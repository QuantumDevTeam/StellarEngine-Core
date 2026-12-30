namespace Stellar.Kernel.Loops;

/// <summary>
/// What a thread does while it waits: the one of a loop (<see cref="ILoopMeta.Idle"/>), or the main one
/// (<see cref="IMaintainer.Idle"/>).
/// </summary>
public enum IdleMode
{
    /// <summary>
    /// Sleeps, and is woken on time: <see cref="IMaintainer.WakeMode"/> says by whom. Only for a loop: nobody wakes the
    /// maintainer.
    /// </summary>
    Maintainer,

    /// <summary>
    /// Sleeps. A loop costs nothing so, and the system may wake it late. The maintainer still stops sleeping
    /// <see cref="IMaintainer.SpinWindow"/> before something is due, as with <see cref="Both"/>.
    /// </summary>
    Wait,

    /// <summary>
    /// Sleeps, and stops sleeping shortly before the moment, so as not to be late for it: <c>SpinWindow</c> says how
    /// long before.
    /// </summary>
    Both,

    /// <summary>
    /// Never sleeps: answers at once, and occupies a whole core.
    /// </summary>
    Spin
}
