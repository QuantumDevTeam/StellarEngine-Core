using System;

using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Timing;

/// <summary>
/// A clock: a time that runs at its own rate, derived from its parent.
/// </summary>
/// <remarks>
/// <para>Clocks form a tree. The root is the system clock, never scaled, never paused. Below it is the clock of an
/// engine, and below that any clock a module or a game makes: a simulation, the interface, a cutscene. A clock runs at
/// <see cref="Scale"/> times the rate of its parent; a paused clock stops, and every clock below it with it. Pausing
/// the simulation clock stops the simulation, while the main loop and everything on the engine clock go on.</para>
/// <para>The parent gives the rate, the <see cref="Source"/> gives the seconds, and each clock has a source of its own:
/// one goes by the machine, the one below it by the frames, another by a server.</para>
/// <para>The time of a clock can be read at any moment from any thread; the main loop reads it once per frame and gives
/// every participant the step of its own clock (<see cref="Lifecycle.IStageContext"/>).</para>
/// </remarks>
public interface IClock
    : IQuant
{
    /// <summary>
    /// Gets the name of the clock, unique within its time system.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the clock this one is derived from, or <c>null</c> for the system clock.
    /// </summary>
    IClock? Parent { get; }

    /// <summary>
    /// Gets or sets where the seconds of this clock come from. A new clock has the source its parent has at that
    /// moment.
    /// </summary>
    /// <remarks>
    /// To set it changes this clock alone: the clocks below keep the source and the time they have. The clock then
    /// shows the time the source shows; set <see cref="Time"/> after it for another one. As with any time that is set,
    /// nothing runs because of it.
    /// </remarks>
    /// <exception cref="System.ArgumentOutOfRangeException">Thrown for a source whose time is negative, infinite or not
    /// a number.</exception>
    /// <exception cref="System.InvalidOperationException">Thrown to set the source of a removed clock.</exception>
    ITimeSource Source { get; set; }

    /// <summary>
    /// Gets or sets the time of the clock, in its seconds.
    /// </summary>
    /// <remarks>
    /// <para>To set it is to move along the time: a saved game that is loaded, a click on the timeline of an editor. A
    /// paused clock takes it too. The clocks below move by as much, each at its scale; one that is paused, or goes by
    /// another <see cref="Source"/>, stays with all below it, and none goes below 0.</para>
    /// <para>Nothing runs because of it: a frame has its usual step, no fixed step is made or missed, and a timer still
    /// waits as long as it was asked to (<see cref="Elapsed"/>).</para>
    /// </remarks>
    /// <exception cref="System.ArgumentOutOfRangeException">Thrown for a time that is negative, infinite or not a
    /// number.</exception>
    /// <exception cref="System.InvalidOperationException">Thrown to set the time of a removed clock.</exception>
    double Time { get; set; }

    /// <summary>
    /// Gets how long the clock has run, in its seconds: its time, had nobody set it. Measure with this one, it never
    /// jumps.
    /// </summary>
    double Elapsed { get; }

    /// <summary>
    /// Gets or sets how fast this clock runs compared with its parent: 1 the same, 0.5 half as fast, 0 frozen
    /// (without being paused). Never negative.
    /// </summary>
    double Scale { get; set; }

    /// <summary>
    /// Gets how fast this clock runs compared with its <see cref="Source"/>: its scale times the rate of its parent, 0
    /// when it or a clock above it is paused.
    /// </summary>
    double Rate { get; }

    /// <summary>
    /// Gets whether this clock itself is paused.
    /// </summary>
    bool IsPaused { get; }

    /// <summary>
    /// Gets whether this clock runs: neither it nor a clock above it is paused.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Gets whether this clock, or one above it, was removed from its system: it has stopped for good.
    /// </summary>
    bool IsRemoved { get; }

    /// <summary>
    /// Gets or sets the fixed step of this clock, in seconds of this clock: the step of
    /// <see cref="Lifecycle.IFixedUpdatable"/>. 0 takes the fixed step of the parent.
    /// </summary>
    double FixedStep { get; set; }

    /// <summary>
    /// Gets the fixed step in effect: this clock's, or the nearest one above it. 0 when none has one: then there are no
    /// fixed steps on this clock.
    /// </summary>
    double EffectiveFixedStep { get; }

    /// <summary>
    /// Raised after the rate of the clock changed (its scale, a pause, a change of a clock above it), after its time
    /// was set, here or above, after its source was set, and after it was removed. Called on the thread that made the
    /// change: be short, do not throw.
    /// </summary>
    event Action<IClock>? Changed;

    /// <summary>
    /// Pauses the clock, and every clock below it.
    /// </summary>
    /// <exception cref="System.InvalidOperationException">Thrown for the system clock.</exception>
    void Pause();

    /// <summary>
    /// Resumes the clock.
    /// </summary>
    void Resume();

    /// <summary>
    /// Gets the time of the clock at a moment of its <see cref="Source"/>: the clocks of one source, read at the same
    /// moment, agree.
    /// </summary>
    /// <param name="now">The moment, as <see cref="ITimeSource.Now"/> says it. One before the last change of the clock
    /// gives the time the clock had at that change, so the time only goes back when it is set.</param>
    /// <returns>The time of the clock, in its seconds.</returns>
    double TimeAt(double now);

    /// <summary>
    /// Gets how long the clock had run by a moment of its <see cref="Source"/> (<see cref="Elapsed"/>).
    /// </summary>
    /// <param name="now">The moment, as for <see cref="TimeAt"/>.</param>
    /// <returns>The seconds of the clock.</returns>
    double ElapsedAt(double now);

    /// <summary>
    /// Gets everything the clock shows at a moment of its <see cref="Source"/>, in one reading: another thread cannot
    /// change the clock in the middle of it.
    /// </summary>
    /// <param name="now">The moment, as for <see cref="TimeAt"/>.</param>
    /// <returns>What the clock shows, and the source it goes by: compare it with the one the moment is from.</returns>
    ClockState StateAt(double now);
}
