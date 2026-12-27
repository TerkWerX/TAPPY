using Tappy.Core.Output;

namespace Tappy.Core.Joyride;

public sealed record Change(string Slot, string Control, bool Down);
public sealed record Pulse(double Power, int Milliseconds);

public interface IFeedbackPort
{
    string Slot { get; }
    bool SupportsTimedPulse { get; }
    void Play(Pulse pulse);
    void Stop();
}

public sealed class Workspace
{
    private readonly Dictionary<string, HashSet<string>> held = [];
    private readonly Dictionary<(string, string), double> values = [];
    private readonly Dictionary<string, long> lastPulse = [];
    private readonly Dictionary<string, IFeedbackPort> ports = [];
    private readonly HashSet<string> stopping = [];

    public void Attach(string slot, IFeedbackPort port)
    {
        if (!port.SupportsTimedPulse || port.Slot != slot || ports.ContainsKey(slot))
            throw new InvalidOperationException("Feedback requires a matching, available timed port.");
        ports.Add(slot, port);
    }

    public void StopFeedback(string slot)
    {
        lastPulse.Remove(slot);
        if (ports.TryGetValue(slot, out var port))
        {
            stopping.Add(slot);
            port.Stop();
            ports.Remove(slot);
            stopping.Remove(slot);
        }
    }

    public Pulse? Feedback(Change change, long milliseconds, int strength)
    {
        if (stopping.Contains(change.Slot)) throw new InvalidOperationException("Feedback stop unconfirmed.");
        if (strength <= 0)
        {
            StopFeedback(change.Slot);
            return null;
        }
        if (!change.Down || milliseconds < 0 ||
            (lastPulse.TryGetValue(change.Slot, out var last) && milliseconds - last < 150)) return null;
        var pulse = new Pulse(Math.Min(strength, 100) / 100d, 60);
        if (ports.TryGetValue(change.Slot, out var port))
        {
            try
            {
                if (port.Slot != change.Slot || !port.SupportsTimedPulse)
                    throw new InvalidOperationException("Feedback port changed.");
                port.Play(pulse);
            }
            catch
            {
                StopFeedback(change.Slot);
                throw;
            }
        }
        lastPulse[change.Slot] = milliseconds;
        return pulse;
    }

    public bool Active(string slot, string key) => held.TryGetValue(slot, out var keys) && keys.Contains(key);

    public IReadOnlyList<Change> Update(string slot, Deck deck, IReadOnlyDictionary<string, int> frame,
        IReadOnlyDictionary<string, Calibration> settings)
    {
        var next = deck.Digital.Where(k => frame.GetValueOrDefault(k) > 0).ToHashSet();
        var axes = new Dictionary<string, double>();
        foreach (var axis in deck.Analog)
        {
            if (!frame.TryGetValue(axis, out var raw)) continue;
            if (axis is "Pitch" or "Yaw" or "Roll" && deck == Deck.Steam && !next.Contains("Grip")) continue;
            var calibration = settings.GetValueOrDefault(axis) ?? new Calibration();
            var value = calibration.Apply(raw, values.TryGetValue((slot, axis), out var old) ? old : null);
            axes[axis] = value;
            if (value >= (Active(slot, axis + "High") ? .60 : .75)) next.Add(axis + "High");
            if (-value >= (Active(slot, axis + "Low") ? .60 : .75)) next.Add(axis + "Low");
        }
        void Pad(string side, bool touched)
        {
            if (touched && axes.TryGetValue(side + "PadX", out var x) && axes.TryGetValue(side + "PadY", out var y)
                && x * x + y * y > .09)
                next.Add(side + "Sector" + ((int)Math.Floor(Math.Atan2(y, x) * 4 / Math.PI + 8.5) % 8));
        }
        Pad("", next.Contains("LeftTouch") || next.Contains("RightTouch") || next.Contains("Touch"));
        Pad("Left", next.Contains("LeftTouch"));
        Pad("Right", next.Contains("RightTouch"));
        foreach (var axis in deck.Analog)
        {
            if (axes.TryGetValue(axis, out var value)) values[(slot, axis)] = value;
            else values.Remove((slot, axis));
        }
        var changes = held.TryGetValue(slot, out var prior)
            ? prior.Except(next).Select(k => new Change(slot, k, false))
                .Concat(next.Except(prior).Select(k => new Change(slot, k, true))).ToArray()
            : Array.Empty<Change>();
        held[slot] = next;
        return changes;
    }

    public IReadOnlyList<Change> Remove(string slot)
    {
        foreach (var key in values.Keys.Where(k => k.Item1 == slot).ToArray()) values.Remove(key);
        held.Remove(slot, out var keys);
        StopFeedback(slot);
        return keys != null ? keys.Select(k => new Change(slot, k, false)).ToArray() : [];
    }

    public double? Axis(string slot, string axis) => values.TryGetValue((slot, axis), out var value) ? value : null;

    public static (MidiShortMessage Midi, byte[] Osc) Route(double value, int channel, int cc, string address)
    {
        if (!double.IsFinite(value) || Math.Abs(value) > 1 || channel is < 1 or > 16 || cc is < 0 or > 127)
            throw new ArgumentOutOfRangeException(nameof(value));
        var level = (value + 1) / 2;
        return (MidiMessageParser.Create(MidiShortMessageKind.ControlChange, channel, cc, (int)Math.Round(level * 127)),
            OscPacketBuilder.Build(address, level.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture)));
    }
}
