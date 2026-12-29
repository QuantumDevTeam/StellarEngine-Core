using Stellar.Core.Timing;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Loops;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Loops;
using Stellar.Runtime.Threading;

using ITimer = Stellar.Kernel.Timing.ITimer;

namespace Stellar.Runtime.Tests;

/// <summary>
/// Timers as work of the maintainer. Most tests call it by hand, on a time they set.
/// </summary>
public sealed class MaintainedTimersTests : IDisposable
{
    private readonly EngineControl _control = new();
    private readonly ManualTimeSource _source = new();
    private readonly RecordingMaintainer _maintainer = new();
    private readonly TimingSystem _timing;
    private readonly MaintainedTimers _timers;
    private FailureReaction? _reaction;

    public MaintainedTimersTests()
    {
        _timing = new TimingSystem(_source, 0);
        _timers = new MaintainedTimers(_maintainer, NewCatcher(), _control, _source);
    }

    private Catcher NewCatcher()
    {
        return new Catcher(failure => _reaction ?? FailureReactions.Default(failure.Level));
    }

    // What the timers ask for after a call at a moment: null when they need nobody
    private TimeSpan? At(double now)
    {
        _source.Now = now;
        _maintainer.Asked = null;
        _timers.Maintain().IsCompletedSuccessfully.Should().BeTrue();
        return _maintainer.Asked;
    }

    public void Dispose()
    {
        _control.Dispose();
    }

    [Fact]
    public void ATimer_RunsOnce_AndIsNotLookedAtBefore()
    {
        int ran = 0;
        ITimer timer = _timers.Schedule(_timing.Engine, 2, () => ran++);
        _maintainer.Asked.Should().Be(TimeSpan.Zero, "the maintainer has to learn when it is due");

        At(0).Should().Be(TimeSpan.FromSeconds(2));
        At(1.5).Should().Be(TimeSpan.FromSeconds(0.5));
        ran.Should().Be(0);

        At(2).Should().BeNull();
        ran.Should().Be(1);
        timer.IsActive.Should().BeFalse();
    }

    [Fact]
    public void ARepeatingTimer_ThatMissedRuns_RunsOnce_AndStaysOnItsGrid()
    {
        int ran = 0;
        ITimer timer = _timers.Schedule(_timing.Engine, 1, () => ran++, 1);

        At(3.25).Should().Be(TimeSpan.FromSeconds(0.75));
        ran.Should().Be(1);
        At(4);
        ran.Should().Be(2);

        timer.Cancel();
        At(9).Should().BeNull();
        ran.Should().Be(2);
    }

    [Fact]
    public void TheRateOfTheClock_CountsInTheSleep_AndAStandingClockNeedsNobody()
    {
        IClock clock = _timing.CreateClock("slow", scale: 0.5);
        _timers.Schedule(clock, 1, () => { });
        At(0).Should().Be(TimeSpan.FromSeconds(2));

        clock.Pause();
        _maintainer.Asked.Should().Be(TimeSpan.Zero, "the clock told that it changed");
        At(100).Should().BeNull();

        _maintainer.Asked = null;
        clock.Resume();
        _maintainer.Asked.Should().Be(TimeSpan.Zero);
        At(100).Should().Be(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void AClockNobodyCanForesee_IsLookedAtOften()
    {
        IClock clock = _timing.CreateClock("frames", source: new ManualTimeSource());
        _timers.Schedule(clock, 5, () => { });

        At(0).Should().Be(TimeSpan.FromMilliseconds(10));
    }

    [Fact]
    public void ATimerOnARemovedClock_IsDropped_AndItsClockIsNotListenedTo()
    {
        IClock clock = _timing.CreateClock("gone");
        int ran = 0;
        _timers.Schedule(clock, 1, () => ran++);
        ITimer other = _timers.Schedule(_timing.Engine, 1, () => { });
        _timing.Remove(clock);
        other.Cancel();
        At(5).Should().BeNull();
        ran.Should().Be(0);

        _timing.Engine.Scale = 2;

        _maintainer.Asked.Should().BeNull("nobody follows the clock any more");
    }

    [Fact]
    public void ACallback_MayAddTimers_AndCancelOnesDueWithIt()
    {
        List<string> calls = [];
        ITimer second = null!;
        _timers.Schedule(_timing.Engine, 1, () =>
        {
            calls.Add("first");
            second.Cancel();
            _timers.Schedule(_timing.Engine, 0, () => calls.Add("added"));
        });
        second = _timers.Schedule(_timing.Engine, 1, () => calls.Add("second"));

        At(1).Should().Be(TimeSpan.Zero);
        calls.Should().Equal("first");
        At(1).Should().BeNull();
        calls.Should().Equal("first", "added");
    }

    [Theory]
    [InlineData(FailureReaction.Log, true, false)]
    [InlineData(FailureReaction.StopExecution, false, false)]
    [InlineData(FailureReaction.StopEngine, false, true)]
    public void AFailedTimer_DoesWhatTheReactionSays_AndTheOthersRun(
        FailureReaction reaction, bool goesOn, bool stopsEngine)
    {
        _reaction = reaction;
        int others = 0;
        ITimer broken = _timers.Schedule(_timing.Engine, 1, () => throw new InvalidDataException(), 1);
        _timers.Schedule(_timing.Engine, 1, () => others++);

        At(1);

        broken.IsActive.Should().Be(goesOn);
        others.Should().Be(1);
        _control.IsStopRequested.Should().Be(stopsEngine);
    }

    [Fact]
    public async Task UnderARealMaintainer_ATimerRunsOnTheMainThread_NotEarly()
    {
        using var dispatcher = new MainThreadDispatcher();
        using var control = new EngineControl();
        var timing = new TimingSystem();
        var maintainer = new LoopMaintainer(dispatcher, NewCatcher(), control);
        var timers = new MaintainedTimers(maintainer, NewCatcher(), control, timing.System.Source);
        maintainer.Add(timers);
        var main = new Thread(() =>
        {
            dispatcher.Bind();
            maintainer.Run();
        }) { IsBackground = true };
        main.Start();

        var ran = new TaskCompletionSource<(Thread, double)>();
        double asked = timing.Engine.Elapsed;
        timers.Schedule(timing.Engine, 0.05,
            () => ran.SetResult((Thread.CurrentThread, timing.Engine.Elapsed)));
        (Thread thread, double elapsed) = await ran.Task.WaitAsync(TimeSpan.FromSeconds(20));

        control.RequestStop(StopReason.Regular);
        main.Join(TimeSpan.FromSeconds(20)).Should().BeTrue();
        thread.Should().BeSameAs(main);
        (elapsed - asked).Should().BeGreaterThanOrEqualTo(0.05);
    }

    private sealed class ManualTimeSource : ITimeSource
    {
        public double Now { get; set; }
    }

    // Remembers only what it was asked for
    private sealed class RecordingMaintainer : IMaintainer
    {
        public ILoop? Main { get; set; }

        public MaintainerIdle Idle { get; set; }

        public TimeSpan SpinWindow { get; set; }

        public TimeSpan StopTimeout { get; set; }

        public TimeSpan? Asked { get; set; }

        public IReadOnlyList<ILoop> Loops => [];

        public void Start(ILoop loop)
        {
            throw new NotSupportedException();
        }

        public Task StopAsync(ILoop loop)
        {
            throw new NotSupportedException();
        }

        public void Add(IMaintained work)
        {
            throw new NotSupportedException();
        }

        public bool Remove(IMaintained work)
        {
            return false;
        }

        public void Wake(IMaintained work, TimeSpan delay = default)
        {
            Asked = Asked is { } asked && asked < delay ? asked : delay;
        }
    }
}
