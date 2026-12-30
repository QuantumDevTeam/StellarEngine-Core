using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;
using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// One object called in the pipeline: the object itself, and what has to be known to call it.
/// </summary>
/// <param name="quant">The object given to <c>IPipeline.Add</c>.</param>
/// <param name="clock">The clock it lives by.</param>
/// <param name="order">Its place among the others: lower is called earlier.</param>
/// <param name="sequence">Its number of arrival, for objects of the same order.</param>
/// <remarks>
/// The game adds an <see cref="IParticipant"/>, it is wrapped in a participant. <see cref="Participants"/> keeps and
/// sorts them, <see cref="ClockReadings"/> gives them the time of the run, <see cref="StageCalls"/> calls them.
/// </remarks>
internal sealed class Participant(IParticipant quant, IClock clock, int order, long sequence)
{
    /// <summary>
    /// Its calls, by <see cref="Stage.Number"/>; <c>null</c> where none was made yet. Made once: a change of the lists
    /// does not make them again.
    /// </summary>
    private StageCall?[] _calls = [];

    /// <summary>
    /// Gets the object itself. Also, its identity: a participant to remove is found by it.
    /// </summary>
    public IParticipant Quant { get; } = quant;

    /// <summary>
    /// Gets the clock it lives by: pause or slow it, and the object is paused or slowed.
    /// </summary>
    public IClock Clock { get; } = clock;

    /// <summary>
    /// Gets its place in every stage: lower is called earlier. Modules of the engine have -1000, the application 0.
    /// </summary>
    public int Order { get; } = order;

    /// <summary>
    /// Gets its number of arrival: of two objects with the same <see cref="Order"/> the one added first is called
    /// first.
    /// </summary>
    public long Sequence { get; } = sequence;

    /// <summary>
    /// Gets the object as the contract of <c>FixedUpdate</c>, or <c>null</c>. Cast once here, not at every step.
    /// </summary>
    public IFixedUpdatable? FixedUpdatable { get; } = quant as IFixedUpdatable;

    /// <summary>
    /// Gets the number the profiler knows its calls by. The name behind it is the full name of its type; it is
    /// registered when a profiler first asks, so nothing is spent without one.
    /// </summary>
    public int Marker => _marker != 0
        ? _marker
        : _marker = ProfilerMarkers.Register(Quant.GetType().FullName ?? Quant.GetType().Name,
            ProfilerCategory.Application);

    /// <summary>
    /// The value of <see cref="Marker"/>; 0 until it is registered.
    /// </summary>
    private int _marker;

    /// <summary>
    /// Gets or sets what its clock shows in the current run. <see cref="ClockReadings.Regroup"/> sets it
    /// before the stages; <c>null</c> only until its first run.
    /// </summary>
    public ClockReading? Reading { get; set; }

    /// <summary>
    /// Finds its call in a stage, or makes it. Not for two threads at once.
    /// </summary>
    /// <param name="stage">The stage, not the one of the fixed steps.</param>
    public StageCall CallIn(Stage stage)
    {
        if (_calls.Length <= stage.Number)
        {
            Array.Resize(ref _calls, stage.Number + 1);
        }

        return _calls[stage.Number] ??= stage.Contract.Bind(Quant);
    }

    /// <summary>
    /// Makes the calls in all the stages there are, on the thread that adds it: the next run does not have to.
    /// </summary>
    /// <param name="stages">The stages.</param>
    public void Prepare(Stage[] stages)
    {
        foreach (Stage stage in stages)
        {
            if (!stage.IsFixed && stage.Contract.HasCode(Quant))
            {
                CallIn(stage);
            }
        }
    }
}
