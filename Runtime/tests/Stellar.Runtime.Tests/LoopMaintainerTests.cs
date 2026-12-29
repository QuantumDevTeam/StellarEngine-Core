using System.Collections.Concurrent;
using System.Diagnostics;

using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Loops;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Loops;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Tests;

/// <summary>
/// The maintainer: where loops run, how they end, what their failures mean, and the work it calls.
/// </summary>
public sealed class LoopMaintainerTests : IDisposable
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(20);

    private readonly EngineControl _control = new();
    private readonly ConcurrentQueue<Failure> _failures = new();
    private readonly LoopMaintainer _maintainer;
    private readonly MainThreadDispatcher _dispatcher = new();
    private readonly Thread _main;
    private FailureReaction? _reaction;
    private TestWork? _works;

    public LoopMaintainerTests()
    {
        var catcher = new Catcher(failure =>
        {
            _failures.Enqueue(failure);
            return _reaction ?? FailureReactions.Default(failure.Level);
        });
        _maintainer = new LoopMaintainer(_dispatcher, catcher, _control);
        _main = new Thread(() =>
        {
            _dispatcher.Bind();
            _maintainer.Run();
        }) { IsBackground = true };
    }

    private void Stop()
    {
        _control.RequestStop(StopReason.Regular);
        _main.Join(Long).Should().BeTrue("the maintainer ends with the engine");
    }

    private void EndsByItself()
    {
        _main.Join(Long).Should().BeTrue("the engine has to stop");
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
    public async Task ALoop_RunsWhereItsMetaSays_AndEndsWhenAsked(LoopPlacement placement)
    {
        var thread = new TaskCompletionSource<Thread>();
        var loop = new TestLoop(async context =>
        {
            thread.SetResult(Thread.CurrentThread);
            await context.WaitAsync(Timeout.InfiniteTimeSpan);
        }, placement);
        _main.Start();
        _maintainer.Start(loop);

        Thread ran = await thread.Task.WaitAsync(Long);
        loop.Meta.State.Should().Be(LoopState.Running);
        _maintainer.Loops.Should().Equal(loop);
        ReferenceEquals(ran, _main).Should().Be(placement == LoopPlacement.MainThread);
        ran.IsThreadPoolThread.Should().Be(placement == LoopPlacement.Async);

        await _maintainer.StopAsync(loop).WaitAsync(Long);
        loop.Meta.State.Should().Be(LoopState.Stopped);
        _maintainer.Loops.Should().BeEmpty();
        _failures.Should().BeEmpty();
        _control.IsStopRequested.Should().BeFalse();
    }

    [Theory]
    [InlineData(LoopPlacement.Thread)]
    [InlineData(LoopPlacement.MainThread)]
    public async Task AnAwait_ComesBackToTheThreadOfTheLoop(LoopPlacement placement)
    {
        var same = new TaskCompletionSource<bool>();
        _main.Start();
        _maintainer.Start(new TestLoop(async context =>
        {
            int before = Environment.CurrentManagedThreadId;
            await Task.Run(() => { });
            await context.WaitAsync(TimeSpan.FromMilliseconds(5));
            same.SetResult(before == Environment.CurrentManagedThreadId && context.Dispatcher!.IsMainThread);
        }, placement));

        (await same.Task.WaitAsync(Long)).Should().BeTrue();
    }

    [Theory]
    [InlineData(LoopPlacement.Thread)]
    [InlineData(LoopPlacement.MainThread)]
    public async Task WhileALoopWaits_TheWorkPostedToItRuns(LoopPlacement placement)
    {
        var context = new TaskCompletionSource<ILoopContext>();
        _main.Start();
        _maintainer.Start(new TestLoop(running =>
        {
            context.SetResult(running);
            running.Wait(Timeout.InfiniteTimeSpan).Should().BeFalse();
            return default;
        }, placement));

        bool onItsThread = false;
        ILoopContext loop = await context.Task.WaitAsync(Long);
        await loop.Dispatcher!.InvokeAsync(() => onItsThread = loop.Dispatcher.IsMainThread).WaitAsync(Long);

        onItsThread.Should().BeTrue();
        Stop();
        _failures.Should().BeEmpty();
    }

    [Fact]
    public void WhileALoopOfTheMainThreadWaits_TheMaintainerWorks()
    {
        var work = new TestWork(_ => default);
        _maintainer.Main = new TestLoop(context =>
        {
            context.Wait(TimeSpan.Zero);
            _maintainer.Add(work);
            context.Wait(TimeSpan.Zero);
            return default;
        }, LoopPlacement.MainThread);
        _maintainer.Start(_maintainer.Main);
        _main.Start();

        EndsByItself();
        work.Calls.Should().Be(1);
    }

    [Fact]
    public async Task ALoopWithoutAThread_CannotHoldOne()
    {
        var thrown = new TaskCompletionSource<Exception?>();
        _main.Start();
        _maintainer.Start(new TestLoop(context =>
        {
            thrown.SetResult(Record.Exception(() => context.Wait(TimeSpan.Zero)));
            return default;
        }, LoopPlacement.Async));

        (await thrown.Task.WaitAsync(Long)).Should().BeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task ALoop_StartsAgain_InAnotherPlace()
    {
        var threads = new ConcurrentQueue<bool>();
        var loop = new TestLoop(_ =>
        {
            threads.Enqueue(ReferenceEquals(Thread.CurrentThread, _main));
            return default;
        });
        _main.Start();

        _maintainer.Start(loop);
        await _maintainer.StopAsync(loop).WaitAsync(Long);
        threads.Clear();
        loop.Meta.Placement = LoopPlacement.MainThread;

        var ran = new TestLoop(async context =>
        {
            _maintainer.Start(loop);
            while (threads.IsEmpty)
            {
                await context.WaitAsync(TimeSpan.FromMilliseconds(1));
            }
        }, name: "other");
        _maintainer.Main = ran;
        _maintainer.Start(ran);

        EndsByItself();
        threads.Should().Equal(true);
    }

    [Fact]
    public void TwoLoops_CannotRunUnderOneName()
    {
        _maintainer.Start(new TestLoop(async context => await context.WaitAsync(Timeout.InfiniteTimeSpan)));

        Action again = () => _maintainer.Start(new TestLoop(_ => default));

        again.Should().Throw<ArgumentException>().WithMessage("*test*runs already*");
        _main.Start();
    }

    [Fact]
    public void NoLoopStarts_WhenTheEngineStops()
    {
        _control.RequestStop(StopReason.Regular);

        Action start = () => _maintainer.Start(new TestLoop(_ => default));

        start.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void WhenTheMainLoopEnds_TheEngineStops_AndTheOthersWithIt()
    {
        var other = new TestLoop(async context => await context.WaitAsync(Timeout.InfiniteTimeSpan), name: "other");
        _maintainer.Main = new TestLoop(_ => default);
        _maintainer.Start(other);
        _main.Start();
        _maintainer.Start(_maintainer.Main);

        EndsByItself();
        _control.StopReason.Should().Be(StopReason.Regular);
        other.Meta.State.Should().Be(LoopState.Stopped);
    }

    [Theory]
    [InlineData(LoopPlacement.Thread)]
    [InlineData(LoopPlacement.MainThread)]
    [InlineData(LoopPlacement.Async)]
    public void WhatGetsOutOfALoop_StopsTheEngine(LoopPlacement placement)
    {
        var loop = new TestLoop(async context =>
        {
            await context.WaitAsync(TimeSpan.FromMilliseconds(1));
            throw new InvalidDataException("broken");
        }, placement);
        _maintainer.Start(loop);
        _main.Start();

        EndsByItself();
        _control.StopReason.Should().Be(StopReason.CriticalError);
        _control.StopException.Should().BeOfType<InvalidDataException>();
        loop.Meta.Failure!.Exception.Should().BeOfType<InvalidDataException>();
    }

    [Fact]
    public void ACancellationNobodyAskedFor_StopsTheEngineToo()
    {
        _maintainer.Start(new TestLoop(_ => throw new OperationCanceledException()));
        _main.Start();

        EndsByItself();
        _control.StopReason.Should().Be(StopReason.CriticalError);
    }

    [Fact]
    public async Task ACancellationByTheStop_IsAUsualEnd()
    {
        var loop = new TestLoop(async context => await Task.Delay(Timeout.Infinite, context.StopToken));
        _main.Start();
        _maintainer.Start(loop);

        await _maintainer.StopAsync(loop).WaitAsync(Long);

        _failures.Should().BeEmpty();
        _control.IsStopRequested.Should().BeFalse();
    }

    [Theory]
    [InlineData(FailureReaction.Log, false, false, false)]
    [InlineData(FailureReaction.StopExecution, false, true, false)]
    [InlineData(FailureReaction.StopExecution, true, true, true)]
    [InlineData(FailureReaction.StopEngine, false, true, true)]
    public async Task AGuardedFailure_DoesWhatTheReactionSays(
        FailureReaction reaction, bool isMain, bool stopsLoop, bool stopsEngine)
    {
        _reaction = reaction;
        var asked = new TaskCompletionSource<bool>();
        var loop = new TestLoop(async context =>
        {
            context.Guard(() => throw new InvalidDataException(), "a step").Should().BeFalse();
            asked.SetResult(context.IsStopRequested);
            await context.WaitAsync(Timeout.InfiniteTimeSpan);
        });
        _maintainer.Main = isMain ? loop : null;
        _maintainer.Start(loop);
        _main.Start();

        (await asked.Task.WaitAsync(Long)).Should().Be(stopsLoop);
        if (stopsEngine)
        {
            SpinWait.SpinUntil(() => _control.IsStopRequested, Long).Should().BeTrue();
        }

        _control.IsStopRequested.Should().Be(stopsEngine);
    }

    [Theory]
    [InlineData(LoopPlacement.Thread)]
    [InlineData(LoopPlacement.MainThread)]
    [InlineData(LoopPlacement.Async)]
    public void ALoopStartedBeforeTheEngineRuns_WaitsForIt(LoopPlacement placement)
    {
        bool isUp = false;
        bool wasUp = false;
        var loop = new TestLoop(_ =>
        {
            wasUp = Volatile.Read(ref isUp);
            return default;
        }, placement);
        _maintainer.Main = loop;

        _maintainer.Start(loop);
        Thread.Sleep(30);
        _dispatcher.HasWork.Should().BeFalse();
        loop.Meta.State.Should().Be(LoopState.Created);

        Volatile.Write(ref isUp, true);
        _main.Start();
        EndsByItself();
        wasUp.Should().BeTrue();
    }

    [Fact]
    public void ALoopStoppedBeforeTheEngineRuns_NeverRuns()
    {
        int ran = 0;
        var loop = new TestLoop(_ =>
        {
            ran++;
            return default;
        });
        _maintainer.Start(loop);

        _maintainer.StopAsync(loop).IsCompleted.Should().BeTrue();
        _main.Start();
        Stop();

        ran.Should().Be(0);
        loop.Meta.State.Should().Be(LoopState.Stopped);
    }

    [Fact]
    public void ALoopThatDoesNotEnd_DoesNotKeepTheEngine()
    {
        using var release = new ManualResetEventSlim();
        using var runs = new ManualResetEventSlim();
        _maintainer.StopTimeout = TimeSpan.FromMilliseconds(50);
        _maintainer.Start(new TestLoop(_ =>
        {
            runs.Set();
            release.Wait(Long);
            return default;
        }));
        _main.Start();
        runs.Wait(Long).Should().BeTrue();

        Stop();

        _failures.Should().ContainSingle().Which.Message.Should().Contain("test");
        release.Set();
    }

    [Fact]
    public void AStoppingLoop_MayStillNeedTheMainThread()
    {
        bool saved = false;
        using var runs = new ManualResetEventSlim();
        _maintainer.Start(new TestLoop(async context =>
        {
            runs.Set();
            await context.WaitAsync(Timeout.InfiniteTimeSpan);
            await _dispatcher.InvokeAsync(() => saved = true);
        }));
        _main.Start();
        runs.Wait(Long).Should().BeTrue();

        Stop();

        saved.Should().BeTrue();
        _failures.Should().BeEmpty();
    }

    [Fact]
    public async Task TwoLoops_MayStopEachOther()
    {
        TestLoop left = null!;
        TestLoop right = null!;
        using var meeting = new Barrier(2);
        left = new TestLoop(async _ =>
        {
            meeting.SignalAndWait(Long);
            await _maintainer.StopAsync(right);
        }, name: "l");
        right = new TestLoop(async context =>
        {
            meeting.SignalAndWait(Long);
            _ = _maintainer.StopAsync(left);
            await context.WaitAsync(Timeout.InfiniteTimeSpan);
        }, name: "r");
        _maintainer.Start(left);
        _maintainer.Start(right);

        await _maintainer.StopAsync(left).WaitAsync(Long);
        await _maintainer.StopAsync(right).WaitAsync(Long);
    }

    [Fact]
    public async Task Work_IsCalledWhenAdded_AndThenOnlyWhenWoken()
    {
        var work = new TestWork(_ => default);
        _main.Start();
        _maintainer.Add(work);
        await work.Called(1);

        await _dispatcher.InvokeAsync(() => { });
        await Task.Delay(50);
        work.Calls.Should().Be(1, "nobody woke it");

        _maintainer.Wake(work);
        await work.Called(2);

        _maintainer.Remove(work).Should().BeTrue();
        _maintainer.Wake(work);
        await _dispatcher.InvokeAsync(() => { });
        work.Calls.Should().Be(2);
    }

    [Theory]
    [InlineData(MaintainerIdle.Wait)]
    [InlineData(MaintainerIdle.Spin)]
    [InlineData(MaintainerIdle.Both)]
    public async Task Work_WokenForLater_IsNeverCalledEarly(MaintainerIdle idle)
    {
        _maintainer.Idle = idle;
        var delay = TimeSpan.FromMilliseconds(30);
        long asked = 0;
        long came = 0;
        var work = new TestWork(call =>
        {
            if (call == 1)
            {
                asked = Stopwatch.GetTimestamp();
                _maintainer.Wake(_works!, TimeSpan.FromSeconds(100));
                _maintainer.Wake(_works!, delay); // the earliest counts
            }
            else
            {
                came = Stopwatch.GetTimestamp();
            }

            return default;
        });
        _works = work;
        _main.Start();
        _maintainer.Add(work);

        await work.Called(2);
        Stopwatch.GetElapsedTime(asked, came).Should().BeGreaterThanOrEqualTo(delay - TimeSpan.FromMilliseconds(0.01));
    }

    [Fact]
    public async Task WorkThatWaits_HoldsNobody_AndIsNotCalledTwiceAtOnce()
    {
        var file = new TaskCompletionSource();
        int? returnedTo = null;
        var work = new TestWork(async call =>
        {
            if (call == 1)
            {
                await file.Task;
                returnedTo = Environment.CurrentManagedThreadId;
            }
        });
        _main.Start();
        _maintainer.Add(work);
        await work.Called(1);

        _maintainer.Wake(work);
        await _dispatcher.InvokeAsync(() => { });
        await _dispatcher.InvokeAsync(() => { });
        work.Calls.Should().Be(1, "the first call still waits for its file");

        file.SetResult();
        await work.Called(2);
        returnedTo.Should().Be(_main.ManagedThreadId);
    }

    [Theory]
    [InlineData(FailureReaction.Log, 2, false)]
    [InlineData(FailureReaction.StopExecution, 1, false)]
    [InlineData(FailureReaction.StopEngine, 1, true)]
    public async Task WorkThatFails_DoesWhatTheReactionSays(FailureReaction reaction, int calls, bool stopsEngine)
    {
        _reaction = reaction;
        var work = new TestWork(call => call == 1 ? throw new InvalidDataException() : default);
        _maintainer.Add(work);
        _main.Start();
        SpinWait.SpinUntil(() => !_failures.IsEmpty, Long).Should().BeTrue();

        if (stopsEngine)
        {
            EndsByItself();
        }
        else
        {
            await _dispatcher.InvokeAsync(() => { });
            _maintainer.Wake(work);
            await _dispatcher.InvokeAsync(() => { });
            await _dispatcher.InvokeAsync(() => { });
        }

        work.Calls.Should().Be(calls);
        _control.IsStopRequested.Should().Be(stopsEngine);
    }

    private sealed class TestLoop(
        Func<ILoopContext, ValueTask> run, LoopPlacement placement = LoopPlacement.Thread, string name = "test")
        : Loop<LoopMeta>(new LoopMeta(name, placement))
    {
        public override ValueTask Run(ILoopContext context)
        {
            return run(context);
        }
    }

    private sealed class TestWork(Func<int, ValueTask> maintain)
        : IMaintained
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public ValueTask Maintain()
        {
            return maintain(Interlocked.Increment(ref _calls));
        }

        public async Task Called(int times)
        {
            using var limit = new CancellationTokenSource(Long);
            while (Calls < times)
            {
                await Task.Delay(1, limit.Token);
            }
        }
    }
}
