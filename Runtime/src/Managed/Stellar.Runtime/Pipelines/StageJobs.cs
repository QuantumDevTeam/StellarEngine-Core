using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Pipelines;

/// <summary>
/// Keeps the deadlines of jobs (<see cref="IJob.Deadline"/>): a stage starts once the jobs due before it have ended.
/// </summary>
/// <param name="run">The run: a wait ends when it is asked to stop.</param>
/// <param name="failures">Takes a failure of the wait.</param>
internal sealed class StageJobs(PipelineRun run, PipelineFailures failures)
{
    /// <summary>
    /// How long one wait lasts, in seconds: after it comes a look whether the engine stops, then the wait goes on.
    /// </summary>
    private const double Slice = 0.1;

    /// <summary>
    /// The span of the waiting in the profiler.
    /// </summary>
    private static readonly ProfilerMarker Marker = new("Loop.Jobs", ProfilerCategory.Jobs);

    /// <summary>
    /// Waits for the jobs due before a stage, helping with them.
    /// </summary>
    /// <param name="jobs">The scheduler, or <c>null</c> when there is no job system.</param>
    /// <param name="stage">The stage about to run.</param>
    /// <param name="profiler">The recording, or <c>null</c>.</param>
    public void WaitBefore(IJobScheduler? jobs, PipelineStage stage, IProfilerSession? profiler)
    {
        if (jobs is null)
        {
            return;
        }

        using ProfilerScope scope = Marker.Auto(profiler);

        try
        {
            while (!jobs.WaitForDeadline(stage, Slice))
            {
                if (run.IsStopRequested)
                {
                    return;
                }
            }
        }
        catch (Exception exception)
        {
            failures.Report(exception, $"the jobs due before {stage}", stage);
        }
    }
}
