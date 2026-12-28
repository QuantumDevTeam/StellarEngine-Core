using System.Collections.Generic;

using Stellar.Kernel.Data.Catalog;
using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Timing;

/// <summary>
/// The clocks of one engine.
/// </summary>
/// <remarks>
/// Every engine instance has its own: two engines in one process (an editor and the game it runs) pause, scale and
/// step their time apart. Safe to use from any thread.
/// </remarks>
public interface ITimingSystem
    : IQuant
{
    /// <summary>
    /// The name of the system clock.
    /// </summary>
    const string SystemClockName = "System";

    /// <summary>
    /// The name of the engine clock.
    /// </summary>
    const string EngineClockName = "Engine";

    /// <summary>
    /// The name of the source every clock starts with: the machine.
    /// </summary>
    const string SystemSourceName = "System";

    /// <summary>
    /// Gets the time sources there are, by name, in any case. Modules and games add their own; a clock takes one with
    /// <see cref="IClock.Source"/>, and keeps it whatever happens here later.
    /// </summary>
    ICatalog<string, ITimeSource> Sources { get; }

    /// <summary>
    /// Gets the system clock, the root of every clock: never scaled, never paused.
    /// </summary>
    IClock System { get; }

    /// <summary>
    /// Gets the clock of the engine: the parent of the clocks of modules and games, and the clock of the main loop
    /// unless it is given another. Pausing it pauses the engine time, not the main loop.
    /// </summary>
    IClock Engine { get; }

    /// <summary>
    /// Gets every clock, the system and engine clocks included.
    /// </summary>
    IReadOnlyCollection<IClock> Clocks { get; }

    /// <summary>
    /// Gets or sets what a game does with the time of a clock; <c>null</c> while no module of the engine brings it. The
    /// module sets it when it starts, and takes it back when it stops.
    /// </summary>
    IClockEffects? Effects { get; set; }

    /// <summary>
    /// Creates a clock.
    /// </summary>
    /// <param name="name">The name, unique within this system.</param>
    /// <param name="parent">The parent; the engine clock by default.</param>
    /// <param name="scale">How fast it runs compared with its parent.</param>
    /// <param name="source">Where its seconds come from (<see cref="IClock.Source"/>); the source the parent has now by
    /// default.</param>
    /// <returns>The clock: at time 0, or at the time of the source that was given.</returns>
    /// <exception cref="System.ArgumentException">Thrown if the name is taken, or the parent belongs to another system
    /// or was removed.</exception>
    /// <exception cref="System.ArgumentOutOfRangeException">Thrown for a scale that makes no sense, or a source whose
    /// time is none (<see cref="IClock.Source"/>).</exception>
    IClock CreateClock(string name, IClock? parent = null, double scale = 1, ITimeSource? source = null);

    /// <summary>
    /// Finds a clock by name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The clock, or <c>null</c>.</returns>
    IClock? Find(string name);

    /// <summary>
    /// Removes a clock, and the clocks below it. They stop for good at the time they reached: what follows them is not
    /// called any more.
    /// </summary>
    /// <param name="clock">The clock. The system and engine clocks cannot be removed.</param>
    /// <returns><c>true</c> if it was there.</returns>
    bool Remove(IClock clock);
}
