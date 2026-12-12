using Godot;
using Homeform;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

// Tests construct their own archives from checked-in model sources. No historical
// release ZIPs or network downloads are required on a clean checkout.
internal static class ModelPackFixtures
{
    public static string Starter(string directory)
        => Build("starter", null, directory);

    public static string AirConditioning(string directory)
        => Build("air-conditioning", null, directory);

    public static string Lounge(string version, string directory)
        => Build("lounge", version, directory);

    private static string Build(string packName, string? version, string directory)
    {
        var root = ProjectSettings.GlobalizePath("res://../model-packs/" + packName);
        var manifest = JsonSerializer.Deserialize<ModelPackManifest>(File.ReadAllText(Path.Combine(root, "catalog.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        if (version != null)
        {
            var ids = version switch
            {
                "1.0.0" or "1.1.0" => new[] { "soft-sofa-charcoal-230" },
                "1.2.0" => new[] { "soft-sofa-charcoal-230", "corduroy-swivel-chair-orange-63", "striped-rug-black-white-240x170", "floor-lamp-blue-182" },
                "1.3.0" => new[] { "soft-sofa-charcoal-230", "corduroy-swivel-chair-orange-63", "striped-rug-black-white-240x170", "floor-lamp-blue-182", "round-table-oak-black-105", "shell-chair-oak-black-52", "tv-stand-white-open-160" },
                // 1.5.0 appended the pendants to these fourteen; 1.6.0 added the bedroom set and espresso machine.
                "1.4.0" => manifest.Models.Take(14).Select(m => m.Id).ToArray(),
                "1.7.0" => manifest.Models.Take(28).Select(m => m.Id).ToArray(),
                "1.6.0" => manifest.Models.Take(24).Select(m => m.Id).ToArray(),
                "1.5.0" => manifest.Models.Where((m, index) => index < 14 || m.Properties?.Hanging != null).Select(m => m.Id).ToArray(),
                _ when version == manifest.Version => manifest.Models.Select(m => m.Id).ToArray(),
                _ => throw new InvalidOperationException("Unsupported fixture version: " + version)
            };
            manifest.Models = manifest.Models.Where(model => ids.Contains(model.Id)).ToList();
            if (manifest.Models.Count != ids.Length) throw new InvalidDataException("Fixture model source is missing.");
            manifest.Version = version;
        }
        Directory.CreateDirectory(directory);
        var destination = Path.Combine(directory, $"fixture-{packName}-{manifest.Version}.zip");
        using var archive = new ZipArchive(File.Create(destination), ZipArchiveMode.Create);
        foreach (var model in manifest.Models)
        {
            var bytes = File.ReadAllBytes(Path.Combine(root, model.File));
            if (packName == "lounge" && version == "1.0.0")
            {
                bytes = WithoutFurnitureProperties(bytes);
                model.Properties = null;
            }
            model.Sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            using var stream = archive.CreateEntry(model.File, CompressionLevel.Fastest).Open();
            stream.Write(bytes);
        }
        using (var stream = archive.CreateEntry("catalog.json").Open()) JsonSerializer.Serialize(stream, manifest);
        return destination;
    }

    private static byte[] WithoutFurnitureProperties(byte[] glb)
    {
        int oldLength = BitConverter.ToInt32(glb, 12);
        var json = JsonNode.Parse(Encoding.UTF8.GetString(glb, 20, oldLength))!.AsObject();
        if (json["extras"] is JsonObject extras) extras.Remove("homeform_properties");
        var encoded = Encoding.UTF8.GetBytes(json.ToJsonString());
        int length = (encoded.Length + 3) & ~3;
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write(0x46546c67u); writer.Write(2u); writer.Write((uint)(glb.Length - oldLength + length));
        writer.Write((uint)length); writer.Write(0x4e4f534au); writer.Write(encoded);
        for (int i = encoded.Length; i < length; i++) writer.Write((byte)' ');
        writer.Write(glb, 20 + oldLength, glb.Length - 20 - oldLength);
        return output.ToArray();
    }
}
