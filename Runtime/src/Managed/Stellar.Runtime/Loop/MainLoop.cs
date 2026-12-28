using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Threading;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Threading;

using ITimer = Stellar.Kernel.Timing.ITimer;
using Timer = Stellar.Runtime.Timing.Timer;

namespace Stellar.Runtime.Loop;

/// <summary>
/// A main loop: runs frames on one thread until it, or its engine, is asked to stop.
/// </summary>
/// <remarks>
/// <para>A frame: the work posted to the thread (when the loop owns it), the participants added or removed since the
/// previous frame, the clocks read once, the timers that are due, the phases of <see cref="FramePhase"/>, then the
/// loops attached to this one. Then the wait for the next frame, if the frame rate is limited.</para>
/// <para>Each call of each participant is caught on its own (<see cref="CatchLevel.MainLoop"/>): a failing
/// participant does not take down the frame, the failure system decides whether the engine stops.</para>
/// <para>The loop holds the order of a frame; each step is a class of its own: <see cref="LoopPosted"/>,
/// <see cref="LoopClocks"/>, <see cref="LoopTimers"/>, <see cref="LoopJobs"/>, <see cref="LoopPhases"/>,
/// <see cref="FixedSteps"/>.</para>
/// </remarks>
public sealed class MainLoop
    : IMainLoop
{
    /// <summary>
    /// The span of the timers in the profiler.
    /// </summary>
    private static readonly ProfilerMarker TimersMarker = new("Loop.Timers", ProfilerCategory.Loop);

    /// <summary>
    /// The queue of work for the thread of the loop. An attached loop has the one of its host.
    /// </summary>
    private readonly MainThreadDispatcher _dispatcher;

    /// <summary>
    /// Stops the engine, and says when it stops.
    /// </summary>
    private readonly EngineControl _control;

    /// <summary>
    /// Where the moments of the frames come from.
    /// </summary>
    private readonly ITimeSource _source;

    /// <summary>
    /// Whom the loop calls.
    /// </summary>
    private readonly Participants _participants = new();

    /// <summary>
    /// What the clocks show in the current frame.
    /// </summary>
    private readonly LoopClocks _clocks = new();

    /// <summary>
    /// The timers of <see cref="Schedule"/>.
    /// </summary>
    private readonly LoopTimers _timers;

    /// <summary>
    /// Runs the posted work and waits for the next frame.
    /// </summary>
    private readonly LoopPosted _posted;

    /// <summary>
    /// Waits for the jobs a phase needs.
    /// </summary>
    private readonly LoopJobs _jobs;

    /// <summary>
    /// Calls the participants.
    /// </summary>
    private readonly LoopPhases _phases;

    /// <summary>
    /// Makes the fixed steps, at the pace of their clocks.
    /// </summary>
    private readonly FixedSteps _fixedSteps;

    /// <summary>
    /// Shows the frames to the profiler.
    /// </summary>
    private readonly LoopProfile _profile;

    /// <summary>
    /// Guards the changes of <see cref="_attached"/>.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    /// The loops that run inside the frames of this one. Replaced whole on a change, so a frame reads it without the
    /// lock.
    /// </summary>
    private MainLoop[] _attached = [];

    /// <summary>
    /// The <see cref="EngineState"/> of the loop, as a number: any thread reads it.
    /// </summary>
    private int _state = (int)EngineState.Created;

    /// <summary>
    /// Set by <see cref="Pause"/>: the frames go on, the phases do not run.
    /// </summary>
    private volatile bool _paused;

    /// <summary>
    /// Whether this loop alone was asked to stop. The primary one stops with the engine instead.
    /// </summary>
    private volatile bool _stopRequested;

    /// <summary>
    /// The number of the current frame. Only the thread of the loop changes it.
    /// </summary>
    private ulong _frameIndex;

    /// <summary>
    /// The moment of the previous frame; not a number before the first one, whose step is 0.
    /// </summary>
    private double _previousNow = double.NaN;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainLoop"/> class.
    /// </summary>
    /// <param name="options">How the loop runs.</param>
    /// <param name="clock">The clock of the loop.</param>
    /// <param name="source">Where the time comes from: the source of the time system of the clocks.</param>
    /// <param name="dispatcher">The dispatcher of the thread of the loop.</param>
    /// <param name="ownsDispatcher">Whether the loop runs the posted work (it does unless it is attached).</param>
    /// <param name="catcher">Catches what the participants throw.</param>
    /// <param name="control">The control of the engine: every loop stops with it.</param>
    /// <param name="isPrimary">Whether stopping this loop stops the engine.</param>
    public MainLoop(
        MainLoopOptions options, IClock clock, ITimeSource source, MainThreadDispatcher dispatcher,
        bool ownsDispatcher, Catcher catcher, EngineControl control, bool isPrimary = false)
    {
        Options = options;
        Clock = clock;
        _source = source;
        _dispatcher = dispatcher;
        _control = control;
        IsPrimary = isPrimary;

        var failures = new LoopFailures(this, catcher, control);
        _timers = new LoopTimers(failures);
        _posted = new LoopPosted(this, dispatcher, ownsDispatcher, source, catcher, control);
        _jobs = new LoopJobs(this, failures);
        _phases = new LoopPhases(this, _participants, failures);
        _fixedSteps = new FixedSteps(this, _participants, _jobs, _phases);
        _profile = new LoopProfile(options.Name);
    }

    /// <summary>
    /// Gets how the loop runs.
    /// </summary>
    public MainLoopOptions Options { get; private set; }

    /// <summary>
    /// Gets whether stopping this loop stops the engine.
    /// </summary>
    public bool IsPrimary { get; }

    /// <summary>
    /// Gets or sets the number of frames after which the loop stops; 0 for no limit.
    /// </summary>
    public ulong MaxFrames { get; set; }

    /// <summary>
    /// Gets or sets where the loop finds the job system whose deadlines it keeps (<see cref="IJob.Deadline"/>); asked
    /// once a frame. <c>null</c>: the loop waits for no job. The engine sets it for the primary loop only: a deadline
    /// means a phase of one loop.
    /// </summary>
    public Func<IJobSystem?>? JobSystem { get; set; }

    /// <inheritdoc/>
    public string Name => Options.Name;

    /// <inheritdoc/>
    public IClock Clock { get; }

    /// <inheritdoc/>
    public IMainThreadDispatcher Dispatcher => _dispatcher;

    /// <inheritdoc/>
    public EngineState State => (EngineState)Volatile.Read(ref _state);

    /// <inheritdoc/>
    public ulong FrameIndex => Interlocked.Read(ref _frameIndex);

    /// <summary>
    /// Gets whether the loop, or its engine, was asked to stop.
    /// </summary>
    public bool IsStopRequested => _stopRequested || _control.IsStopRequested;

    /// <inheritdoc/>
    public void Add(IQuant participant, IClock? clock = null, int order = 0)
    {
        ArgumentNullException.ThrowIfNull(participant);

        if (!Participant.TakesPart(participant))
        {
            throw new ArgumentException(
                $"{participant.GetType().FullName} takes part in no phase: it is not updatable, fixed updatable or renderable",
                nameof(participant));
        }

        _participants.Add(participant, clock ?? Clock, order);
    }

    /// <inheritdoc/>
    public bool Remove(IQuant participant)
    {
        return _participants.Remove(participant);
    }

    /// <inheritdoc/>
    public ITimer Schedule(double delay, Action callback, IClock? clock = null, double period = 0)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (delay < 0 || double.IsNaN(delay))
        {
            throw new ArgumentOutOfRangeException(nameof(delay));
        }

        IClock timerClock = clock ?? Clock;
        var timer = new Timer(timerClock, LoopClocks.Sample(timerClock, _source.Now) + delay, period, callback);

        _timers.Add(timer);
        return timer;
    }

    /// <inheritdoc/>
    public void Pause()
    {
        _paused = true;
    }

    /// <inheritdoc/>
    public void Resume()
    {
        _paused = false;
    }

    /// <inheritdoc/>
    public void RequestStop()
    {
        if (IsPrimary)
        {
            _control.RequestStop(StopReason.Regular);
            return;
        }

        _stopRequested = true;
        _dispatcher.Post(static () => { });
    }

    /// <summary>
    /// Runs frames until the loop or the engine is asked to stop.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown if called from another thread than the one of the loop.</exception>
    public void Run()
    {
        if (!_dispatcher.IsMainThread)
        {
            throw new InvalidOperationException($"The loop {Name} runs on the thread of its dispatcher");
        }

        double frameDuration = Options.TargetFrameRate > 0 ? 1 / Options.TargetFrameRate : 0;
        double nextFrame = _source.Now;

        while (!IsStopRequested)
        {
            RunFrame(_source.Now);

            if (MaxFrames > 0 && FrameIndex >= MaxFrames)
            {
                RequestStop();
                break;
            }

            if (frameDuration > 0)
            {
                nextFrame = _posted.WaitForFrame(nextFrame + frameDuration, frameDuration);
            }
        }

        SetState(EngineState.Stopped);
    }

    /// <summary>
    /// Reads every clock somebody follows, participants and timers, and forgets the others.
    /// </summary>
    /// <param name="now">The moment of the frame.</param>
    /// <param name="shrink">The part of the real step that counts: below 1 when the frame took longer than
    /// <c>MaxDeltaTime</c>.</param>
    private void ReadClocks(double now, double shrink)
    {
        _clocks.Begin(now, shrink);
        foreach (Participant participant in _participants.Items)
        {
            _clocks.Follow(participant);
        }

        _timers.Follow(_clocks);
        _clocks.End();
    }

    /// <summary>
    /// Runs the phases in order, each after the jobs it needs. A request to stop is looked at before every one. The
    /// fixed steps have a pace of their own: the frame only tells them what time it is.
    /// </summary>
    /// <param name="now">The moment of the frame.</param>
    /// <param name="unscaledDelta">The step of the frame, not scaled by any clock.</param>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    private void RunPhases(double now, double unscaledDelta, IProfilerSession? profiler)
    {
        // Read once: only this thread changes it, and Interlocked.Read is not free
        ulong frameIndex = _frameIndex;
        IJobScheduler? jobs = JobSystem?.Invoke()?.Scheduler;

        foreach (FramePhase phase in LoopPhases.All)
        {
            if (phase == FramePhase.FixedUpdate)
            {
                _fixedSteps.CatchUp(now, jobs, profiler);
                continue;
            }

            if (IsStopRequested)
            {
                return;
            }

            _jobs.WaitBefore(jobs, phase, profiler);

            if (IsStopRequested)
            {
                return;
            }

            _phases.Run(phase, frameIndex, unscaledDelta, profiler);
        }
    }

    /// <summary>
    /// Runs one frame.
    /// </summary>
    /// <param name="now">The moment of the frame, as the time source says it.</param>
    public void RunFrame(double now)
    {
        double realDelta = double.IsNaN(_previousNow)
            ? 0
            : Math.Max(0, now - _previousNow);
        double delta = Options.MaxDeltaTime > 0
            ? Math.Min(realDelta, Options.MaxDeltaTime)
            : realDelta;
        _previousNow = now;

        // Read once a frame: null while nobody records, and then nothing below costs more than a check
        IProfilerSession? profiler = Profiler.Current;
        using ProfilerScope frameScope = _profile.Begin(profiler, _frameIndex);

        _posted.Run(profiler);
        _participants.Apply();
        ReadClocks(now, realDelta > 0 ? delta / realDelta : 1);

        using (TimersMarker.Auto(profiler))
        {
            _timers.Run(_clocks);
        }

        SetState(_paused ? EngineState.Paused : EngineState.Running);
        if (!_paused)
        {
            RunPhases(now, delta, profiler);
        }
        else
        {
            _fixedSteps.Skip(now);
        }

        _profile.Count(profiler);

        lock (_gate)
        {
            foreach (MainLoop attached in Volatile.Read(ref _attached))
            {
                if (!attached.IsStopRequested)
                {
                    attached.RunFrame(now);
                }
            }
        }

        Interlocked.Increment(ref _frameIndex);
    }

    /// <summary>
    /// Attaches a loop: it runs a frame at the end of every frame of this one, on the same thread.
    /// </summary>
    /// <param name="loop">The loop to attach.</param>
    internal void Attach(MainLoop loop)
    {
        lock (_gate)
        {
            _attached = [.. _attached, loop];
        }
    }

    /// <summary>
    /// Detaches a loop; nothing happens if it is not attached here.
    /// </summary>
    /// <param name="loop">The loop to detach.</param>
    internal void Detach(MainLoop loop)
    {
        lock (_gate)
        {
            _attached = [.. _attached.Where(attached => !ReferenceEquals(attached, loop))];
        }
    }

    /// <summary>
    /// Says that the loop has stopped: for one that never ran, or ran inside another.
    /// </summary>
    internal void MarkStopped()
    {
        SetState(EngineState.Stopped);
    }

    /// <summary>
    /// Changes how the loop runs, before it runs: the name stays.
    /// </summary>
    /// <param name="options">How.</param>
    internal void Configure(MainLoopOptions options)
    {
        Options = options with { Name = Options.Name };
    }

    /// <summary>
    /// Changes <see cref="State"/>.
    /// </summary>
    /// <param name="state">The new state.</param>
    private void SetState(EngineState state)
    {
        Volatile.Write(ref _state, (int)state);
    }
}
