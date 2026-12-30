using System;
using System.Threading.Tasks;

using Stellar.Kernel.JobSystem;

namespace Stellar.Kernel.Lifecycle;

// #<WIP>
/// <summary>
/// A place in a pipeline that is not passed until what it waits for has ended: a stage (<see cref="IStage"/>), or
/// whatever stage comes next (<see cref="IPipeline.Next"/>).
/// </summary>
/// <remarks>
/// <para>Safe from any thread. Each wait is for one time: the first run of the stage from now on. Given to a stage while
/// it waits already, it is waited for too.</para>
/// <para>The thread of the pipeline first helps with the job, then goes on with its other work until the job has
/// ended.</para>
/// </remarks>
public interface IStageGate
{
    /// <summary>
    /// Has the stage wait for a job. The job knows nothing about it.
    /// </summary>
    /// <param name="job">The job, given to the job system before. One that has ended is not waited for.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="job"/> is <c>null</c>.</exception>
    void WaitFor(IJob job);

    /// <summary>
    /// Has the stage wait for a task. The stage runs after a failed one too; the failure is reported.
    /// </summary>
    /// <param name="task">The task.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="task"/> is <c>null</c>.</exception>
    void WaitFor(Task task);
}
