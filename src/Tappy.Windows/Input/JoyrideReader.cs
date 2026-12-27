using System.Runtime.InteropServices;

namespace Tappy.Windows.Input;

// WinMM slots are transient. Never restore a selected slot across sessions.
public sealed record JoyrideReader(uint Slot, string Name, int Buttons, uint Flags, (int Low, int High)[] Ranges)
{
    [DllImport("winmm.dll")]
    private static extern uint joyGetNumDevs();

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern uint joyGetDevCapsW(nuint slot, [Out] byte[] caps, uint size);

    [DllImport("winmm.dll")]
    private static extern uint joyGetPosEx(uint slot, [In, Out] uint[] state);

    public static IEnumerable<JoyrideReader> Discover()
    {
        var count = Math.Min(16u, joyGetNumDevs());
        for (uint slot = 0; slot < count; slot++)
        {
            var reader = Capabilities(slot);
            if (reader?.Sample() != null) yield return reader;
        }
    }

    public ushort Manufacturer { get; init; }
    public ushort Product { get; init; }

    public bool SameCapabilities(JoyrideReader? other) => other != null && Slot == other.Slot &&
        Manufacturer == other.Manufacturer && Product == other.Product && Name == other.Name &&
        Buttons == other.Buttons && Flags == other.Flags && Ranges.SequenceEqual(other.Ranges);

    private static JoyrideReader? Capabilities(uint slot)
    {
        // JOYCAPSW has a 32 WCHAR product name and non-contiguous axis ranges.
        var caps = new byte[728];
        if (joyGetDevCapsW(slot, caps, (uint)caps.Length) != 0) return null;
        int Field(int offset) => BitConverter.ToInt32(caps, offset);
        var ranges = new[] { 68, 76, 84, 104, 112, 120 }.Select(i => (Field(i), Field(i + 4))).ToArray();
        return new JoyrideReader(slot, System.Text.Encoding.Unicode.GetString(caps, 4, 64).TrimEnd('\0'),
            Math.Clamp(Field(92), 0, 32), (uint)Field(128), ranges)
        {
            Manufacturer = BitConverter.ToUInt16(caps, 0),
            Product = BitConverter.ToUInt16(caps, 2)
        };
    }

    public override string ToString() => $"{Slot + 1} • {Name} • {Buttons} buttons";

    public Dictionary<string, int>? Sample()
    {
        var report = new uint[13];
        report[0] = 52;
        report[1] = 0xff;
        if (joyGetPosEx(Slot, report) != 0 || !SameCapabilities(Capabilities(Slot))) return null;
        return Decode(report);
    }

    public Dictionary<string, int> Decode(uint[] report)
    {
        var result = new Dictionary<string, int>();
        for (int i = 0; i < Buttons; i++)
            if ((report[8] & (1u << i)) != 0) result[$"Button{i + 1}"] = 1000;
        for (int i = 0; i < 6; i++)
        {
            if (i >= 2 && (Flags & (1u << (i - 2))) == 0) continue;
            var (low, high) = Ranges[i];
            if (high > low)
                result["XYZRUV"[i].ToString()] = (int)Math.Round(1000 * Math.Clamp((report[i + 2] - (double)low) / (high - (double)low), 0, 1));
        }
        if ((Flags & 16) != 0 && report[10] < 36000)
            result["Hat" + ((report[10] + 2250) / 4500 % 8)] = 1000;
        return result;
    }
}
