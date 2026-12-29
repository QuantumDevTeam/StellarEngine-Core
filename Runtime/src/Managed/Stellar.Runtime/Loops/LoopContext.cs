using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Loops;
using Stellar.Kernel.Threading;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Loops;

/// <summary>
/// One run of a loop: what the loop gets, and what its maintainer knows about it.
/// </summary>
internal sealed class LoopContext(
    ILoop loop, LoopMaintainer maintainer, MainThreadDispatcher? dispatcher, MaintainerFailures failures)
    : ILoopContext
{
    // Kept, not made on every turn
    private readonly Action<Action> _runPosted = action => failures.RunPosted(action, loop);

    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly bool _isOnMainThread = ReferenceEquals(dispatcher, maintainer.Dispatcher);

    // Asked to stop, or ended already: there is nothing to ask any more. Guarded by _gate
    private bool _isLeaving;

    /// <summary>Gets the failure the loop was stopped by, if any.</summary>
    public Failure? Failure { get; private set; }

    /// <inheritdoc/>
    public IMainThreadDispatcher? Dispatcher => dispatcher;

    /// <inheritdoc/>
    public CancellationToken StopToken => _stop.Token;

    /// <inheritdoc/>
    public bool IsStopRequested => _stop.IsCancellationRequested;

    /// <summary>Gets where the loop was started.</summary>
    public required LoopPlacement Placement { get; init; }

    /// <summary>Gets the loop.</summary>
    public ILoop Loop => loop;

    /// <summary>Gets the task that completes when the loop has ended.</summary>
    public Task Ended => _ended.Task;

    /// <summary>Asks the loop to stop.</summary>
    public void RequestStop()
    {
        lock (_gate)
        {
            if (_isLeaving)
            {
                return;
            }

            _isLeaving = true;
            loop.Meta.Enter(LoopState.Stopping);
        }

        // What waits for the token goes on elsewhere: who asks a loop to stop never runs its code
        _ = _stop.CancelAsync();
        dispatcher?.Wake();
    }

    /// <summary>Says that the loop has ended.</summary>
    /// <param name="failure">The failure that got out of it, if any.</param>
    public void End(Failure? failure)
    {
        lock (_gate)
        {
            _isLeaving = true;
            loop.Meta.Enter(LoopState.Stopped, failure ?? Failure);
        }

        _ended.TrySetResult();
    }

    /// <summary>Runs the work posted to the thread of the loop.</summary>
    public void Drain()
    {
        dispatcher!.Drain(_runPosted);
    }

    /// <inheritdoc/>
    public bool Wait(TimeSpan time)
    {
        if (dispatcher is not { IsMainThread: true })
        {
            throw new InvalidOperationException(
                $"The loop {loop.Meta.Label.Name} waits on its own thread only; use {nameof(WaitAsync)} elsewhere");
        }

        long until = Moment.In(time);

        while (!IsStopRequested)
        {
            if (_isOnMainThread)
            {
                maintainer.Turn();
            }
            else
            {
                Drain();
            }

            if (IsStopRequested || Moment.Now >= until)
            {
                break;
            }

            if (_isOnMainThread)
            {
                maintainer.BeIdle(until);
            }
            else
            {
                IdleWait.Until(dispatcher, until, MaintainerIdle.Wait, TimeSpan.Zero);
            }
        }

        return !IsStopRequested;
    }

    /// <inheritdoc/>
    public async ValueTask<bool> WaitAsync(TimeSpan time)
    {
        try
        {
            await Task.Delay(time, _stop.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Asked to stop: the answer below says so
        }

        return !IsStopRequested;
    }

    /// <inheritdoc/>
    public bool Guard(Action action, string operation)
    {
        ArgumentNullException.ThrowIfNull(action);

        try
        {
            action();
            return true;
        }
        catch (Exception exception)
        {
            if (failures.Report(exception, $"{operation} in {loop.Meta.Label.Name}", loop, IsStopRequested) is
                { } failure)
            {
                Failure ??= failure;
                RequestStop();
                maintainer.OnFailed(this, failure);
            }

            return false;
        }
    }
}
