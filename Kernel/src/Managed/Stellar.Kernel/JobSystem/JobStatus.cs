namespace Stellar.Kernel.JobSystem;

/// <summary>
/// Where a job is. Mirrors <c>STELLAR_JOB_STATUS_*</c> of JobSystem/Abi/JobStatus.h of the native kernel.
/// </summary>
public enum JobStatus
{
    /// <summary>The system does not know the job: never given, or forgotten since.</summary>
    Unknown = 0,

    /// <summary>Waits for the jobs it depends on.</summary>
    Waiting = 1,

    /// <summary>In the ready queue, no part has started.</summary>
    Ready = 2,

    /// <summary>At least one part has started.</summary>
    Running = 3,

    /// <summary>Every part has run without an error.</summary>
    Completed = 4,

    /// <summary>A part threw, or a native part returned an error.</summary>
    Failed = 5,

    /// <summary>Never ran, or stopped before every part ran: <see cref="JobState.CancelReasons"/> tells why.</summary>
    Cancelled = 6
}
