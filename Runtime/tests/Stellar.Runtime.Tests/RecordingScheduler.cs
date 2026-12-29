using System.Reflection;

using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;

namespace Stellar.Runtime.Tests;

/// <summary>
/// A job system that only answers when a loop asks for the jobs due before a stage.
/// </summary>
public class RecordingScheduler
    : DispatchProxy
{
    private Func<PipelineStage, bool> _wait = _ => true;
    private IJobScheduler? _scheduler;

    public static IJobSystem System(Func<PipelineStage, bool> wait)
    {
        IJobScheduler scheduler = Create<IJobScheduler, RecordingScheduler>();
        // ReSharper disable once SuspiciousTypeConversion.Global
        ((RecordingScheduler)scheduler)._wait = wait;

        IJobSystem system = Create<IJobSystem, RecordingScheduler>();
        // ReSharper disable once SuspiciousTypeConversion.Global
        ((RecordingScheduler)system)._scheduler = scheduler;
        return system;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        return method!.Name switch
        {
            "get_Scheduler" => _scheduler,
            nameof(IJobScheduler.WaitForDeadline) => _wait((PipelineStage)args![0]!),
            _ => throw new NotSupportedException(method.Name)
        };
    }
}
