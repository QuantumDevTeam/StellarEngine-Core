using Stellar.Kernel;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Timing;

using ITimer = Stellar.Kernel.Timing.ITimer;

namespace Stellar.Runtime.Pipelines;

/// <summary>
/// A pipeline: who takes part in it, its timers and its settings. See <see cref="IPipeline"/>.
/// </summary>
/// <remarks>
/// What happens between <see cref="Begin"/> and <see cref="End"/> is the work of <see cref="PipelineRun"/>.
/// </remarks>
public sealed class Pipeline
    : IPipeline
{
    private readonly Participants _participants = new();
    private readonly PipelineTimers _timers;
    private readonly PipelineRun _run;

    private volatile bool _isPaused;
    private double _maxDeltaTime = 0.25;
    private int _maxFixedSteps = 8;

    /// <summary>
    /// Gets whether anybody takes part. Those added since the last run count too.
    /// </summary>
    internal bool HasParticipants => _participants.Any;

    /// <summary>
    /// Gets or sets where to find the job system whose deadlines are kept (<see cref="IJob.Deadline"/>); asked once a
    /// run. <c>null</c>: no job is waited for. The engine sets it for the pipeline of the main loop only.
    /// </summary>
    public Func<IJobSystem?>? JobSystem { get; set; }

    /// <inheritdoc/>
    public Label Label { get; }

    /// <inheritdoc/>
    public IClock Clock { get; }

    /// <inheritdoc/>
    public ulong Index => _run.Index;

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
    /// Initializes a new instance of the <see cref="Pipeline"/> class.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="clock">The clock of the participants added without one.</param>
    /// <param name="catcher">Catches what the participants throw.</param>
    /// <param name="control">The control of the engine.</param>
    public Pipeline(string name, IClock clock, Catcher catcher, EngineControl control)
    {
        ArgumentNullException.ThrowIfNull(clock);

        Label = Label.New(name);
        Clock = clock;

        var failures = new PipelineFailures(this, catcher, control);
        _timers = new PipelineTimers(failures);
        _run = new PipelineRun(this, _participants, _timers, failures, control);
    }

    /// <inheritdoc/>
    public Identifier UID => Label.UID;

    /// <inheritdoc/>
    public void Add(IQuant participant, IClock? clock = null, int order = 0)
    {
        ArgumentNullException.ThrowIfNull(participant);

        if (!Participant.TakesPart(participant))
        {
            throw new ArgumentException(
                $"{participant.GetType().FullName} takes part in no stage: it is not updatable, fixed updatable or renderable",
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
        _run.Begin(stop);
    }

    /// <inheritdoc/>
    public void Run(PipelineStage stage)
    {
        _run.Run(stage);
    }

    /// <inheritdoc/>
    public void End()
    {
        _run.End(Ended);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{Label.Name} (pipeline)";
    }
}
