using System;

using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Timing;

/// <summary>
/// Whoever runs timers. On which thread they run, and how often they are looked at, is up to it.
/// </summary>
public interface ITimers
    : IQuantumObject
{
    /// <summary>
    /// Gets the clock of the timers scheduled without one.
    /// </summary>
    IClock Clock { get; }

    /// <summary>
    /// Schedules work on a clock. Safe from any thread.
    /// </summary>
    /// <param name="delay">The seconds of the clock before it runs.</param>
    /// <param name="callback">The work.</param>
    /// <param name="clock">The clock; <see cref="Clock"/> by default.</param>
    /// <param name="period">Seconds of the clock between two runs, or 0 to run once.</param>
    /// <returns>The timer.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for a negative time, or not a number.</exception>
    ITimer Schedule(double delay, Action callback, IClock? clock = null, double period = 0);
}
