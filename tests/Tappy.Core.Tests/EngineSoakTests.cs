using System.Diagnostics;
using Tappy.Core.Input;
using Tappy.Core.Models;

namespace Tappy.Core.Tests;

public sealed class EngineSoakTests(Xunit.Abstractions.ITestOutputHelper log)
{
    [Fact]
    public void PickupForwardsOnlyAfterCrossingAndResets()
    {
        var output = new RecordingControllerActionOutput();
        var engine = new Tappy.Core.Execution.MappingEngine(new RecordingKeyboardOutput(),
            new() { SelfInjectionMarker = TestProfiles.Marker }, actionOutput: output);
        var key = new ControlId("test:cc-1:increase");
        var profile = ControllerProfile.Create(TestProfiles.Identity(), [key], 2);
        profile.Layers[0].Bindings.Add(new()
        {
            ControlId = key,
            PressSequence = ControllerActionSequenceDefinition.Once("pickup", new ControllerActionStepDefinition
            {
                Type = ControllerActionStepType.Midi,
                Arguments = "Tappy.Pickup.v1",
                Value = "cc:1:7:64"
            })
        });
        engine.SetProfile(new TappyProfile { Controllers = [profile] }.CreateSnapshot());
        TestProfiles.Activate(engine, key);
        void Sample(int raw)
        {
            engine.Process(ControlSignal.Physical(TestProfiles.Session(), key, ControlSignalKind.Press, 20) with { AbsoluteMidiValue = raw });
            engine.Process(ControlSignal.Physical(TestProfiles.Session(), key, ControlSignalKind.Release, 21));
        }
        Sample(20);
        Assert.Empty(output.Started);
        Sample(70);
        Assert.Equal("cc:1:7:70", Assert.Single(output.Started).Sequence.Steps.Single().Value);
        Sample(88);
        Assert.Equal(2, output.Started.Count);
        engine.SetRehearsalMode(true);
        engine.SetRehearsalMode(false);
        Sample(90);
        Assert.Equal(2, output.Started.Count);
    }

    [Fact]
    public void ConditionGuardsPressAndKeepsPairedRelease()
    {
        var output = new RecordingKeyboardOutput();
        var key = new ControlId("test:key");
        var gate = new ControlId("test:gate");
        var engine = TestProfiles.CreateEngine(output, [(key, KeyboardActionDefinition.Hold("F24"), null)]);
        TestProfiles.Activate(engine, key);
        engine.SetRequirement("layer-1", key, gate);
        void Send(ControlId id, bool down) => engine.Process(ControlSignal.Physical(TestProfiles.Session(), id,
            down ? ControlSignalKind.Press : ControlSignalKind.Release, 10));
        Send(key, true);
        Send(key, false);
        Assert.Empty(output.Events);
        Send(gate, true);
        Send(key, true);
        Send(gate, false);
        Send(key, false);
        Assert.Equal("F24", Assert.Single(output.DownKeys));
        Assert.Equal(output.DownKeys, output.UpKeys);
    }

    [Fact]
    public void HoldExpiryReleasesAndDisarms()
    {
        var clock = new FakeClock();
        var output = new RecordingKeyboardOutput();
        var control = new ControlId("test:held");
        var engine = TestProfiles.CreateEngine(output, [(control, KeyboardActionDefinition.Hold("F24"), null)], clock);
        TestProfiles.Activate(engine, control);
        engine.MaximumHoldSeconds = 1;
        engine.Process(ControlSignal.Physical(TestProfiles.Session(), control, ControlSignalKind.Press, 10));
        Assert.True(engine.NeedsGestureTick);
        clock.Timestamp = 999;
        Assert.Null(engine.TickGestures());
        clock.Timestamp = 1000;
        engine.TickGestures();
        Assert.True(engine.RehearsalMode);
        Assert.Equal("F24", Assert.Single(output.UpKeys));
    }

    [Fact]
    public void SimulatedDayBalancesOutputAndReleasesState()
    {
        var output = new RecordingKeyboardOutput();
        var control = new ControlId("test:soak");
        var clock = new FakeClock();
        var engine = TestProfiles.CreateEngine(output, [(control, KeyboardActionDefinition.Hold("F24"), null)], clock);
        TestProfiles.Activate(engine, control);
        var session = TestProfiles.Session();
        var elapsed = new long[86400];
        var baseline = GC.GetTotalMemory(true);
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < elapsed.Length; i++)
        {
            clock.Timestamp = 1000L * (1 + i);
            var start = Stopwatch.GetTimestamp();
            engine.Process(ControlSignal.Physical(session, control, ControlSignalKind.Press, clock.Timestamp));
            engine.Process(ControlSignal.Physical(session, control, ControlSignalKind.Release, clock.Timestamp + 1));
            elapsed[i] = Stopwatch.GetTimestamp() - start;
            if (output.Events.Count != 2 || !output.Events[0].IsDown || output.Events[1].IsDown)
                Assert.Fail($"Unbalanced output at {i}");
            output.Events.Clear();
            if (i % 1000 == 0) Assert.Empty(engine.InputStates.GetPressedControls(session));
        }
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - allocated) / elapsed.Length;
        var retained = GC.GetTotalMemory(true) - baseline;
        Array.Sort(elapsed);
        double Us(double p) => elapsed[(int)(p * elapsed.Length)] * 1e6 / Stopwatch.Frequency;
        log.WriteLine($"Press/release pair median {Us(.5):F2} us, p95 {Us(.95):F2} us, p99 {Us(.99):F2} us, {bytes} B/pair, process managed delta {retained} B");
        Assert.InRange(bytes, 0, 65536);
        Assert.Empty(engine.InputStates.GetPressedControls(session));
    }

    [Fact]
    public void ForegroundChangeDoesNotRetargetRelease()
    {
        var control = new ControlId("test:scene");
        var profile = ControllerProfile.Create(TestProfiles.Identity(), [control], 2);
        for (var i = 0; i < 2; i++)
            profile.Layers[i].Bindings.Add(new()
            {
                ControlId = control,
                PressAction = KeyboardActionDefinition.Hold("F24"),
                ReleaseAction = KeyboardActionDefinition.Tap(i == 0 ? "F21" : "F22")
            });
        var lookups = 0;
        var bank = "layer-2";
        var output = new RecordingKeyboardOutput();
        var engine = new Tappy.Core.Execution.MappingEngine(output, new() { SelfInjectionMarker = TestProfiles.Marker, SceneBank = _ => { lookups++; return bank; } });
        engine.SetProfile(new TappyProfile { Controllers = [profile] }.CreateSnapshot());
        TestProfiles.Activate(engine, control);
        engine.Process(ControlSignal.Physical(TestProfiles.Session(), control, ControlSignalKind.Press, 10));
        bank = "layer-1";
        engine.Process(ControlSignal.Physical(TestProfiles.Session(), control, ControlSignalKind.Release, 11));
        Assert.Equal(new[] { "F24", "F22" }, output.UpKeys);
        Assert.Equal(1, lookups);
    }

    [Fact]
    public void DynamicTextUsesFrozenIdsOnce()
    {
        Assert.Equal("{layer} B", Tappy.Core.Output.ControllerActionOutputRequest.ExpandContext("{control} {layer}", "{layer}", "B"));
        Assert.Throws<ArgumentException>(() => Tappy.Core.Output.ControllerActionOutputRequest.ExpandContext("{control}", new string('a', 33000), ""));
    }


    [Fact]
    public void RepeatSoakWithResourceSampling()
    {
        var seconds = int.TryParse(Environment.GetEnvironmentVariable("TAPPY_SOAK_SECONDS"), out var requested)
            ? Math.Clamp(requested, 0, 86400) : 0;
        using var process = Process.GetCurrentProcess();
        var clock = Stopwatch.StartNew();
        SimulatedDayBalancesOutputAndReleasesState();
        process.Refresh();
        var handles = process.HandleCount;
        var baseline = GC.GetTotalMemory(true);
        int cycles = 1;
        while (cycles < 2 || clock.Elapsed.TotalSeconds < seconds)
        {
            SimulatedDayBalancesOutputAndReleasesState();
            cycles++;
            process.Refresh();
            Assert.True(process.HandleCount - handles < 128, "Unexpected process handle growth.");
            Assert.True(GC.GetTotalMemory(true) - baseline < 32 * 1024 * 1024, "Unexpected retained managed memory.");
        }
        log.WriteLine($"Completed {cycles} simulated days in {clock.Elapsed.TotalSeconds:F1}s, handle delta {process.HandleCount - handles}, managed delta {GC.GetTotalMemory(true) - baseline} bytes.");
    }

}
