using Tappy.Core.Joyride;
using Tappy.Core.Output;

namespace Tappy.Windows.Output;

// Only a deliberately named local loopback is eligible. Never use the mapper or an instrument by default.
public sealed class WiredMidiSession(WiredPerformance performance, IMidiOutput? output, string? destination) : IDisposable
{
    public static bool Eligible(string? name) => name != null &&
        (name.Equals("Tappy", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Tappy ", StringComparison.OrdinalIgnoreCase)) && name.Trim() == name;

    private int neutral;
    private bool pressed;
    private bool stopped;
    private bool fault;
    public bool Armed { get; private set; }
    public string Status => stopped ? "Stopped" : output == null ? "Monitor only" : Armed ? "LIVE" :
        neutral < 32 ? "Release controls and center sticks" : pressed ? "Release A" : "Press A to identify";
    public long Messages { get; private set; }
    public MidiShortMessage? Latest { get; private set; }

    public void Accept(Triton report, CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(stopped || fault, this);
        token.ThrowIfCancellationRequested();
        long priorGaps = performance.Missing;
        long frames = performance.Frames;
        var events = performance.Process(report);
        if (performance.Frames == frames) return;
        if (output != null && !Armed)
        {
            if (!Eligible(destination)) throw new InvalidOperationException("Select a dedicated Tappy loopback.");
            uint flags = report.Flags & 0x0fffffff;
            bool centered = report.Controls["LT"] < 30 && report.Controls["RT"] < 30 &&
                report.Controls.Where(k => k.Key is "LeftX" or "LeftY" or "RightX" or "RightY").All(k => Math.Abs(k.Value - 500) <= 40);
            if (!centered || flags > 1 || priorGaps != performance.Missing || (flags == 1 && neutral < 32))
            {
                neutral = 0;
                pressed = false;
            }
            else if (flags == 1) pressed = true;
            else if (pressed) Armed = true;
            else neutral = Math.Min(32, neutral + 1);
            return;
        }
        if (Armed && priorGaps != performance.Missing) throw new IOException("Missed controller report. Stopping MIDI.");
        foreach (var message in events)
        {
            token.ThrowIfCancellationRequested();
            try { output?.Send(destination, message); }
            catch { fault = true; throw; }
            Latest = message;
            Messages++;
        }
    }

    public void Dispose()
    {
        if (stopped) return;
        stopped = true;
        try
        {
            var releases = performance.Stop();
            if (Armed && output != null)
            {
                try
                {
                    if (!fault) foreach (var release in releases) output.Send(destination, release);
                }
                finally { output.Reset(); }
            }
        }
        finally
        {
            Armed = false;
            output?.Dispose();
        }
    }
}
