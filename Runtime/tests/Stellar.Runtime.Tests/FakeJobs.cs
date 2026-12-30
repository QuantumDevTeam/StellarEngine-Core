using System.Reflection;

using Stellar.Kernel;
using Stellar.Kernel.JobSystem;

namespace Stellar.Runtime.Tests;

/// <summary>
/// A job system that runs nothing: the test says when a job ends, and sees when the pipeline asks for one.
/// </summary>
public class FakeJobs
    : DispatchProxy
{
    private readonly Lock _gate = new();
    private readonly HashSet<Identifier> _ended = [];
    private Action<JobState>? _handlers;
    private IJobScheduler? _scheduler;
    private FakeJobs? _state;

    /// <summary>Called when the pipeline helps with a job; <c>true</c> says that the job has ended.</summary>
    public Func<Identifier, bool>? OnHelp { get; set; }

    /// <summary>A job that has ended while the handlers of its end still run: the wait says no, the state says yes.</summary>
    public Identifier Telling { get; set; }

    /// <summary>Called when a job is given.</summary>
    public Action<IJob>? OnSchedule { get; set; }

    public static (IJobSystem System, FakeJobs Jobs) Make()
    {
        IJobSystem system = Create<IJobSystem, FakeJobs>();
        // ReSharper disable once SuspiciousTypeConversion.Global
        var state = (FakeJobs)system;
        state._scheduler = Create<IJobScheduler, FakeJobs>();
        // ReSharper disable once SuspiciousTypeConversion.Global
        ((FakeJobs)state._scheduler)._state = state;
        return (system, state);
    }

    public static IJob Job()
    {
        var job = Identifier.New();
        IJob made = Create<IJob, FakeJob>();
        // ReSharper disable once SuspiciousTypeConversion.Global
        ((FakeJob)made).UID = job;
        return made;
    }

    /// <summary>Ends a job, and tells about it unless asked not to.</summary>
    public void End(IJob job, bool tell = true)
    {
        Action<JobState>? handlers;
        lock (_gate)
        {
            _ended.Add(job.UID);
            handlers = _handlers;
        }

        if (tell)
        {
            handlers?.Invoke(new JobState(job.UID, JobStatus.Completed));
        }
    }

    private bool Help(Identifier job)
    {
        if (OnHelp?.Invoke(job) == true)
        {
            return true;
        }

        lock (_gate)
        {
            return _ended.Contains(job);
        }
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        switch (method!.Name)
        {
            case "get_Scheduler": return _scheduler;
            case "add_Ended":
                lock (_gate) { _handlers += (Action<JobState>)args![0]!; }

                return null;
            case "remove_Ended":
                lock (_gate) { _handlers -= (Action<JobState>)args![0]!; }

                return null;
            case nameof(IJobScheduler.WaitForOnly): return _state!.Help((Identifier)args![0]!);
            case nameof(IJobScheduler.GetState):
                var job = (Identifier)args![0]!;
                return new JobState(job, job == _state!.Telling ? JobStatus.Completed : JobStatus.Running);
            case nameof(IJobScheduler.Schedule):
                _state!.OnSchedule?.Invoke((IJob)args![0]!);
                return null;
            default: throw new NotSupportedException(method.Name);
        }
    }

    /// <summary>A job of which only the identifier matters.</summary>
    public class FakeJob
        : DispatchProxy
    {
        public Identifier UID { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            return method!.Name == "get_UID" ? UID : throw new NotSupportedException(method.Name);
        }
    }
}
