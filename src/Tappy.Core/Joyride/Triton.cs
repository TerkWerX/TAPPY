using System.Buffers.Binary;
using Tappy.Core.Output;

namespace Tappy.Core.Joyride;

// Wired 28DE:1302 only. Byte offsets include the report ID.
// References and qualification boundaries are in docs/STEAM_USB.md.
public sealed record Triton(byte Sequence, uint Flags, Dictionary<string, int> Controls,
    short AccelX, short AccelY, short AccelZ, short GyroX, short GyroY, short GyroZ)
{
    private static readonly string[] Keys =
        "A B X Y Quick RightClick View R4 R5 R1 Hat4 Hat2 Hat6 Hat0 Menu LeftClick Steam L4 L5 L1 RightStickTouch RightTouch RightPadClick RightTriggerClick LeftStickTouch LeftTouch LeftPadClick LeftTriggerClick".Split(' ');

    public static IEnumerable<string> Names(uint flags)
    {
        for (int i = 0; i < Keys.Length; i++)
            if ((flags & (1u << i)) != 0) yield return Keys[i];
    }

    public static Triton Decode(byte[] data, bool motion = false, bool grips = false)
    {
        if (data.Length != 54 || data[0] != 0x42) throw new InvalidDataException("Expected 54-byte wired state 0x42.");
        short Signed(int offset) => BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(offset));
        int Axis(int offset) => (int)Math.Round((Signed(offset) + 32768d) * 1000 / 65535);
        int Level(int offset) => Math.Min(1000, (int)Math.Round(BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset)) * 1000d / 32767));
        var flags = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(2));
        var state = new Dictionary<string, int>
        {
            ["LT"] = Level(6),
            ["RT"] = Level(8),
            ["LeftX"] = Axis(10),
            ["LeftY"] = Axis(12),
            ["RightX"] = Axis(14),
            ["RightY"] = Axis(16)
        };
        for (int i = 0; i < Keys.Length; i++)
            if ((flags & (1u << i)) != 0) state[Keys[i]] = 1000;
        void Pad(string side, int offset)
        {
            if (!state.ContainsKey(side + "Touch")) return;
            state[side + "PadX"] = Axis(offset);
            state[side + "PadY"] = Axis(offset + 2);
            state[side + "Pressure"] = Level(offset + 4);
        }
        Pad("Left", 18);
        Pad("Right", 24);
        if (grips && (flags & (1u << 28)) != 0) state["RightGrip"] = 1000;
        if (grips && (flags & (1u << 29)) != 0) state["LeftGrip"] = 1000;
        if (motion)
        {
            state["Grip"] = 1000;
            state["Pitch"] = Axis(40);
            state["Yaw"] = Axis(42);
            state["Roll"] = Axis(44);
        }
        return new(data[1], flags, state, Signed(34), Signed(36), Signed(38), Signed(40), Signed(42), Signed(44));
    }
}

public sealed class WiredPerformance
{
    private readonly SteamMidi instrument;
    private readonly Workspace rig = new();
    private readonly Dictionary<string, Calibration> tuning;
    private readonly bool grids;
    private byte? sequence;
    private readonly Dictionary<string, (int Low, int High)> ranges = [];

    public WiredPerformance(string map, int channel, int velocity, bool grids,
        IReadOnlyDictionary<string, Calibration>? calibration = null, bool pressureVelocity = false)
    {
        instrument = new SteamMidi(map, channel, velocity) { PressureVelocity = pressureVelocity };
        this.grids = grids;
        tuning = Deck.Steam.Analog.ToDictionary(k => k, k => calibration?.GetValueOrDefault(k) ??
            new Calibration(Dead: k.StartsWith("LeftPad") || k.StartsWith("RightPad") || k.EndsWith("Pressure") ||
                k is "LT" or "RT" ? 0 : .05));
        foreach (var item in tuning.Values) item.Apply(500);
    }

    public long Frames { get; private set; }
    public long Missing { get; private set; }
    public long Duplicates { get; private set; }
    public uint Seen { get; private set; }
    private uint previous;
    private uint pressed;
    public uint Cycled { get; private set; }
    public IEnumerable<string> VerifiedEdges => Triton.Names(Cycled);
    public IReadOnlyDictionary<string, (int Low, int High)> Ranges => ranges;

    public MidiShortMessage[] Process(Triton report)
    {
        if (sequence is byte prior)
        {
            int delta = (report.Sequence - prior + 256) % 256;
            if (delta == 0) { Duplicates++; return []; }
            Missing += delta - 1;
            if (delta == 1)
            {
                pressed |= report.Flags & ~previous;
                Cycled |= pressed & ~report.Flags;
                pressed &= report.Flags;
            }
            else pressed = 0;
        }
        previous = report.Flags;
        sequence = report.Sequence;
        Frames++;
        Seen |= report.Flags;
        foreach (var (key, value) in report.Controls)
        {
            if (!tuning.ContainsKey(key)) continue;
            ranges[key] = ranges.TryGetValue(key, out var old) ? (Math.Min(value, old.Low), Math.Max(value, old.High)) : (value, value);
        }
        rig.Update("USB", Deck.Steam, report.Controls, tuning);
        return instrument.Update(rig, "USB", grids);
    }

    public MidiShortMessage[] Stop()
    {
        sequence = null;
        pressed = 0;
        rig.Remove("USB");
        return instrument.Stop();
    }
}
