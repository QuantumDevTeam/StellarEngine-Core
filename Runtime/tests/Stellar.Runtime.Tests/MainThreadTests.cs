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
}
