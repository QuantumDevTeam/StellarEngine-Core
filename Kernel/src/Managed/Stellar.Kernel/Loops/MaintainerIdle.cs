namespace Stellar.Kernel.Loops;

/// <summary>
/// What the maintainer does while there is nothing to do.
/// </summary>
public enum MaintainerIdle
{
    /// <summary>
    /// Sleeps until there is a reason. Costs nothing; the system may wake it late.
    /// </summary>
    Wait,

    /// <summary>
    /// Never sleeps: answers at once, and occupies a whole core.
    /// </summary>
    Spin,

    /// <summary>
    /// Sleeps, and stops sleeping shortly before something is due (<see cref="IMaintainer.SpinWindow"/>), so as not to be
    /// late for it.
    /// </summary>
    Both
}
