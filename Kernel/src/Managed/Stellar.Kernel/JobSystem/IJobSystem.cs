using System;

using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.JobSystem;

/// <summary>
/// The job system of an engine instance: the planner, the ready queue and the worker threads, as one service.
/// </summary>
/// <remarks>
/// <para>Each engine instance has its own; nothing of it is static. It owns its parts: they live as long as it does,
/// and <see cref="IDisposable.Dispose"/> stops the threads and cancels every job left
/// (<see cref="JobCancelReasons.Reset"/>).</para>
/// <para>Code that gives jobs needs <see cref="Scheduler"/>; code that runs the threads needs <see cref="Pool"/>; the
/// ready queue is <see cref="IThreadPool.JobQueue"/> of the pool.</para>
/// </remarks>
public interface IJobSystem
    : IQuantumObject, IDisposable
{
    /// <summary>
    /// Gets the planner of jobs.
    /// </summary>
    IJobScheduler Scheduler { get; }

    /// <summary>
    /// Gets the worker threads, with the ready queue they take from.
    /// </summary>
    IThreadPool Pool { get; }

    /// <summary>
    /// Gets the number of jobs that have not ended.
    /// </summary>
    int PendingCount { get; }

    /// <summary>
    /// Raised once for every job given from C# that ended, whatever the status, on the thread that ended it (usually a
    /// worker).
    /// </summary>
    /// <remarks>
    /// <para>The state carries what a failed job threw (<see cref="JobState.Exception"/>). A handler that throws does
    /// not stop the system: the failure goes to the failure system the job system was given.</para>
    /// <para>Whoever waits for a job waits for its handlers too, and for those of no other job. So a handler may wait
    /// for another job, but never for the one it is told about, nor for one cancelled because of it.</para>
    /// </remarks>
    event Action<JobState>? Ended;
}
