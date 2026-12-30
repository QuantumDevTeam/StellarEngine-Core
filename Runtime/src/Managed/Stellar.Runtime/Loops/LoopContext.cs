using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Loops;
using Stellar.Kernel.Threading;
using Stellar.Runtime.Threading;
using Stellar.Runtime.Threading.Precise;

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

    // When the maintainer has to wake the thread of the loop; never while it does not ask for that
    private long _wakeDue = Moment.Never;

    // Only the thread of the loop touches them
    private PreciseTimer? _timer;
    private bool _hasAskedForTimer;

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

    /// <summary>Gets when the maintainer has to wake the thread of the loop.</summary>
    public long WakeDue => Volatile.Read(ref _wakeDue);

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

    /// <summary>Wakes the thread of the loop if the moment it asked for has come.</summary>
    /// <param name="now">The moment now.</param>
    public void WakeIfDue(long now)
    {
        long due = WakeDue;

        // Not a plain write: the loop may have asked for another moment meanwhile
        if (due <= now && Interlocked.CompareExchange(ref _wakeDue, Moment.Never, due) == due)
        {
            dispatcher!.Wake();
        }
    }

    // The timer of the loop, made when it is needed for the first time; null where the system has none
    private PreciseTimer? FindTimer()
    {
        if (!_hasAskedForTimer)
        {
            _hasAskedForTimer = true;
            _timer = maintainer.CreateTimer();
        }

        return _timer;
    }

    /// <summary>Waits on the own thread of the loop, as its settings say. May come back early.</summary>
    /// <param name="until">The moment.</param>
    public void BeIdle(long until)
    {
        IdleMode idle = loop.Meta.Idle;
        if (idle != IdleMode.Maintainer || until == Moment.Never)
        {
            IdleWait.Until(dispatcher!, until, idle, loop.Meta.SpinWindow);
            return;
        }

        if (maintainer.WakeMode == WakeMode.Timer && FindTimer() is { } timer)
        {
            IdleWait.Until(dispatcher!, until, timer);
            return;
        }

        // Exchange, not a write: the maintainer has to see it before the loop looks at what the maintainer waits for
        Interlocked.Exchange(ref _wakeDue, until);
        maintainer.AskToWake(until);
        IdleWait.Until(dispatcher!, until, idle, TimeSpan.Zero);
        Volatile.Write(ref _wakeDue, Moment.Never);
    }

    /// <summary>Lets go of what the thread of the loop waited with. Called there, once the loop has ended.</summary>
    public void LeaveThread()
    {
        _timer?.Dispose();
        _timer = null;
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
                BeIdle(until);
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
