using System.Diagnostics;

using Stellar.Core.Timing;
using Stellar.Kernel.Configuration;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Loops;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Loops;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Tests;

/// <summary>
/// The loop that runs in frames: its pace, its end, and what runs between the frames.
/// </summary>
public sealed class FrameLoopTests : IDisposable
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(20);

    private readonly EngineControl _control = new();
    private readonly MainThreadDispatcher _dispatcher = new();
    private readonly LoopMaintainer _maintainer;
    private readonly Thread _main;

    public FrameLoopTests()
    {
        var catcher = new Catcher(failure => FailureReactions.Default(failure.Level));
        _maintainer = new LoopMaintainer(_dispatcher, catcher, _control);
        _main = new Thread(() =>
        {
            _dispatcher.Bind();
            _maintainer.Run();
        }) { IsBackground = true };
    }

    private void RunToTheEnd(FrameLoop<FrameLoopMeta> loop)
    {
        _maintainer.Main = loop;
        _maintainer.Start(loop);
        _main.Start();
        _main.Join(Long).Should().BeTrue("the loop has a limit of frames");
    }

    public void Dispose()
    {
        _control.RequestStop(StopReason.Regular);
        if (_main.ThreadState.HasFlag(System.Threading.ThreadState.Unstarted) || _main.Join(Long))
        {
            _dispatcher.Dispose();
            _control.Dispose();
        }
    }

    [Theory]
    [InlineData(LoopPlacement.Thread)]
    [InlineData(LoopPlacement.MainThread)]
    [InlineData(LoopPlacement.Async)]
    public void Frames_KeepTheirRate_WhereverTheLoopRuns(LoopPlacement placement)
    {
        List<ulong> frames = [];
        long first = 0;
        long last = 0;
        TestFrames loop = null!;
        loop = new TestFrames(async _ =>
        {
            last = Stopwatch.GetTimestamp();
            first = first == 0 ? last : first;
            frames.Add(loop.Meta.FrameIndex);
            await Task.Yield();
        }, placement) { Meta = { TargetFrameRate = 50, MaxFrames = 11 } };

        RunToTheEnd(loop);

        frames.Should().Equal(Enumerable.Range(0, 11).Select(index => (ulong)index));
        loop.Meta.FrameIndex.Should().Be(11);
        Stopwatch.GetElapsedTime(first, last).Should().BeGreaterThan(TimeSpan.FromMilliseconds(180));
        _control.StopReason.Should().Be(StopReason.Regular);
    }

    [Theory]
    [InlineData(LoopPlacement.Thread)]
    [InlineData(LoopPlacement.MainThread)]
    public void WithoutARate_ThePostedWorkStillRuns_BetweenTheFrames(LoopPlacement placement)
    {
        List<string> calls = [];
        var loop = new TestFrames(context =>
        {
            calls.Add("frame");
            context.Dispatcher!.Post(() => calls.Add("posted"));
            return default;
        }, placement) { Meta = { MaxFrames = 3 } };

        RunToTheEnd(loop);

        calls.Take(5).Should().Equal("frame", "posted", "frame", "posted", "frame");
    }

    [Fact]
    public async Task AnotherRate_CountsWhileTheLoopWaits()
    {
        var second = new TaskCompletionSource();
        TestFrames loop = null!;
        loop = new TestFrames(_ =>
        {
            if (loop.Meta.FrameIndex == 1)
            {
                second.TrySetResult();
            }

            return default;
        }) { Meta = { TargetFrameRate = 0.001 } };
        _main.Start();
        _maintainer.Start(loop);
        await Task.Delay(30);
        second.Task.IsCompleted.Should().BeFalse();

        loop.Meta.TargetFrameRate = 1000;

        await second.Task.WaitAsync(Long);
    }

    [Fact]
    public async Task WhileThePaceClockStands_NoFrameComes()
    {
        IClock clock = new TimingSystem().CreateClock("pace");
        int frames = 0;
        var loop = new TestFrames(_ =>
        {
            Interlocked.Increment(ref frames);
            return default;
        }) { Meta = { TargetFrameRate = 500, PaceClock = clock } };
        clock.Pause();
        _main.Start();
        _maintainer.Start(loop);

        await Task.Delay(60);
        Volatile.Read(ref frames).Should().Be(1, "only the first one does not wait");

        clock.Resume();
        SpinWait.SpinUntil(() => Volatile.Read(ref frames) > 3, Long).Should().BeTrue();
        await _maintainer.StopAsync(loop).WaitAsync(Long);
    }

    [Fact]
    public void ThePaceClock_CountsTheFrames_AtItsOwnRate()
    {
        IClock clock = new TimingSystem().CreateClock("pace", scale: 0.5);
        var loop = new TestFrames(_ => default)
            { Meta = { TargetFrameRate = 50, PaceClock = clock, MaxFrames = 4 } };

        var watch = Stopwatch.StartNew();
        RunToTheEnd(loop);

        // Three waits of 20 ms of the clock, 40 ms of the machine
        watch.Elapsed.TotalMilliseconds.Should().BeGreaterThan(100);
    }

    [Fact]
    public async Task ARemovedPaceClock_LeavesTheMachine()
    {
        var timing = new TimingSystem();
        IClock clock = timing.CreateClock("pace");
        clock.Pause();
        int frames = 0;
        var loop = new TestFrames(_ =>
        {
            Interlocked.Increment(ref frames);
            return default;
        }) { Meta = { TargetFrameRate = 500, PaceClock = clock } };
        _main.Start();
        _maintainer.Start(loop);
        await Task.Delay(30);

        timing.Remove(clock);

        SpinWait.SpinUntil(() => Volatile.Read(ref frames) > 3, Long).Should().BeTrue();
    }

    [Fact]
    public void TheSettingsOfTheApplication_AreTaken_AndTheRestStays()
    {
        var meta = new FrameLoopMeta("main") { TargetFrameRate = 30, MaxFrames = 7 };

        meta.Read(new RuntimeConfiguration
        {
            Settings = new Dictionary<string, string> { ["targetFrameRate"] = "120" }
        });

        meta.TargetFrameRate.Should().Be(120);
        meta.MaxFrames.Should().Be(7);
    }

    [Fact]
    public async Task ALateFrame_IsNotCaughtUp()
    {
        var meta = new FrameLoopMeta("late") { TargetFrameRate = 20 };
        var pace = new FramePace(meta);
        pace.Start();
        pace.Left().Should().BePositive();

        await Task.Delay(180);
        pace.Left().Should().Be(TimeSpan.Zero);
        pace.Next();

        pace.Left().Should().BePositive("the missed frames are dropped");
    }

    [Fact]
    public void ALoop_CountsItsFramesAgain_OnEveryRun()
    {
        var loop = new TestFrames(_ => default) { Meta = { MaxFrames = 2 } };
        _main.Start();

        for (int run = 0; run < 2; run++)
        {
            _maintainer.Start(loop);
            SpinWait.SpinUntil(() => loop.Meta.State == LoopState.Stopped, Long).Should().BeTrue();
            loop.Meta.FrameIndex.Should().Be(2);
            loop.Meta.Failure.Should().BeNull();
        }
    }

    [Fact]
    public void ARateThatIsNone_IsRefused()
    {
        var meta = new FrameLoopMeta("test");

        FluentActions.Invoking(() => meta.TargetFrameRate = -1).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => meta.TargetFrameRate = double.NaN).Should().Throw<ArgumentOutOfRangeException>();
    }

    private sealed class TestFrames(Func<ILoopContext, ValueTask> frame, LoopPlacement placement = LoopPlacement.Thread)
        : FrameLoop<FrameLoopMeta>(new FrameLoopMeta("frames", placement))
    {
        protected override ValueTask Frame(ILoopContext context)
        {
            return frame(context);
        }
    }
}
