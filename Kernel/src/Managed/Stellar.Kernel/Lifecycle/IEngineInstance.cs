using Stellar.Kernel.Loops;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Services;
using Stellar.Kernel.Threading;
using Stellar.Kernel.Timing;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// One engine: its control, its time, its loops, its services.
/// </summary>
/// <remarks>
/// <para>An engine is an object, not the process: several can live side by side (an editor and the game it runs),
/// each started, paused, stopped and failing on its own. A module reaches the engine it runs in through
/// <see cref="EntryPoint.IRunContext.Engine"/>, never through something global.</para>
/// </remarks>
public interface IEngineInstance
    : IQuantumObject
{
    /// <summary>
    /// Gets the name of the engine, unique within the process.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the control of the engine: its state, and the way to stop it.
    /// </summary>
    IEngineControl Control { get; }

    /// <summary>
    /// Gets the clocks of the engine. They come with Stellar.Core, the first module to start.
    /// </summary>
    /// <exception cref="System.InvalidOperationException">Thrown before Stellar.Core has started.</exception>
    ITimingSystem Timing { get; }

    /// <summary>
    /// Gets the maintainer of the engine: it leads the main thread and runs the loops.
    /// </summary>
    IMaintainer Maintainer { get; }

    /// <summary>
    /// Gets the phases of the main loop. The entry points that take part in phases are here; they run only when a loop
    /// calls them. Any other loop has phases of its own: <see cref="CreatePhases"/>.
    /// </summary>
    /// <exception cref="System.InvalidOperationException">Thrown before Stellar.Core has started.</exception>
    IPhases MainPhases { get; }

    /// <summary>
    /// Gets the timers that run on the main thread, whether there is a loop or not. A timer that touches what the
    /// participants of the phases do belongs to <see cref="MainPhases"/>.
    /// </summary>
    /// <exception cref="System.InvalidOperationException">Thrown before Stellar.Core has started.</exception>
    ITimers Timers { get; }

    /// <summary>
    /// Gets the dispatcher of the main thread of the engine.
    /// </summary>
    IMainThreadDispatcher Dispatcher { get; }

    /// <summary>
    /// Gets the services of the engine, once the module that owns them has started.
    /// </summary>
    IServiceCatalog? Services { get; }

    /// <summary>
    /// Makes phases with participants of their own, for a loop that has its own. The one who asked keeps them.
    /// </summary>
    /// <param name="name">The name, for people.</param>
    /// <param name="clock">The clock of the participants added without one; the engine clock by default.</param>
    /// <returns>The phases.</returns>
    /// <remarks>They wait for no jobs: only <see cref="MainPhases"/> keep the deadlines.</remarks>
    /// <exception cref="System.InvalidOperationException">Thrown before Stellar.Core has started.</exception>
    IPhases CreatePhases(string name, IClock? clock = null);
}
