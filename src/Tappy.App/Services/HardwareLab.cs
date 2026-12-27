using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tappy.App.Services;

internal static class HardwareLab
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record Pack(int Version, string Model, string[] Labels);

    internal static Pack Verify(Stream source, IEnumerable<string> trustedKeys)
    {
        using var zip = new ZipArchive(source, ZipArchiveMode.Read, true);
        if (zip.Entries.Count != 2) throw new InvalidDataException("Expected manifest and signature only.");
        byte[] Entry(string name, int limit)
        {
            var entry = zip.GetEntry(name) ?? throw new InvalidDataException("Missing " + name);
            if (entry.Length < 1 || entry.Length > limit) throw new InvalidDataException("Invalid entry size.");
            using var stream = entry.Open();
            var data = new byte[(int)entry.Length];
            stream.ReadExactly(data);
            if (stream.ReadByte() != -1) throw new InvalidDataException("Unexpected trailing data.");
            return data;
        }
        var bytes = Entry("controller.json", 65536);
        var signature = Entry("signature.bin", 1024);
        if (!trustedKeys.Any(pem =>
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(pem);
            return rsa.KeySize >= 2048 && rsa.VerifyData(bytes, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        })) throw new InvalidDataException("No trusted publisher verified this pack.");
        var pack = JsonSerializer.Deserialize<Pack>(bytes);
        static bool Valid(string s) => !string.IsNullOrWhiteSpace(s) && s.Length <= 80 && !s.Any(char.IsControl);
        if (pack is not { Version: 1, Labels.Length: > 0 and <= 256 } || !Valid(pack.Model) || !pack.Labels.All(Valid))
            throw new InvalidDataException("Invalid controller labels.");
        return pack;
    }

    private static string[] TrustedKeys()
    {
        var trust = Path.Combine(AppContext.BaseDirectory, "ControllerPacks", "trusted-publishers.json");
        using var doc = JsonDocument.Parse(File.ReadAllBytes(trust));
        var root = doc.RootElement;
        if (root.GetProperty("product").GetString() != "Tappy" || root.GetProperty("schema_version").GetInt32() != 1)
            throw new InvalidDataException("Unknown trust list.");
        return root.GetProperty("publishers").EnumerateArray().Select(p => p.GetProperty("publicKeyPem").GetString()!).ToArray();
    }

    internal static IEnumerable<Pack> Catalog()
    {
        if (!Directory.Exists(StudioData.Root)) yield break;
        var keys = TrustedKeys();
        foreach (var path in Directory.EnumerateFiles(StudioData.Root, "pack-*.json").Take(100))
        {
            if (new FileInfo(path).Length > 180000) throw new InvalidDataException("Oversized cached pack.");
            var data = JsonSerializer.Deserialize<byte[]>(File.ReadAllBytes(path)) ?? throw new InvalidDataException("Empty pack.");
            using var stream = new MemoryStream(data, false);
            var pack = Verify(stream, keys);
            yield return pack;
        }
    }

    internal static Pack Install(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 131072) throw new InvalidDataException("Pack exceeds 128 KiB.");
        using var copy = new MemoryStream();
        file.CopyTo(copy);
        copy.Position = 0;
        var data = copy.ToArray();
        var pack = Verify(copy, TrustedKeys());
        StudioData.Save("pack-" + Convert.ToHexString(SHA256.HashData(data)) + ".json", data);
        return pack;
    }

    internal static string[] Learn(string identity, byte[] idle, byte[] sample)
    {
        if (string.IsNullOrWhiteSpace(identity) || idle.Length is < 2 or > 65 || idle.Length != sample.Length || idle[0] != sample[0])
            throw new ArgumentException("Use the same device and report ID with 1–64 data bytes.");
        return Enumerable.Range(0, (idle.Length - 1) * 8)
            .Where(bit => ((idle[1 + bit / 8] ^ sample[1 + bit / 8]) & (1 << (bit % 8))) != 0)
            .Select(bit => $"{identity}:report-{idle[0]}:bit-{bit}").ToArray();
    }
}
