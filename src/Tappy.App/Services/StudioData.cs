using System.Text.Json;
using Tappy.Core.Models;
using Tappy.Core.Output;

namespace Tappy.App.Services;

internal static class StudioData
{
    internal static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tappy", "Studio");
    internal static T Read<T>(string file) where T : new()
    {
        return ReadAt<T>(Path.Combine(Root, file));
    }

    internal static T ReadAt<T>(string path) where T : new()
    {
        if (!File.Exists(path) && !File.Exists(path + ".previous")) return new();
        try { return Decode<T>(path); }
        catch (Exception ex) when ((ex is JsonException or FileNotFoundException) && File.Exists(path + ".previous"))
        {
            return Decode<T>(path + ".previous");
        }
    }

    private static T Decode<T>(string path) =>
        JsonSerializer.Deserialize<T>(File.ReadAllBytes(path)) ?? throw new JsonException("Empty Studio record.");

    internal static void Save<T>(string file, T data) => SaveAt(Path.Combine(Root, file), data);

    internal static void SaveAt<T>(string path, T data)
    {
        var folder = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(folder);
        var temporary = Path.Combine(folder, Guid.NewGuid().ToString("N"));
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(data);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }
            if (!File.Exists(path)) File.Move(temporary, path);
            else
            {
                string backup = path + ".previous";
                try { _ = Decode<T>(path); }
                catch (JsonException) { backup = path + ".damaged-" + Guid.NewGuid().ToString("N"); }
                File.Replace(temporary, path, backup);
            }
        }
        finally { File.Delete(temporary); }
    }

    internal static int Scale(int sample, int low, int high)
    {
        if (low == high) throw new ArgumentException("Endpoints must differ.");
        return (int)Math.Round(127 * Math.Clamp((sample - (double)low) / (high - (double)low), 0, 1));
    }

    internal static string Preview(ControllerActionStepDefinition step) => step.Type switch
    {
        ControllerActionStepType.Midi => $"{step.Target} • {MidiMessageParser.Parse(step.Value)}",
        ControllerActionStepType.Osc when step.Amount is > 0 and <= 65535 && !string.IsNullOrWhiteSpace(step.Target)
            => $"{step.Target}:{step.Amount} • {Convert.ToHexString(OscPacketBuilder.Build(step.Value, step.Arguments))}",
        _ => throw new ArgumentException("Only MIDI and OSC presets with valid endpoints are supported.")
    };

    internal static string Help(string query)
    {
        string[] topics =
        [
            "Emergency stop • Press Pause/Break or choose Emergency stop in the tray. Check output cleanup before continuing.",
            "Rehearsal • Verify mappings with output disabled. Windows still receives pass-through keys.",
            "Bank • Group-select controls, open Bank tools, choose a destination and preview a batch or application template. Undo and redo apply to this window only.",
            "Restore • Exit Tappy. Use tools/Workspace.ps1 Restore with a trusted snapshot path. Profile history restores individual saves.",
            "Timing • Enable Time added steps in the assignment editor. Delays measure time between added steps. Edit release switches sides.",
            "Variables • In Text enter one name=value per line. Preview {name}, {control} and {layer} before inserting fixed text.",
            "Scene • Confirm a controller, enter the foreground process name and choose a bank. The rule lasts for this session.",
            "MIDI and OSC • Use Presets and simulated send in the editor to review packets without transmitting.",
            "Sign-in • Manage the per-user shortcut separately from Start minimized. An edited or conflicting shortcut stays untouched.",
            "Trigger simulator • Enter synthetic joystick samples and MIDI transport or SysEx bytes. No device is opened.",
            "Rollover • Open the live overlay to view held controls. Its 100 ms sampling interval can miss short taps.",
            "PowerShell • Only run trusted commands. One-shot capture keeps up to 4096 characters per stream in memory until viewed or replaced."
        ];
        var results = topics.Where(t => t.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
        return results.Length == 0 ? "No matching help topic." : string.Join("\n\n", results);
    }

}
