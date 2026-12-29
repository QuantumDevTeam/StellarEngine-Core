using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Phasing;

/// <summary>
/// Keeps the deadlines of jobs (<see cref="IJob.Deadline"/>): a phase starts once the jobs due before it have ended.
/// </summary>
/// <param name="owner">The phases: a wait ends when they are asked to stop.</param>
/// <param name="failures">Takes a failure of the wait.</param>
internal sealed class PhaseJobs(Phases owner, PhaseFailures failures)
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
    /// Waits for the jobs due before a phase, helping with them.
    /// </summary>
    /// <param name="jobs">The scheduler, or <c>null</c> when there is no job system.</param>
    /// <param name="phase">The phase about to run.</param>
    /// <param name="profiler">The recording, or <c>null</c>.</param>
    public void WaitBefore(IJobScheduler? jobs, FramePhase phase, IProfilerSession? profiler)
    {
        if (jobs is null)
        {
            return;
        }

        using ProfilerScope scope = Marker.Auto(profiler);

        try
        {
            while (!jobs.WaitForDeadline(phase, Slice))
            {
                if (owner.IsStopRequested)
                {
                    return;
                }
            }
        }
        catch (Exception exception)
        {
            failures.Report(exception, $"the jobs due before {phase}", phase);
        }
    }
}
