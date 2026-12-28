// ReSharper disable SuspiciousTypeConversion.Global

using System.Reflection;

using Stellar.Kernel;
using Stellar.Kernel.JobSystem;

namespace Stellar.Runtime.Tests;

/// <summary>
/// A job system of the contracts only, as the runtime knows it: a job runs on a thread of .NET once the ones it
/// depends on have completed, and is canceled when one of them has not.
/// </summary>
public class FakeJobSystem
    : DispatchProxy
{
    private readonly Dictionary<Identifier, Task<JobStatus>> _jobs = [];

    /// <summary>Gets how many jobs were given.</summary>
    public int Scheduled => _jobs.Count;

    private Action<JobState>? _ended;

    public static (IJobSystem System, FakeJobSystem Fake) Create()
    {
        IJobSystem system = Create<IJobSystem, FakeJobSystem>();
        var fake = (FakeJobSystem)system;
        IJobScheduler scheduler = Create<IJobScheduler, SchedulerOf>();
        ((SchedulerOf)scheduler).Owner = fake;
        fake._scheduler = scheduler;
        return (system, fake);
    }

    private IJobScheduler? _scheduler;

    private async Task<JobStatus> Run(IJob job, Task<JobStatus>[] earlier)
    {
        JobStatus[] states = await Task.WhenAll(earlier).ConfigureAwait(false);

        JobStatus status = states.All(state => state == JobStatus.Completed)
            ? await Task.Run(() => Execute(job)).ConfigureAwait(false)
            : JobStatus.Cancelled;

        _ended?.Invoke(new JobState(job.UID, status));
        return status;
    }

    private static JobStatus Execute(IJob job)
    {
        try
        {
            job.Execute(null!, 0, 1);
            return JobStatus.Completed;
        }
        catch
        {
            return JobStatus.Failed;
        }
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        switch (method!.Name)
        {
            case "get_Scheduler": return _scheduler;
            case "add_Ended":
                _ended += (Action<JobState>)args![0]!;
                return null;
            case "remove_Ended":
                _ended -= (Action<JobState>)args![0]!;
                return null;
            default: throw new NotSupportedException(method.Name);
        }
    }

    /// <summary>The scheduler of a <see cref="FakeJobSystem"/>.</summary>
    public class SchedulerOf
        : DispatchProxy
    {
        internal FakeJobSystem? Owner { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name != nameof(IJobScheduler.Schedule) || args![0] is not IJob job)
            {
                throw new NotSupportedException($"{method.Name}: the main thread must not be blocked by the start");
            }

            Task<JobStatus>[] earlier = [.. job.Dependencies.Select(id => Owner!._jobs[id])];
            Owner!._jobs[job.UID] = Owner.Run(job, earlier);
            return null;
        }
    }
}
