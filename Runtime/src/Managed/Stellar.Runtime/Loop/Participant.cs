using System.Collections.Concurrent;
using System.Reflection;

using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Loop;

/// <summary>
/// One object the loop calls every frame: the object itself, and what the loop has to know to call it.
/// </summary>
/// <param name="quant">The object given to <c>IMainLoop.Add</c>.</param>
/// <param name="clock">The clock it lives by.</param>
/// <param name="order">Its place among the others: lower is called earlier.</param>
/// <param name="sequence">Its number of arrival, for objects of the same order.</param>
/// <remarks>
/// The game adds an <see cref="IQuant"/>, the loop wraps it in a participant. <see cref="Participants"/> keeps and
/// sorts them, <see cref="LoopClocks"/> gives them the time of the frame, <see cref="LoopPhases"/> calls them.
/// </remarks>
internal sealed class Participant(IQuant quant, IClock clock, int order, long sequence)
{
    /// <summary>
    /// For each type of object, which phases it has code for, indexed by <see cref="FramePhase"/>. Worked out by
    /// reflection once per type, and shared by every loop.
    /// </summary>
    private static readonly ConcurrentDictionary<Type, bool[]> PhasesOfTypes = new();

    /// <summary>
    /// Gets the object itself. Also, its identity: the loop finds a participant to remove by it.
    /// </summary>
    public IQuant Quant { get; } = quant;

    /// <summary>
    /// Gets the clock it lives by: pause or slow it, and the object is paused or slowed.
    /// </summary>
    public IClock Clock { get; } = clock;

    /// <summary>
    /// Gets its place in every phase: lower is called earlier. Modules of the engine have -1000, the application 0.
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
    /// Gets or sets what its clock shows in the current frame. <see cref="LoopClocks.Follow(Participant)"/> sets it
    /// before the phases; <c>null</c> only until its first frame.
    /// </summary>
    public ClockFrame? Frame { get; set; }

    /// <summary>
    /// Tells whether the loop can call an object at all: it has at least one of the three contracts.
    /// </summary>
    /// <param name="quant">The object.</param>
    /// <returns><c>false</c>: <c>IMainLoop.Add</c> refuses it.</returns>
    public static bool TakesPart(IQuant quant)
    {
        return quant is IUpdatable or IFixedUpdatable or IRenderable;
    }

    /// <summary>
    /// Tells whether the object has code of its own for a phase. The contracts have empty methods by default, and an
    /// empty one is not worth a call every frame.
    /// </summary>
    /// <param name="phase">The phase.</param>
    public bool TakesPartIn(FramePhase phase)
    {
        return PhasesOfTypes.GetOrAdd(Quant.GetType(), static type => PhasesOf(type))[(int)phase];
    }

    /// <summary>
    /// Works out which phases a type has code for: the slow part behind <see cref="TakesPartIn"/>.
    /// </summary>
    /// <param name="type">The type of object.</param>
    /// <returns>A flag for each <see cref="FramePhase"/>.</returns>
    private static bool[] PhasesOf(Type type)
    {
        bool[] phases = new bool[Enum.GetValues<FramePhase>().Length];
        if (typeof(IUpdatable).IsAssignableFrom(type))
        {
            phases[(int)FramePhase.PreUpdate] = HasCode(type, typeof(IUpdatable), nameof(IUpdatable.PreUpdate));
            phases[(int)FramePhase.Update] = HasCode(type, typeof(IUpdatable), nameof(IUpdatable.Update));
            phases[(int)FramePhase.PostUpdate] = HasCode(type, typeof(IUpdatable), nameof(IUpdatable.PostUpdate));
        }

        if (typeof(IFixedUpdatable).IsAssignableFrom(type))
        {
            phases[(int)FramePhase.FixedUpdate] =
                HasCode(type, typeof(IFixedUpdatable), nameof(IFixedUpdatable.FixedUpdate));
        }

        if (typeof(IRenderable).IsAssignableFrom(type))
        {
            phases[(int)FramePhase.PreRender] = HasCode(type, typeof(IRenderable), nameof(IRenderable.PreRender));
            phases[(int)FramePhase.Render] = HasCode(type, typeof(IRenderable), nameof(IRenderable.Render));
            phases[(int)FramePhase.PostRender] = HasCode(type, typeof(IRenderable), nameof(IRenderable.PostRender));
        }

        return phases;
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
