namespace Stellar.Kernel.Loops;

/// <summary>
/// Who wakes the loops that sleep with <see cref="IdleMode.Maintainer"/>.
/// </summary>
public enum WakeMode
{
    /// <summary>
    /// The maintainer, from the main thread: it looks at the clock before every work, and does not start one when a loop
    /// is due (<see cref="IMaintainer.WakeAhead"/>). A work that takes long is not interrupted, and may make a loop late.
    /// </summary>
    Clock,

    /// <summary>
    /// Experimental: an exact timer of the system, one for every loop. The main thread has no part in it. Where the
    /// system has none the engine warns once, and goes by <see cref="Clock"/>.
    /// </summary>
    Timer
}
