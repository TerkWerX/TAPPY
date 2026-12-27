using System.IO;
using System.Text.Json;
using Tappy.Core.Profiles;
using Tappy.Windows.Profiles;

namespace Tappy.App.Runtime;

internal static class SlotBackup
{
    private sealed record Backup(string Format, int Version, JsonElement Profile);

    internal static async Task WriteAsync(string path, TappyProfileSnapshot snapshot)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using var data = JsonDocument.Parse(new ProfileSerializer().Serialize(snapshot));
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                16384, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, new Backup("Tappy.Slot", 1, data.RootElement)).ConfigureAwait(false);
                stream.Flush(true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    internal static async Task<ProfileVersion> ReadAsync(string path)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            var file = await JsonSerializer.DeserializeAsync<Backup>(stream).ConfigureAwait(false);
            if (file is not { Format: "Tappy.Slot", Version: 1, Profile.ValueKind: JsonValueKind.Object } ||
                !file.Profile.TryGetProperty("Controllers", out var devices) || devices.ValueKind != JsonValueKind.Array ||
                !file.Profile.TryGetProperty("SchemaVersion", out _))
            { throw new InvalidDataException("Select a Tappy device slot backup."); }
            return new ProfileVersion(File.GetLastWriteTimeUtc(path),
                new ProfileSerializer().Deserialize(file.Profile.GetRawText()));
        }
        catch (JsonException ex) { throw new InvalidDataException("Unreadable slot backup.", ex); }
    }
}
