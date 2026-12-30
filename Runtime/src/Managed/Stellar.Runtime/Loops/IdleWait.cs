using Stellar.Kernel.Loops;
using Stellar.Runtime.Threading;
using Stellar.Runtime.Threading.Precise;

namespace Stellar.Runtime.Loops;

/// <summary>
/// The wait of a thread that has nothing to do, until its dispatcher is woken or a moment comes.
/// </summary>
internal static class IdleWait
{
    // How long to spin between two looks at the dispatcher, in iterations of the processor
    private const int Spins = 32;

    // How long before the moment a sleep with an exact timer ends, in milliseconds: the timer itself may be so late
    private const double TimerMargin = 1;

    private static void Sleep(MainThreadDispatcher dispatcher, double milliseconds)
    {
        // The wait takes whole milliseconds and cuts the rest off. A wait of more than 24 days just ends early
        TimeSpan time = double.IsPositiveInfinity(milliseconds)
            ? Timeout.InfiniteTimeSpan
            : TimeSpan.FromMilliseconds(Math.Min(milliseconds, int.MaxValue));
        dispatcher.WaitForWork(time);
    }

    private static void Spin(MainThreadDispatcher dispatcher, long until)
    {
        while (Moment.Now < until && !dispatcher.WaitForWork(TimeSpan.Zero))
        {
            Thread.SpinWait(Spins);
        }
    }

    /// <summary>
    /// Waits with an exact timer: sleeps nearly to the end, then spins. May come back early, as the other one.
    /// </summary>
    /// <param name="dispatcher">The dispatcher of the calling thread.</param>
    /// <param name="until">The moment.</param>
    /// <param name="timer">The timer of the calling thread.</param>
    public static void Until(MainThreadDispatcher dispatcher, long until, PreciseTimer timer)
    {
        double sleep = Moment.Left(until) - TimerMargin;
        if (sleep > 0)
        {
            dispatcher.WaitForWork(timer, TimeSpan.FromMilliseconds(Math.Min(sleep, int.MaxValue / 2)));
        }
        else
        {
            Spin(dispatcher, until);
        }
    }

    /// <summary>
    /// Waits. May come back early: the caller looks at what there is to do and waits again.
    /// </summary>
    /// <param name="dispatcher">The dispatcher of the calling thread.</param>
    /// <param name="until">The moment.</param>
    /// <param name="idle">How to wait.</param>
    /// <param name="window">How long before the moment <see cref="IdleMode.Both"/> stops sleeping; zero for never.</param>
    public static void Until(MainThreadDispatcher dispatcher, long until, IdleMode idle, TimeSpan window)
    {
        double left = Moment.Left(until);
        if (left <= 0)
        {
            return;
        }

        switch (idle)
        {
            // The maintainer wakes the dispatcher on time. If it is busy, the sleep ends by itself
            case IdleMode.Maintainer:
            case IdleMode.Wait:
            case IdleMode.Both when window == TimeSpan.Zero:
                Sleep(dispatcher, Math.Ceiling(left));
                break;

            case IdleMode.Spin:
                Spin(dispatcher, until);
                break;

            case IdleMode.Both:
                double sleep = Math.Floor(left - window.TotalMilliseconds);

                if (sleep >= 1)
                {
                    // Only this far: the caller comes back for the rest
                    Sleep(dispatcher, sleep);
                }
                else
                {
                    Spin(dispatcher, until);
                }

                break;
        }
    }
}
