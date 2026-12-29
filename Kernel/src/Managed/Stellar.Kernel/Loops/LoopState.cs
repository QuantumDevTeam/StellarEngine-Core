namespace Stellar.Kernel.Loops;

/// <summary>
/// What a loop is doing.
/// </summary>
public enum LoopState
{
    /// <summary>It was not started yet.</summary>
    Created,

    /// <summary>It was started.</summary>
    Running,

    /// <summary>It was asked to stop and has not ended yet.</summary>
    Stopping,

    /// <summary>It has ended. It may be started again.</summary>
    Stopped
}
