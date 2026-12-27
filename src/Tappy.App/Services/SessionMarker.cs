using System.Text.Json;

namespace Tappy.App.Services;

public sealed class SessionMarker
{
    private readonly string _path;

    public SessionMarker(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        _path = Path.Combine(dataDirectory, "running-session.json");
    }

    public PreviousSession? Begin()
    {
        PreviousSession? previous = null;
        if (File.Exists(_path))
        {
            try
            {
                previous = JsonSerializer.Deserialize<PreviousSession>(File.ReadAllText(_path))
                    ?? new PreviousSession(0, DateTimeOffset.MinValue, "Unreadable recovery marker");
            }
            catch
            {
                previous = new PreviousSession(0, DateTimeOffset.MinValue, "Unreadable recovery marker");
            }
        }

        var version = typeof(SessionMarker).Assembly.GetName().Version?.ToString(3) ?? "unknown";
        var current = new PreviousSession(Environment.ProcessId, DateTimeOffset.UtcNow, version);
        File.WriteAllText(_path, JsonSerializer.Serialize(current));
        return previous;
    }

    public bool TryComplete(bool outputStateConfirmedSafe)
    {
        if (!outputStateConfirmedSafe)
        {
            return false;
        }

        try
        {
            File.Delete(_path);
            return true;
        }
        catch
        {
            // Recovery is conservative: an undeletable marker prompts on next launch.
            return false;
        }
    }
}

public sealed record PreviousSession(int ProcessId, DateTimeOffset StartedUtc, string Version);
