using System;

using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.JobSystem;

/// <summary>
/// The worker threads of a job system: they take jobs from <see cref="JobQueue"/> and sleep while it is empty.
/// </summary>
/// <remarks>A part of an <see cref="IJobSystem"/>, which owns it and stops its threads when it is disposed.</remarks>
public interface IThreadPool
    : IQuantumObject
{
    /// <summary>
    /// Gets the ready queue the threads take from.
    /// </summary>
    IJobQueue JobQueue { get; }

    /// <summary>
    /// Gets the number of threads, idle or busy.
    /// </summary>
    int ThreadCount { get; }

    /// <summary>
    /// Starts threads. A running pool is stopped first: the pieces its threads run finish, the queue stays.
    /// </summary>
    /// <param name="threadCount">Number of threads. Must be greater than zero.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if <paramref name="threadCount"/> is not positive.</exception>
    void Start(int threadCount);

    /// <summary>
    /// Stops the threads after the pieces they run; the queue stays. The pool can be started again.
    /// </summary>
    /// <param name="waitForTasks">
    /// Blocks until the threads have exited. Without it the running jobs are also asked to stop early
    /// (<see cref="IJobContext.CancellationToken"/>).
    /// </param>
    void Stop(bool waitForTasks = true);

    /// <summary>
    /// Changes the number of threads; the queue stays. The same number does nothing.
    /// </summary>
    /// <param name="newThreadCount">The new number of threads. Must be greater than zero.</param>
    /// <param name="waitForTasks">As for <see cref="Stop"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if <paramref name="newThreadCount"/> is not positive.</exception>
    void Resize(int newThreadCount, bool waitForTasks = true);
}
