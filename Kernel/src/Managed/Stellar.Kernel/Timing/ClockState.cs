namespace Stellar.Kernel.Timing;

/// <summary>
/// What a clock shows at one moment: everything in it is of the same moment, whatever other threads do with the clock.
/// </summary>
/// <param name="Source">What the clock goes by. Another one than the moment was taken from: ask it for its moment and read
/// the clock again.</param>
/// <param name="Time">The time of the clock, in its seconds (<see cref="IClock.Time"/>).</param>
/// <param name="Elapsed">How long the clock has run, in its seconds (<see cref="IClock.Elapsed"/>).</param>
/// <param name="IsRunning">Whether neither the clock nor one above it is paused (<see cref="IClock.IsRunning"/>).</param>
public readonly record struct ClockState(ITimeSource Source, double Time, double Elapsed, bool IsRunning);
