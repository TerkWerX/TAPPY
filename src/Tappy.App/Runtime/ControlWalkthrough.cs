using System.Collections.Concurrent;

namespace Tappy.App.Runtime;

// An unordered set for this dialog only. No timing, sequence, assignment text or typing log.
internal sealed class ControlWalkthrough(string persistentId)
{
    private readonly ConcurrentDictionary<string, byte> _seen = new(StringComparer.Ordinal);

    internal void Observe(object? sender, RuntimeControlUpdate input)
    {
        if (input.ControllerPersistentId == persistentId && input.CanAssign && input.IsPressed &&
            !input.IsSnapshot && !input.IsRepeat && !input.ControlId.StartsWith("combination:", StringComparison.Ordinal))
        { _seen.TryAdd(input.ControlId, 0); }
    }

    internal string Report(IEnumerable<(string Id, string Label)> controls)
    {
        var expected = controls.DistinctBy(c => c.Id).ToArray();
        var missing = expected.Where(c => !_seen.ContainsKey(c.Id)).ToArray();
        return $"Checked {expected.Length - missing.Length} of {expected.Length} known controls. " +
            (missing.Length == 0 ? "Press any additional controls to discover them." :
                $"Next · {missing[0].Label}\nRemaining · {string.Join(", ", missing.Select(c => c.Label))}");
    }
}
