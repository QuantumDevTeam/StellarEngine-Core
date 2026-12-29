using System.Diagnostics;

using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Loops;

/// <summary>
/// When the next frame of a loop is due. Only the loop touches it.
/// </summary>
/// <param name="meta">The settings of the loop, looked at every time: a change counts at once.</param>
internal sealed class FramePace(FrameLoopMeta meta)
{
    // The longest waits before the settings, and a clock nobody can foresee, are looked at again, in seconds
    private const double MachineSlice = 0.1;
    private const double ClockSlice = 0.01;

    // The clock _frame is counted on; null for the machine
    private IClock? _clock;

    // When the last frame was due. The next one is counted from here, not from its end: there is no drift
    private double _frame;

    private double Now => _clock?.Elapsed ?? Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    private double Duration => meta.TargetFrameRate is > 0 and var rate ? 1 / rate : 0;

    // Another clock counts from this moment
    private void FollowClock()
    {
        IClock? clock = meta.PaceClock is { IsRemoved: false } given ? given : null;

        if (ReferenceEquals(clock, _clock))
        {
            return;
        }

        _clock = clock;
        _frame = Now;
    }

    /// <summary>Says that the first frame starts now.</summary>
    public void Start()
    {
        FollowClock();

        // Not a repeat: FollowClock sets it only for another clock, and the machine is not one
        _frame = Now;
    }

    /// <summary>
    /// Finds how long to wait before asking again; zero once the frame is due.
    /// </summary>
    public TimeSpan Left()
    {
        FollowClock();

        double duration = Duration;
        double left = _frame + duration - Now;
        if (duration <= 0 || left <= 0)
        {
            return TimeSpan.Zero;
        }

        double seconds = _clock is null
            ? Math.Min(left, MachineSlice)
            : Math.Min(_clock.Rate > 0 ? left / _clock.Rate : ClockSlice, ClockSlice);

        // Never zero: the frame is not due yet
        return TimeSpan.FromTicks((long)Math.Ceiling(seconds * TimeSpan.TicksPerSecond));
    }

    /// <summary>
    /// Says that the next frame starts. The frames missed by a late one are not run.
    /// </summary>
    public void Next()
    {
        double duration = Duration;
        double now = Now;
        double due = _frame + duration;
        _frame = due < now - duration ? now : due;
    }
}
