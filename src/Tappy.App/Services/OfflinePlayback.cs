using Tappy.Core.Models;

namespace Tappy.App.Services;

internal sealed class OfflinePlayback
{
    private readonly Dictionary<string, (ControlBindingDefinition Binding, int Start)> _held = [];
    private readonly List<(int At, string Text)> _events = [];
    internal int Now { get; private set; }
    internal bool Down(string id) => _held.ContainsKey(id);

    internal void Advance(int milliseconds)
    {
        if (milliseconds < 0 || milliseconds > 600000) throw new ArgumentOutOfRangeException(nameof(milliseconds));
        Now = checked(Now + milliseconds);
    }

    internal void Toggle(string id, ControlBindingDefinition binding, string? requireHeld = null)
    {
        if (_events.Count > 4096) throw new InvalidOperationException("Reset the simulation to continue.");
        if (_held.Remove(id, out var item))
        {
            _events.Add((Now, id + " released"));
            var once = item.Binding.PressSequence.Mode == ControllerActionSequenceMode.RunOnce;
            var end = Project(id, item.Binding.PressSequence, item.Start, once ? int.MaxValue : Now);
            Project(id, item.Binding.ReleaseSequence, once ? Math.Max(Now, end) : Now, int.MaxValue);
            Direct(id, item.Binding.ReleaseAction);
            return;
        }
        if (!binding.Enabled || (requireHeld != null && !Down(requireHeld)))
        {
            _events.Add((Now, id + " skipped"));
            return;
        }
        _held.Add(id, (binding.Clone(), Now));
        _events.Add((Now, id + " pressed"));
        Direct(id, binding.PressAction);
    }

    private void Direct(string id, KeyboardActionDefinition action)
    {
        if (action.Keys.Count > 0) _events.Add((Now, $"{id} {action.Mode} {string.Join(" + ", action.Keys.Select(k => k.Value))}"));
    }

    private int Project(string id, ControllerActionSequenceDefinition sequence, int at, int until)
    {
        foreach (var step in sequence.Steps)
        {
            if (at > until) break;
            if (step.Type == ControllerActionStepType.Delay) at = checked(at + step.DurationMs);
            else _events.Add((at, $"{id} {step.Type}"));
        }
        return at;
    }

    internal string[] Timeline() => _events.OrderBy(e => e.At).Select(e => $"{e.At} ms • {e.Text}").ToArray();
}
