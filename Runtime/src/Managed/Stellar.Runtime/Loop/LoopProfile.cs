using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Loop;

/// <summary>
/// What a profiler sees of the frames of a loop: their span and index, and what they allocate and collect.
/// </summary>
/// <param name="name">The name of the loop.</param>
internal sealed class LoopProfile(string name)
{
    /// <summary>
    /// Bytes the thread of the loop allocated during a frame.
    /// </summary>
    private static readonly ProfilerCounter Allocated = new("Memory.AllocatedInFrame", ProfilerCategory.Memory);

    /// <summary>
    /// Garbage collections of generation 0 since the process started.
    /// </summary>
    private static readonly ProfilerCounter Collections = new("Memory.Gen0Collections", ProfilerCategory.Memory);

    /// <summary>
    /// The span of a whole frame, named after the loop.
    /// </summary>
    private readonly ProfilerMarker _frame = new($"Loop.{name}", ProfilerCategory.Loop);

    /// <summary>
    /// What the thread had allocated when the frame began.
    /// </summary>
    private long _allocated;

    /// <summary>
    /// Marks the start of a frame.
    /// </summary>
    /// <param name="profiler">The recording, or <c>null</c>.</param>
    /// <param name="frameIndex">The frame.</param>
    /// <returns>The span of the frame, to be disposed at its end.</returns>
    public ProfilerScope Begin(IProfilerSession? profiler, ulong frameIndex)
    {
        if (profiler is null)
        {
            return default;
        }

        profiler.Write(ProfilerEvent.Now(_frame.Id, ProfilerEventKind.Frame, (long)frameIndex));
        _allocated = GC.GetAllocatedBytesForCurrentThread();
        return _frame.Auto(profiler);
    }

    /// <summary>
    /// Counts what the frame allocated and collected. Called at its end.
    /// </summary>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    public void Count(IProfilerSession? profiler)
    {
        if (profiler is null)
        {
            return;
        }

        Allocated.Set(profiler, GC.GetAllocatedBytesForCurrentThread() - _allocated);
        Collections.Set(profiler, GC.CollectionCount(0));
    }
}
