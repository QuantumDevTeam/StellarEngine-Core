using System;

using Stellar.Kernel.Interop;

namespace Stellar.Kernel.JobSystem;

/// <summary>
/// The state of a job: live, or what it ended with.
/// </summary>
/// <param name="Job">The identifier of the job.</param>
/// <param name="Status">Where it is.</param>
/// <param name="CancelReasons">Why it was cancelled; <see cref="JobCancelReasons.None"/> otherwise.</param>
/// <param name="Cause">
/// The job whose failure or cancellation started it all, or the unknown dependency; <see cref="Identifier.Empty"/> when
/// there is none.
/// </param>
/// <param name="Code">The error of a failed native job; <see cref="NativeResult.Unknown"/> for a C# exception.</param>
/// <param name="Message">What a failed native job told; <c>null</c> otherwise.</param>
/// <param name="Exception">
/// What a failed C# job threw; only where the job system tells that a job ended (its event), never in
/// <see cref="IJobScheduler.GetState"/>.
/// </param>
public readonly record struct JobState(
    Identifier Job,
    JobStatus Status,
    JobCancelReasons CancelReasons = JobCancelReasons.None,
    Identifier Cause = default,
    NativeResult Code = NativeResult.Ok,
    string? Message = null,
    Exception? Exception = null
)
{
    /// <summary>
    /// Gets whether the job has ended: completed, failed or cancelled.
    /// </summary>
    public bool HasEnded => Status is JobStatus.Completed or JobStatus.Failed or JobStatus.Cancelled;

    /// <summary>
    /// Gets what happened, in one line.
    /// </summary>
    public string Describe()
    {
        return Status switch
        {
            JobStatus.Failed when Exception is { } exception =>
                $"job {Job} failed: {exception.GetType().Name}: {exception.Message}",
            JobStatus.Failed =>
                $"job {Job} failed: {Code}{(Message is null ? string.Empty : ": " + Message)}",
            JobStatus.Cancelled when Cause.IsEmpty =>
                $"job {Job} was cancelled ({CancelReasons})",
            JobStatus.Cancelled =>
                $"job {Job} was cancelled ({CancelReasons}) because of job {Cause}",
            _ => $"job {Job} is {Status}"
        };
    }
}
