namespace Tappy.Core.Joyride;

// A-B combines two pedals, A+B averages linked throttles, A+ and A- split a centered stick.
public sealed class AxisMix
{
    private readonly string[] parts;
    private readonly char operation;

    public AxisMix(string expression)
    {
        if (string.IsNullOrEmpty(expression)) throw new ArgumentException("Choose an axis.");
        operation = expression.Contains('+') ? '+' : expression.Contains('-') ? '-' : ' ';
        parts = expression.Split(operation);
        if (parts.Length > 2 || operation == ' ' && parts.Length > 1 ||
            !Deck.Catalog.Any(deck => deck.Analog.Contains(parts[0]) &&
                (parts.Length == 1 || parts[1] == "" || deck.Analog.Contains(parts[1]))))
            throw new ArgumentException("Choose axes on the same controller, e.g. BrakeR-BrakeL.");
    }

    public double? Read(Workspace rig, string slot)
    {
        if (rig.Axis(slot, parts[0]) is not double first) return null;
        if (parts.Length == 1) return first;
        if (parts[1] == "") return 2 * Math.Max(0, operation == '+' ? first : -first) - 1;
        if (rig.Axis(slot, parts[1]) is not double second) return null;
        return (operation == '+' ? first + second : first - second) / 2;
    }
}

public sealed class HoldWatch
{
    private readonly Dictionary<(string Slot, string Key), long> held = [];

    public void Remove(string slot)
    {
        foreach (var key in held.Keys.Where(k => k.Slot == slot).ToArray()) held.Remove(key);
    }

    public string[] Observe(string slot, IEnumerable<string> active, long now)
    {
        var keys = active.ToHashSet();
        foreach (var pair in held.Keys.Where(p => p.Slot == slot && !keys.Contains(p.Key)).ToArray()) held.Remove(pair);
        foreach (var key in keys) held.TryAdd((slot, key), now);
        return held.Where(p => now - p.Value >= 30000).Select(p => p.Key.Slot + "." + p.Key.Key).ToArray();
    }
}
