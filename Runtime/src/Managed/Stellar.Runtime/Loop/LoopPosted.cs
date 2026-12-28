using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Profiling;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Loop;

/// <summary>
/// The work posted to the thread of a loop: run at the start of a frame, and while the loop waits for the next one.
/// </summary>
/// <param name="loop">The loop.</param>
/// <param name="dispatcher">The dispatcher of its thread.</param>
/// <param name="owns">Whether the loop runs the work; an attached one leaves it to its host.</param>
/// <param name="source">Where the time comes from.</param>
/// <param name="catcher">Catches what the work throws.</param>
/// <param name="control">The control of the engine.</param>
internal sealed class LoopPosted(
    MainLoop loop, MainThreadDispatcher dispatcher, bool owns, ITimeSource source, Catcher catcher,
    EngineControl control)
{
    /// <summary>
    /// The span of the posted work in the profiler.
    /// </summary>
    private static readonly ProfilerMarker Marker = new("Loop.Posted", ProfilerCategory.Jobs);

    /// <summary>
    /// Runs what is in the queue now, and stops the engine if a failure in it demands that.
    /// </summary>
    private void Drain()
    {
        if (dispatcher.Drain(catcher, CatchLevel.MainLoop))
        {
            control.RequestStop(StopReason.CriticalError);
        }
    }

    /// <summary>
    /// Runs the work posted since the previous frame. An attached loop does nothing: its host runs it.
    /// </summary>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    public void Run(IProfilerSession? profiler)
    {
        if (!owns)
        {
            return;
        }

        using ProfilerScope scope = Marker.Auto(profiler);
        Drain();
    }

    /// <summary>
    /// Waits until the next frame is due, running the work posted meanwhile: a <c>Post</c> does not have to wait for a
    /// frame.
    /// </summary>
    /// <param name="nextFrame">When the next frame is due, in seconds of the time source.</param>
    /// <param name="frameDuration">How long a frame lasts, in seconds.</param>
    /// <returns>When it starts: now, if the loop is late by more than a frame, so the missed ones are not run.</returns>
    public double WaitForFrame(double nextFrame, double frameDuration)
    {
        while (!loop.IsStopRequested)
        {
            double remaining = nextFrame - source.Now;
            if (remaining <= 0)
            {
                break;
            }

            if (dispatcher.WaitForWork(TimeSpan.FromSeconds(remaining)) && owns)
            {
                Drain();
            }
        }

        double now = source.Now;
        return nextFrame < now - frameDuration ? now : nextFrame;
    }
}
