namespace Tappy.App.Services;

// Offline parsing only. No device handles or output sinks.
internal sealed class TriggerSimulator
{
    private int _ticks;
    private bool _playing;
    private int _direction;

    internal string Transport(byte status)
    {
        switch (status)
        {
            case 0xfa:
                _playing = true;
                _ticks = 0;
                return "Start";
            case 0xfb:
                _playing = true;
                return "Continue";
            case 0xfc:
                _playing = false;
                return "Stop";
            case 0xf8:
                if (!_playing) return "Clock • stopped";
                return ++_ticks % 24 == 0 ? $"Quarter {_ticks / 24}" : $"Tick {_ticks}";
            default:
                throw new ArgumentException("Expected FA, FB, FC or F8.");
        }
    }

    internal static string SystemExclusive(byte[] frame)
    {
        if (frame.Length is < 4 or > 4096 || frame[0] != 0xf0 || frame[^1] != 0xf7 ||
            frame[1..^1].Any(b => b > 127)) throw new ArgumentException("Expected a complete SysEx frame with 7-bit data.");
        var size = frame[1] == 0 ? 3 : 1;
        if (frame.Length < size + 3) throw new ArgumentException("Missing manufacturer ID or payload.");
        return $"SysEx • ID {Convert.ToHexString(frame, 1, size)} • {frame.Length - size - 2} data bytes";
    }

    internal string Axis(int sample, int low, int high)
    {
        var value = StudioData.Scale(sample, low, high);
        var before = _direction;
        _direction = value switch
        {
            <= 31 => -1,
            >= 96 => 1,
            >= 48 and <= 79 => 0,
            _ => _direction
        };
        var result = before == _direction ? "steady" :
            _direction == 0 ? "release" : (before == 0 ? "" : "release then ") + (_direction > 0 ? "press positive" : "press negative");
        return $"CC {value} • {result}";
    }

    internal static string Preview(string input)
    {
        if (input.Length > 12288) throw new ArgumentException("Use at most 12,288 characters.");
        var simulator = new TriggerSimulator();
        var rows = new List<string>();
        foreach (var line in input.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith("pickup ", StringComparison.OrdinalIgnoreCase))
            {
                var data = line[7..].Split(',').Select(int.Parse).ToArray();
                if (data.Length < 2 || data.Any(v => v is < 0 or > 127)) throw new ArgumentException("Use a target and samples from 0 to 127.");
                var active = false;
                var prior = data[1];
                foreach (var value in data.Skip(1))
                {
                    active |= (value - data[0]) * (prior - data[0]) <= 0;
                    rows.Add(active ? $"CC {value}" : $"Waiting for {data[0]}");
                    prior = value;
                }
            }
            else if (line.StartsWith("axis ", StringComparison.OrdinalIgnoreCase))
            {
                var values = line[5..].Split(',', StringSplitOptions.TrimEntries).Select(int.Parse).ToArray();
                if (values.Length < 3) throw new ArgumentException("Enter axis minimum, maximum and samples.");
                foreach (var sample in values.Skip(2)) rows.Add(simulator.Axis(sample, values[0], values[1]));
            }
            else
            {
                var frame = Convert.FromHexString(line.Replace(" ", ""));
                if (frame.Length > 0 && frame[0] == 0xf0) rows.Add(SystemExclusive(frame));
                else foreach (var status in frame) rows.Add(simulator.Transport(status));
            }
            if (rows.Count > 512) throw new ArgumentException("Preview is limited to 512 events.");
        }
        return string.Join("\n", rows);
    }
}
