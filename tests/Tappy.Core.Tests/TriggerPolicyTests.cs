using Tappy.Core.Abstractions;

namespace Tappy.Core.Tests;

// Executable specification for future opt-in gestures, independent of live dispatch.
public sealed class TriggerPolicyTests
{
    private enum Result { Pending, Tap, Double, Long, LayerOn, LayerOff, Chord, Leader, Cancel }

    private sealed class Gesture(IMonotonicClock clock, bool dual = false, bool doubles = false)
    {
        private long _start = clock.GetTimestamp();
        private bool _waiting;
        private bool _second;
        private bool _layer;
        private bool _finished;
        private int _matches;
        private decimal Elapsed => (clock.GetTimestamp() - _start) * 1000m / clock.TimestampFrequency;

        private Result Finish(Result result)
        {
            _finished = true;
            return result;
        }

        internal Result Cancel() => Finish(!_finished && _layer ? Result.LayerOff : Result.Cancel);

        internal Result Leader(bool matched) =>
            Finish(!_finished && matched && Elapsed < 750 ? Result.Leader : Result.Cancel);

        internal Result Advance(bool release = false, bool secondPress = false,
            bool partner = false, int largestMatches = 0)
        {
            if (_finished) { return Result.Cancel; }
            if (_waiting)
            {
                if (Elapsed >= 250) { return Finish(Result.Tap); }
                if (!secondPress) { return Result.Pending; }
                _waiting = false;
                _second = true;
                _start = clock.GetTimestamp();
            }
            if (_layer) { return release ? Finish(Result.LayerOff) : Result.Pending; }
            // Matching closes at 60 ms. Dispatch waits for final release.
            if (largestMatches > 0 && Elapsed < 60) { _matches = largestMatches; }
            if (_matches > 0)
            {
                if (!release) { return Result.Pending; }
                return Finish(_matches == 1 ? Result.Chord : Result.Cancel);
            }
            if (dual && (partner || Elapsed >= 200))
            {
                _layer = true;
                return Result.LayerOn;
            }
            if (Elapsed >= 500) { return Finish(Result.Long); }
            if (!release) { return Result.Pending; }
            if (_second) { return Finish(Result.Double); }
            if (!doubles) { return Finish(Result.Tap); }
            _waiting = true;
            _start = clock.GetTimestamp();
            return Result.Pending;
        }
    }

    [Theory]
    [InlineData(499, false)]
    [InlineData(500, true)]
    [InlineData(501, true)]
    public void LongPressUsesOriginalDeadline(int elapsed, bool longPress)
    {
        var clock = new FakeClock(100, 10_000);
        var gesture = new Gesture(clock);
        clock.Timestamp += elapsed * 10;
        Assert.Equal(longPress ? Result.Long : Result.Tap, gesture.Advance(release: true));
        Assert.Equal(Result.Cancel, gesture.Advance(release: true));
    }

    [Theory]
    [InlineData(249, true)]
    [InlineData(250, false)]
    public void SecondPressMustPrecedeExpiry(int gap, bool doubleTap)
    {
        var clock = new FakeClock();
        var gesture = new Gesture(clock, doubles: true);
        clock.Timestamp = 100;
        Assert.Equal(Result.Pending, gesture.Advance(release: true));
        clock.Timestamp += gap;
        Assert.Equal(doubleTap ? Result.Pending : Result.Tap, gesture.Advance(secondPress: true));
        Assert.Equal(doubleTap ? Result.Double : Result.Cancel, gesture.Advance(release: true));
    }

    [Fact]
    public void LongSecondHoldSuppressesBothTaps()
    {
        var clock = new FakeClock();
        var gesture = new Gesture(clock, doubles: true);
        gesture.Advance(release: true);
        clock.Timestamp = 100;
        gesture.Advance(secondPress: true);
        clock.Timestamp = 600;
        Assert.Equal(Result.Long, gesture.Advance());
        Assert.Equal(Result.Cancel, gesture.Advance(release: true));
    }

    [Fact]
    public void ChordBeatsDualRoleBeforeDeadlineAndTiesCancel()
    {
        var clock = new FakeClock();
        var chord = new Gesture(clock, dual: true);
        var tied = new Gesture(clock, dual: true);
        var late = new Gesture(clock, dual: true);
        clock.Timestamp = 59;
        Assert.Equal(Result.Pending, chord.Advance(partner: true, largestMatches: 1));
        Assert.Equal(Result.Pending, tied.Advance(partner: true, largestMatches: 2));
        clock.Timestamp = 60;
        Assert.Equal(Result.LayerOn, late.Advance(partner: true, largestMatches: 1));
        Assert.Equal(Result.LayerOff, late.Advance(release: true));
        clock.Timestamp = 600;
        Assert.Equal(Result.Chord, chord.Advance(release: true));
        Assert.Equal(Result.Cancel, tied.Advance(release: true));
    }

    [Fact]
    public void DisconnectUnwindsLayerAndDropsPendingTapAtDeadline()
    {
        var clock = new FakeClock();
        var dual = new Gesture(clock, dual: true);
        var tap = new Gesture(clock, doubles: true);
        tap.Advance(release: true);
        clock.Timestamp = 199;
        Assert.Equal(Result.Pending, dual.Advance());
        clock.Timestamp++;
        Assert.Equal(Result.LayerOn, dual.Advance());
        Assert.Equal(Result.LayerOff, dual.Cancel());
        clock.Timestamp = 250;
        Assert.Equal(Result.Cancel, tap.Cancel());
        Assert.Equal(Result.Cancel, tap.Advance());
    }

    [Theory]
    [InlineData(749, true, true)]
    [InlineData(750, true, false)]
    [InlineData(100, false, false)]
    public void LeaderHasOneDeadlineAndNoReplay(int gap, bool matched, bool accepted)
    {
        var clock = new FakeClock();
        var leader = new Gesture(clock);
        clock.Timestamp = gap;
        Assert.Equal(accepted ? Result.Leader : Result.Cancel, leader.Leader(matched));
        Assert.Equal(Result.Cancel, leader.Leader(true));
    }

    [Fact]
    public void DisconnectPreemptsChordAndLeaderWithoutReplayingSingles()
    {
        var clock = new FakeClock();
        var chord = new Gesture(clock);
        var leader = new Gesture(clock);
        clock.Timestamp = 30;
        Assert.Equal(Result.Pending, chord.Advance(largestMatches: 1));
        Assert.Equal(Result.Cancel, chord.Cancel());
        Assert.Equal(Result.Cancel, leader.Cancel());
        Assert.Equal(Result.Cancel, chord.Advance(release: true));
        Assert.Equal(Result.Cancel, leader.Leader(true));
    }

    [Fact]
    public void OrdinaryReleaseAndExpiredSingleDoNotWaitForAnotherPress()
    {
        var clock = new FakeClock();
        var single = new Gesture(clock, doubles: true);
        Assert.Equal(Result.Tap, new Gesture(clock).Advance(release: true));
        Assert.Equal(Result.Pending, single.Advance(release: true));
        clock.Timestamp = 249;
        Assert.Equal(Result.Pending, single.Advance());
        clock.Timestamp++;
        Assert.Equal(Result.Tap, single.Advance());
        Assert.Equal(Result.Cancel, single.Advance());
    }
}
