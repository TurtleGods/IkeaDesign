using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Homeform;

public sealed class MaterialPackManifest
{
    public string Format { get; set; } = "";
    public string Id { get; set; } = "";
    public string Version { get; set; } = "";
    public string Name { get; set; } = "";
    public List<SurfaceMaterialEntry> Materials { get; set; } = new();
}

public sealed class SurfaceMaterialEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Color { get; set; } = "";
    public string Normal { get; set; } = "";
    public string Roughness { get; set; } = "";
    public Dictionary<string,string> Sha256 { get; set; } = new();
    public float DefaultSize { get; set; } = 1;
    public float NormalDepth { get; set; } = .3f;
    public float RoughnessScale { get; set; } = 1;
    public bool MirrorRepeat { get; set; }
    public float[] SampleRegion { get; set; } = new[]{0f,0f,1f,1f};
    public string Source { get; set; } = "";
    public string License { get; set; } = "";
    public IEnumerable<string> Maps => new[]{Color,Normal,Roughness};
}

public sealed record CatalogMaterial(string Key,string Directory,SurfaceMaterialEntry Entry);

// Data-only, versioned material packs. Validate every entry and texture hash before
// publishing an installation, and keep earlier versions for existing room files.
public static class MaterialPackStore
{
    private const long Limit=128*1024*1024;
    private static readonly Regex Id=new("^[a-z0-9][a-z0-9-]{0,79}$");
    private static readonly Regex Version=new("^[0-9]{1,6}\\.[0-9]{1,6}\\.[0-9]{1,6}$");
    public static MaterialPackManifest Parse(string json)
    {
        var pack=JsonSerializer.Deserialize<MaterialPackManifest>(json) ?? throw new InvalidDataException("材質清單無效。");
        if(pack.Format!="homeform-material-pack-v1" || !Id.IsMatch(pack.Id) || !Version.IsMatch(pack.Version)
            || string.IsNullOrWhiteSpace(pack.Name) || pack.Materials is not { Count: >0 and <=100 })
            throw new InvalidDataException("不是支援的材質套件。");
        var ids=new HashSet<string>();
        foreach(var material in pack.Materials)
        {
            if(material==null || !Id.IsMatch(material.Id) || !ids.Add(material.Id) || string.IsNullOrWhiteSpace(material.Name)
                || !float.IsFinite(material.DefaultSize) || material.DefaultSize<.05f || material.DefaultSize>20
                || !float.IsFinite(material.NormalDepth) || material.NormalDepth<0 || material.NormalDepth>2
                || !float.IsFinite(material.RoughnessScale) || material.RoughnessScale<.05f || material.RoughnessScale>2
                || material.SampleRegion is not { Length:4 } || material.SampleRegion.Any(v=>!float.IsFinite(v) || v<0 || v>1)
                || material.SampleRegion[2]<=0 || material.SampleRegion[3]<=0
                || material.SampleRegion[0]+material.SampleRegion[2]>1 || material.SampleRegion[1]+material.SampleRegion[3]>1)
                throw new InvalidDataException("材質參數無效。");
            foreach(var map in material.Maps)
                if(!SafeName(map) || Path.GetExtension(map).ToLowerInvariant() is not (".jpg" or ".png")
                    || !material.Sha256.TryGetValue(map,out var hash) || !Regex.IsMatch(hash,"^[a-f0-9]{64}$"))
                    throw new InvalidDataException("材質缺少貼圖或 SHA256 校驗碼。");
        }
        return pack;
    }
    private static bool SafeName(string name) => !string.IsNullOrEmpty(name) && name.Length<180
        && Regex.IsMatch(name,"^[a-zA-Z0-9_.-]+$") && name is not ("." or "..");
    public static IEnumerable<CatalogMaterial> Entries(MaterialPackManifest pack,string directory)
        => pack.Materials.Select(m=>new CatalogMaterial($"{pack.Id}@{pack.Version}/{m.Id}",directory,m));
    public static IEnumerable<CatalogMaterial> Catalog(string root)
    {
        if(!System.IO.Directory.Exists(root)) return Array.Empty<CatalogMaterial>();
        var result=new List<CatalogMaterial>();
        foreach(var file in System.IO.Directory.EnumerateFiles(root,"catalog.json",SearchOption.AllDirectories))
            try { result.AddRange(Entries(Parse(System.IO.File.ReadAllText(file)),Path.GetDirectoryName(file)!)); }
            catch { /* An incomplete or invalid pack must not prevent starting the app. */ }
        return result;
    }
    public static MaterialPackManifest Install(string zip,string root)
    {
        using var stream=System.IO.File.OpenRead(zip);
        if(stream.Length>Limit) throw new InvalidDataException("材質包不能超過 128 MiB。");
        using var archive=new ZipArchive(stream,ZipArchiveMode.Read);
        long total=0;
        var files=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach(var file in archive.Entries)
        {
            if(!SafeName(file.FullName) || Path.GetExtension(file.FullName).ToLowerInvariant() is not (".json" or ".txt" or ".jpg" or ".png")
                || (file.ExternalAttributes>>16 & 0xf000)==0xa000 || !files.TryAdd(file.FullName,file)
                || file.Length>Limit || (total+=file.Length)>Limit || files.Count>400)
                throw new InvalidDataException("材質包包含不支援的檔案或超出大小限制。");
        }
        if(!files.TryGetValue("catalog.json",out var catalog) || catalog.Length>1024*1024)
            throw new InvalidDataException("缺少材質清單。");
        MaterialPackManifest pack;
        using(var reader=new StreamReader(catalog.Open())) pack=Parse(reader.ReadToEnd());
        // Verify all referenced maps even if this version was previously installed.
        foreach(var material in pack.Materials)
        foreach(var map in material.Maps)
        {
            if(!files.TryGetValue(map,out var file)) throw new InvalidDataException("缺少貼圖："+map);
            using var input=file.Open();
            if(Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant()!=material.Sha256[map])
                throw new InvalidDataException("貼圖校驗失敗："+map);
        }
        stream.Position=0;
        // Archive identity also prevents silently replacing a published version.
        var hash=Convert.ToHexString(SHA256.HashData(stream));
        var destination=Path.Combine(Path.GetFullPath(root),pack.Id,pack.Version);
        if(System.IO.Directory.Exists(destination))
        {
            if(System.IO.File.ReadAllText(Path.Combine(destination,".sha256"))!=hash)
                throw new InvalidDataException("已安裝的同版本內容不同，請提高材質包版本。");
            return pack;
        }
        System.IO.Directory.CreateDirectory(root);
        var staging=Path.Combine(Path.GetFullPath(root),".install-"+Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(staging);
        try
        {
            foreach(var file in files.Values) file.ExtractToFile(Path.Combine(staging,file.FullName));
            System.IO.File.WriteAllText(Path.Combine(staging,".sha256"),hash);
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            System.IO.Directory.Move(staging,destination);
        }
        finally { if(System.IO.Directory.Exists(staging)) System.IO.Directory.Delete(staging,true); }
        return pack;
    }
}
