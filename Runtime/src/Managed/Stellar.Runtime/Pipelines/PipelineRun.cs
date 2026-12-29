using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Lifecycle;

namespace Stellar.Runtime.Pipelines;

/// <summary>
/// The run of a pipeline, from <see cref="Begin"/> to <see cref="End"/>: when it is, how long since the one before, and
/// what is still to be done in it.
/// </summary>
/// <remarks>
/// <para>One object for every run of a pipeline, so a run allocates nothing. Only the caller of the pipeline touches it;
/// <see cref="Index"/> is for any thread.</para>
/// <para>It holds the order of the steps; each is a class of its own: <see cref="ClockReadings"/>,
/// <see cref="PipelineTimers"/>, <see cref="StageJobs"/>, <see cref="StageCalls"/>, <see cref="FixedSteps"/>. A failing
/// participant does not take down the others: the failure system decides whether the engine stops.</para>
/// </remarks>
internal sealed class PipelineRun
{
    private readonly Pipeline _owner;
    private readonly EngineControl _control;
    private readonly Participants _participants;
    private readonly PipelineTimers _timers;
    private readonly PipelineFailures _failures;
    private readonly PipelineProfile _profile;

    private readonly SourceReadings _sources = new();
    private readonly ClockReadings _clocks = new();
    private readonly StageJobs _jobs;
    private readonly StageCalls _calls;
    private readonly FixedSteps _fixedSteps;

    // 1 between Begin and End
    private int _isOpen;

    private ulong _index;
    private CancellationToken _stop;
    private bool _isSkipped;
    private double _delta;
    private IJobScheduler? _scheduler;
    private IProfilerSession? _profiler;
    private ProfilerScope _span;

    /// <summary>
    /// Gets the number of the run; between two runs, how many there were.
    /// </summary>
    public ulong Index => Volatile.Read(ref _index);

    /// <summary>
    /// Gets whether somebody asked for the run to stop: its caller, or anyone for the whole engine.
    /// </summary>
    public bool IsStopRequested => _stop.IsCancellationRequested || _control.IsStopRequested;

    /// <summary>
    /// Initializes a new instance of the <see cref="PipelineRun"/> class.
    /// </summary>
    /// <param name="owner">The pipeline.</param>
    /// <param name="participants">Whom it calls.</param>
    /// <param name="timers">Its timers.</param>
    /// <param name="failures">Takes what they throw.</param>
    /// <param name="control">The control of the engine.</param>
    public PipelineRun(
        Pipeline owner, Participants participants,
        PipelineTimers timers, PipelineFailures failures,
        EngineControl control)
    {
        _owner = owner;
        _control = control;
        _participants = participants;
        _timers = timers;
        _failures = failures;
        _profile = new PipelineProfile(owner.Label.Name);
        _jobs = new StageJobs(this, failures);
        _calls = new StageCalls(owner, participants, failures);
        _fixedSteps = new FixedSteps(owner, this, participants, _jobs, _calls);
    }

    // The clocks of the participants and of the timers; the others are forgotten
    private void ReadClocks()
    {
        _clocks.Begin(_sources, _owner.MaxDeltaTime);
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
        _sources.Begin();
        ITimeSource source = _owner.Clock.Source;
        _sources.Of(source);

        double step = Index == 0 ? 0 : _sources.StepOf(source);
        double longest = _owner.MaxDeltaTime;
        return longest > 0 ? Math.Min(step, longest) : step;
    }

    private void CheckOpen()
    {
        if (Volatile.Read(ref _isOpen) == 0)
        {
            throw new InvalidOperationException(
                $"The pipeline {_owner.Label.Name} has not begun: call {nameof(Begin)} first");
        }
    }

    /// <summary>
    /// Begins a run: see <see cref="IPipeline.Begin"/>.
    /// </summary>
    /// <param name="stop">Cancelled when the caller is asked to stop.</param>
    /// <exception cref="InvalidOperationException">Thrown if the previous run has not ended.</exception>
    public void Begin(CancellationToken stop)
    {
        if (Interlocked.Exchange(ref _isOpen, 1) != 0)
        {
            throw new InvalidOperationException(
                $"The pipeline {_owner.Label.Name} has not ended: {nameof(End)} was not called, or two loops run it at once");
        }

        _stop = stop;
        _delta = ReadStep();

        // Read once a run: null while nobody records, and then nothing below costs more than a check
        _profiler = Profiler.Current;
        _span = _profile.Begin(_profiler, _index);
        _scheduler = _owner.JobSystem?.Invoke()?.Scheduler;

        _participants.Apply();
        ReadClocks();
        _timers.Run(_clocks, _profiler);

        // After the timers: one of them may have paused the pipeline
        _isSkipped = _owner.IsPaused;
        if (_isSkipped)
        {
            _fixedSteps.Skip(_sources);
        }
    }

    /// <summary>
    /// Runs a stage: see <see cref="IPipeline.Run"/>.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <exception cref="InvalidOperationException">Thrown if no run has begun.</exception>
    public void Run(PipelineStage stage)
    {
        CheckOpen();
        if (_isSkipped || IsStopRequested)
        {
            return;
        }

        // The fixed steps have a pace of their own, and each waits for its jobs
        if (stage == PipelineStage.FixedUpdate)
        {
            _fixedSteps.CatchUp(_sources, _scheduler, _profiler);
            return;
        }

        _jobs.WaitBefore(_scheduler, stage, _profiler);
        if (!IsStopRequested)
        {
            _calls.Run(stage, _index, _delta, _profiler);
        }
    }

    /// <summary>
    /// Ends the run.
    /// </summary>
    /// <param name="ended">Whom to tell; nobody is told while the pipeline is paused.</param>
    /// <exception cref="InvalidOperationException">Thrown if no run has begun.</exception>
    public void End(Action? ended)
    {
        CheckOpen();
        if (!_isSkipped && ended is not null)
        {
            _failures.Guard(ended, "the end of the pipeline");
        }

        _profile.Count(_profiler);
        _span.Dispose();
        _span = default;
        Volatile.Write(ref _index, _index + 1);
        Volatile.Write(ref _isOpen, 0);
    }
}
