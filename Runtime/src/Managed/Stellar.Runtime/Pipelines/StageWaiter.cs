using System.Runtime.CompilerServices;

using Stellar.Kernel;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// Waits before a stage until everything the stage waits for has ended (<see cref="IStageGate"/>).
/// </summary>
/// <param name="name">The name of the pipeline.</param>
/// <param name="run">The run: a wait ends when it is asked to stop.</param>
/// <param name="next">What whatever stage comes next waits for.</param>
/// <param name="failures">Takes a failure of a wait, or of a task.</param>
/// <remarks>
/// Waiting allocates nothing: the signal is one for all, and the state of the methods is taken from a pool.
/// First the thread helps: it runs what is ready of each job. Then it is let go, and the run goes on once the last one
/// has ended. The thread of a loop does its other work meanwhile.
/// </remarks>
internal sealed class StageWaiter(string name, PipelineRun run, StageWaits next, PipelineFailures failures)
{
    /// <summary>
    /// How long one wait lasts at most. After it comes a look whether the engine stops, whether there is something to
    /// help with, and whether the job is gone without a word: taken out of the queue, it never ends.
    /// </summary>
    private static readonly TimeSpan Slice = TimeSpan.FromMilliseconds(10);

    /// <summary>
    /// The span of the waiting in the profiler.
    /// </summary>
    private readonly ProfilerMarker _marker = new($"Loop.{name}.Jobs", ProfilerCategory.Jobs);

    /// <summary>
    /// What is waited for now. Kept between runs only to allocate nothing.
    /// </summary>
    private readonly List<StageWait> _taken = [];

    /// <summary>
    /// Wakes the wait.
    /// </summary>
    private readonly WaitSignal _signal = new();

    // Helps with the job. While the handlers of its end run, the wait still says no, though the job has ended: a handler
    // added meanwhile hears nothing, so the state is asked too
    private static bool HasEnded(Identifier job, IJobScheduler scheduler)
    {
        return scheduler.WaitForOnly(job, 0) || scheduler.GetState(job).HasEnded;
    }

    private void Report(Exception exception, IStage stage)
    {
        failures.Report(exception, $"what {stage.Label.Name} waits for", stage);
    }

    private bool HasEnded(StageWait wait, IJobSystem? jobs, IStage stage)
    {
        try
        {
            // Without a job system nobody can have given the job
            return wait.Job is { } job
                ? jobs is null || HasEnded(job.UID, jobs.Scheduler)
                : wait.Task is { IsCompletedSuccessfully: true };
        }
        catch (Exception exception)
        {
            Report(exception, stage);
            return true;
        }
    }

    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
    private async ValueTask WaitForTask(Task task, IStage stage)
    {
        if (!task.IsCompleted)
        {
            task.ConfigureAwait(false).GetAwaiter().UnsafeOnCompleted(_signal.Setter);
        }

        while (!task.IsCompleted && !run.IsStopRequested)
        {
            await _signal.Wait(Slice);
        }

        if (task.IsFaulted)
        {
            Report(task.Exception.InnerException ?? task.Exception, stage);
        }
    }

    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
    private async ValueTask WaitForJob(Identifier job, IJobSystem jobs)
    {
        _signal.Watch(job);
        jobs.Ended += _signal.JobEnded;
        try
        {
            // Asked again after the handler is there: the job may have ended just before
            while (!_signal.HasEnded && !HasEnded(job, jobs.Scheduler) && !run.IsStopRequested)
            {
                await _signal.Wait(Slice);
            }
        }
        finally
        {
            jobs.Ended -= _signal.JobEnded;
        }
    }

    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
    private async ValueTask WaitFor(StageWait wait, IJobSystem? jobs, IStage stage)
    {
        try
        {
            if (wait.Task is { } task)
            {
                await WaitForTask(task, stage);
            }
            else if (jobs is not null)
            {
                await WaitForJob(wait.Job!.UID, jobs);
            }
        }
        catch (Exception exception)
        {
            Report(exception, stage);
        }
    }

    /// <summary>
    /// Tells whether a stage has anything to wait for.
    /// </summary>
    /// <param name="stage">The stage about to run.</param>
    public bool IsNeeded(Stage stage)
    {
        return !stage.Waits.IsEmpty || !next.IsEmpty;
    }

    /// <summary>
    /// Waits for everything a stage needs. What is added meanwhile is waited for too.
    /// </summary>
    /// <param name="stage">The stage about to run.</param>
    /// <param name="jobs">The job system, or <c>null</c> when there is none.</param>
    /// <param name="profiler">The recording, or <c>null</c>.</param>
    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
    public async ValueTask Before(Stage stage, IJobSystem? jobs, IProfilerSession? profiler)
    {
        using ProfilerScope scope = _marker.Auto(profiler);

        while (IsNeeded(stage) && !run.IsStopRequested)
        {
            stage.Waits.TakeInto(_taken);
            next.TakeInto(_taken);

            // Helps with all of them before it waits for any
            for (int index = _taken.Count - 1; index >= 0; index--)
            {
                if (HasEnded(_taken[index], jobs, stage))
                {
                    _taken.RemoveAt(index);
                }
            }

            while (_taken.Count > 0)
            {
                await WaitFor(_taken[^1], jobs, stage);
                if (run.IsStopRequested)
                {
                    break;
                }

                _taken.RemoveAt(_taken.Count - 1);
            }

            stage.Waits.Return(_taken);
            _taken.Clear();
        }
    }
}
