using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Homeform;

public sealed class ModelPackManifest
{
    public string Format { get; set; } = "";
    public string Id { get; set; } = "";
    public string Version { get; set; } = "";
    public string Name { get; set; } = "";
    public List<ModelPackEntry> Models { get; set; } = new();
}

public sealed class ModelPackEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string File { get; set; } = "";
    [JsonPropertyName("dimensions_m")] public float[] Dimensions { get; set; } = Array.Empty<float>();
    public string Sha256 { get; set; } = "";
    public FurnitureProperties? Properties { get; set; }
}

public sealed record InstalledModelPack(ModelPackManifest Manifest, string Directory);
public sealed record ModelPackPreview(ModelPackManifest Manifest, string Sha256);
public sealed record CatalogModel(InstalledModelPack Pack, ModelPackEntry Model);

// Data-only ZIP packs. Installation stages a fully validated archive before publishing
// an immutable version directory, so old projects can keep using their original files.
public static class ModelPackStore
{
    // Keep historical installations for saved projects; expose each model only once in the catalog.
    public static CatalogModel[] Catalog(string root) => List(root)
        .SelectMany(pack => pack.Manifest.Models.Select(model => new CatalogModel(pack, model)))
        .GroupBy(entry => entry.Model.Id, StringComparer.OrdinalIgnoreCase)
        .Select(group => group.OrderByDescending(entry => entry.Pack.Manifest.Version,
            Comparer<string>.Create(CompareVersions)).ThenBy(entry => entry.Pack.Manifest.Id, StringComparer.Ordinal).First())
        .OrderBy(entry => entry.Model.Name, StringComparer.Ordinal).ToArray();

    public static int CompareVersions(string left, string right)
    {
        var a = left.Split('-', 2); var b = right.Split('-', 2);
        var av = a[0].Split('.'); var bv = b[0].Split('.');
        for (int i = 0; i < 3; i++)
        {
            int result = System.Numerics.BigInteger.Parse(av[i]).CompareTo(System.Numerics.BigInteger.Parse(bv[i]));
            if (result != 0) return result;
        }
        if (a.Length != b.Length) return a.Length == 1 ? 1 : -1;
        if (a.Length == 1) return 0;
        var ap = a[1].Split('.'); var bp = b[1].Split('.');
        for (int i = 0; i < Math.Min(ap.Length, bp.Length); i++)
        {
            bool an = ap[i].All(c => c >= '0' && c <= '9'), bn = bp[i].All(c => c >= '0' && c <= '9');
            var ai = an ? System.Numerics.BigInteger.Parse(ap[i]) : System.Numerics.BigInteger.Zero;
            var bi = bn ? System.Numerics.BigInteger.Parse(bp[i]) : System.Numerics.BigInteger.Zero;
            int result = an && bn ? ai.CompareTo(bi) : an != bn ? (an ? -1 : 1) : string.Compare(ap[i], bp[i], StringComparison.Ordinal);
            if (result != 0) return result;
        }
        return ap.Length.CompareTo(bp.Length);
    }

    private const long MaxBytes = 512L * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static readonly Regex Identifier = new(@"^[a-z0-9][a-z0-9._-]{0,79}$");
    private static readonly Regex Version = new(@"^\d+\.\d+\.\d+(?:-[a-zA-Z0-9.-]+)?$");
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        { ".json", ".glb", ".png", ".jpg", ".jpeg", ".webp", ".txt", ".md" };

    private static string SafePath(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Contains('\\') || value.Contains(':') || value.StartsWith('/'))
            throw new InvalidDataException("套件內含無效檔案路徑。");
        var segments = value.TrimEnd('/').Split('/');
        if (segments.Any(s => s.Length == 0 || s is "." or ".." || s.EndsWith('.') || s.EndsWith(' ')
            || s.Any(c => char.IsControl(c) || "<>\"|?*".Contains(c))))
            throw new InvalidDataException("套件內含不安全的檔案路徑。");
        return string.Join('/', segments);
    }

    private static void ValidateManifest(ModelPackManifest manifest)
    {
        if (manifest.Format != "homeform-model-pack-v1" || !Identifier.IsMatch(manifest.Id ?? "")
            || !Version.IsMatch(manifest.Version ?? "") || string.IsNullOrWhiteSpace(manifest.Name)
            || manifest.Name.Length > 200 || manifest.Models is not { Count: > 0 and <= 2000 })
            throw new InvalidDataException("不是支援的 Homeform 模型套件，或缺少名稱、ID、版本與物件清單。");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var model in manifest.Models)
        {
            model?.Properties?.Validate();
            if (model == null || !Identifier.IsMatch(model.Id ?? "") || !ids.Add(model.Id!)
                || string.IsNullOrWhiteSpace(model.Name) || model.Name.Length > 200
                || !SafePath(model.File).EndsWith(".glb", StringComparison.OrdinalIgnoreCase)
                || model.Dimensions is not { Length: 3 } || model.Dimensions.Any(v => !float.IsFinite(v) || v < .001f || v > 30)
                || model.Dimensions[1] > 8
                || (model.Sha256?.Length > 0 && !Regex.IsMatch(model.Sha256, "^[a-fA-F0-9]{64}$")))
                throw new InvalidDataException("套件的物件 ID、檔案或尺寸資料無效。");
        }
    }

    private static (ModelPackManifest Manifest, Dictionary<string, ZipArchiveEntry> Files) Read(ZipArchive archive)
    {
        if (archive.Entries.Count > 5000) throw new InvalidDataException("套件的檔案數量過多。");
        long total = 0;
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            var name = SafePath(entry.FullName);
            if ((entry.ExternalAttributes >> 16 & 0xf000) == 0xa000)
                throw new InvalidDataException("套件不能包含符號連結。");
            if (entry.FullName.EndsWith('/')) continue;
            if (!Extensions.Contains(Path.GetExtension(name)) || entry.Length > MaxBytes || total > MaxBytes-entry.Length)
                throw new InvalidDataException("套件包含不支援的檔案，或解壓後超過 512 MiB。");
            total += entry.Length;
            if (!entries.TryAdd(name, entry)) throw new InvalidDataException("套件內有重複的檔案路徑。");
        }
        var catalogs = entries.Where(pair => pair.Key == "catalog.json" || pair.Key.EndsWith("/catalog.json", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (catalogs.Length != 1 || catalogs[0].Value.Length > 1024*1024)
            throw new InvalidDataException("套件必須包含一份 catalog.json 清單。");
        using var stream = catalogs[0].Value.Open();
        var manifest = JsonSerializer.Deserialize<ModelPackManifest>(stream, Json) ?? throw new InvalidDataException("套件清單無效。");
        ValidateManifest(manifest);
        var prefix = catalogs[0].Key[..^"catalog.json".Length];
        var files = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (var pair in entries)
        {
            if (!pair.Key.StartsWith(prefix, StringComparison.Ordinal)) throw new InvalidDataException("套件內含清單資料夾以外的檔案。");
            files.Add(pair.Key[prefix.Length..], pair.Value);
        }
        foreach (var model in manifest.Models)
            if (!files.ContainsKey(model.File)) throw new InvalidDataException($"套件缺少模型：{model.File}");
        return (manifest, files);
    }

    private static string Hash(Stream stream) => Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();

    public static ModelPackPreview Inspect(string zip)
    {
        using var input = System.IO.File.OpenRead(zip);
        if (input.Length > MaxBytes) throw new InvalidDataException("模型套件不能超過 512 MiB。");
        var sha = Hash(input);
        input.Position = 0;
        using var archive = new ZipArchive(input, ZipArchiveMode.Read);
        return new(Read(archive).Manifest, sha);
    }

    public static InstalledModelPack Install(string zip, string root, string expectedSha)
    {
        using var input = System.IO.File.OpenRead(zip);
        if (input.Length > MaxBytes || Hash(input) != expectedSha) throw new InvalidDataException("套件檔案已變更，請重新選取。");
        input.Position = 0;
        using var archive = new ZipArchive(input, ZipArchiveMode.Read);
        var (manifest, files) = Read(archive);
        System.IO.Directory.CreateDirectory(root);
        var destination = Path.Combine(Path.GetFullPath(root), manifest.Id, manifest.Version);
        if (System.IO.Directory.Exists(destination))
        {
            if (System.IO.File.ReadAllText(Path.Combine(destination,".archive-sha256")) == expectedSha)
                return new(manifest, destination);
            throw new InvalidDataException("此版本已安裝但內容不同，請使用新的套件版本。");
        }
        var staging = Path.Combine(Path.GetFullPath(root), ".install-"+Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(staging);
        try
        {
            foreach (var (relative, entry) in files)
            {
                var target = Path.Combine(staging, relative.Replace('/', Path.DirectorySeparatorChar));
                System.IO.Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using var source = entry.Open();
                using var output = System.IO.File.Create(target);
                var buffer = new byte[81920];
                int count;
                while ((count = source.Read(buffer)) > 0)
                {
                    if (output.Length > entry.Length-count) throw new InvalidDataException("套件檔案超出宣告大小。");
                    output.Write(buffer,0,count);
                }
                if (output.Length != entry.Length) throw new InvalidDataException("套件檔案不完整。");
            }
            foreach (var model in manifest.Models)
            {
                using var file = System.IO.File.OpenRead(Path.Combine(staging,model.File));
                if (!string.IsNullOrEmpty(model.Sha256) && !Hash(file).Equals(model.Sha256,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"模型校驗失敗：{model.Name}");
                file.Position = 0;
                using var reader = new BinaryReader(file);
                if (file.Length < 20 || reader.ReadUInt32() != 0x46546c67 || reader.ReadUInt32() != 2 || reader.ReadUInt32() != file.Length)
                    throw new InvalidDataException($"不是有效的 GLB 模型：{model.Name}");
                var length = reader.ReadUInt32();
                if (reader.ReadUInt32() != 0x4e4f534a || length > file.Length-20 || length > 32*1024*1024)
                    throw new InvalidDataException("GLB 模型清單無效。");
                using var gltf = JsonDocument.Parse(reader.ReadBytes((int)length));
                // Self-contained GLBs work across machines without fetching external files.
                foreach (var group in new[] { "buffers", "images" })
                    if (gltf.RootElement.TryGetProperty(group, out var items))
                        foreach (var item in items.EnumerateArray())
                            if (item.TryGetProperty("uri",out var uri) && !(uri.GetString()??"").StartsWith("data:",StringComparison.Ordinal))
                                throw new InvalidDataException("模型的貼圖與資料必須包含在 GLB 中。");
            }
            System.IO.File.WriteAllText(Path.Combine(staging,".archive-sha256"),expectedSha);
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            System.IO.Directory.Move(staging,destination);
            return new(manifest,destination);
        }
        finally { if (System.IO.Directory.Exists(staging)) System.IO.Directory.Delete(staging,true); }
    }

    // Removes every installed version of one pack. Projects that used it fall back to placeholder boxes.
    public static void Remove(string root, string id)
    {
        if (!Identifier.IsMatch(id ?? "")) throw new InvalidDataException("套件 ID 無效。");
        var folder = Path.Combine(Path.GetFullPath(root), id!);
        if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
    }

    public static IEnumerable<InstalledModelPack> List(string root)
    {
        if (!System.IO.Directory.Exists(root)) yield break;
        foreach (var folder in System.IO.Directory.EnumerateDirectories(root).Where(p => !Path.GetFileName(p).StartsWith('.')).OrderBy(p=>p))
        foreach (var version in System.IO.Directory.EnumerateDirectories(folder).OrderBy(p=>p))
        {
            ModelPackManifest? manifest = null;
            try
            {
                manifest = JsonSerializer.Deserialize<ModelPackManifest>(System.IO.File.ReadAllText(Path.Combine(version,"catalog.json")),Json);
                if (manifest != null) ValidateManifest(manifest);
            }
            catch { manifest = null; }
            if (manifest != null) yield return new(manifest,version);
        }
    }
}
