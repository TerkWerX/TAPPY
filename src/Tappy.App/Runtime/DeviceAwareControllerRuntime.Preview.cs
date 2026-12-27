using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Output;

namespace Tappy.App.Runtime;

public sealed partial class DeviceAwareControllerRuntime
{
    // The preview is projected on demand. Never reuse binding names or arbitrary
    // step summaries here because they can contain text, paths and commands.
    internal string RouteLabel()
    {
        lock (_gate)
        {
            if (_isRehearsal && _engine.LastRehearsalRoute is { } last) return $"Last rehearsal • {last.Bank} • {last.Target.Value}";
            return Scene.Active.Count > 0 ? "Foreground rules active" : "Manual routing";
        }
    }

    internal string RehearsalPreview(string? physicalId)
    {
        lock (_gate)
        {
            if (!_isRehearsal) { return "Enable Rehearsal before previewing a control."; }
            if (GetBankEndpoint() is not { } endpoint ||
                FindEditableController(endpoint.PersistentId) is not { } controller)
            { return "Identify and confirm a controller in Rehearsal."; }
            if (physicalId is null || AssignmentReportLocked(physicalId) is not { } report)
            { return "Select or press an assignable control."; }
            var id = new ControlId(report);
            var layer = controller.Layers.Single(l => l.Id == controller.ActiveLayerId);
            var combination = controller.Combinations.FirstOrDefault(c => c.ControlId == id);
            var kind = combination is null ? _controlLabels.GetValueOrDefault(id, "Selected control") :
                $"Combination of {combination.Members.Count} controls";
            List<string> lines = [$"{endpoint.DisplayName} · Bank {controller.Layers.IndexOf(layer) + 1}", kind, ""];
            if (_engine.LastRehearsalRoute is { } route)
            {
                var effective = controller.Layers.FirstOrDefault(l => l.Id == route.Bank)?.Bindings.FirstOrDefault(b => b.ControlId == route.Target);
                lines.Add($"Last resolved press • {route.Bank} • {route.Target.Value}");
                if (effective != null && !controller.BankControls.Any(b => b.ControlId == route.Target))
                {
                    Timeline(lines, "Resolved press", effective.PressAction, effective.PressSequence);
                    Timeline(lines, "Resolved release", effective.ReleaseAction, effective.ReleaseSequence);
                }
                lines.Add("Selected tile in manual bank");
            }
            if (Scene.Active.Count > 0) lines.Add("Manual bank preview only. Foreground rules may select another bank.");
            var gestures = _engine.GesturesFor(endpoint.PersistentId, layer.Id, id);
            if (gestures.Count > 0)
            {
                lines.Add("Gesture rules · " + string.Join(", ", gestures));
                lines.Add("Rules may redirect this control. The timeline below describes its original assignment.");
            }
            var navigation = controller.BankControls.FirstOrDefault(b => b.ControlId == id);
            var binding = layer.Bindings.FirstOrDefault(b => b.ControlId == id);
            bool Active(ControlCombination item) =>
                controller.BankControls.Any(b => b.ControlId == item.ControlId) ||
                layer.Bindings.Any(b => b.Enabled && b.ControlId == item.ControlId);
            var overlaps = controller.Combinations.Count(c => c.ControlId != id && Active(c) &&
                (combination is null ? c.Members.Contains(id) : c.Members.Intersect(combination.Members).Any()));
            if (overlaps > 0)
            {
                lines.Add($"Conflict check · {overlaps} overlapping combination(s). The largest match wins. Equal largest matches cancel.");
            }
            if (combination is not null || overlaps > 0)
            { lines.Add("Dispatch waits until all participating buttons are released."); }
            if (navigation is not null)
            {
                lines.Add($"Bank control · {navigation.Operation} on release. Navigation stays active in Rehearsal.");
                if (binding is not null) { lines.Add("The all-bank control overrides this bank’s assignment."); }
            }
            else if (binding is null) { lines.Add("No assignment in this bank."); }
            else if (!binding.Enabled) { lines.Add("Assignment disabled. Review its saved steps."); }
            else if ((combination is not null || overlaps > 0) && ControlCombination.RequiresHold(binding))
            { lines.Add("Blocked · combinations require run-once actions."); }
            else
            {
                if (controller.SourceMode.Effective != EffectiveSourceMode.PassThrough)
                { lines.Add("Blocked · requested input mode is unavailable."); }
                Timeline(lines, "Press", binding.PressAction, binding.PressSequence);
                Timeline(lines, "Release", binding.ReleaseAction, binding.ReleaseSequence);
                if (!binding.PressSequence.IsEmpty && !binding.ReleaseSequence.IsEmpty &&
                    binding.PressSequence.Mode == ControllerActionSequenceMode.RunOnce)
                { lines.Add("The release sequence waits for the press sequence to finish."); }
                lines.Add("Macro output suppressed by Rehearsal.");
            }
            return string.Join(Environment.NewLine, lines);
        }
    }

    private static string Keys(IEnumerable<KeyboardOutputKey> keys) =>
        string.Join(" + ", keys.Select(k => KeyboardOutputCapabilities.IsSupported(k) ? k.Value : "unsupported key"));

    private static void Timeline(List<string> lines, string phase, KeyboardActionDefinition direct,
        ControllerActionSequenceDefinition sequence)
    {
        if (direct.Mode == KeyboardActionMode.None && sequence.IsEmpty) { return; }
        lines.Add("");
        lines.Add(phase + (sequence.Mode switch
        {
            ControllerActionSequenceMode.WhileHeld => " · held until release",
            ControllerActionSequenceMode.RepeatWhileHeld => " · repeat until release, up to 20 seconds",
            _ => " · once"
        }));
        if (direct.Mode != KeyboardActionMode.None)
        {
            var verb = direct.Mode == KeyboardActionMode.Tap ? "Tap" : "Hold until release";
            lines.Add($"+0 ms   {verb} {Keys(direct.Keys)}");
        }
        var time = 0;
        foreach (var step in sequence.Steps)
        {
            var held = sequence.Mode == ControllerActionSequenceMode.WhileHeld;
            var duration = step.Type switch
            {
                ControllerActionStepType.Delay => step.DurationMs,
                ControllerActionStepType.KeyboardChord when !held => Math.Clamp(step.DurationMs, 1, 5000),
                _ => 0
            };
            var label = step.Type switch
            {
                ControllerActionStepType.KeyboardChord when held => $"Hold {Keys(step.Keys)}",
                ControllerActionStepType.KeyboardChord => $"Tap {Keys(step.Keys)} for {duration} ms",
                ControllerActionStepType.KeyDown => $"Key down · {Keys(step.Keys)}",
                ControllerActionStepType.KeyUp => $"Key up · {Keys(step.Keys)}",
                ControllerActionStepType.Delay => $"Wait {duration} ms",
                ControllerActionStepType.Text => $"Type text · {step.Value.Length} characters hidden",
                ControllerActionStepType.PowerShellCommand => "PowerShell · command hidden",
                ControllerActionStepType.LaunchProgram => "Launch · destination hidden",
                ControllerActionStepType.Midi => "MIDI message",
                ControllerActionStepType.Osc => "OSC message",
                ControllerActionStepType.MouseButton => "Mouse button",
                ControllerActionStepType.MouseMove => "Mouse movement",
                ControllerActionStepType.MouseWheel => "Scroll",
                _ => "Unknown action"
            };
            lines.Add($"+{time} ms   {label}");
            time += duration;
        }
    }
}
