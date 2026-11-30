using System;

namespace Stellar.Kernel.JobSystem;

/// <summary>
/// Why a job was cancelled. A job may have several: one cancelled because of another takes over its reasons, so the
/// end of a chain still tells what happened at its start. Mirrors <c>STELLAR_JOB_CANCEL_REASON_*</c> of
/// JobSystem/Abi/JobCancelReasons.h of the native kernel.
/// </summary>
/// <example>
/// C depends on B, B on A, and A failed: B is <see cref="DependencyFailed"/>, C is
/// <see cref="DependencyCancelled"/> | <see cref="DependencyFailed"/>, and both have A as their
/// <see cref="JobState.Cause"/>.
/// </example>
[Flags]
public enum JobCancelReasons : uint
{
    /// <summary>Not cancelled.</summary>
    None = 0,

    /// <summary>A job it depends on failed.</summary>
    DependencyFailed = 1u << 0,

    /// <summary>A job it depends on was cancelled.</summary>
    DependencyCancelled = 1u << 1,

    /// <summary>It depends on a job the system does not know (never given, or forgotten); the cause is that one.
    /// </summary>
    UnknownDependency = 1u << 2,

    /// <summary>The system was reset or disposed before the job ran.</summary>
    Reset = 1u << 3,

    /// <summary>It was taken out of the ready queue (<see cref="IJobQueue.TryDequeue"/>).</summary>
    Taken = 1u << 4,

    /// <summary>The ready queue was cleared before the job ran.</summary>
    Cleared = 1u << 5
}
