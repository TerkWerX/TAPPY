using System.IO;
using System.Text.Json;
using Tappy.App.Runtime;
using Tappy.Core.Execution;

namespace Tappy.App.ViewModels;

public sealed partial class ControllerWorkspace
{
    private readonly ChordHub _chordHub = new();
    private GestureRule[] _gestureRules = [];
    private string? _gesturePath;
    internal IReadOnlyList<GestureRule> GestureRules => _gestureRules;
    internal string? GestureLoadError { get; private set; }

    private void LoadGestures(string? settingsPath)
    {
        if (settingsPath is null) { return; }
        _gesturePath = settingsPath + ".gestures.json";
        try
        {
            var rules = JsonSerializer.Deserialize<GestureRule[]>(File.ReadAllBytes(_gesturePath))
                ?? throw new InvalidDataException("Empty gesture data.");
            GestureRule.Validate(rules);
            _gestureRules = rules;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            GestureLoadError = "Gesture settings could not be read. Restore the local gestures file and restart before enabling output.";
        }
    }

    internal RuntimeOperation SaveGestures(GestureRule[] rules)
    {
        if (GestureLoadError is not null) { return RuntimeOperation.Failed(GestureLoadError); }
        var runtimes = Tabs.Select(t => t.Runtime).OfType<DeviceAwareControllerRuntime>().ToArray();
        var installed = new List<DeviceAwareControllerRuntime>();
        string? temp = null;
        try
        {
            GestureRule.Validate(rules);
            if (_gesturePath is not null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_gesturePath))!);
                temp = _gesturePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(rules));
            }
            foreach (var runtime in runtimes)
            {
                runtime.InstallGestures(rules, _chordHub);
                installed.Add(runtime);
            }
            if (temp is not null) { File.Move(temp, _gesturePath!, overwrite: true); }
            _gestureRules = rules;
            return RuntimeOperation.Ok("Gestures saved. All tabs remain in Rehearsal.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        {
            foreach (var runtime in installed)
            {
                try { runtime.InstallGestures(_gestureRules, _chordHub); }
                catch (InvalidOperationException)
                { GestureLoadError = "Gesture configuration changed during input. Restart Tappy before enabling output."; }
            }
            return RuntimeOperation.Failed(GestureLoadError ?? e.Message);
        }
        finally
        {
            if (temp is not null)
            {
                try { File.Delete(temp); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
