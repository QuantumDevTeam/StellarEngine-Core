using System.Runtime.CompilerServices;

using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Lifecycle;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// The run of a pipeline, from <see cref="Begin"/> to <see cref="End"/>: when it is, how long since the one before, and
/// what is still to be done in it.
/// </summary>
/// <remarks>
/// <para>One object for every run of a pipeline, so a run that waits for nothing allocates nothing. Only the caller of the pipeline touches it;
/// <see cref="Index"/> is for any thread.</para>
/// <para>It holds the order of the steps; each is a class of its own: <see cref="ClockReadings"/>,
/// <see cref="PipelineTimers"/>, <see cref="StageWaiter"/>, <see cref="StageCalls"/>, <see cref="FixedSteps"/>. A failing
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
    private readonly StageWaiter _waiter;
    private readonly StageCalls _calls;
    private readonly FixedSteps _fixedSteps;

    // 1 between Begin and End
    private int _isOpen;

    // Whether a stage waits, or makes its fixed steps: nothing else may be run meanwhile
    private bool _isBusy;

    private ulong _index;
    private CancellationToken _stop;
    private bool _isSkipped;
    private double _delta;
    private IJobSystem? _jobs;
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
    /// <param name="stages">Its stages.</param>
    /// <param name="next">What whatever stage comes next waits for.</param>
    /// <param name="timers">Its timers.</param>
    /// <param name="failures">Takes what they throw.</param>
    /// <param name="control">The control of the engine.</param>
    public PipelineRun(
        Pipeline owner, Participants participants,
        StageList stages, StageWaits next,
        PipelineTimers timers, PipelineFailures failures,
        EngineControl control)
    {
        _owner = owner;
        _control = control;
        _participants = participants;
        _timers = timers;
        _failures = failures;
        _profile = new PipelineProfile(owner.Label.Name);
        _waiter = new StageWaiter(owner.Label.Name, this, next, failures);
        _calls = new StageCalls(owner, failures);
        _fixedSteps = new FixedSteps(owner, this, stages.FixedUpdate, _waiter, _calls, failures);
    }

    // The clocks of the participants and of the timers; the others are forgotten
    private void ReadClocks(bool changed)
    {
        _clocks.Begin(_sources, _owner.MaxDeltaTime);
        if (changed)
        {
            _clocks.Regroup(_participants.Items);
        }

        _clocks.ReadFollowed();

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

        if (_isBusy)
        {
            throw new InvalidOperationException(
                $"A stage of the pipeline {_owner.Label.Name} has not ended: await what {nameof(Run)} returns");
        }
    }

    private void Call(Stage stage)
    {
        _calls.Run(stage, _index, _delta, _profiler);
        stage.Followers.Start(stage, _jobs, _failures);
    }

    // The slow way: there is something to wait for, or the stage has steps
    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
    private async ValueTask RunSlowly(Stage stage)
    {
        _isBusy = true;
        try
        {
            // The fixed steps have a pace of their own, and each waits by itself
            if (stage.IsFixed)
            {
                await _fixedSteps.CatchUp(_sources, _jobs, _profiler);
                return;
            }

            await _waiter.Before(stage, _jobs, _profiler);
            if (!IsStopRequested)
            {
                Call(stage);
            }
        }
        finally
        {
            _isBusy = false;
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
        _jobs = _owner.JobSystem?.Invoke();

        ReadClocks(_participants.Apply());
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
    /// <returns>A task that has completed already if there was nothing to wait for.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown if no run has begun, or another stage has not ended.
    /// </exception>
    public ValueTask Run(Stage stage)
    {
        CheckOpen();
        if (_isSkipped || IsStopRequested)
        {
            return default;
        }

        if (stage.IsFixed || _waiter.IsNeeded(stage))
        {
            return RunSlowly(stage);
        }

        Call(stage);
        return default;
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
