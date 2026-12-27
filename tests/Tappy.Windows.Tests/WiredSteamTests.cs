using System.Buffers.Binary;
using Tappy.Core.Joyride;
using Tappy.Core.Output;
using Tappy.Windows.Input;
using Tappy.Windows.Output;

namespace Tappy.Windows.Tests;

public sealed class WiredSteamTests
{
    private sealed class Sink : IMidiOutput
    {
        public bool Fail;
        public int Resets;
        public bool Closed;
        public List<MidiShortMessage> Messages { get; } = [];
        public void Send(string? name, MidiShortMessage message)
        {
            Assert.Equal("Tappy DAW", name);
            if (Fail) throw new IOException();
            Messages.Add(message);
        }
        public void Reset() => Resets++;
        public void Dispose() => Closed = true;
    }

    private static byte[] Packet(int seq, uint flags = 0)
    {
        var bytes = new byte[54];
        bytes[0] = 0x42;
        bytes[1] = (byte)seq;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(2), flags);
        return bytes;
    }

    private static Triton State(int seq, uint flags = 0) => Triton.Decode(Packet(seq, flags));
    private static WiredPerformance Piano() => new(SteamMidi.DefaultMap, 1, 90, true);
    private static void Identify(WiredMidiSession session)
    {
        for (int i = 0; i < 32; i++) session.Accept(State(i), default);
        session.Accept(State(32, 1), default);
        Assert.False(session.Armed);
        session.Accept(State(33), default);
        Assert.True(session.Armed);
    }

    [Theory]
    [InlineData(0x1302, 0xff00, 1, true)]
    [InlineData(0x1304, 0xff00, 1, false)]
    [InlineData(0x1302, 1, 6, false)]
    [InlineData(0x1302, 1, 2, false)]
    [InlineData(0x1302, 0xff00, 2, false)]
    public void OnlyWiredVendorCollection(int product, int page, int usage, bool match) =>
        Assert.Equal(match, SteamUsb.Matches(0x28de, (uint)product, (ushort)page, (ushort)usage));

    [Theory]
    [InlineData(4, "Quick")]
    [InlineData(7, "R4")]
    [InlineData(8, "R5")]
    [InlineData(17, "L4")]
    [InlineData(18, "L5")]
    [InlineData(26, "LeftPadClick")]
    [InlineData(22, "RightPadClick")]
    [InlineData(23, "RightTriggerClick")]
    [InlineData(27, "LeftTriggerClick")]
    public void SpecialButtons(int bit, string key) => Assert.Equal(1000, State(0, 1u << bit).Controls[key]);

    [Fact]
    public void TouchSensorAndOptIns()
    {
        var data = Packet(1, (1u << 25) | (1u << 28));
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(18), short.MinValue);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(22), short.MaxValue);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(40), -1200);
        var frame = Triton.Decode(data);
        Assert.Equal(0, frame.Controls["LeftPadX"]);
        Assert.Equal(1000, frame.Controls["LeftPressure"]);
        Assert.Equal(-1200, frame.GyroX);
        Assert.False(frame.Controls.ContainsKey("RightPadX"));
        Assert.False(frame.Controls.ContainsKey("Pitch"));
        Assert.False(frame.Controls.ContainsKey("RightGrip"));
        var enabled = Triton.Decode(data, true, true);
        Assert.True(enabled.Controls.ContainsKey("RightGrip"));
        Assert.True(enabled.Controls["Pitch"] < 500);
    }

    [Fact]
    public void RejectsWrongPacketAndTracksWrap()
    {
        Assert.Throws<InvalidDataException>(() => Triton.Decode(new byte[54]));
        Assert.Throws<InvalidDataException>(() => Triton.Decode(Packet(0)[..53]));
        var piano = Piano();
        foreach (var seq in new[] { 255, 0, 0, 3 }) piano.Process(State(seq));
        Assert.Equal(1, piano.Duplicates);
        Assert.Equal(2, piano.Missing);
        Assert.Equal(3, piano.Frames);
    }

    [Fact]
    public void QualificationRequiresBothEdgesWithoutGaps()
    {
        var piano = Piano();
        piano.Process(State(0, 1));
        piano.Process(State(1));
        Assert.Empty(piano.VerifiedEdges);
        piano.Process(State(2, 1));
        piano.Process(State(4));
        Assert.Empty(piano.VerifiedEdges);
        piano.Process(State(5, 1));
        piano.Process(State(6));
        Assert.Equal("A", Assert.Single(piano.VerifiedEdges));
    }

    [Fact]
    public void IdleDriftStaysSilent()
    {
        var piano = Piano();
        for (int i = 0; i < 2048; i++)
        {
            var data = Packet(i);
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(10), (short)(400 + i % 180));
            Assert.Empty(piano.Process(Triton.Decode(data)));
        }
        Assert.Equal(0, piano.Missing);
        Assert.Equal(2048, piano.Frames);
    }

    [Fact]
    public void IdentifyDoesNotLeakAndStopReleases()
    {
        var sink = new Sink();
        using var session = new WiredMidiSession(Piano(), sink, "Tappy DAW");
        Identify(session);
        Assert.Empty(sink.Messages);
        session.Accept(State(34, 1 << 17), default);
        Assert.True(Assert.Single(sink.Messages).IsNoteOn);
        session.Dispose();
        Assert.Equal(MidiShortMessageKind.NoteOff, sink.Messages.Last().Kind);
        Assert.Equal(1, sink.Resets);
        Assert.True(sink.Closed);
    }

    [Fact]
    public void HeldButtonAndDuplicatesCannotIdentify()
    {
        using var session = new WiredMidiSession(Piano(), new Sink(), "Tappy DAW");
        for (int i = 0; i < 40; i++) session.Accept(State(i, 1), default);
        for (int i = 0; i < 50; i++) session.Accept(State(40), default);
        session.Accept(State(41, 1), default);
        session.Accept(State(42), default);
        Assert.False(session.Armed);
    }

    [Fact]
    public void GapStopsBeforeDispatch()
    {
        var sink = new Sink();
        using var session = new WiredMidiSession(Piano(), sink, "Tappy DAW");
        Identify(session);
        Assert.Throws<IOException>(() => session.Accept(State(35, 2), default));
        Assert.Empty(sink.Messages);
    }

    [Fact]
    public void OutputFailureDoesNotReopen()
    {
        var sink = new Sink { Fail = true };
        using var session = new WiredMidiSession(Piano(), sink, "Tappy DAW");
        Identify(session);
        Assert.Throws<IOException>(() => session.Accept(State(34, 2), default));
        session.Dispose();
        Assert.True(sink.Closed);
        Assert.Equal(1, sink.Resets);
    }

    [Fact]
    public void CancellationSuppressesDispatch()
    {
        var sink = new Sink();
        using var session = new WiredMidiSession(Piano(), sink, "Tappy DAW");
        Identify(session);
        Assert.Throws<OperationCanceledException>(() => session.Accept(State(34, 2), new CancellationToken(true)));
        Assert.Empty(sink.Messages);
    }

    [Theory]
    [InlineData("Tappy DAW", true)]
    [InlineData("Tappy", true)]
    [InlineData("", false)]
    [InlineData("FL STUDIO FIRE", false)]
    [InlineData("TappyOther", false)]
    public void DestinationGuard(string device, bool eligible) => Assert.Equal(eligible, WiredMidiSession.Eligible(device));

    [Theory]
    [InlineData(false, 40)]
    [InlineData(true, 39)]
    public void ScaleAndPressure(bool minor, int note)
    {
        var piano = new WiredPerformance(SteamMidi.PadScale(36, minor), 2, 120, true, pressureVelocity: true);
        piano.Process(State(0));
        var data = Packet(1, 1 << 25);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(20), short.MinValue);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(22), 16384);
        var message = Assert.Single(piano.Process(Triton.Decode(data)));
        Assert.Equal(note, message.Data1);
        Assert.Equal(64, message.Data2);
        Assert.Equal(2, message.Channel);
    }
}
