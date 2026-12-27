using System.Diagnostics;
using System.Text;

namespace Tappy.Windows.Output;

public static class ShellResult
{
    private static int _enabled;
    private static string? _result;
    public static bool Enabled { get => Volatile.Read(ref _enabled) != 0; set => Interlocked.Exchange(ref _enabled, value ? 1 : 0); }
    public static string Take() => Interlocked.Exchange(ref _result, null) ?? "No completed capture.";

    internal static async Task RunAsync(ProcessStartInfo info, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var capture = Interlocked.Exchange(ref _enabled, 0) != 0;
        info.RedirectStandardError = info.RedirectStandardOutput = capture;
        using var process = Process.Start(info) ?? throw new InvalidOperationException("PowerShell did not start.");
        var output = capture ? Drain(process.StandardOutput) : Task.FromResult("");
        var error = capture ? Drain(process.StandardError) : Task.FromResult("");
        try
        {
            await Task.WhenAll(output, error, process.WaitForExitAsync()).WaitAsync(token).ConfigureAwait(false);
            if (capture) Interlocked.Exchange(ref _result, $"Exit {process.ExitCode}\n{output.Result}\nErrors\n{error.Result}");
        }
        catch (OperationCanceledException)
        {
            if (capture) Interlocked.Exchange(ref _result, "Cancellation requested.");
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) when (process.HasExited) { }
            throw;
        }
    }

    internal static async Task<string> Drain(TextReader reader)
    {
        var buffer = new char[1024];
        var result = new StringBuilder();
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false)) > 0)
            result.Append(buffer, 0, Math.Min(count, 4096 - result.Length));
        return result.ToString();
    }

}
