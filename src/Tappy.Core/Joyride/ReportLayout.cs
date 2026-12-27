namespace Tappy.Core.Joyride;

// Fields describe a complete frame. Offsets include the optional report ID byte.
public sealed record ReportField(string Control, int Offset, int Bits, int Min = 0, int Max = 1);

public sealed record ReportLayout(string Device, int Length, byte? ReportId, ReportField[] Fields)
{
    public Dictionary<string, int> Decode(Deck deck, string device, ReadOnlySpan<byte> report)
    {
        if (string.IsNullOrWhiteSpace(Device) || device != Device || Length is < 1 or > 4096 ||
            report.Length != Length || (ReportId.HasValue && ReportId != report[0]) ||
            Fields is not { Length: > 0 and <= 512 })
            throw new InvalidDataException("Check device, report ID, length and layout.");
        var occupied = new bool[Length * 8];
        var result = new Dictionary<string, int>();
        foreach (var field in Fields)
        {
            if (field == null || field.Bits is < 1 or > 32 || field.Offset < (ReportId.HasValue ? 8 : 0)
                || field.Offset > occupied.Length - field.Bits || field.Min >= field.Max)
                throw new InvalidDataException("Invalid field bounds.");
            var analog = deck.Analog.Contains(field.Control);
            if (!analog && (!deck.Digital.Contains(field.Control) || field.Bits != 1 || field.Min != 0 || field.Max != 1))
                throw new InvalidDataException("Unknown control or invalid button.");
            long limit = 1L << field.Bits;
            long high = field.Min < 0 ? limit / 2 : limit;
            if (field.Min < -limit / 2 || field.Max >= high) throw new InvalidDataException("Range exceeds field.");
            long value = 0;
            for (int i = 0; i < field.Bits; i++)
            {
                int bit = field.Offset + i;
                if (occupied[bit]) throw new InvalidDataException("Overlapping fields.");
                occupied[bit] = true;
                value |= (long)((report[bit / 8] >> (bit % 8)) & 1) << i;
            }
            if (field.Min < 0 && value >= high) value -= limit;
            if (value < field.Min || value > field.Max || !result.TryAdd(field.Control,
                (int)Math.Round((value - field.Min) * 1000d / ((long)field.Max - field.Min))))
                throw new InvalidDataException("Out-of-range or duplicate control.");
        }
        return result;
    }
}
