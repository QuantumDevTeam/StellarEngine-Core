using System.Diagnostics;

namespace Stellar.Runtime.Loops;

/// <summary>
/// Moments of the machine, in ticks of <see cref="Stopwatch"/>.
/// </summary>
internal static class Moment
{
    /// <summary>The moment that never comes.</summary>
    public const long Never = long.MaxValue;

    /// <summary>How much of a moment a tick of <see cref="TimeSpan"/> is.</summary>
    public static readonly double PerTick = (double)Stopwatch.Frequency / TimeSpan.TicksPerSecond;

    /// <summary>Gets the moment now.</summary>
    public static long Now => Stopwatch.GetTimestamp();

    /// <summary>
    /// The moment in some time from now; <see cref="Never"/> for an infinite one.
    /// </summary>
    public static long In(TimeSpan time)
    {
        if (time == Timeout.InfiniteTimeSpan)
        {
            return Never;
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(time, TimeSpan.Zero);

        double ticks = time.TotalSeconds * Stopwatch.Frequency;
        long now = Now;
        return ticks >= Never - now ? Never : now + (long)ticks;
    }

    /// <summary>
    /// The milliseconds left until a moment, negative once it has passed; infinity for <see cref="Never"/>.
    /// </summary>
    public static double Left(long moment)
    {
        return moment == Never ? double.PositiveInfinity : (moment - Now) * 1000.0 / Stopwatch.Frequency;
    }
}
