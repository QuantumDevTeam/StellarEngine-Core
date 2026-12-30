using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// The jobs that start once a stage has run (<see cref="IPipeline.Between"/>). Filled from any thread.
/// </summary>
internal sealed class StageFollowers
{
    private readonly Lock _gate = new();
    private readonly List<(IJob Job, IStageGate Before)> _items = [];

    // Read without the lock: most stages have none
    private volatile int _count;

    /// <summary>
    /// Adds a job.
    /// </summary>
    /// <param name="job">The job.</param>
    /// <param name="before">What waits for it.</param>
    public void Add(IJob job, IStageGate before)
    {
        lock (_gate)
        {
            _items.Add((job, before));
            _count = _items.Count;
        }
    }

    /// <summary>
    /// Gives the jobs to the job system: the stage has run.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="jobs">The job system, or <c>null</c> when there is none.</param>
    /// <param name="failures">Takes the failure of a job that was refused; the others are given.</param>
    public void Start(IStage stage, IJobSystem? jobs, PipelineFailures failures)
    {
        if (_count == 0)
        {
            return;
        }

        (IJob Job, IStageGate Before)[] items;
        lock (_gate)
        {
            items = [.. _items];
            _items.Clear();
            _count = 0;
        }

        foreach ((IJob job, IStageGate before) in items)
        {
            try
            {
                if (jobs is null)
                {
                    throw new InvalidOperationException("The engine has no job system any more");
                }

                jobs.Scheduler.Schedule(job);
                before.WaitFor(job);
            }
            catch (Exception exception)
            {
                failures.Report(exception, $"the job after {stage.Label.Name}", stage);
            }
        }
    }
}
