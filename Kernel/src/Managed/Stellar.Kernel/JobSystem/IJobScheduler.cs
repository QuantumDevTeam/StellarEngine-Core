using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.JobSystem;

/// <summary>
/// Plans <see cref="IJob"/> instances by their dependencies and hands the ready ones to the threads of the pool.
/// </summary>
/// <remarks>
/// <para>The scheduler is autonomous: a job given to <see cref="Schedule(IJob)"/> runs as soon as every job it depends
/// on has completed, highest priority first; nobody starts it. A thread that waits runs jobs meanwhile, so waiting from
/// inside a job never blocks.</para>
/// <para>A part of an <see cref="IJobSystem"/>, which owns it: the system frees it.</para>
/// </remarks>
public interface IJobScheduler
    : IQuantumObject
{
    /// <summary>
    /// Gets whether threads take jobs: the threads of the pool, or a thread inside <see cref="Run"/>.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Gives a job to the planner: it runs once every job of <see cref="IJob.Dependencies"/> has completed.
    /// </summary>
    /// <param name="job">The job. Cannot be <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="job"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">A job with the same identifier has not ended yet.</exception>
    /// <remarks>
    /// Dependencies are jobs given before: live ones, or ended ones the scheduler still remembers. A dependency that
    /// failed, was canceled or is unknown cancels the job at once (<see cref="JobState.CancelReasons"/>).
    /// </remarks>
    void Schedule(IJob job);

    /// <summary>
    /// Gives jobs in order: a job may depend on one before it in the collection, not after it.
    /// </summary>
    /// <param name="jobs">The jobs. Cannot be <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="jobs"/> is <c>null</c>.</exception>
    void Schedule(IEnumerable<IJob> jobs);

    /// <summary>
    /// The calling thread works for the scheduler until <see cref="Stop"/>.
    /// </summary>
    void Run();

    /// <summary>
    /// Runs <see cref="Run"/> on a thread of its own.
    /// </summary>
    /// <returns>A task that completes when that thread stops: at <see cref="Stop"/> or <see cref="Reset"/>.</returns>
    Task StartAsync();

    /// <summary>
    /// Stops the threads: the pieces they run finish, the jobs not started stay until the next start.
    /// </summary>
    void Stop();

    /// <summary>
    /// Gets the state of a job: live, or remembered after it ended.
    /// </summary>
    /// <param name="job">The identifier of the job.</param>
    /// <returns>Its state; <see cref="JobStatus.Unknown"/> if the scheduler does not know it.</returns>
    /// <remarks>
    /// A canceled job tells why (<see cref="JobState.CancelReasons"/>) and because of which job
    /// (<see cref="JobState.Cause"/>).
    /// </remarks>
    JobState GetState(Identifier job);

    /// <summary>
    /// Blocks the calling thread until a job has ended, running jobs meanwhile.
    /// </summary>
    /// <param name="job">The identifier of the job.</param>
    /// <param name="maxTime">Maximum time to wait, in seconds; <see cref="double.PositiveInfinity"/> for ever.</param>
    /// <returns>Whether it has ended; <c>true</c> for a job the scheduler does not know.</returns>
    /// <remarks>
    /// The calling thread runs jobs meanwhile, any of them, so it may be called from inside a job. A long one may keep
    /// it after the job has ended: a frame waits with <see cref="WaitForOnly"/>.
    /// </remarks>
    bool WaitFor(Identifier job, double maxTime = double.PositiveInfinity);

    /// <summary>
    /// Blocks the calling thread until a job has ended, helping only with that job and the ones it depends on: no other
    /// job can keep the thread.
    /// </summary>
    /// <param name="job">The identifier of the job.</param>
    /// <param name="maxTime">Maximum time to wait, in seconds; <see cref="double.PositiveInfinity"/> for ever.</param>
    /// <returns>Whether it has ended; <c>true</c> for a job the scheduler does not know.</returns>
    /// <remarks>By default, it is <see cref="WaitFor"/>.</remarks>
    bool WaitForOnly(Identifier job, double maxTime = double.PositiveInfinity)
    {
        return WaitFor(job, maxTime);
    }

    /// <summary>
    /// Blocks the calling thread until every job that must end before a stage (<see cref="IJob.Deadline"/>) has ended,
    /// helping with them as <see cref="WaitForOnly"/> does. The pipeline of the main loop calls it before each one.
    /// </summary>
    /// <param name="stage">The stage about to run.</param>
    /// <param name="maxTime">Maximum time to wait, in seconds; <see cref="double.PositiveInfinity"/> for ever.</param>
    /// <returns>Whether they have ended; <c>false</c> when the time ran out first, and they are still waited for.</returns>
    /// <remarks>By default, there are no deadlines, and nothing is waited for.</remarks>
    bool WaitForDeadline(PipelineStage stage, double maxTime = double.PositiveInfinity)
    {
        return true;
    }

    /// <summary>
    /// Blocks the calling thread until no job is left, running jobs meanwhile.
    /// </summary>
    /// <param name="maxTime">Maximum time to wait, in seconds; <see cref="double.PositiveInfinity"/> for ever.</param>
    /// <returns>Whether every job has ended; <c>false</c> when the time ran out first.</returns>
    /// <remarks>Nothing is canceled when the time runs out. A job given meanwhile is waited for too.</remarks>
    bool WaitForCompletion(double maxTime = double.PositiveInfinity);

    /// <summary>
    /// Stops the threads, cancels every job no thread has started (<see cref="JobCancelReasons.Reset"/>), forgets the
    /// ended ones and asks the running ones to stop early (<see cref="IJobContext.CancellationToken"/>).
    /// </summary>
    void Reset();
}
