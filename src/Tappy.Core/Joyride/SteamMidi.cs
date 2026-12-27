using Tappy.Core.Output;

namespace Tappy.Core.Joyride;

// Accept normalized logical controls only. No assumptions about Valve report offsets.
public sealed class SteamMidi
{
    private readonly Dictionary<string, (bool Note, int Number)> bindings = [];
    private readonly HashSet<int> sounding = [];
    private readonly Dictionary<int, int> last = [];
    private readonly int channel;
    private readonly int velocity;
    private bool initialized;
    private readonly HashSet<string> blocked = [];

    private static bool Momentary(string key) => !Deck.Steam.Analog.Contains(key) || key is "LeftPressure" or "RightPressure";
    public static IEnumerable<string> GridKeys(string side) => Enumerable.Range(1, 16).Select(n => side + "Cell" + n);
    public static string DefaultMap => string.Join(" ", Deck.Steam.Digital.OrderBy(k => k.EndsWith("TriggerClick", StringComparison.Ordinal)).Select((key, i) => $"{key}=N{36 + i}")
        .Concat(Deck.Steam.Analog.Select((key, i) => $"{key}=C{16 + i}"))
        .Concat(GridKeys("Left").Concat(GridKeys("Right")).Select((key, i) => $"{key}=N{72 + i}")));

    public static string PadScale(int root, bool minor)
    {
        if (root is < 0 or > 72) throw new ArgumentOutOfRangeException(nameof(root));
        int[] offsets = minor ? [0, 2, 3, 5, 7, 8, 10] : [0, 2, 4, 5, 7, 9, 11];
        return string.Join(" ", GridKeys("Left").Concat(GridKeys("Right")).Select((k, i) =>
            $"{k}=N{root + 12 * (i / 7) + offsets[i % 7]}"));
    }

    public bool PressureVelocity { get; init; }

    public SteamMidi(string map, int channel, int velocity)
    {
        if (channel is < 1 or > 16 || velocity is < 1 or > 127 || string.IsNullOrWhiteSpace(map) || map.Length > 4096)
            throw new ArgumentException("Choose channel 1–16, velocity 1–127 and a nonempty map.");
        this.channel = channel;
        this.velocity = velocity;
        var digital = Deck.Steam.Digital.Concat(GridKeys("Left")).Concat(GridKeys("Right")).ToHashSet();
        var numbers = new HashSet<(bool, int)>();
        foreach (var token in map.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = token.Split('=');
            if (pair.Length != 2 || pair[1].Length < 2 || pair[1][0] is not ('N' or 'C') ||
                !int.TryParse(pair[1][1..], out var number) || number is < 0 or > 127)
                throw new ArgumentException("Expected control=N36 or axis=C16.");
            bool note = pair[1][0] == 'N';
            if ((!digital.Contains(pair[0]) && !Deck.Steam.Analog.Contains(pair[0])) ||
                (note && !digital.Contains(pair[0])) || (!note && number >= 120) ||
                !numbers.Add((note, number)) || !bindings.TryAdd(pair[0], (note, number)))
                throw new ArgumentException("Unknown, duplicate or incompatible assignment • " + token);
        }
    }

    private MidiShortMessage Message(MidiShortMessageKind kind, int id, int value) =>
        MidiMessageParser.Create(kind, channel, id, value);

    public MidiShortMessage[] Stop()
    {
        var result = sounding.Select(n => Message(MidiShortMessageKind.NoteOff, n, 0)).ToList();
        foreach (var (key, binding) in bindings)
            if (!binding.Note && Momentary(key) && last.GetValueOrDefault(binding.Number) > 0)
                result.Add(Message(MidiShortMessageKind.ControlChange, binding.Number, 0));
        sounding.Clear();
        last.Clear();
        blocked.Clear();
        initialized = false;
        return result.ToArray();
    }

    public MidiShortMessage[] Update(Workspace rig, string slot, bool grids)
    {
        var down = Deck.Steam.Digital.Where(k => rig.Active(slot, k)).ToHashSet();
        var axes = Deck.Steam.Analog.ToDictionary(k => k, k => rig.Axis(slot, k));
        if (!initialized) blocked.UnionWith(down);
        foreach (var side in new[] { "Left", "Right" })
        {
            if (!down.Contains(side + "Touch") || blocked.Contains(side + "Touch"))
            {
                axes[side + "PadX"] = axes[side + "PadY"] = axes[side + "Pressure"] = null;
                continue;
            }
            if (grids && axes[side + "PadX"] is double x && axes[side + "PadY"] is double y)
            {
                static int Cell(double v) => Math.Clamp((int)((v + 1) * 2), 0, 3);
                down.Add(side + "Cell" + (1 + Cell(x) + 4 * Cell(y)));
            }
        }
        if (!down.Contains("LeftTouch") && !down.Contains("RightTouch")) axes["PadX"] = axes["PadY"] = null;
        blocked.IntersectWith(down);
        down.ExceptWith(blocked);
        var notes = new HashSet<int>();
        var changes = new List<MidiShortMessage>();
        foreach (var (key, binding) in bindings)
        {
            var id = binding.Number;
            if (binding.Note)
            {
                if (down.Contains(key)) notes.Add(id);
                continue;
            }
            int level;
            if (axes.TryGetValue(key, out var axis))
            {
                if (axis == null)
                {
                    if (Momentary(key) && last.GetValueOrDefault(id) > 0)
                        changes.Add(Message(MidiShortMessageKind.ControlChange, id, 0));
                    last.Remove(id);
                    continue;
                }
                level = (int)Math.Round((axis.Value + 1) * 63.5);
            }
            else level = down.Contains(key) ? 127 : 0;
            if (initialized && (!last.TryGetValue(id, out var previous) || previous != level))
                changes.Add(Message(MidiShortMessageKind.ControlChange, id, level));
            last[id] = level;
        }
        initialized = true;
        var messages = sounding.Except(notes).Select(n => Message(MidiShortMessageKind.NoteOff, n, 0)).ToList();
        messages.AddRange(changes);
        foreach (var note in notes.Except(sounding))
        {
            int attack = velocity;
            if (PressureVelocity)
            {
                var source = bindings.First(p => p.Value.Note && p.Value.Number == note).Key;
                var side = source.StartsWith("LeftCell", StringComparison.Ordinal) ? "Left" :
                    source.StartsWith("RightCell", StringComparison.Ordinal) ? "Right" : null;
                if (side != null && axes[side + "Pressure"] is double force && force > -1)
                    attack = Math.Clamp((int)Math.Round((force + 1) * 63.5), 1, 127);
            }
            messages.Add(Message(MidiShortMessageKind.NoteOn, note, attack));
        }
        sounding.Clear();
        sounding.UnionWith(notes);
        return messages.ToArray();
    }
}
