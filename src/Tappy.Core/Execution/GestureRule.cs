namespace Tappy.Core.Execution;

public enum GestureKind { Tap, Double, Long, Toggle, Momentary, OneShot, DualRole, Additive, Consuming, Leader }

// Rules reference existing assignments, never copied action payloads or keystroke histories.
public sealed record GestureRule(string Device, string Bank, string Source, GestureKind Kind, string Target,
    string PartnerDevice = "", string PartnerBank = "", string[]? Tokens = null)
{
    public bool IsChord => Kind is GestureKind.Additive or GestureKind.Consuming;
    public bool IsBank => Kind is GestureKind.Momentary or GestureKind.OneShot or GestureKind.DualRole;

    public static void Validate(IReadOnlyList<GestureRule> rules)
    {
        static bool Bad(string? id) => string.IsNullOrWhiteSpace(id) || id.Length > 512 || id != id.Trim();
        static bool BadControl(string? id) => Bad(id) || id != id!.ToLowerInvariant() ||
            id.StartsWith("combination:", StringComparison.Ordinal) || id.StartsWith("gesture:", StringComparison.Ordinal);
        if (rules.Count > 256) { throw new InvalidDataException("At most 256 gesture rules are supported."); }
        var used = new Dictionary<(string, string, string), List<GestureRule>>();
        foreach (var rule in rules)
        {
            if (rule is null || !Enum.IsDefined(rule.Kind) || Bad(rule.Device) || Bad(rule.Bank) ||
                BadControl(rule.Source) || (rule.IsBank ? Bad(rule.Target) : BadControl(rule.Target)) ||
                (rule.IsBank && rule.Bank == rule.Target) ||
                (rule.IsChord && (Bad(rule.PartnerDevice) || Bad(rule.PartnerBank) || rule.Device == rule.PartnerDevice)))
            { throw new InvalidDataException("Choose a valid gesture, assignment and distinct target bank or device."); }
            var tokens = rule.Tokens ?? [];
            if (tokens.Any(BadControl) || (rule.Kind == GestureKind.Leader ? tokens.Length is < 1 or > 3 :
                tokens.Length != (rule.IsChord ? 1 : 0)))
            { throw new InvalidDataException("Choose one chord partner or one to three ordered leader steps."); }

            var key = (rule.Device, rule.Bank, rule.Source);
            if (!used.TryGetValue(key, out var previous)) { used[key] = previous = []; }
            foreach (var other in previous)
            {
                if (rule.Kind == GestureKind.Leader && other.Kind == GestureKind.Leader)
                {
                    var length = Math.Min(tokens.Length, other.Tokens!.Length);
                    if (!tokens.Take(length).SequenceEqual(other.Tokens.Take(length))) { continue; }
                    throw new InvalidDataException("Leader sequences cannot duplicate or prefix each other.");
                }
                static bool Timed(GestureKind kind) => kind is GestureKind.Tap or GestureKind.Double or GestureKind.Long;
                if (other.Kind == rule.Kind || !Timed(other.Kind) || !Timed(rule.Kind))
                { throw new InvalidDataException("This control already participates in an incompatible gesture."); }
            }
            previous.Add(rule);
            if (rule.IsChord && !used.TryAdd((rule.PartnerDevice, rule.PartnerBank, tokens[0]), [rule]))
            { throw new InvalidDataException("That partner already has a gesture in its bank."); }
        }
    }
}
