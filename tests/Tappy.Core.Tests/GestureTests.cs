using Tappy.Core.Execution;
using Tappy.Core.Input;
using Tappy.Core.Models;

namespace Tappy.Core.Tests;

public sealed class GestureTests
{
    private const string Device = "controller-a";
    private const string Bank = "layer-1";
    private const string A = "test:a", B = "test:b", C = "test:c", D = "test:d";

    private sealed class Rig
    {
        internal readonly RecordingKeyboardOutput Output = new();
        internal readonly FakeClock Clock;
        internal readonly MappingEngine Engine;
        internal readonly ControllerSessionId Session;

        internal Rig(GestureRule[] rules, string device = Device, FakeClock? clock = null, ChordHub? hub = null, Func<string, string?>? scene = null)
        {
            Clock = clock ?? new FakeClock();
            var identity = TestProfiles.Identity("session-" + device, device);
            Session = identity.SessionId;
            var profile = ControllerProfile.Create(identity, new[] { A, B, C, D }.Select(s => new ControlId(s)), 3);
            foreach (var (key, action) in new[] { (A, "A"), (B, "B"), (C, "C"), (D, "CTRL") })
            {
                profile.Layers[0].Bindings.Add(new ControlBindingDefinition
                {
                    ControlId = new(key),
                    Name = action,
                    PressAction = key == D ? KeyboardActionDefinition.Hold(action) : KeyboardActionDefinition.Tap(action)
                });
                profile.Layers[1].Bindings.Add(new ControlBindingDefinition
                {
                    ControlId = new(key),
                    Name = "temporary",
                    PressAction = KeyboardActionDefinition.Hold("F24")
                });
            }
            Engine = new MappingEngine(Output, new MappingEngineOptions { SelfInjectionMarker = TestProfiles.Marker, SceneBank = scene }, Clock);
            Engine.SetProfile(new TappyProfile { Controllers = [profile] }.CreateSnapshot());
            Engine.SetRehearsalMode(true);
            Engine.ConfigureGestures(rules, hub);
            Engine.Activation.SelectCandidate(Session);
            Tap(A);
            Engine.Activation.Confirm();
            Engine.SetRehearsalMode(false);
        }

        internal MappingResult Send(string key, bool down) => Engine.Process(ControlSignal.Physical(
            Session, new ControlId(key), down ? ControlSignalKind.Press : ControlSignalKind.Release, Clock.Timestamp));
        internal void Tap(string key) { Send(key, true); Send(key, false); }
        internal void Tick(int ms) { Clock.Timestamp += ms; Engine.TickGestures(); }
    }

    [Theory]
    [InlineData(249, "B")]
    [InlineData(250, "C")]
    public void DoubleDeadlineFallsBackToTap(int gap, string first)
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.Double, B), new(Device, Bank, A, GestureKind.Tap, C)]);
        rig.Tap(A);
        Assert.Empty(rig.Output.Events);
        rig.Clock.Timestamp += gap;
        rig.Tap(A);
        Assert.Equal([first], rig.Output.DownKeys);
        rig.Tick(250);
        Assert.Equal(gap == 249 ? new[] { "B" } : ["C", "C"], rig.Output.DownKeys);
    }

    [Fact]
    public void LongWinsOnSecondHoldAndRepeatCannotRetrigger()
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.Double, B), new(Device, Bank, A, GestureKind.Long, C)]);
        rig.Tap(A);
        rig.Tick(150);
        rig.Send(A, true);
        rig.Tick(499);
        Assert.Empty(rig.Output.Events);
        rig.Send(A, true);
        rig.Tick(1);
        rig.Tick(1000);
        rig.Send(A, false);
        Assert.Equal(["C"], rig.Output.DownKeys);
    }

    [Fact]
    public void ToggleReleasesOnSecondPressAndEmergencyStop()
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.Toggle, D)]);
        rig.Tap(A);
        Assert.Equal(["CTRL"], rig.Output.DownKeys);
        Assert.Empty(rig.Output.UpKeys);
        rig.Tap(A);
        Assert.Equal(["CTRL"], rig.Output.UpKeys);
        rig.Tap(A);
        rig.Engine.EmergencyStop();
        Assert.Equal(["CTRL", "CTRL"], rig.Output.UpKeys);
    }

    [Fact]
    public void PendingTapCannotEscapeRehearsalOrDisconnection()
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.Double, B)]);
        rig.Engine.SetRehearsalMode(true);
        rig.Tap(A);
        rig.Engine.SetRehearsalMode(false);
        rig.Tick(300);
        rig.Tap(A);
        rig.Engine.DisconnectController(rig.Session);
        rig.Tick(300);
        Assert.Empty(rig.Output.Events);
    }

    [Theory]
    [InlineData(GestureKind.DualRole)]
    [InlineData(GestureKind.Momentary)]
    public void BankPartnerFreezesReleaseAcrossUnwind(GestureKind kind)
    {
        var rig = new Rig([new(Device, Bank, A, kind, "layer-2")]);
        rig.Send(A, true);
        rig.Send(B, true);
        rig.Send(A, false);
        Assert.Empty(rig.Output.UpKeys);
        rig.Send(B, false);
        rig.Tap(B);
        Assert.Equal(["F24", "B"], rig.Output.DownKeys);
        Assert.Equal(["F24", "B"], rig.Output.UpKeys);
    }

    [Fact]
    public void OneShotOnlyAffectsOnePress()
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.OneShot, "layer-2")]);
        rig.Tap(A);
        rig.Tap(B);
        rig.Tap(C);
        Assert.Equal(["F24", "C"], rig.Output.DownKeys);
    }

    [Theory]
    [InlineData(199, 1)]
    [InlineData(200, 0)]
    public void DualRoleSoloThreshold(int ms, int taps)
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.DualRole, "layer-2")]);
        rig.Send(A, true);
        rig.Clock.Timestamp += ms;
        rig.Send(A, false);
        Assert.Equal(taps, rig.Output.DownKeys.Count);
    }

    private static (Rig Left, Rig Right) Pair(GestureKind kind)
    {
        var clock = new FakeClock();
        var hub = new ChordHub();
        GestureRule[] rules = [new(Device, Bank, A, kind, C, "other", Bank, [B])];
        return (new Rig(rules, Device, clock, hub), new Rig(rules, "other", clock, hub));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConsumingPairWaitsForFinalReleaseInEitherOrder(bool leftFirst)
    {
        var (left, right) = Pair(GestureKind.Consuming);
        left.Send(A, true);
        left.Tick(59);
        right.Send(B, true);
        left.Tick(900);
        if (leftFirst) { left.Send(A, false); } else { right.Send(B, false); }
        Assert.Empty(left.Output.Events);
        if (leftFirst) { right.Send(B, false); } else { left.Send(A, false); }
        left.Tick(1);
        Assert.Equal(["C"], left.Output.DownKeys);
        Assert.Empty(right.Output.Events);
    }

    [Fact]
    public void AdditivePairKeepsSinglesAndResolvesInReverseOrder()
    {
        var (left, right) = Pair(GestureKind.Additive);
        right.Send(B, true);
        left.Send(A, true);
        right.Send(B, false);
        left.Send(A, false);
        Assert.Equal(["A", "C"], left.Output.DownKeys);
        Assert.Equal(["B"], right.Output.DownKeys);
    }

    [Fact]
    public void ChordAtDeadlineIsTwoSingles()
    {
        var (left, right) = Pair(GestureKind.Consuming);
        left.Send(A, true);
        right.Tick(60);
        right.Tap(B);
        left.Send(A, false);
        Assert.Equal(["A"], left.Output.DownKeys);
        Assert.Equal(["B"], right.Output.DownKeys);
    }

    [Fact]
    public void PartnerDisconnectCancelsPendingWinner()
    {
        var (left, right) = Pair(GestureKind.Consuming);
        left.Send(A, true);
        right.Send(B, true);
        left.Send(A, false);
        right.Engine.DisconnectController(right.Session);
        left.Tick(90);
        Assert.Empty(left.Output.Events);
        Assert.Empty(right.Output.Events);
    }

    [Theory]
    [InlineData(749, true)]
    [InlineData(750, false)]
    public void LeaderDeadlineDoesNotRestartBetweenTokens(int elapsed, bool match)
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.Leader, C, Tokens: [B, B])]);
        rig.Tap(A);
        rig.Tick(500);
        rig.Tap(B);
        rig.Clock.Timestamp = elapsed;
        rig.Tap(B);
        Assert.Equal([match ? "C" : "B"], rig.Output.DownKeys);
    }

    [Fact]
    public void LeaderMismatchPassesUnrelatedInputAndNeverReplaysPrefix()
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.Leader, C, Tokens: [B, B])]);
        rig.Tap(A);
        rig.Tap(B);
        rig.Tap(C);
        rig.Tap(B);
        Assert.Equal(["C", "B"], rig.Output.DownKeys);
    }

    [Fact]
    public void LeaderChoosesBranchAndIgnoresRepeatedMake()
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.Leader, A, Tokens: [B, C]),
            new(Device, Bank, A, GestureKind.Leader, C, Tokens: [B, B])]);
        rig.Tap(A);
        rig.Send(B, true);
        rig.Send(B, true);
        rig.Send(B, false);
        Assert.Empty(rig.Output.Events);
        rig.Tap(C);
        Assert.Equal(["A"], rig.Output.DownKeys);
    }

    [Fact]
    public void ConflictsAndOverlongSequencesAreRejected()
    {
        var leader = new GestureRule(Device, Bank, A, GestureKind.Leader, C, Tokens: [B]);
        Assert.Throws<InvalidDataException>(() => GestureRule.Validate([leader, leader with { Tokens = [B, C] }]));
        Assert.Throws<InvalidDataException>(() => GestureRule.Validate([leader with { Tokens = [A, B, C, D] }]));
        Assert.Throws<InvalidDataException>(() => GestureRule.Validate([
            new(Device, Bank, A, GestureKind.Long, C), new(Device, Bank, A, GestureKind.DualRole, "layer-2")]));
    }

    [Fact]
    public void ToggleCannotLatchATapOrCrossABankChange()
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.Toggle, B), new(Device, Bank, C, GestureKind.Toggle, D)]);
        Assert.Equal(MappingDisposition.SourceNeedsAttention, rig.Send(A, true).Disposition);
        rig.Send(A, false);
        Assert.Empty(rig.Output.Events);
        rig.Tap(C);
        Assert.False(rig.Engine.SetActiveLayer(rig.Session, "layer-2"));
        rig.Engine.SetRehearsalMode(true);
        Assert.Equal(["CTRL"], rig.Output.UpKeys);
        Assert.True(rig.Engine.SetActiveLayer(rig.Session, "layer-2"));
    }

    [Fact]
    public void TemporaryBankCancelsWithRehearsalAndNeverPersists()
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.OneShot, "layer-2")]);
        rig.Tap(A);
        Assert.NotNull(rig.Engine.GestureStatus);
        rig.Engine.SetRehearsalMode(true);
        rig.Engine.SetRehearsalMode(false);
        rig.Tap(B);
        Assert.Equal(["B"], rig.Output.DownKeys);
    }

    [Fact]
    public void ChordCannotUsePartnerInRehearsal()
    {
        var (left, right) = Pair(GestureKind.Consuming);
        right.Engine.SetRehearsalMode(true);
        left.Send(A, true);
        right.Tap(B);
        left.Send(A, false);
        Assert.Equal(["A"], left.Output.DownKeys);
        Assert.Empty(right.Output.Events);
    }

    [Fact]
    public void RepressDuringChordCancelsWithoutLateOutput()
    {
        var (left, right) = Pair(GestureKind.Consuming);
        left.Send(A, true);
        right.Send(B, true);
        left.Send(A, false);
        left.Tap(A);
        right.Send(B, false);
        left.Tick(1000);
        Assert.Empty(left.Output.Events);
        Assert.Empty(right.Output.Events);
    }

    [Fact]
    public void LeaderCannotSurviveEmergencyStop()
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.Leader, C, Tokens: [B])]);
        rig.Tap(A);
        rig.Engine.EmergencyStop();
        rig.Tap(B);
        Assert.DoesNotContain("C", rig.Output.DownKeys);
    }

    [Fact]
    public void HeldTargetSurvivesPulseAndReleasesOnlyAtPhysicalUp()
    {
        var rig = new Rig([new(Device, Bank, A, GestureKind.Tap, D)]);
        rig.Send(D, true);
        rig.Tap(A);
        Assert.Equal(["CTRL"], rig.Output.DownKeys);
        Assert.Empty(rig.Output.UpKeys);
        rig.Send(D, false);
        Assert.Equal(["CTRL"], rig.Output.UpKeys);
    }

    [Fact]
    public void ChordSingleStartsAtSixtyMillisecondsAndBalancesOnRelease()
    {
        var (left, _) = Pair(GestureKind.Consuming);
        left.Send(A, true);
        left.Tick(59);
        Assert.Empty(left.Output.Events);
        left.Tick(1);
        Assert.Equal(["A"], left.Output.DownKeys);
        left.Send(A, false);
        Assert.Equal(["A"], left.Output.UpKeys);
    }

    [Fact]
    public void SceneChangedDuringTapKeepsOriginalTargetUntilRelease()
    {
        var scene = Bank;
        var rig = new Rig([new(Device, Bank, A, GestureKind.Tap, B)], scene: _ => scene);
        rig.Send(A, true);
        scene = "layer-2";
        rig.Send(A, false);
        rig.Tap(A);
        Assert.Equal(new[] { "B", "F24" }, rig.Output.DownKeys);
        Assert.Equal(rig.Output.DownKeys, rig.Output.UpKeys);
    }

}
