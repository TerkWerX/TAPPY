using System.Collections.Concurrent;
using System.Threading.Channels;
using Tappy.Core.Execution;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Output;
using Tappy.Core.Profiles;
using Tappy.Windows.Output;

namespace Tappy.Windows.Tests;

public sealed class ControllerActionLifetimeTests
{
    [Theory]
    [InlineData(WindowsControllerActionOutput.Retrigger.Restart)]
    [InlineData(WindowsControllerActionOutput.Retrigger.Ignore)]
    [InlineData(WindowsControllerActionOutput.Retrigger.QueueOne)]
    public async Task RetriggerRespectsPolicyAndStops(WindowsControllerActionOutput.Retrigger policy)
    {
        var started = Channel.CreateUnbounded<int>();
        Task Wait(int ms, CancellationToken token)
        {
            started.Writer.TryWrite(ms);
            return Task.Delay(System.Threading.Timeout.Infinite, token);
        }
        using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(new KeyboardSink()), new MidiSink(), Wait)
        { PolicyOverride = policy };
        ControllerActionOutputRequest Job(int id) => Request($"job{id}", ControllerActionSequenceMode.RunOnce, Delay(id)) with { Control = "pad" };
        Assert.True(output.Start(Job(1)));
        Assert.Equal(1, await started.Reader.ReadAsync().AsTask().WaitAsync(Timeout));
        if (policy == WindowsControllerActionOutput.Retrigger.Ignore)
            Assert.Throws<SequenceCapacityException>(() => output.Start(Job(2)));
        else
        {
            Assert.True(output.Start(Job(2)));
            if (policy == WindowsControllerActionOutput.Retrigger.QueueOne)
            {
                Assert.Throws<SequenceCapacityException>(() => output.Start(Job(3)));
                Assert.True(output.ReleaseOwner("job1"));
            }
            Assert.Equal(2, await started.Reader.ReadAsync().AsTask().WaitAsync(Timeout));
        }
        var workers = output.CurrentExecutionsCompletion;
        Assert.True(output.ReleaseAll());
        await workers.WaitAsync(Timeout);
    }

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task CancellationCannotSnapshotBeforeAnInFlightKeyAcquisition()
    {
        using var entered = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        using var releaseEntered = new ManualResetEventSlim();
        var sink = new KeyboardSink
        {
            BeforeSend = batch =>
        {
            if (!batch[0].Flags.HasFlag(KeyboardInjectionFlags.KeyUp))
            {
                entered.Set();
                Assert.True(resume.Wait(Timeout));
            }
        }
        };
        using var output = Output(sink);
        Assert.True(output.Start(Request("held", ControllerActionSequenceMode.WhileHeld, Chord("Ctrl"))));
        Assert.True(entered.Wait(Timeout));
        var released = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            releaseEntered.Set();
            try { released.SetResult(output.ReleaseOwner("held")); }
            catch (Exception error) { released.SetException(error); }
        })
        { IsBackground = true };
        try
        {
            thread.Start();
            Assert.True(releaseEntered.Wait(Timeout));
            // Both old and fixed implementations block on the dispatch lock here. The old
            // implementation had already taken its empty snapshot before entering this wait.
            Assert.True(SpinWait.SpinUntil(() => thread.ThreadState.HasFlag(ThreadState.WaitSleepJoin), Timeout));
        }
        finally
        {
            resume.Set();
        }
        Assert.True(await released.Task.WaitAsync(Timeout));
        Assert.True(output.ReleaseAll());
        Assert.Equal(["down:A2", "up:A2"], sink.Events);
    }

    [Fact]
    public async Task SharedModifiersSurviveBothMacroAndDirectOwners()
    {
        var sink = new KeyboardSink();
        var keyboard = new OwnedKeyboardOutput(new SendInputKeyboardOutput(sink));
        using var output = new WindowsControllerActionOutput(keyboard, new MidiSink());
        var first = ControlId.Create("test", "direct");
        var second = ControlId.Create("test", "sequence");
        var engine = Engine(keyboard, output,
            new ControlBindingDefinition { ControlId = first, PressAction = KeyboardActionDefinition.Hold("Ctrl", "A") },
            new ControlBindingDefinition
            {
                ControlId = second,
                PressSequence = Sequence(
                ControllerActionSequenceMode.WhileHeld, Chord("LeftCtrl", "B"), Delay(1))
            });
        Activate(engine, first);
        Press(engine, first);
        Press(engine, second);
        await sink.ReadBatchAsync();
        await sink.ReadBatchAsync();
        Release(engine, first);
        Assert.Equal(["down:A2", "down:41", "down:42", "up:41"], sink.Events);
        Release(engine, second);
        Assert.Equal(["down:A2", "down:41", "down:42", "up:41", "up:42", "up:A2"], sink.Events);
    }

    [Fact]
    public async Task ConcurrentMacrosRetainTheirSharedModifier()
    {
        var sink = new KeyboardSink();
        using var output = Output(sink);
        Assert.True(output.Start(Request("one", ControllerActionSequenceMode.WhileHeld, Chord("Ctrl", "A"), Delay(1))));
        await sink.ReadBatchAsync();
        Assert.True(output.Start(Request("two", ControllerActionSequenceMode.WhileHeld, Chord("Ctrl", "B"), Delay(1))));
        await sink.ReadBatchAsync();
        Assert.True(output.ReleaseOwner("one"));
        Assert.Equal(["down:A2", "down:41", "down:42", "up:41"], sink.Events);
        Assert.True(output.ReleaseOwner("two"));
        Assert.Equal(["down:A2", "down:41", "down:42", "up:41", "up:42", "up:A2"], sink.Events);
    }

    [Fact]
    public async Task FailedFinalCleanupRaisesFaultAndRetainsOwnershipForRetry()
    {
        var sink = new KeyboardSink { RejectUp = true };
        using var output = Output(sink);
        var fault = new TaskCompletionSource<ControllerActionOutputFault>(TaskCreationOptions.RunContinuationsAsynchronously);
        output.Faulted += (_, error) => fault.TrySetResult(error);
        Assert.True(output.Start(Request("once", ControllerActionSequenceMode.RunOnce,
            new ControllerActionStepDefinition { Type = ControllerActionStepType.KeyDown, Keys = [new("Ctrl")] })));
        await fault.Task.WaitAsync(Timeout);
        Assert.False(output.ReleaseAll());
        Assert.False(output.Start(Request("once", ControllerActionSequenceMode.WhileHeld, Chord("A"))));
        sink.RejectUp = false;
        Assert.True(output.ReleaseAll());
        Assert.Equal(["down:A2", "up:A2"], sink.Events);
        Assert.True(output.Start(Request("once", ControllerActionSequenceMode.WhileHeld, Chord("A"))));
        Assert.True(output.ReleaseAll());
    }

    [Fact]
    public async Task RapidReleaseRunsAfterItsDelayedMidiPressAndBalancesNote()
    {
        var midi = new MidiSink();
        var delay = new ControlledDelay();
        var keyboard = new OwnedKeyboardOutput(new SendInputKeyboardOutput(new KeyboardSink()));
        using var output = new WindowsControllerActionOutput(keyboard, midi, delay.WaitAsync);
        var control = ControlId.Create("test", "midi");
        var engine = Engine(keyboard, output, new ControlBindingDefinition
        {
            ControlId = control,
            PressSequence = Sequence(ControllerActionSequenceMode.RunOnce, Delay(250), Midi("note:1:60:100")),
            ReleaseSequence = Sequence(ControllerActionSequenceMode.RunOnce, Midi("noteoff:1:60:0"))
        });
        Activate(engine, control);
        Press(engine, control);
        var completed = output.CurrentExecutionsCompletion;
        await delay.Entered.Task.WaitAsync(Timeout);
        Release(engine, control);
        Assert.Empty(midi.Events);
        delay.Resume.TrySetResult();
        await completed.WaitAsync(Timeout);
        Assert.Equal([MidiShortMessageKind.NoteOn, MidiShortMessageKind.NoteOff], midi.Events.Select(item => item.Kind));
    }

    [Fact]
    public async Task CompletedPressRetainsMidiUntilItsLaterFollowUp()
    {
        var midi = new MidiSink();
        using var output = Output(new KeyboardSink(), midi);
        var press = Request("press", ControllerActionSequenceMode.RunOnce, Midi("note:1:60:100"))
            with
        { RetainMidiUntilFollowUp = true };
        Assert.True(output.Start(press));
        var completed = output.CurrentExecutionsCompletion;
        await midi.ReadAsync();
        Assert.True(output.Start(Request("release", ControllerActionSequenceMode.RunOnce, Midi("noteoff:1:60:0"))
            with
        { PreviousOwnerId = "press" }));
        await completed.WaitAsync(Timeout);
        Assert.Equal([MidiShortMessageKind.NoteOn, MidiShortMessageKind.NoteOff], midi.Events.Select(item => item.Kind));
    }

    [Fact]
    public async Task CancellingBeforeDelayedMidiPressPreventsQueuedReleaseOutput()
    {
        var midi = new MidiSink();
        var delay = new ControlledDelay();
        using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(new KeyboardSink()), midi, delay.WaitAsync);
        Assert.True(output.Start(Request("press", ControllerActionSequenceMode.RunOnce, Delay(250), Midi("note:1:60:100"))
            with
        { RetainMidiUntilFollowUp = true }));
        var completed = output.CurrentExecutionsCompletion;
        await delay.Entered.Task.WaitAsync(Timeout);
        Assert.True(output.Start(Request("release", ControllerActionSequenceMode.RunOnce, Midi("noteoff:1:60:0"))
            with
        { PreviousOwnerId = "press" }));
        Assert.True(output.ReleaseOwner("release"));
        delay.Resume.TrySetResult();
        await completed.WaitAsync(Timeout);
        Assert.Empty(midi.Events);
    }

    [Fact]
    public async Task CancelledRunOnceMidiAndConcurrentOwnersReleaseOnlyFinalNote()
    {
        var midi = new MidiSink();
        var delay = new ControlledDelay();
        using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(new KeyboardSink()), midi, delay.WaitAsync);
        Assert.True(output.Start(Request("one", ControllerActionSequenceMode.WhileHeld, Midi("note:1:60:100"))));
        await midi.ReadAsync();
        Assert.True(output.Start(Request("two", ControllerActionSequenceMode.RunOnce, Midi("note:1:60:100"), Delay(500), Midi("noteoff:1:60:0"))));
        await delay.Entered.Task.WaitAsync(Timeout);
        Assert.True(output.ReleaseOwner("one"));
        Assert.Single(midi.Events);
        Assert.True(output.ReleaseOwner("two"));
        Assert.Equal([MidiShortMessageKind.NoteOn, MidiShortMessageKind.NoteOff], midi.Events.Select(item => item.Kind));
    }

    [Fact]
    public async Task CleanupFailureCallbackCanSynchronouslyRequestAnotherCleanup()
    {
        var sink = new KeyboardSink { RejectUp = true };
        using var output = Output(sink);
        var faultHandled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        output.Faulted += (_, _) =>
        {
            sink.RejectUp = false;
            Assert.True(Task.Run(output.ReleaseAll).Wait(Timeout));
            faultHandled.TrySetResult();
        };
        Assert.True(output.Start(Request("once", ControllerActionSequenceMode.RunOnce,
            new ControllerActionStepDefinition { Type = ControllerActionStepType.KeyDown, Keys = [new("Ctrl")] })));
        await faultHandled.Task.WaitAsync(Timeout);
        Assert.Equal(["down:A2", "up:A2"], sink.Events);
    }

    private static WindowsControllerActionOutput Output(KeyboardSink sink, MidiSink? midi = null) =>
        new(new SendInputKeyboardOutput(sink), midi ?? new MidiSink());

    private static ControllerActionStepDefinition Chord(params string[] keys) => new()
    {
        Type = ControllerActionStepType.KeyboardChord,
        Keys = keys.Select(key => new KeyboardOutputKey(key)).ToList()
    };
    private static ControllerActionStepDefinition Midi(string description) => new()
    {
        Type = ControllerActionStepType.Midi,
        Target = "fake-port",
        Value = description
    };
    private static ControllerActionStepDefinition Delay(int milliseconds) => new()
    {
        Type = ControllerActionStepType.Delay,
        DurationMs = milliseconds
    };
    private static ControllerActionSequenceDefinition Sequence(ControllerActionSequenceMode mode, params ControllerActionStepDefinition[] steps) =>
        new() { Mode = mode, Steps = [.. steps] };
    private static readonly ControllerSessionId Session = new("session");
    private static readonly ControllerIdentity Identity = new(Session, new ControllerPersistentId("controller"),
        ControllerIdentityConfidence.SerialExact, "Test");

    private static ControllerActionOutputRequest Request(string owner, ControllerActionSequenceMode mode, params ControllerActionStepDefinition[] steps)
    {
        var control = ControlId.Create("test", "one");
        var controller = ControllerProfile.Create(Identity, [control]);
        controller.Layers[0].Bindings.Add(new ControlBindingDefinition { ControlId = control, PressSequence = Sequence(mode, steps) });
        var sequence = new TappyProfile { Controllers = [controller] }.CreateSnapshot().Controllers[0].Layers[0].Bindings[0].PressSequence;
        return new(owner, "scope", sequence, InjectedInputMarker.Value, new ExecutionAncestry("test"));
    }

    private static MappingEngine Engine(OwnedKeyboardOutput keyboard, WindowsControllerActionOutput output, params ControlBindingDefinition[] bindings)
    {
        var controller = ControllerProfile.Create(Identity, bindings.Select(item => item.ControlId));
        controller.Layers[0].Bindings.AddRange(bindings);
        var engine = new MappingEngine(keyboard, new MappingEngineOptions { SelfInjectionMarker = InjectedInputMarker.Value }, actionOutput: output);
        engine.SetProfile(new TappyProfile { Controllers = [controller] }.CreateSnapshot());
        return engine;
    }
    private static void Activate(MappingEngine engine, ControlId control)
    {
        engine.Activation.SelectCandidate(Session);
        Press(engine, control);
        Release(engine, control);
        engine.Activation.Confirm();
    }
    private static void Press(MappingEngine engine, ControlId control) =>
        engine.Process(ControlSignal.Physical(Session, control, ControlSignalKind.Press, 10));
    private static void Release(MappingEngine engine, ControlId control) =>
        engine.Process(ControlSignal.Physical(Session, control, ControlSignalKind.Release, 20));

    private sealed class ControlledDelay
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal Task WaitAsync(int _, CancellationToken token)
        {
            Entered.TrySetResult();
            return Resume.Task.WaitAsync(token);
        }
    }

    private sealed class KeyboardSink : IKeyboardInputSink
    {
        private readonly Channel<KeyboardInjection[]> _batches = Channel.CreateUnbounded<KeyboardInjection[]>();
        internal ConcurrentQueue<string> Events { get; } = new();
        internal Action<IReadOnlyList<KeyboardInjection>>? BeforeSend { get; init; }
        internal volatile bool RejectUp;
        public int Send(IReadOnlyList<KeyboardInjection> inputs)
        {
            BeforeSend?.Invoke(inputs);
            if (RejectUp && inputs[0].Flags.HasFlag(KeyboardInjectionFlags.KeyUp))
            {
                return 0;
            }
            foreach (var input in inputs)
            {
                Events.Enqueue($"{(input.Flags.HasFlag(KeyboardInjectionFlags.KeyUp) ? "up" : "down")}:{input.VirtualKey:X2}");
            }
            _batches.Writer.TryWrite(inputs.ToArray());
            return inputs.Count;
        }
        internal Task<KeyboardInjection[]> ReadBatchAsync() => _batches.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
    }

    private sealed class MidiSink : IMidiOutput
    {
        private readonly Channel<MidiShortMessage> _messages = Channel.CreateUnbounded<MidiShortMessage>();
        internal ConcurrentQueue<MidiShortMessage> Events { get; } = new();
        public void Send(string? preferredDeviceName, MidiShortMessage message)
        {
            Events.Enqueue(message);
            _messages.Writer.TryWrite(message);
        }
        public void Reset() { }
        public void Dispose() { }
        internal Task<MidiShortMessage> ReadAsync() => _messages.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
    }

    [Theory]
    [InlineData(ControllerActionStepType.LaunchProgram)]
    [InlineData(ControllerActionStepType.PowerShellCommand)]
    public async Task Engineering_StopDoesNotWaitForLauncher(ControllerActionStepType kind)
    {
        var sink = new KeyboardSink();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(sink), new MidiSink())
        {
            Launch = _ => { entered.TrySetResult(); Assert.True(resume.Wait(Timeout)); }
        };
        var hold = Chord("A");
        hold.Type = ControllerActionStepType.KeyDown;
        Assert.True(output.Start(Request("launch", ControllerActionSequenceMode.RunOnce, hold,
            new ControllerActionStepDefinition { Type = kind, Value = "fixture" }, Chord("B"))));
        var completed = output.CurrentExecutionsCompletion;
        try
        {
            await entered.Task.WaitAsync(Timeout);
            Assert.True(await Task.Run(output.ReleaseAll).WaitAsync(TimeSpan.FromSeconds(1)));
            Assert.Equal(["down:41", "up:41"], sink.Events);
        }
        finally { resume.Set(); }
        await completed.WaitAsync(Timeout);
        Assert.Equal(["down:41", "up:41"], sink.Events);
    }

    private static ControllerActionStepDefinition MouseStep(string value) =>
        new() { Type = ControllerActionStepType.MouseButton, Value = value };

    [Fact]
    public async Task Engineering_MouseHoldSurvivesOtherOwnerRelease()
    {
        var events = new ConcurrentQueue<string>();
        var midi = new MidiSink();
        using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(new KeyboardSink()), midi)
        {
            MouseTransition = (button, down, _) => events.Enqueue($"{button}-{down}")
        };
        foreach (var owner in new[] { "first", "other" })
        {
            Assert.True(output.Start(Request(owner, ControllerActionSequenceMode.WhileHeld,
                MouseStep("Right Down"), Midi(owner == "first" ? "note:1:60:100" : "note:1:61:100"))));
            await midi.ReadAsync();
        }
        Assert.True(output.ReleaseOwner("first"));
        Assert.Equal(["right-True"], events);
        Assert.True(output.ReleaseAll());
        Assert.Equal(["right-True", "right-False"], events);
    }

    [Fact]
    public async Task Engineering_ClickRetriesRejectedUp()
    {
        var events = new ConcurrentQueue<bool>();
        using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(new KeyboardSink()), new MidiSink())
        {
            MouseTransition = (_, down, _) =>
            {
                events.Enqueue(down);
                if (events.Count == 2) { throw new IOException("Rejected up"); }
            }
        };
        var fault = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        output.Faulted += (_, _) => fault.TrySetResult();
        Assert.True(output.Start(Request("click", ControllerActionSequenceMode.RunOnce, MouseStep("Left Click"))));
        await fault.Task.WaitAsync(Timeout);
        Assert.True(output.ReleaseAll());
        Assert.Equal([true, false, false], events);
    }

    [Fact]
    public async Task Engineering_CapacityAndBudgetNeverBlockCleanup()
    {
        var midi = new MidiSink();
        using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(new KeyboardSink()), midi)
        { MaximumWorkers = 2, TransitionsPerSecond = 1 };
        Assert.True(output.Start(Request("a", ControllerActionSequenceMode.WhileHeld, Midi("note:1:60:100"))));
        await midi.ReadAsync();
        Assert.True(output.Start(Request("b", ControllerActionSequenceMode.WhileHeld, Midi("note:1:61:100"))));
        Assert.Throws<SequenceCapacityException>(() => output.Start(Request("c", ControllerActionSequenceMode.RunOnce, Delay(1))));
        var finished = output.CurrentExecutionsCompletion;
        await Task.Delay(50);
        Assert.Single(midi.Events);
        Assert.True(output.ReleaseAll());
        await finished.WaitAsync(Timeout);
        Assert.Equal([true, false], midi.Events.Select(e => e.IsNoteOn));
        Assert.True(output.Start(Request("next", ControllerActionSequenceMode.RunOnce, Delay(1))));
        await output.CurrentExecutionsCompletion.WaitAsync(Timeout);
    }

    [Fact]
    public async Task Engineering_MidiNotesRemainOwnedOnTwoPorts()
    {
        var a = new MidiSink();
        var b = new MidiSink();
        var ports = new Queue<IMidiOutput>([a, b]);
        using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(new KeyboardSink()),
            new SequenceMidiOutput(ports.Dequeue));
        foreach (var (name, sink) in new[] { ("A", a), ("B", b) })
        {
            var step = Midi("note:1:60:100");
            step.Target = name;
            Assert.True(output.Start(Request(name, ControllerActionSequenceMode.WhileHeld, step)));
            Assert.True((await sink.ReadAsync()).IsNoteOn);
        }
        Assert.True(output.ReleaseOwner("B"));
        Assert.False((await b.ReadAsync()).IsNoteOn);
        Assert.Single(a.Events);
        Assert.True(output.ReleaseOwner("A"));
        Assert.False((await a.ReadAsync()).IsNoteOn);
        Assert.Empty(ports);
    }

    [Fact]
    public async Task Engineering_FullSchedulerSuppressesPairWithoutFault()
    {
        var keyboard = new OwnedKeyboardOutput(new SendInputKeyboardOutput(new KeyboardSink()));
        using var output = new WindowsControllerActionOutput(keyboard, new MidiSink()) { MaximumWorkers = 1 };
        var button = ControlId.Create("fixture", "paired");
        var engine = Engine(keyboard, output, new ControlBindingDefinition
        {
            ControlId = button,
            PressSequence = Sequence(ControllerActionSequenceMode.RunOnce, Midi("note:1:60:100")),
            ReleaseSequence = Sequence(ControllerActionSequenceMode.RunOnce, Midi("noteoff:1:60:0"))
        });
        Activate(engine, button);
        Assert.True(output.Start(Request("busy", ControllerActionSequenceMode.WhileHeld, Delay(1))));
        var completed = output.CurrentExecutionsCompletion;
        foreach (var kind in new[] { ControlSignalKind.Press, ControlSignalKind.Release })
        {
            var result = engine.Process(ControlSignal.Physical(Session, button, kind, 30));
            Assert.Equal(MappingDisposition.RateLimited, result.Disposition);
        }
        Assert.True(output.ReleaseAll());
        await completed.WaitAsync(Timeout);
    }

    [Fact]
    public async Task Engineering_PacedMessagesResumeAfterWindow()
    {
        var midi = new MidiSink();
        using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(new KeyboardSink()), midi)
        { TransitionsPerSecond = 1 };
        var start = Environment.TickCount64;
        Assert.True(output.Start(Request("paced", ControllerActionSequenceMode.RunOnce,
            Midi("cc:1:1:1"), Midi("cc:1:1:2"))));
        await output.CurrentExecutionsCompletion.WaitAsync(Timeout);
        Assert.Equal(2, midi.Events.Count);
        Assert.True(Environment.TickCount64 - start >= 1000);
    }

    [Fact]
    public void Engineering_TextPacingIncludesEarlierSteps()
    {
        Assert.Null(SequenceLimits.Validate(ControllerActionSequenceMode.RunOnce,
            [(ControllerActionStepType.Text, 0, 3000)]));
        Assert.NotNull(SequenceLimits.Validate(ControllerActionSequenceMode.RunOnce,
            [(ControllerActionStepType.Text, 0, 1500), (ControllerActionStepType.Text, 0, 1501)]));
        Assert.NotNull(SequenceLimits.Validate(ControllerActionSequenceMode.RepeatWhileHeld,
            [(ControllerActionStepType.Delay, 1000, 0), (ControllerActionStepType.Text, 0, 1901)]));
    }

    [Fact]
    public async Task Remote_SharedHoldsSurviveConcurrentTabCleanup()
    {
        for (var round = 0; round < 20; round++)
        {
            var sink = new KeyboardSink();
            var midi = new MidiSink();
            var mouse = new ConcurrentQueue<bool>();
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var arrived = 0;
            Task Hold(int _, CancellationToken token)
            {
                if (Interlocked.Increment(ref arrived) == 3) { ready.TrySetResult(); }
                return Task.Delay(System.Threading.Timeout.Infinite, token);
            }
            using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(sink), midi, Hold)
            {
                MouseTransition = (_, down, _) => mouse.Enqueue(down)
            };
            var starts = new[] { "a", "b", "c" }.Select(tab => Task.Run(() =>
                output.Start(Request(tab, ControllerActionSequenceMode.WhileHeld,
                    Chord("Ctrl"), MouseStep("Right Down"), Midi("note:1:60:100"), Delay(200), Chord("F24"))
                    with
                { ScopeId = tab })));
            Assert.All(await Task.WhenAll(starts), ok => Assert.True(ok));
            await ready.Task.WaitAsync(Timeout);
            var workers = output.CurrentExecutionsCompletion;
            Assert.All(await Task.WhenAll(Task.Run(() => output.ReleaseScope("a")),
                Task.Run(() => output.ReleaseOwner("b"))), ok => Assert.True(ok));
            Assert.Equal(["down:A2"], sink.Events);
            Assert.Equal([true], mouse);
            Assert.Single(midi.Events);
            Assert.True(output.ReleaseAll());
            await workers.WaitAsync(Timeout);
            Assert.True(output.ReleaseAll());
            Assert.Equal(["down:A2", "up:A2"], sink.Events);
            Assert.Equal([true, false], mouse);
            Assert.False(output.HasPendingOwnership);
            Assert.Equal([MidiShortMessageKind.NoteOn, MidiShortMessageKind.NoteOff], midi.Events.Select(m => m.Kind));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Remote_StopAtDispatchBoundaryReportsReleaseFailure(bool rejectRelease)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        var sink = new KeyboardSink
        {
            RejectUp = rejectRelease,
            BeforeSend = inputs =>
            {
                if (inputs[0].Flags.HasFlag(KeyboardInjectionFlags.KeyUp)) { return; }
                entered.TrySetResult();
                if (!resume.Wait(Timeout)) { throw new TimeoutException(); }
            }
        };
        // Snapshot completion before the sink takes the dispatch lock.
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task DelayGate(int ms, CancellationToken token) =>
            ms == 1 ? start.Task.WaitAsync(token) : Task.Delay(System.Threading.Timeout.Infinite, token);
        using var output = new WindowsControllerActionOutput(new SendInputKeyboardOutput(sink), new MidiSink(), DelayGate);
        var faults = new ConcurrentQueue<ControllerActionOutputFault>();
        output.Faulted += (_, fault) => faults.Enqueue(fault);
        Assert.True(output.Start(Request("held", ControllerActionSequenceMode.WhileHeld,
            Delay(1), Chord("Ctrl"), Delay(5000), Chord("F24"))));
        var workers = output.CurrentExecutionsCompletion;
        start.TrySetResult();
        await entered.Task.WaitAsync(Timeout);
        var stopping = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stop = Task.Run(() =>
        {
            stopping.TrySetResult();
            return output.ReleaseAll();
        });
        try
        {
            await stopping.Task.WaitAsync(Timeout);
            Assert.False(stop.IsCompleted);
        }
        finally { resume.Set(); }
        Assert.Equal(!rejectRelease, await stop.WaitAsync(TimeSpan.FromSeconds(1)));
        await workers.WaitAsync(Timeout);
        Assert.Equal(rejectRelease, output.HasPendingOwnership);
        Assert.Equal(rejectRelease ? 1 : 0, faults.Count);
        sink.RejectUp = false;
        Assert.True(output.ReleaseAll());
        Assert.False(output.HasPendingOwnership);
        Assert.Equal(["down:A2", "up:A2"], sink.Events);
    }

    [Fact]
    public async Task ResultCaptureDrainsBeyondDisplayLimit()
    {
        using var reader = new System.IO.StringReader(new string('a', 9000));
        Assert.Equal(4096, (await Tappy.Windows.Output.ShellResult.Drain(reader)).Length);
        Assert.Equal(-1, reader.Peek());
    }

}
