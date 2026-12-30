namespace Stellar.Kernel.Loops;

/// <summary>
/// Where a loop runs.
/// </summary>
public enum LoopPlacement
{
    /// <summary>
    /// On a thread of its own: <c>await</c> in the loop comes back to it.
    /// </summary>
    Thread,

    /// <summary>
    /// On the main thread of the engine, in turns with the maintainer: the maintainer works while the loop waits
    /// (<see cref="ILoopContext.Wait"/>, or an <c>await</c>). A loop that never waits holds up the whole main thread.
    /// One loop at a time.
    /// </summary>
    MainThread,

    /// <summary>
    /// On no thread of its own: between two <c>await</c> the loop occupies nothing. For work that mostly waits.
    /// </summary>
    Async
}
