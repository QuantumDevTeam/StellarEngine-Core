using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// What a profiler sees of the runs of a pipeline: their span and index, and what they allocate and collect.
/// </summary>
/// <param name="name">The name of the pipeline.</param>
internal sealed class PipelineProfile(string name)
{
    /// <summary>
    /// Bytes the thread allocated during a run.
    /// </summary>
    private static readonly ProfilerCounter Allocated = new("Memory.AllocatedInFrame", ProfilerCategory.Memory);

    /// <summary>
    /// Garbage collections of generation 0 since the process started.
    /// </summary>
    private static readonly ProfilerCounter Collections = new("Memory.Gen0Collections", ProfilerCategory.Memory);

    /// <summary>
    /// The span of a whole run, named after the pipeline.
    /// </summary>
    private readonly ProfilerMarker _frame = new($"Loop.{name}", ProfilerCategory.Loop);

    /// <summary>
    /// What the thread had allocated when the run began.
    /// </summary>
    private long _allocated;

    /// <summary>
    /// The thread the run began on.
    /// </summary>
    private int _thread;

    /// <summary>
    /// Marks the start of a run.
    /// </summary>
    /// <param name="profiler">The recording, or <c>null</c>.</param>
    /// <param name="runIndex">The run.</param>
    /// <returns>The span of the run, to be disposed at its end.</returns>
    public ProfilerScope Begin(IProfilerSession? profiler, ulong runIndex)
    {
        if (profiler is null)
        {
            return default;
        }

        profiler.Write(ProfilerEvent.Now(_frame.Id, ProfilerEventKind.Frame, (long)runIndex));
        _thread = Environment.CurrentManagedThreadId;
        _allocated = GC.GetAllocatedBytesForCurrentThread();
        return _frame.Auto(profiler);
    }

    /// <summary>
    /// Counts what the run allocated and collected. Called at its end.
    /// </summary>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    public void Count(IProfilerSession? profiler)
    {
        if (profiler is null)
        {
            return;
        }

        // A loop without a thread of its own may end a run on another one: the difference would mean nothing
        if (_thread == Environment.CurrentManagedThreadId)
        {
            Allocated.Set(profiler, GC.GetAllocatedBytesForCurrentThread() - _allocated);
        }

        Collections.Set(profiler, GC.CollectionCount(0));
    }
}
