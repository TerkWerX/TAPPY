using Tappy.Core.Input;
using Tappy.Core.Models;

namespace Tappy.App.Runtime;

public sealed partial class DeviceAwareControllerRuntime
{
    // One clear per bank, scoped to this confirmation. Never serialize undo state.
    private readonly Dictionary<string, ControlBindingDefinition> _clearedBindings = new();

    internal RuntimeOperation ClearAssignment(ControllerAssignmentTarget target) =>
        ChangeClearedAssignment(target, undo: false);

    internal RuntimeOperation UndoClear() => ChangeClearedAssignment(null, undo: true);

    private RuntimeOperation ChangeClearedAssignment(ControllerAssignmentTarget? target, bool undo)
    {
        RuntimeControlUpdate[] updates;
        string message;
        lock (_gate)
        {
            if (GetBankEndpoint() is not { } endpoint ||
                (target is not null && !IsCurrentAssignmentTargetLocked(target)))
            { return RuntimeOperation.Failed("The controller or bank changed. Select the control again."); }
            if (_engine.InputStates.GetPressedControls(new ControllerSessionId(endpoint.SessionId)).Count > 0)
            { return RuntimeOperation.Failed("Release all controller buttons before changing assignments."); }
            var controller = FindEditableController(endpoint.PersistentId)!;
            var bank = controller.Layers.Single(layer => layer.Id == controller.ActiveLayerId);
            if (undo)
            {
                if (!_clearedBindings.TryGetValue(bank.Id, out var saved))
                { return RuntimeOperation.Failed("Nothing has been cleared in this bank during this session."); }
                if (bank.Bindings.Any(b => b.ControlId == saved.ControlId) ||
                    controller.BankControls.Any(b => b.ControlId == saved.ControlId) ||
                    !controller.Layout.Rows.SelectMany(row => row.Controls).Any(c => c.ControlId == saved.ControlId) ||
                    (ControlCombination.RequiresHold(saved) && CombinationRequiresRunOnce(controller, saved.ControlId)))
                { return RuntimeOperation.Failed("The original control or mapping changed. Undo would conflict with the new setup."); }
                bank.Bindings.Add(saved);
                _clearedBindings.Remove(bank.Id);
                message = $"Assignment restored in {bank.Name}.";
            }
            else
            {
                var id = new ControlId(target!.ControlId);
                if (controller.BankControls.Any(b => b.ControlId == id))
                { return RuntimeOperation.Failed("This button changes banks. Remove its bank control before clearing the underlying assignment."); }
                var binding = bank.Bindings.FirstOrDefault(b => b.ControlId == id);
                if (binding is null) { return RuntimeOperation.Failed("This control has no assignment in the current bank."); }
                _clearedBindings[bank.Id] = binding.Clone();
                bank.Bindings.Remove(binding);
                message = $"Assignment cleared in {bank.Name}. Undo clear is available until another clear or reconfirmation.";
            }
            if (!RecordCleanupResultLocked(OutputOwnership.SetProfile(_editableProfile.CreateSnapshot())))
            {
                _isRehearsal = true;
                RecordCleanupResultLocked(OutputOwnership.SetRehearsalMode(true));
                return RuntimeOperation.Failed("Assignment changed in memory. Output cleanup failed. Restart before enabling output.");
            }
            _engine.ConnectController(controller.Identity);
            updates = CreateControlUpdatesLocked(controller, isSnapshot: true);
        }
        PublishReleasedUpdates(updates);
        RaiseState(mappingStatus: message);
        return RuntimeOperation.Ok(message);
    }
}
