using Stellar.Kernel.Timing;

using ITimer = Stellar.Kernel.Timing.ITimer;

namespace Stellar.Runtime.Loop;

/// <summary>
/// Work scheduled on a clock by a main loop.
/// </summary>
public sealed class LoopTimer
    : ITimer
{
    private long _runs;
    private volatile bool _active = true;

    internal LoopTimer(IClock clock, double delay, double period, Action callback)
    {
        if (period is < 0 or double.NaN)
        {
            throw new ArgumentOutOfRangeException(nameof(period));
        }

        Clock = clock;
        DueElapsed = clock.Elapsed + delay;
        Period = period;
        Callback = callback;
    }

    /// <inheritdoc/>
    public IClock Clock { get; }

    /// <summary>
    /// Gets how long the clock will have run when the timer runs next (<see cref="IClock.Elapsed"/>): setting the time
    /// of the clock makes nobody wait longer or less.
    /// </summary>
    internal double DueElapsed { get; private set; }

    /// <inheritdoc/>
    /// <remarks>Moves with the time of the clock when that is set.</remarks>
    public double DueTime
    {
        get
        {
            double now = Clock.Source.Now;
            return Clock.TimeAt(now) + (DueElapsed - Clock.ElapsedAt(now));
        }
    }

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
    /// Records a run, and finds the next one: a repeating timer that fell behind runs once, not once per period missed,
    /// and goes on along the same grid.
    /// </summary>
    /// <param name="elapsed">How long the clock had run.</param>
    internal void Ran(double elapsed)
    {
        Interlocked.Increment(ref _runs);

        if (Period <= 0)
        {
            _active = false;
            return;
        }

        double next = DueElapsed + (Math.Floor((elapsed - DueElapsed) / Period) + 1) * Period;
        if (next <= elapsed)
        {
            // The division has rounded down
            next += Period;
        }

        // A period next to nothing has no grid: it means every frame
        DueElapsed = double.IsFinite(next) && next > elapsed ? next : elapsed + Period;
    }
}
