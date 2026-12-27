using Tappy.App.Services;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Profiles;

namespace Tappy.App.Runtime;

internal sealed record BankPreview(ControllerBankEndpoint Endpoint, string Destination, string Before,
    string After, int Changes, string Summary, string Context);

public sealed partial class DeviceAwareControllerRuntime
{
    private ControllerProfile BankController(ControllerBankEndpoint expected)
    {
        if (!_isRehearsal || _restoring || !expected.SameConnection(GetBankEndpoint()))
        { throw new InvalidOperationException("Return to Rehearsal and reopen bank tools for this controller."); }
        return FindEditableController(expected.PersistentId)!;
    }

    private static InputLayerDefinition BankById(ControllerProfile controller, string id) =>
        controller.Layers.FirstOrDefault(l => l.Id == id) ??
            throw new InvalidOperationException("That bank is no longer available.");

    internal string ExportBank(ControllerBankEndpoint endpoint, string bank)
    {
        lock (_gate) { return PortableBank.Export(BankById(BankController(endpoint), bank)); }
    }

    private static string BankContext(ControllerProfile controller) => System.Text.Json.JsonSerializer.Serialize(new
    {
        Controls = controller.Layout.Rows.SelectMany(row => row.Controls).Select(c => c.ControlId?.Value),
        controller.Combinations,
        controller.BankControls
    });

    internal BankPreview PreviewBank(ControllerBankEndpoint endpoint, string destination, string json)
    {
        var source = PortableBank.Read(json);
        lock (_gate)
        {
            var controller = BankController(endpoint);
            var target = BankById(controller, destination);
            var next = target.Clone();
            var controls = controller.Layout.Rows.SelectMany(row => row.Controls)
                .Where(c => c.ControlId.HasValue).Select(c => c.ControlId!.Value).ToHashSet();
            controls.UnionWith(controller.Combinations.Select(c => c.ControlId));
            var changes = 0;
            var skipped = 0;
            var rows = new List<string>();
            foreach (var binding in source.Bindings)
            {
                var id = binding.ControlId;
                var reason = !controls.Contains(id) ? "missing ID" : AssignmentReportLocked(id.Value) is null ? "reserved" :
                    id.Value == TargusKeypadLayout.TripleZeroReference || controller.BankControls.Any(b => b.ControlId == id)
                        ? "reserved" :
                    ControlCombination.RequiresHold(binding) && CombinationRequiresRunOnce(controller, id)
                        ? "combination requires run-once" :
                    ValidateSequence(binding.PressSequence) ?? ValidateSequence(binding.ReleaseSequence) ??
                    ValidateMidiLifetime(binding.PressSequence, binding.ReleaseSequence);
                if (reason is not null)
                {
                    skipped++;
                    rows.Add($"Skip · {id.Value} · {reason}");
                    continue;
                }
                var prior = target.Bindings.FirstOrDefault(b => b.ControlId == id);
                if (prior is not null && PortableBank.DescribeBinding(prior) == PortableBank.DescribeBinding(binding))
                { rows.Add($"Same · {id.Value}"); continue; }
                var types = binding.PressSequence.Steps.Concat(binding.ReleaseSequence.Steps)
                    .Select(s => s.Type.ToString()).Distinct().ToArray();
                var detail = types.Length == 0 ? "keyboard" : string.Join(", ", types);
                rows.Add($"{(prior is null ? "Add" : "Replace")} · {id.Value} · {detail}");
                next.Bindings.RemoveAll(b => b.ControlId == id);
                next.Bindings.Add(binding.Clone());
                changes++;
            }
            foreach (var existing in target.Bindings.Where(b => source.Bindings.All(s => s.ControlId != b.ControlId)))
            { rows.Add($"Keep · {existing.ControlId.Value} · destination only"); }
            var summary = $"{target.Name} · {changes} changes · {skipped} skipped\n" + string.Join("\n", rows);
            return new(endpoint, destination, PortableBank.Export(target), PortableBank.Export(next), changes, summary, BankContext(controller));
        }
    }

    internal async Task<RuntimeOperation> ApplyBankAsync(BankPreview preview)
    {
        if (preview.Changes == 0) { return RuntimeOperation.Failed("No changes to apply."); }
        var replacement = PortableBank.Read(preview.After);
        lock (_gate)
        {
            if (!CanApplyLocked(preview, BankController(preview.Endpoint)))
            { return RuntimeOperation.Failed("Release controls and refresh the preview. The bank or layout may have changed."); }
        }
        var backup = await SaveProfileAsync().ConfigureAwait(false);
        if (!backup.Succeeded) { return backup; }
        RuntimeControlUpdate[] updates;
        lock (_gate)
        {
            var controller = BankController(preview.Endpoint);
            var bank = BankById(controller, preview.Destination);
            if (!CanApplyLocked(preview, controller))
            { return RuntimeOperation.Failed("Release controls and refresh the preview. The bank may have changed."); }
            var index = controller.Layers.IndexOf(bank);
            controller.Layers[index] = replacement;
            if (!RecordCleanupResultLocked(OutputOwnership.SetProfile(_editableProfile.CreateSnapshot())))
            {
                controller.Layers[index] = bank;
                RecordCleanupResultLocked(OutputOwnership.SetProfile(_editableProfile.CreateSnapshot()));
                return RuntimeOperation.Failed("Output cleanup failed. Restart before trying again.");
            }
            _engine.ConnectController(controller.Identity);
            _clearedBindings.Remove(bank.Id);
            updates = CreateControlUpdatesLocked(controller, isSnapshot: true);
        }
        PublishReleasedUpdates(updates);
        RaiseState(mappingStatus: "Bank updated in Rehearsal.");
        try { return await SaveProfileAsync().ConfigureAwait(false); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        { return RuntimeOperation.Failed("Updated in memory only. Retry saving the profile. " + e.Message); }
    }

    private bool CanApplyLocked(BankPreview preview, ControllerProfile controller) =>
        controller.ActiveLayerId == preview.Endpoint.ActiveLayerId &&
        PortableBank.Export(BankById(controller, preview.Destination)) == preview.Before &&
        BankContext(controller) == preview.Context &&
        _engine.InputStates.GetPressedControls(new ControllerSessionId(preview.Endpoint.SessionId)).Count == 0;

    internal BankPreview PreviewBatch(ControllerBankEndpoint endpoint, string sourceBank, string destination,
        string? template, IEnumerable<string> selection, bool clear)
    {
        lock (_gate)
        {
            var controller = BankController(endpoint);
            var target = BankById(controller, destination);
            var selected = selection.Select(AssignmentReportLocked).OfType<string>()
                .Select(id => new ControlId(id)).Distinct().ToHashSet();
            if (selected.Count == 0) { throw new InvalidOperationException("Group-select assignable tiles on the main screen first."); }
            if (!clear)
            {
                var sourceId = template is null ? null : AssignmentReportLocked(template);
                var original = BankById(controller, sourceBank).Bindings.FirstOrDefault(b => b.ControlId.Value == sourceId)
                    ?? throw new InvalidOperationException("Select a mapped template tile in the source bank before opening Bank tools.");
                var source = InputLayerDefinition.Create(0);
                foreach (var id in selected)
                {
                    var copy = original.Clone();
                    copy.ControlId = id;
                    source.Bindings.Add(copy);
                }
                return PreviewBank(endpoint, destination, PortableBank.Export(source));
            }

            var next = target.Clone();
            var removed = next.Bindings.Where(b => selected.Contains(b.ControlId) &&
                !controller.BankControls.Any(command => command.ControlId == b.ControlId)).ToArray();
            foreach (var binding in removed) { next.Bindings.Remove(binding); }
            var summary = $"{target.Name} · clear {removed.Length} assignments · {selected.Count - removed.Length} unchanged\n" +
                string.Join("\n", removed.Select(b => $"Clear · {b.ControlId.Value}"));
            return new(endpoint, destination, PortableBank.Export(target), PortableBank.Export(next),
                removed.Length, summary, BankContext(controller));
        }
    }
}
