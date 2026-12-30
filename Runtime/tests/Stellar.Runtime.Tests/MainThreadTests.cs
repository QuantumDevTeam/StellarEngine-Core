using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Tests;

/// <summary>
/// The way to the main thread, and the control of the engine. Moved from the tests of the old main loop.
/// </summary>
public sealed class MainThreadTests
    : IDisposable
{
    private readonly MainThreadDispatcher _dispatcher = new();
    private readonly EngineControl _control = new();
    private readonly Catcher _catcher = new(FailureKind.Engine);

    public void Dispose()
    {
        _dispatcher.Dispose();
        _control.Dispose();
        _catcher.Dispose();
    }

    [Fact]
    public async Task Dispatcher_InvokeAsync_FromAnotherThread_RunsOnTheMainThread()
    {
        int mainThread = Environment.CurrentManagedThreadId;
        int ranOn = 0;

        var invoked = Task.Run(() => _dispatcher.InvokeAsync(() => ranOn = Environment.CurrentManagedThreadId));

        while (!invoked.IsCompleted)
        {
            _dispatcher.Drain(_catcher, CatchLevel.MainLoop);
            Thread.Sleep(1);
        }

        await invoked;
        ranOn.Should().Be(mainThread);
    }

    [Fact]
    public void Pump_BringsAwaitBackToTheMainThread()
    {
        int mainThread = Environment.CurrentManagedThreadId;

        int after = MainThreadPump.Run(_dispatcher, _catcher, CatchLevel.MainLoop, async () =>
        {
            await Task.Delay(10);
            await Task.Run(() => { });
            return Environment.CurrentManagedThreadId;
        });

        after.Should().Be(mainThread);
    }

    [Fact]
    public void Control_FirstStopWins()
    {
        _control.RequestStop(StopReason.ModuleUnloading);
        _control.RequestStop(StopReason.CriticalError);

        _control.StopReason.Should().Be(StopReason.ModuleUnloading);
        _control.StopToken.IsCancellationRequested.Should().BeTrue();
    }

    // The thread of the test is the main one: it runs what is posted until the task has ended
    private void RunUntil(Task task)
    {
        SynchronizationContext? previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new MainThreadSynchronizationContext(_dispatcher));
        try
        {
            var limit = System.Diagnostics.Stopwatch.StartNew();
            while (!task.IsCompleted && limit.Elapsed < TimeSpan.FromSeconds(20))
            {
                _dispatcher.WaitForWork(TimeSpan.FromMilliseconds(20));
                _dispatcher.Drain(action => action());
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        task.IsCompleted.Should().BeTrue();
    }

    [Fact]
    public void WorkThatWaits_EndsWithItsLastStep_OnTheMainThread()
    {
        var file = new TaskCompletionSource();
        int main = Environment.CurrentManagedThreadId;
        int before = 0;
        int after = 0;
        var work = Task.Run(() => _dispatcher.InvokeAsync(async () =>
        {
            before = Environment.CurrentManagedThreadId;
            _dispatcher.Post(() => file.SetResult()); // The thread is free meanwhile
            await file.Task;
            after = Environment.CurrentManagedThreadId;
        }));

        RunUntil(work);

        work.IsCompletedSuccessfully.Should().BeTrue();
        before.Should().Be(main);
        after.Should().Be(main, "the task is not over at the first await");
    }

    [Fact]
    public async Task Work_GivesItsResult_FromAnyThread()
    {
        var plain = Task.Run(() => _dispatcher.InvokeAsync(() => Environment.CurrentManagedThreadId));
        var waits = Task.Run(() => _dispatcher.InvokeAsync(async () =>
        {
            await Task.Yield();
            return "done";
        }));
        int main = Environment.CurrentManagedThreadId;

        RunUntil(Task.WhenAll(plain, waits));

        (await plain).Should().Be(main);
        (await waits).Should().Be("done");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WhatTheWorkThrows_GetsToWhoeverWaits(bool isHere)
    {
        Func<Task> fails = async () =>
        {
            await Task.Yield();
            throw new InvalidDataException("late");
        };
        Func<int> failsAtOnce = () => throw new InvalidDataException("at once");
        Func<Task> isCancelled = () => throw new OperationCanceledException();

        // On the main thread its context has to be there: RunUntil sets it for the posted work
        Task late = isHere ? _dispatcher.InvokeAsync(fails) : Task.Run(() => _dispatcher.InvokeAsync(fails));
        Task atOnce = isHere
            ? _dispatcher.InvokeAsync(failsAtOnce)
            : Task.Run(() => _dispatcher.InvokeAsync(failsAtOnce));
        Task cancelled = isHere
            ? _dispatcher.InvokeAsync(isCancelled)
            : Task.Run(() => _dispatcher.InvokeAsync(isCancelled));

        RunUntil(Task.WhenAll(late, atOnce, cancelled));

        (await Record.ExceptionAsync(() => late))
            .Should()
            .BeOfType<InvalidDataException>()
            .Which.Message.Should()
            .Be("late");
        (await Record.ExceptionAsync(() => atOnce)).Should().BeOfType<InvalidDataException>();
        cancelled.IsCanceled.Should().BeTrue();
    }
}
