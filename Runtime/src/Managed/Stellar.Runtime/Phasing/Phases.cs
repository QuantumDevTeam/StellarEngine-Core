using Stellar.Kernel;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Timing;

using ITimer = Stellar.Kernel.Timing.ITimer;

namespace Stellar.Runtime.Phasing;

/// <summary>
/// Phases and their participants: see <see cref="IPhases"/>.
/// </summary>
/// <remarks>
/// It holds the order of a run; each step is a class of its own: <see cref="PhaseClocks"/>, <see cref="PhaseTimers"/>,
/// <see cref="PhaseJobs"/>, <see cref="PhaseCalls"/>, <see cref="FixedSteps"/>. A failing participant does not take
/// down the others: the failure system decides whether the engine stops.
/// </remarks>
public sealed class Phases
    : IPhases
{
    private static readonly ProfilerMarker TimersMarker = new("Loop.Timers", ProfilerCategory.Loop);

    private readonly EngineControl _control;
    private readonly FrameMoments _moments = new();
    private readonly Participants _participants = new();
    private readonly PhaseClocks _clocks = new();
    private readonly PhaseFailures _failures;
    private readonly PhaseTimers _timers;
    private readonly PhaseJobs _jobs;
    private readonly PhaseCalls _calls;
    private readonly FixedSteps _fixedSteps;
    private readonly PhaseProfile _profile;

    // 1 between Begin and End
    private int _isOpen;

    // What the run between Begin and End goes by. Only its caller touches it
    private CancellationToken _stop;
    private bool _isSkipped;
    private double _delta;
    private IJobScheduler? _scheduler;
    private IProfilerSession? _profiler;
    private ProfilerScope _span;

    private ulong _index;
    private volatile bool _isPaused;
    private double _maxDeltaTime = 0.25;
    private int _maxFixedSteps = 8;

    // Whether somebody asked for the run to stop: its caller, or anyone for the whole engine
    internal bool IsStopRequested => _stop.IsCancellationRequested || _control.IsStopRequested;

    /// <summary>
    /// Gets whether anybody takes part. Those added since the last run count too.
    /// </summary>
    internal bool HasParticipants => _participants.Any;

    /// <summary>
    /// Gets or sets where to find the job system whose deadlines are kept (<see cref="IJob.Deadline"/>); asked once a
    /// run. <c>null</c>: no job is waited for. The engine sets it for the phases of the main loop only.
    /// </summary>
    public Func<IJobSystem?>? JobSystem { get; set; }

    /// <inheritdoc/>
    public Label Label { get; }

    /// <inheritdoc/>
    public IClock Clock { get; }

    /// <inheritdoc/>
    public ulong Index => Volatile.Read(ref _index);

    /// <inheritdoc/>
    public bool IsPaused
    {
        get => _isPaused;
        set => _isPaused = value;
    }

    /// <inheritdoc/>
    public double MaxDeltaTime
    {
        get => Volatile.Read(ref _maxDeltaTime);
        set
        {
            if (!(value >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            Volatile.Write(ref _maxDeltaTime, value);
        }
    }

    /// <inheritdoc/>
    public int MaxFixedSteps
    {
        get => Volatile.Read(ref _maxFixedSteps);
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            Volatile.Write(ref _maxFixedSteps, value);
        }
    }

    /// <inheritdoc/>
    public event Action? Ended;

    /// <summary>
    /// Initializes a new instance of the <see cref="Phases"/> class.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="clock">The clock of the participants added without one.</param>
    /// <param name="catcher">Catches what the participants throw.</param>
    /// <param name="control">The control of the engine.</param>
    public Phases(string name, IClock clock, Catcher catcher, EngineControl control)
    {
        ArgumentNullException.ThrowIfNull(clock);

        Label = Label.New(name);
        Clock = clock;
        _control = control;
        _failures = new PhaseFailures(this, catcher, control);
        _timers = new PhaseTimers(_failures);
        _jobs = new PhaseJobs(this, _failures);
        _calls = new PhaseCalls(this, _participants, _failures);
        _fixedSteps = new FixedSteps(this, _participants, _jobs, _calls);
        _profile = new PhaseProfile(name);
    }

    /// <inheritdoc/>
    public Identifier UID => Label.UID;

    // The clocks of the participants and of the timers; the others are forgotten
    private void ReadClocks()
    {
        _clocks.Begin(_moments, MaxDeltaTime);
        foreach (Participant participant in _participants.Items)
        {
            _clocks.Follow(participant);
        }

        _timers.Follow(_clocks);
        _clocks.End();
    }

    // The step of the run, not scaled by any clock. The source is asked first: this is when the run begins
    private double ReadStep()
    {
        _moments.Begin();
        ITimeSource source = Clock.Source;
        _moments.Of(source);

        double step = Index == 0 ? 0 : _moments.StepOf(source);
        double longest = MaxDeltaTime;
        return longest > 0 ? Math.Min(step, longest) : step;
    }

    private void CheckOpen()
    {
        if (Volatile.Read(ref _isOpen) == 0)
        {
            throw new InvalidOperationException($"The phases {Label.Name} have not begun: call {nameof(Begin)} first");
        }
    }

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
        if (!(delay >= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(delay));
        }

        var timer = new ClockTimer(clock ?? Clock, delay, period, callback);
        _timers.Add(timer);
        return timer;
    }

    /// <inheritdoc/>
    public void Begin(CancellationToken stop = default)
    {
        if (Interlocked.Exchange(ref _isOpen, 1) != 0)
        {
            throw new InvalidOperationException(
                $"The phases {Label.Name} have not ended: {nameof(End)} was not called, or two loops run them at once");
        }

        _stop = stop;
        _delta = ReadStep();

        // Read once a run: null while nobody records, and then nothing below costs more than a check
        _profiler = Profiler.Current;
        _span = _profile.Begin(_profiler, _index);
        _scheduler = JobSystem?.Invoke()?.Scheduler;

        _participants.Apply();
        ReadClocks();
        using (TimersMarker.Auto(_profiler))
        {
            _timers.Run(_clocks);
        }

        // After the timers: one of them may have paused the phases
        _isSkipped = IsPaused;
        if (_isSkipped)
        {
            _fixedSteps.Skip(_moments);
        }
    }

    /// <inheritdoc/>
    public void Run(FramePhase phase)
    {
        CheckOpen();
        if (_isSkipped || IsStopRequested)
        {
            return;
        }

        // The fixed steps have a pace of their own, and each waits for its jobs
        if (phase == FramePhase.FixedUpdate)
        {
            _fixedSteps.CatchUp(_moments, _scheduler, _profiler);
            return;
        }

        _jobs.WaitBefore(_scheduler, phase, _profiler);
        if (!IsStopRequested)
        {
            _calls.Run(phase, _index, _delta, _profiler);
        }
    }

    /// <inheritdoc/>
    public void End()
    {
        CheckOpen();
        if (!_isSkipped && Ended is { } ended)
        {
            _failures.Guard(ended, "the end of the phases");
        }

        _profile.Count(_profiler);
        _span.Dispose();
        _span = default;
        Volatile.Write(ref _index, _index + 1);
        Volatile.Write(ref _isOpen, 0);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{Label.Name} (phases)";
    }
}
