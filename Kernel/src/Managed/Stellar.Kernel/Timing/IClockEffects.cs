using System;

using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Timing;

/// <summary>
/// What a game does with the time of a clock: pauses by several owners, a freeze, a slow motion that comes smoothly.
/// </summary>
/// <remarks>
/// <para>How long something takes is measured by a clock too, never by the machine: by the parent of the clock unless
/// another one is named. For a clock of a game that is the engine clock, for the engine clock the system clock.</para>
/// <para>The clock that measures must not be the one that changes, nor one below it: frozen together, they would never
/// go on. While the clock that measures is paused, the effect waits.</para>
/// <para>Not for the system clock: it is never paused or scaled. Safe to use from any thread.</para>
/// </remarks>
public interface IClockEffects
    : IQuantumObject
{
    /// <summary>
    /// Pauses a clock until the hold is disposed. Several may hold it, a menu and a dialog for instance: it goes on after
    /// the last one, unless it was paused before the first.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <returns>The hold. Disposing it twice counts once.</returns>
    /// <exception cref="InvalidOperationException">Thrown for the system clock.</exception>
    IDisposable Hold(IClock clock);

    /// <summary>
    /// Holds a clock for some time: the pause of a strong hit.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="seconds">How long, in seconds of the clock that measures.</param>
    /// <param name="measuredBy">The clock that measures; the parent of the clock by default.</param>
    /// <returns>The hold, to end it early.</returns>
    /// <exception cref="ArgumentException">Thrown if the clock that measures would stop with the clock.</exception>
    /// <exception cref="InvalidOperationException">Thrown for the system clock.</exception>
    IDisposable Freeze(IClock clock, double seconds, IClock? measuredBy = null);

    /// <summary>
    /// Brings the scale of a clock to another over some time, a step every frame. A newer one on the same clock takes
    /// over from where the scale is.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="scale">The scale at the end.</param>
    /// <param name="seconds">How long it takes, in seconds of the clock that measures.</param>
    /// <param name="measuredBy">The clock that measures; the parent of the clock by default.</param>
    /// <param name="easing">From the part of the time (0 to 1) to the part of the way; smooth at both ends by default.</param>
    /// <returns>The timer that does it: cancelling it leaves the scale where it is.</returns>
    /// <exception cref="ArgumentException">Thrown if the clock that measures would change with the clock.</exception>
    /// <exception cref="InvalidOperationException">Thrown for the system clock.</exception>
    ITimer ScaleTo(
        IClock clock, double scale, double seconds, IClock? measuredBy = null,
        Func<double, double>? easing = null);
}
