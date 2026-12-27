using Tappy.Core.Output;

namespace Tappy.Windows.Output;

// Called under the scheduler dispatch gate. Each destination keeps its own
// WinMM handle so opening B never resets outstanding notes on A.
internal sealed class SequenceMidiOutput(Func<IMidiOutput> create) : IMidiOutput
{
    private readonly Dictionary<string, IMidiOutput> _ports = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public void Send(string? preferredDeviceName, MidiShortMessage message)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var name = preferredDeviceName?.Trim() ?? string.Empty;
        if (!_ports.TryGetValue(name, out var port))
        {
            port = create();
            _ports.Add(name, port);
        }
        port.Send(name, message);
    }

    public void Reset() => Visit(port => port.Reset());

    public void Dispose()
    {
        if (_disposed) { return; }
        _disposed = true;
        try { Visit(port => port.Dispose()); }
        finally { _ports.Clear(); }
    }

    private void Visit(Action<IMidiOutput> action)
    {
        List<Exception> errors = [];
        foreach (var port in _ports.Values)
        {
            try { action(port); }
            catch (Exception error) { errors.Add(error); }
        }
        if (errors.Count != 0) { throw new AggregateException(errors); }
    }
}
