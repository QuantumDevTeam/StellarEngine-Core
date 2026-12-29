using System.Collections.Concurrent;
using System.Reflection;

using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Pipelines;

/// <summary>
/// One object called in the pipeline: the object itself, and what has to be known to call it.
/// </summary>
/// <param name="quant">The object given to <c>IPipeline.Add</c>.</param>
/// <param name="clock">The clock it lives by.</param>
/// <param name="order">Its place among the others: lower is called earlier.</param>
/// <param name="sequence">Its number of arrival, for objects of the same order.</param>
/// <remarks>
/// The game adds an <see cref="IQuant"/>, it is wrapped in a participant. <see cref="Participants"/> keeps and
/// sorts them, <see cref="ClockReadings"/> gives them the time of the run, <see cref="StageCalls"/> calls them.
/// </remarks>
internal sealed class Participant(IQuant quant, IClock clock, int order, long sequence)
{
    /// <summary>
    /// For each type of object, which stages it has code for, indexed by <see cref="PipelineStage"/>. Worked out by
    /// reflection once per type, and shared by all stages.
    /// </summary>
    private static readonly ConcurrentDictionary<Type, bool[]> StagesOfTypes = new();

    /// <summary>
    /// Gets the object itself. Also, its identity: a participant to remove is found by it.
    /// </summary>
    public IQuant Quant { get; } = quant;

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
    /// Gets the object as the contract of <c>PreUpdate</c>, <c>Update</c> and <c>PostUpdate</c>, or <c>null</c> if it
    /// is not updatable. Cast once here, not at every call.
    /// </summary>
    public IUpdatable? Updatable { get; } = quant as IUpdatable;

    /// <summary>
    /// Gets the object as the contract of <c>FixedUpdate</c>, or <c>null</c>.
    /// </summary>
    public IFixedUpdatable? FixedUpdatable { get; } = quant as IFixedUpdatable;

    /// <summary>
    /// Gets the object as the contract of <c>PreRender</c>, <c>Render</c> and <c>PostRender</c>, or <c>null</c>.
    /// </summary>
    public IRenderable? Renderable { get; } = quant as IRenderable;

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
    /// Gets or sets what its clock shows in the current run. <see cref="ClockReadings.Follow(Participant)"/> sets it
    /// before the stages; <c>null</c> only until its first run.
    /// </summary>
    public ClockReading? Reading { get; set; }

    /// <summary>
    /// Tells whether an object can be called at all: it has at least one of the three contracts.
    /// </summary>
    /// <param name="quant">The object.</param>
    /// <returns><c>false</c>: <c>IPipeline.Add</c> refuses it.</returns>
    public static bool TakesPart(IQuant quant)
    {
        return quant is IUpdatable or IFixedUpdatable or IRenderable;
    }

    /// <summary>
    /// Tells whether the object has code of its own for a stage. The contracts have empty methods by default, and an
    /// empty one is not worth a call in every run.
    /// </summary>
    /// <param name="stage">The stage.</param>
    public bool TakesPartIn(PipelineStage stage)
    {
        return StagesOfTypes.GetOrAdd(Quant.GetType(), static type => StagesOf(type))[(int)stage];
    }

    /// <summary>
    /// Works out which stages a type has code for: the slow part behind <see cref="TakesPartIn"/>.
    /// </summary>
    /// <param name="type">The type of object.</param>
    /// <returns>A flag for each <see cref="PipelineStage"/>.</returns>
    private static bool[] StagesOf(Type type)
    {
        bool[] stages = new bool[Enum.GetValues<PipelineStage>().Length];
        if (typeof(IUpdatable).IsAssignableFrom(type))
        {
            stages[(int)PipelineStage.PreUpdate] = HasCode(type, typeof(IUpdatable), nameof(IUpdatable.PreUpdate));
            stages[(int)PipelineStage.Update] = HasCode(type, typeof(IUpdatable), nameof(IUpdatable.Update));
            stages[(int)PipelineStage.PostUpdate] = HasCode(type, typeof(IUpdatable), nameof(IUpdatable.PostUpdate));
        }

        if (typeof(IFixedUpdatable).IsAssignableFrom(type))
        {
            stages[(int)PipelineStage.FixedUpdate] =
                HasCode(type, typeof(IFixedUpdatable), nameof(IFixedUpdatable.FixedUpdate));
        }

        if (typeof(IRenderable).IsAssignableFrom(type))
        {
            stages[(int)PipelineStage.PreRender] = HasCode(type, typeof(IRenderable), nameof(IRenderable.PreRender));
            stages[(int)PipelineStage.Render] = HasCode(type, typeof(IRenderable), nameof(IRenderable.Render));
            stages[(int)PipelineStage.PostRender] = HasCode(type, typeof(IRenderable), nameof(IRenderable.PostRender));
        }

        return stages;
    }

    /// <summary>
    /// Tells whether a type implements a method of a contract, itself or through another interface, or is left with the
    /// empty default of the contract.
    /// </summary>
    /// <param name="type">The type of object.</param>
    /// <param name="contract">The contract, such as <see cref="IUpdatable"/>.</param>
    /// <param name="method">The name of the method.</param>
    /// <returns><c>true</c> also when it cannot be found out: a needless call is better than a missed one.</returns>
    private static bool HasCode(Type type, Type contract, string method)
    {
        try
        {
            InterfaceMapping map = type.GetInterfaceMap(contract);
            for (int i = 0; i < map.InterfaceMethods.Length; i++)
            {
                if (map.InterfaceMethods[i].Name == method)
                {
                    return map.TargetMethods[i] is not { } target || target.DeclaringType != contract;
                }
            }
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException
                                              or NotSupportedException)
        {
            // A type the map cannot be made for: called, as if it had code
        }

        return true;
    }
}
