using System.Text.Json;

namespace Tappy.Core.Joyride;

public sealed record RecordedFrame(long Milliseconds, string Slot, string Layout, Dictionary<string, int>? Sample);

public sealed class Recording
{
    public const int Limit = 10000;
    public const int MaxBytes = 8388608;
    private readonly List<RecordedFrame> frames = [];
    public IReadOnlyList<RecordedFrame> Frames => frames;

    public void Append(RecordedFrame frame)
    {
        if (frame == null || frames.Count >= Limit || frame.Milliseconds is < 0 or > 3600000 ||
            (frames.Count > 0 && frame.Milliseconds < frames[^1].Milliseconds) ||
            string.IsNullOrEmpty(frame.Slot) || !Surface.Name(frame.Slot) || frame.Slot.Length > 40)
            throw new InvalidDataException("Check slot, recording length and frame order.");
        var deck = Deck.Catalog.SingleOrDefault(d => d.Name == frame.Layout) ?? throw new InvalidDataException("Unknown layout.");
        if (frame.Sample != null)
        {
            var keys = deck.Analog.Concat(deck.Digital).ToHashSet();
            if (frame.Sample.Any(pair => !keys.Contains(pair.Key) || pair.Value is < 0 or > 1000))
                throw new InvalidDataException("Invalid recorded input.");
        }
        frames.Add(frame with { Sample = frame.Sample == null ? null : new(frame.Sample) });
    }

    public byte[] Export()
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(frames);
        if (data.Length > MaxBytes) throw new InvalidDataException("Recording exceeds 8 MiB.");
        return data;
    }

    public static Recording Read(byte[] bytes)
    {
        if (bytes.Length > MaxBytes) throw new InvalidDataException("Recording exceeds 8 MiB.");
        var result = new Recording();
        foreach (var frame in JsonSerializer.Deserialize<RecordedFrame[]>(bytes) ?? throw new InvalidDataException())
            result.Append(frame);
        return result;
    }
}
