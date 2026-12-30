namespace Stellar.Runtime.Threading.Precise;

/// <summary>
/// An exact timer of the system, for one thread to sleep with. Experimental, and here only until there is a library of the
/// platform.
/// </summary>
internal abstract class PreciseTimer
    : IDisposable
{
    /// <summary>
    /// Makes the timer of this system.
    /// </summary>
    /// <returns>The timer, or <c>null</c> where there is none. Linux has one (<c>timerfd</c>), not done yet.</returns>
    public static PreciseTimer? TryCreate()
    {
        return OperatingSystem.IsWindows() ? WindowsPreciseTimer.TryCreate() : null;
    }

    /// <summary>
    /// Sleeps until a signal comes or the time is over.
    /// </summary>
    /// <param name="signal">The signal.</param>
    /// <param name="time">The time, above zero.</param>
    /// <returns><c>true</c> if the signal ended it.</returns>
    public abstract bool Sleep(WaitHandle signal, TimeSpan time);

    /// <inheritdoc/>
    public abstract void Dispose();
}
