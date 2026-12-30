using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Loops;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Threading;
using Stellar.Runtime.Threading.Precise;

namespace Stellar.Runtime.Loops;

/// <summary>
/// The maintainer of one engine: see <see cref="IMaintainer"/>. <see cref="Run"/> occupies the main thread until the
/// engine has stopped.
/// </summary>
public sealed class LoopMaintainer
    : IMaintainer
{
    private readonly Lock _gate = new();
    private readonly List<LoopContext> _loops = [];
    private readonly MaintainedWorks _works = new();
    private readonly MaintainerFailures _failures;
    private readonly EngineControl _control;

    // Whether Run was called: the loops started before wait for it. Guarded by _gate
    private bool _isRunning;

    // Kept, not made on every turn
    private readonly Action<Action> _runPosted;

    private ILoop? _main;
    private volatile IdleMode _idle = IdleMode.Both;
    private long _spinWindow = TimeSpan.FromMilliseconds(16).Ticks;
    private volatile WakeMode _wakeMode = WakeMode.Clock;
    private long _wakeAhead = TimeSpan.FromMilliseconds(0.5).Ticks;

    // When the first loop has to be woken, ready to be looked at
    private long _nextWake = Moment.Never;
    private int _hasWarnedOfTimer;
    private long _stopTimeout = TimeSpan.FromSeconds(10).Ticks;

    // When a stopping engine gives up waiting; never while it does not stop
    private long _stopDue = Moment.Never;

    /// <inheritdoc/>
    public ILoop? Main
    {
        get => Volatile.Read(ref _main);
        set => Volatile.Write(ref _main, value);
    }

    /// <inheritdoc/>
    public IdleMode Idle
    {
        get => _idle;
        set
        {
            if (value == IdleMode.Maintainer)
            {
                throw new ArgumentException("The maintainer cannot wake itself: choose another mode", nameof(value));
            }

            _idle = value;
            Dispatcher.Wake();
        }
    }

    /// <inheritdoc/>
    public TimeSpan SpinWindow
    {
        get => new(Volatile.Read(ref _spinWindow));
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            Volatile.Write(ref _spinWindow, value.Ticks);
            Dispatcher.Wake();
        }
    }

    /// <inheritdoc/>
    public WakeMode WakeMode
    {
        get => _wakeMode;
        set => _wakeMode = value;
    }

    /// <inheritdoc/>
    public TimeSpan WakeAhead
    {
        get => new(Volatile.Read(ref _wakeAhead));
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            Volatile.Write(ref _wakeAhead, value.Ticks);
        }
    }

    /// <inheritdoc/>
    public TimeSpan StopTimeout
    {
        get => new(Volatile.Read(ref _stopTimeout));
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            Volatile.Write(ref _stopTimeout, value.Ticks);
        }
    }

    /// <summary>
    /// Gets the dispatcher of the main thread.
    /// </summary>
    public MainThreadDispatcher Dispatcher { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="LoopMaintainer"/> class.
    /// </summary>
    /// <param name="dispatcher">The dispatcher of the main thread.</param>
    /// <param name="catcher">Reports what the loops and the maintained work throw.</param>
    /// <param name="control">The control of the engine.</param>
    public LoopMaintainer(MainThreadDispatcher dispatcher, Catcher catcher, EngineControl control)
    {
        Dispatcher = dispatcher;
        _control = control;
        _failures = new MaintainerFailures(catcher, control);
        _runPosted = action =>
        {
            _failures.RunPosted(action, this);
            WakeOnTime();
        };
    }

    /// <inheritdoc/>
    public IReadOnlyList<ILoop> Loops
    {
        get
        {
            lock (_gate)
            {
                return
                [
                    .. _loops
                        .Select(context => context.Loop)
                ];
            }
        }
    }

    /// <summary>
    /// Gets when the first of the loops that sleep has to be woken. May be too early, never too late.
    /// </summary>
    internal long NextWake => Volatile.Read(ref _nextWake);

    /// <summary>
    /// Gets or sets what makes the timers of <see cref="Stellar.Kernel.Loops.WakeMode.Timer"/>.
    /// </summary>
    internal Func<PreciseTimer?> TimerFactory { get; set; } = PreciseTimer.TryCreate;

    // What got out of the loop, or null
    private static async Task<Exception?> Call(LoopContext context)
    {
        try
        {
            if (!context.IsStopRequested)
            {
                await context.Loop.Run(context);
            }

            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private void End(LoopContext context, Exception? exception)
    {
        Failure? failure = null;
        if (exception is not null && !(exception is OperationCanceledException && context.IsStopRequested))
        {
            failure = _failures.ReportFatal(exception, $"the loop {context.Loop.Meta.Label.Name}", context.Loop);
        }

        // Together: whoever sees that it does not run any more sees its last state, and may start it again
        lock (_gate)
        {
            context.End(failure);
            _loops.Remove(context);
            WakeLoops(); // Nobody comes back for this one
        }

        if (ReferenceEquals(context.Loop, Main))
        {
            _control.RequestStop(StopReason.Regular);
        }

        Dispatcher.Wake();
    }

    private async Task RunHere(LoopContext context)
    {
        End(context, await Call(context));
    }

    private void RunOnThread(LoopContext context, MainThreadDispatcher dispatcher)
    {
        dispatcher.Bind();
        SynchronizationContext.SetSynchronizationContext(new MainThreadSynchronizationContext(dispatcher));

        // An await in the loop comes back through the dispatcher, the last one too: there is always something to wake it
        Task<Exception?> run = Call(context);
        while (!run.IsCompleted)
        {
            context.Drain();
            if (!run.IsCompleted)
            {
                context.BeIdle(Moment.Never);
            }
        }

        context.Drain();
        context.LeaveThread();
        End(context, run.Result);
        dispatcher.Dispose();
    }

    private async Task Maintain(MaintainedWorks.Entry entry)
    {
        try
        {
            await entry.Work.Maintain();
        }
        catch (Exception exception)
        {
            string operation = $"the maintenance of {entry.Work}";
            if (_failures.Report(exception, operation, entry.Work, _control.IsStopRequested) is not null)
            {
                _works.Remove(entry.Work);
            }
        }
        finally
        {
            _works.Done(entry);
        }
    }

    private void Launch(LoopContext context)
    {
        switch (context.Placement)
        {
            case LoopPlacement.Thread:
                new Thread(() => RunOnThread(context, (MainThreadDispatcher)context.Dispatcher!))
                {
                    Name = $"Stellar loop: {context.Loop.Meta.Label.Name}",
                    IsBackground = true
                }.Start();
                break;

            case LoopPlacement.MainThread:
                Dispatcher.Post(() => _ = RunHere(context));
                break;

            case LoopPlacement.Async:
                Task.Run(() => RunHere(context));
                break;
        }
    }

    private void LaunchWaiting()
    {
        LoopContext[] waiting;
        lock (_gate)
        {
            _isRunning = true;
            waiting = [.. _loops];
            foreach (LoopContext context in waiting)
            {
                context.Loop.Meta.Enter(LoopState.Running);
            }
        }

        foreach (LoopContext context in waiting)
        {
            Launch(context);
        }
    }

    // Called at once by whoever asks the engine to stop, on their thread
    private void AskEveryoneToStop()
    {
        LoopContext[] loops;
        lock (_gate)
        {
            Volatile.Write(ref _stopDue, Moment.In(StopTimeout));
            loops = [.. _loops];
        }

        foreach (LoopContext context in loops)
        {
            context.RequestStop();
        }

        Dispatcher.Wake();
    }

    private bool HasStopped()
    {
        long due = Volatile.Read(ref _stopDue);
        if (due == Moment.Never)
        {
            return false;
        }

        string[] running =
        [
            .. Loops
                .Select(loop => loop.Meta.Label.Name)
        ];
        if (running.Length == 0 && !_works.IsRunning)
        {
            return true;
        }

        if (Moment.Now < due)
        {
            return false;
        }

        _failures.Warn(running.Length > 0
            ? $"Loops that did not stop in {StopTimeout.TotalSeconds:0.###} s: {string.Join(", ", running)}"
            : $"Maintained work did not end in {StopTimeout.TotalSeconds:0.###} s");
        return true;
    }

    /// <summary>
    /// Stops the engine if the loop that has to stop because of a failure is the main one.
    /// </summary>
    internal void OnFailed(LoopContext context, Failure failure)
    {
        if (ReferenceEquals(context.Loop, Main))
        {
            _control.RequestStop(failure);
        }
    }

    private bool LowerNextWake(long due)
    {
        long next = NextWake;
        while (due < next)
        {
            long seen = Interlocked.CompareExchange(ref _nextWake, due, next);
            if (seen == next)
            {
                return true;
            }

            next = seen;
        }

        return false;
    }

    // Wakes the loops that are due, and finds the next one. Who asks meanwhile lowers _nextWake after it was cleared, or
    // is seen here
    private void WakeLoops()
    {
        lock (_gate)
        {
            Interlocked.Exchange(ref _nextWake, Moment.Never);

            long now = Moment.Now;
            long next = Moment.Never;
            foreach (LoopContext context in _loops)
            {
                context.WakeIfDue(now);
                next = Math.Min(next, context.WakeDue);
            }

            LowerNextWake(next);
        }
    }

    // Between two works. Costs one read when no loop waits, and a look at the clock when one does
    private void WakeOnTime()
    {
        long next = NextWake;
        if (next == Moment.Never || next - Moment.Now > Volatile.Read(ref _wakeAhead) * Moment.PerTick)
        {
            return;
        }

        while (Moment.Now < next)
        {
            Thread.SpinWait(8);
        }

        WakeLoops();
    }

    /// <summary>
    /// Asks to wake a loop, which has written down when (<see cref="LoopContext.WakeDue"/>).
    /// </summary>
    /// <param name="due">The moment.</param>
    internal void AskToWake(long due)
    {
        // Not the earliest: the maintainer comes back before that anyway
        if (LowerNextWake(due))
        {
            Dispatcher.Wake();
        }
    }

    /// <summary>
    /// Makes an exact timer for a loop; warns the first time there is none.
    /// </summary>
    internal PreciseTimer? CreateTimer()
    {
        PreciseTimer? timer = TimerFactory();
        if (timer is null && Interlocked.Exchange(ref _hasWarnedOfTimer, 1) == 0)
        {
            _failures.Warn("There is no exact timer on this system: WakeMode.Timer works as WakeMode.Clock");
        }

        return timer;
    }

    /// <summary>
    /// Does everything there is to do now: the posted work, then the maintained work that is due. Between them it wakes the
    /// loops on time.
    /// </summary>
    internal void Turn()
    {
        WakeOnTime();
        Dispatcher.Drain(_runPosted);

        long now = Moment.Now;
        while (_works.Take(now) is { } entry)
        {
            // A call that waits comes back to this thread through the dispatcher
            _ = Maintain(entry);
            WakeOnTime();
        }
    }

    /// <summary>
    /// Is idle until there is a reason to look again, or a moment comes.
    /// </summary>
    internal void BeIdle(long until)
    {
        long due = Math.Min(Math.Min(until, NextWake), Math.Min(_works.NextDue, Volatile.Read(ref _stopDue)));
        IdleWait.Until(Dispatcher, due, Idle == IdleMode.Spin ? IdleMode.Spin : IdleMode.Both, SpinWindow);
    }

    /// <inheritdoc/>
    public void Start(ILoop loop)
    {
        ArgumentNullException.ThrowIfNull(loop);

        LoopPlacement placement = loop.Meta.Placement;
        MainThreadDispatcher? dispatcher = placement switch
        {
            LoopPlacement.Thread => new MainThreadDispatcher(),
            LoopPlacement.MainThread => Dispatcher,
            _ => null
        };
        var context = new LoopContext(loop, this, dispatcher, _failures) { Placement = placement };

        bool isRunning;
        lock (_gate)
        {
            if (_control.IsStopRequested)
            {
                throw new InvalidOperationException($"The engine is stopping: {loop.Meta.Label.Name} is not started");
            }

            if (_loops.Exists(other =>
                    ReferenceEquals(other.Loop, loop) || other.Loop.Meta.Label.Name == loop.Meta.Label.Name))
            {
                throw new ArgumentException($"A loop named {loop.Meta.Label.Name} runs already", nameof(loop));
            }

            if (placement == LoopPlacement.MainThread
                && _loops.Find(other => other.Placement == LoopPlacement.MainThread) is { } first)
            {
                string name = first.Loop.Meta.Label.Name;
                throw new InvalidOperationException(
                    $"The loop {loop.Meta.Label.Name} cannot have the main thread: {name} runs there. Give it "
                    + $"{nameof(LoopPlacement)}.{nameof(LoopPlacement.Thread)} or {nameof(LoopPlacement.Async)}, or stop "
                    + $"{name} first");
            }

            _loops.Add(context);
            isRunning = _isRunning;
            if (isRunning)
            {
                loop.Meta.Enter(LoopState.Running);
            }
        }

        if (isRunning)
        {
            Launch(context);
        }
    }

    /// <inheritdoc/>
    public Task StopAsync(ILoop loop)
    {
        LoopContext? context;
        bool isWaiting;
        lock (_gate)
        {
            context = _loops.Find(other => ReferenceEquals(other.Loop, loop));
            isWaiting = context is not null && !_isRunning;
            if (isWaiting)
            {
                _loops.Remove(context!);
            }
        }

        if (isWaiting)
        {
            End(context!, null);
        }
        else
        {
            context?.RequestStop();
        }

        return context?.Ended ?? Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void Add(IMaintained work)
    {
        ArgumentNullException.ThrowIfNull(work);

        _works.Add(work);
        Dispatcher.Wake();
    }

    /// <inheritdoc/>
    public bool Remove(IMaintained work)
    {
        return _works.Remove(work);
    }

    /// <inheritdoc/>
    public void Wake(IMaintained work, TimeSpan delay = default)
    {
        _works.Wake(work, Moment.In(delay));
        Dispatcher.Wake();
    }

    /// <summary>
    /// Leads the engine on the calling thread, the main one, until it was asked to stop and its loops have ended.
    /// </summary>
    public void Run()
    {
        SynchronizationContext? previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new MainThreadSynchronizationContext(Dispatcher));

        try
        {
            LaunchWaiting();
            using CancellationTokenRegistration stop = _control.StopToken.Register(AskEveryoneToStop);

            while (true)
            {
                Turn();
                if (HasStopped())
                {
                    return;
                }

                BeIdle(Moment.Never);
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
