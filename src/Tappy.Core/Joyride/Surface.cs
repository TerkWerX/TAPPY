namespace Tappy.Core.Joyride;

public sealed record Zone(int Start, int End, string Name)
{
    public static Zone[] Parse(string text)
    {
        if (text == null || text.Length > 1024) throw new ArgumentException("Zone list too long.");
        var zones = new List<Zone>();
        foreach (var token in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = token.Split(['=', '-']);
            if (p.Length != 3 || !int.TryParse(p[0], out int a) || !int.TryParse(p[1], out int b)
                || a < 0 || b > 1000 || b <= a || !Surface.Name(p[2])
                || zones.Any(z => z.Name == p[2] || (z.Start <= b && z.End >= a)))
                throw new ArgumentException("Use non-overlapping zones like 0-99=Idle 900-1000=Boost.");
            zones.Add(new(a, b, p[2]));
        }
        return zones.ToArray();
    }
}

public sealed class Surface
{
    private readonly Dictionary<string, (int Level, string? Band, HashSet<string> Keys)> slots = [];
    private readonly List<(string Trigger, string? Modifier, string? Leader, string Action)> rules = [];
    private readonly Dictionary<string, long> pressed = [];
    private readonly Zone[] zones;
    private readonly Dictionary<string, (string Action, long Next, int Period)> repeats = [];
    private readonly Dictionary<string, int> periods = [];

    internal static bool Name(string s) => s.Length is > 0 and <= 48 && s.All(c => char.IsLetterOrDigit(c) || c is '_' or '-');
    public IEnumerable<string> Palette => rules.Select(r => r.Action).Distinct().Order();
    private string[] external = [];
    public void SetExternal(string text)
    {
        var values = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (values.Length > 64 || values.Any(v => v.Split('.') is not ["Keys" or "Midi", var key] || !Name(key)))
            throw new ArgumentException("Use Keys.Name or Midi.Name.");
        external = values;
    }
    public IEnumerable<string> Held => slots.SelectMany(p => p.Value.Keys.Select(k => p.Key + "." + k)).Concat(external);
    public void Remove(string slot)
    {
        slots.Remove(slot);
        foreach (var k in repeats.Keys.Where(k => k.StartsWith(slot + ".", StringComparison.Ordinal)).ToArray()) repeats.Remove(k);
        pressed.Clear();
    }

    public Surface(string bands, string mappings)
    {
        zones = Zone.Parse(bands);
        if (mappings == null || mappings.Length > 4096) throw new ArgumentException("Rule list too long.");
        foreach (var entry in mappings.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var timed = entry.Split('@');
            var p = timed[0].Split('=');
            if (timed.Length > 1)
            {
                if (timed.Length != 2 || !int.TryParse(timed[1], out int interval) || interval is < 50 or > 5000 ||
                    p[0].Contains('+') || p[0].Contains('>'))
                    throw new ArgumentException("Repeat a simple trigger with @50 to @5000 milliseconds.");
                periods[p[0]] = interval;
            }
            var chord = p[0].Split(['+', '>']);
            if (p.Length != 2 || !Name(p[1]) || chord.Length > 2 ||
                chord.Any(c => c.Split('.').Length != 2 || !c.Split('.').All(Name)) ||
                rules.Any(r => r.Trigger == chord.Last() && (r.Modifier ?? r.Leader) == (chord.Length == 2 ? chord[0] : null)))
                throw new ArgumentException("Use unique Slot.Key=Action, Modifier+Key or Leader>Key rules.");
            rules.Add((chord.Last(), entry.Contains('+') ? chord[0] : null, entry.Contains('>') ? chord[0] : null, p[1]));
        }
    }

    public string[] Apply(string slot, IEnumerable<string> keys, double? value, long time)
    {
        var next = keys.ToHashSet();
        int level = value.HasValue ? (int)Math.Round((value.Value + 1) * 500) : -1;
        var band = zones.FirstOrDefault(z => level >= z.Start && level <= z.End)?.Name;
        if (band != null) next.Add("Zone_" + band);
        bool known = slots.TryGetValue(slot, out var old);
        slots[slot] = (level, band, next);
        if (!known) return [];
        var result = new List<string>();
        void Edge(string key)
        {
            var trigger = slot + "." + key;
            var options = rules.Where(r => r.Trigger == trigger &&
                (r.Modifier == null || Held.Contains(r.Modifier)) &&
                (r.Leader == null || (pressed.TryGetValue(r.Leader, out var start) && time - start is >= 0 and <= 500)))
                .OrderByDescending(r => r.Modifier != null || r.Leader != null).ToArray();
            if (options.Count(r => r.Modifier != null || r.Leader != null) > 1)
            {
                result.Add(trigger + " • conflicting modifiers");
                return;
            }
            var match = options.FirstOrDefault();
            if (match.Modifier == null && match.Leader == null && match.Action != null && next.Contains(key)
                && periods.TryGetValue(trigger, out var period))
                repeats[trigger] = (match.Action, time + period, period);
            if (match.Leader != null) pressed.Remove(match.Leader);
            if (rules.Any(r => r.Leader == trigger)) pressed[trigger] = time;
            result.Add(match.Action == null ? trigger : trigger + " → " + match.Action);
        }
        if (level >= 0 && old.Level >= 0 && band != old.Band)
        {
            var direction = level > old.Level ? "Up" : "Down";
            if (old.Band != null) Edge("Zone_" + old.Band + "Exit" + direction);
            if (band != null) Edge("Zone_" + band + "Enter" + direction);
        }
        foreach (var k in old.Keys.Except(next))
        {
            repeats.Remove(slot + "." + k);
            Edge(k + "Release");
        }
        foreach (var k in next.Except(old.Keys)) Edge(k);
        foreach (var (key, repeat) in repeats.ToArray())
        {
            if (time < repeat.Next || !key.StartsWith(slot + ".", StringComparison.Ordinal)) continue;
            result.Add(key + " → " + repeat.Action);
            repeats[key] = (repeat.Action, time + repeat.Period, repeat.Period);
        }
        return result.ToArray();
    }
}
