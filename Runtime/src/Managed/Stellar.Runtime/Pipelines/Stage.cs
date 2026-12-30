using Stellar.Kernel;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// A stage of a pipeline: what it calls, on whom, what it waits for and what starts after it.
/// </summary>
/// <param name="owner">The pipeline.</param>
/// <param name="name">The name.</param>
/// <param name="number">Its place in <see cref="StageList"/>.</param>
/// <param name="contract">What it calls.</param>
/// <param name="category">Where the profiler shows it.</param>
internal sealed class Stage(
    IPipeline owner, string name, int number, StageContract contract, ProfilerCategory category)
    : IStage
{
    /// <inheritdoc/>
    public Label Label { get; } = Label.New(name);

    /// <inheritdoc/>
    public IPipeline Pipeline { get; } = owner;

    /// <summary>
    /// Gets its place among the stages of the pipeline.
    /// </summary>
    public int Number { get; } = number;

    /// <summary>
    /// Gets what it calls.
    /// </summary>
    public StageContract Contract { get; } = contract;

    /// <summary>
    /// Gets whether it is the stage of the fixed steps: they have a pace and a context of their own
    /// (<see cref="FixedSteps"/>).
    /// </summary>
    public bool IsFixed { get; init; }

    /// <summary>
    /// Gets its span in the profiler: <c>Loop.Main.Update</c> is the stage <c>Update</c> of the pipeline <c>Main</c>, whose
    /// whole run is <c>Loop.Main</c>.
    /// </summary>
    public ProfilerMarker Marker { get; } = new($"Loop.{owner.Label.Name}.{name}", category);

    /// <summary>
    /// Gets what it waits for.
    /// </summary>
    public StageWaits Waits { get; } = new();

    /// <summary>
    /// Gets the jobs that start after it.
    /// </summary>
    public StageFollowers Followers { get; } = new();

    /// <summary>
    /// Gets or sets whom it calls, sorted. <see cref="Participants.Apply"/> gives another array after a change.
    /// </summary>
    public StageEntry[] Entries { get; set; } = [];

    /// <inheritdoc/>
    public Identifier UID => Label.UID;

    /// <inheritdoc/>
    public void WaitFor(IJob job)
    {
        Waits.WaitFor(job);
    }

    /// <inheritdoc/>
    public void WaitFor(Task task)
    {
        Waits.WaitFor(task);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return Label.Name;
    }
}
