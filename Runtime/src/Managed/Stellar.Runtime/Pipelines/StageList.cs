using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// The stages of a pipeline. They are only added, from any thread.
/// </summary>
internal sealed class StageList
{
    private readonly IPipeline _owner;
    private readonly Lock _gate = new();

    // Replaced, never changed: read without the lock
    private volatile Stage[] _all = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="StageList"/> class with the usual stages.
    /// </summary>
    /// <param name="owner">The pipeline.</param>
    public StageList(IPipeline owner)
    {
        _owner = owner;

        PreUpdate = Add<IUpdatable>(nameof(IUpdatable.PreUpdate), ProfilerCategory.Update);
        FixedUpdate = Add(nameof(IFixedUpdatable.FixedUpdate),
            new StageContract(typeof(IFixedUpdatable),
                typeof(IFixedUpdatable).GetMethod(nameof(IFixedUpdatable.FixedUpdate))!),
            ProfilerCategory.Update, isFixed: true);
        Update = Add<IUpdatable>(nameof(IUpdatable.Update), ProfilerCategory.Update);
        PostUpdate = Add<IUpdatable>(nameof(IUpdatable.PostUpdate), ProfilerCategory.Update);
        PreRender = Add<IRenderable>(nameof(IRenderable.PreRender), ProfilerCategory.Render);
        Render = Add<IRenderable>(nameof(IRenderable.Render), ProfilerCategory.Render);
        PostRender = Add<IRenderable>(nameof(IRenderable.PostRender), ProfilerCategory.Render);
    }

    /// <summary>Gets the stage of <see cref="IPipeline.PreUpdate"/>.</summary>
    public Stage PreUpdate { get; }

    /// <summary>Gets the stage of <see cref="IPipeline.FixedUpdate"/>.</summary>
    public Stage FixedUpdate { get; }

    /// <summary>Gets the stage of <see cref="IPipeline.Update"/>.</summary>
    public Stage Update { get; }

    /// <summary>Gets the stage of <see cref="IPipeline.PostUpdate"/>.</summary>
    public Stage PostUpdate { get; }

    /// <summary>Gets the stage of <see cref="IPipeline.PreRender"/>.</summary>
    public Stage PreRender { get; }

    /// <summary>Gets the stage of <see cref="IPipeline.Render"/>.</summary>
    public Stage Render { get; }

    /// <summary>Gets the stage of <see cref="IPipeline.PostRender"/>.</summary>
    public Stage PostRender { get; }

    /// <summary>
    /// Gets every stage. There is another array after a change.
    /// </summary>
    public Stage[] All => _all;

    // A usual one: the name of the method is the name of the stage
    private Stage Add<TParticipant>(string method, ProfilerCategory category)
        where TParticipant : class, IParticipant
    {
        return Add(method, StageContract.Find(typeof(TParticipant), method), category);
    }

    /// <summary>
    /// Adds a stage.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="contract">What it calls.</param>
    /// <param name="category">Where the profiler shows it.</param>
    /// <param name="isFixed">Whether it is the one of the fixed steps.</param>
    /// <exception cref="ArgumentException">Thrown if the name is taken.</exception>
    public Stage Add(string name, StageContract contract, ProfilerCategory category, bool isFixed = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        lock (_gate)
        {
            if (Array.Exists(_all, other => other.Label.Name == name))
            {
                throw new ArgumentException($"There is a stage {name} already", nameof(name));
            }

            var stage = new Stage(_owner, name, _all.Length, contract, category) { IsFixed = isFixed };
            _all = [.. _all, stage];
            return stage;
        }
    }

    /// <summary>
    /// Finds the stage somebody gave to the pipeline.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <exception cref="ArgumentException">Thrown for a stage of another pipeline.</exception>
    public Stage Own(IStage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return stage is Stage own && ReferenceEquals(own.Pipeline, _owner)
            ? own
            : throw new ArgumentException(
                $"{stage.Label.Name} is not a stage of {_owner.Label.Name}: each pipeline has its own", nameof(stage));
    }
}
