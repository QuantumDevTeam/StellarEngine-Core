using Stellar.Kernel;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;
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
    private readonly StageList _stages;
    private readonly StageWaits _next = new();
    private readonly Participants _participants;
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
    /// Gets or sets where to find the job system whose jobs the stages wait for; asked once a run. <c>null</c>: no job
    /// is waited for.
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
    public IReadOnlyList<IStage> Stages => _stages.All;

    /// <inheritdoc/>
    public IStageGate Next => _next;

    /// <inheritdoc/>
    public IStage PreUpdate => _stages.PreUpdate;

    /// <inheritdoc/>
    public IStage FixedUpdate => _stages.FixedUpdate;

    /// <inheritdoc/>
    public IStage Update => _stages.Update;

    /// <inheritdoc/>
    public IStage PostUpdate => _stages.PostUpdate;

    /// <inheritdoc/>
    public IStage PreRender => _stages.PreRender;

    /// <inheritdoc/>
    public IStage Render => _stages.Render;

    /// <inheritdoc/>
    public IStage PostRender => _stages.PostRender;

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
        _timers = new PipelineTimers(Label.Name, failures);
        _stages = new StageList(this);
        _participants = new Participants(_stages);
        _run = new PipelineRun(this, _participants, _stages, _next, _timers, failures, control);
    }

    /// <inheritdoc/>
    public Identifier UID => Label.UID;

    /// <inheritdoc/>
    public IStage Create<TParticipant>(string name, string? method = null)
        where TParticipant : class, IParticipant
    {
        return _stages.Add(name, StageContract.Find(typeof(TParticipant), method), ProfilerCategory.Update);
    }

    /// <inheritdoc/>
    public void Between(IStage after, IStageGate before, IJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(before);

        Stage first = _stages.Own(after);
        if (!ReferenceEquals(before, _next))
        {
            _stages.Own(before as IStage
                        ?? throw new ArgumentException($"Not a stage, nor {nameof(Next)} of {Label.Name}",
                            nameof(before)));
        }

        if (JobSystem?.Invoke() is null)
        {
            throw new InvalidOperationException("The engine has no job system: there is nobody to run the job");
        }

        first.Followers.Add(job, before);
    }

    /// <inheritdoc/>
    public void Add(IParticipant participant, IClock? clock = null, int order = 0)
    {
        ArgumentNullException.ThrowIfNull(participant);

        if (!Array.Exists(_stages.All, stage => stage.Contract.Fits(participant)))
        {
            throw new ArgumentException(
                $"{participant.GetType().FullName} takes part in no stage of {Label.Name}: {string.Join(", ", _stages.All.AsEnumerable())}",
                nameof(participant));
        }

        _participants.Add(participant, clock ?? Clock, order);
    }

    /// <inheritdoc/>
    public bool Remove(IParticipant participant)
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
    public ValueTask Run(IStage stage)
    {
        return _run.Run(_stages.Own(stage));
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
