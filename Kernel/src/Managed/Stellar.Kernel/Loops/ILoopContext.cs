using System;
using System.Threading;
using System.Threading.Tasks;

using Stellar.Kernel.Quantization;
using Stellar.Kernel.Threading;

namespace Stellar.Kernel.Loops;

/// <summary>
/// What a loop gets for one run.
/// </summary>
public interface ILoopContext
    : IQuantumObject
{
    /// <summary>
    /// Gets the dispatcher of the thread of the loop; <c>null</c> for a loop without one
    /// (<see cref="LoopPlacement.Async"/>).
    /// </summary>
    IMainThreadDispatcher? Dispatcher { get; }

    /// <summary>
    /// Gets a token cancelled when the loop is asked to stop.
    /// </summary>
    CancellationToken StopToken { get; }

    /// <summary>
    /// Gets whether the loop was asked to stop.
    /// </summary>
    bool IsStopRequested { get; }

    /// <summary>
    /// Waits on the thread of the loop, running the work posted to it meanwhile. On the main thread the maintainer
    /// works meanwhile. With no time to wait it runs what is there and comes back.
    /// </summary>
    /// <param name="time">How long; <see cref="Timeout.InfiniteTimeSpan"/> until the loop is asked to stop.</param>
    /// <returns><c>false</c> once the loop was asked to stop.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown on another thread, or for a loop that has none: use <see cref="WaitAsync"/>.
    /// </exception>
    bool Wait(TimeSpan time);

    /// <summary>
    /// Waits without holding a thread.
    /// </summary>
    /// <param name="time">How long; <see cref="Timeout.InfiniteTimeSpan"/> until the loop is asked to stop.</param>
    /// <returns><c>false</c> once the loop was asked to stop.</returns>
    ValueTask<bool> WaitAsync(TimeSpan time);

    /// <summary>
    /// Runs a call that may fail. What a failure means is up to the failure system: the loop goes on, stops, or the
    /// engine does. Nothing gets out of here.
    /// </summary>
    /// <param name="action">The call.</param>
    /// <param name="operation">What it does, for the message of a failure.</param>
    /// <returns><c>true</c> if it succeeded.</returns>
    bool Guard(Action action, string operation);
}
