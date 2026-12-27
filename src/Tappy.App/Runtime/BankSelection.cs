using Tappy.Core.Models;

namespace Tappy.App.Runtime;

internal readonly record struct BankSelection(int Index, string? Error)
{
    internal static BankSelection Resolve(ControllerProfile controller, BankControlOperation operation,
        string layerId, string alternateLayerId)
    {
        var layers = controller.Layers;
        int Find(string id) => layers.FindIndex(layer => layer.Id == id);
        var current = Find(controller.ActiveLayerId);
        if (current < 0) { return new(-1, "The active bank is unavailable. No bank was changed."); }
        if (operation == BankControlOperation.Toggle &&
            (alternateLayerId == layerId || Find(layerId) < 0 || Find(alternateLayerId) < 0))
        { return new(-1, "Choose two different banks that exist on the target."); }
        var index = operation switch
        {
            BankControlOperation.Next => (current + 1) % layers.Count,
            BankControlOperation.Previous => (current + layers.Count - 1) % layers.Count,
            BankControlOperation.Select => Find(layerId),
            BankControlOperation.Toggle => Find(controller.ActiveLayerId == layerId ? alternateLayerId : layerId),
            _ => -1
        };
        return index < 0 ? new(-1, "That bank does not exist on this target. No bank was changed.") : new(index, null);
    }
}
