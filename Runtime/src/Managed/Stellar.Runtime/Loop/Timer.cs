using Stellar.Kernel.Timing;

using ITimer = Stellar.Kernel.Timing.ITimer;

namespace Stellar.Runtime.Loop;

/// <summary>
/// Work scheduled on a clock by a main loop.
/// </summary>
public sealed class Timer
    : ITimer
{
    private long _runs;
    private volatile bool _active = true;

    internal Timer(IClock clock, double dueTime, double period, Action callback)
    {
        if (period is < 0 or double.NaN)
        {
            throw new ArgumentOutOfRangeException(nameof(period));
        }

        Clock = clock;
        DueTime = dueTime;
        Period = period;
        Callback = callback;
    }

    /// <inheritdoc/>
    public IClock Clock { get; }

    /// <inheritdoc/>
    public double DueTime { get; private set; }

    /// <inheritdoc/>
    public double Period { get; }

    /// <inheritdoc/>
    public ulong Runs => (ulong)Interlocked.Read(ref _runs);

    /// <inheritdoc/>
    /// <remarks>A timer on a removed clock has nothing to wait for: the loop drops it.</remarks>
    public bool IsActive => _active && !Clock.IsRemoved;

    internal Action Callback { get; }

    /// <inheritdoc/>
    public void Cancel()
    {
        _active = false;
    }

    /// <summary>
    /// Records a run at a time of the clock, and finds the next one: a repeating timer that fell behind runs once,
    /// not once per period missed, and goes on along the same grid.
    /// </summary>
    internal void Ran(double time)
    {
        Interlocked.Increment(ref _runs);

        if (Period <= 0)
        {
            _active = false;
            return;
        }

        double next = DueTime + (Math.Floor((time - DueTime) / Period) + 1) * Period;
        if (next <= time)
        {
            // The division has rounded down
            next += Period;
        }

        // A period next to nothing has no grid: it means every frame
        DueTime = double.IsFinite(next) && next > time ? next : time + Period;
    }
}
