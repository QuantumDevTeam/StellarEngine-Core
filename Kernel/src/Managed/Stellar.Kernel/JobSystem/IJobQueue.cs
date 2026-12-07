using System;

using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.JobSystem;

/// <summary>
/// The ready queue: jobs whose dependencies have completed, highest priority first.
/// </summary>
/// <remarks>
/// <para>The threads of an <see cref="IThreadPool"/> take their work from it. A job enqueued here skips the planner:
/// its dependencies are not looked at; use <see cref="IJobScheduler.Schedule(IJob)"/> for a job that must wait for
/// others.</para>
/// <para>A part of an <see cref="IJobSystem"/>, which owns it. Every member is safe to call from any thread.</para>
/// </remarks>
public interface IJobQueue
    : IQuantumObject
{
    /// <summary>
    /// Gets the number of jobs some of whose parts no thread has taken yet.
    /// </summary>
    int JobCount { get; }

    /// <summary>
    /// Gets whether the queue is empty at the moment.
    /// </summary>
    bool IsEmpty { get; }

    /// <summary>
    /// Puts a job straight into the queue.
    /// </summary>
    /// <param name="job">The job. Cannot be <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="job"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">A job with the same identifier has not ended yet.</exception>
    void Enqueue(IJob job);

    /// <summary>
    /// Takes out the first job no thread has started: it counts as cancelled (<see cref="JobCancelReasons.Taken"/>),
    /// and so do the jobs that depend on it. Running it is up to the caller now.
    /// </summary>
    /// <param name="job">The job taken, or <c>null</c> when there is none.</param>
    /// <returns>Whether a job was taken.</returns>
    bool TryDequeue(out IJob job);

    /// <summary>
    /// Cancels every job no thread has started (<see cref="JobCancelReasons.Cleared"/>), and those that depend on them.
    /// </summary>
    void Clear();
}
