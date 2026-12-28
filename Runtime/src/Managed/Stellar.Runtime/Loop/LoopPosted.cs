using System.Diagnostics;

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
/// <param name="catcher">Catches what the work throws.</param>
/// <param name="control">The control of the engine.</param>
internal sealed class LoopPosted(
    MainLoop loop, MainThreadDispatcher dispatcher, bool owns, Catcher catcher, EngineControl control)
{
    /// <summary>
    /// The span of the posted work in the profiler.
    /// </summary>
    private static readonly ProfilerMarker Marker = new("Loop.Posted", ProfilerCategory.Jobs);

    /// <summary>
    /// How long the loop sleeps at most on a clock of its own before it looks at it again: nobody tells how that clock
    /// will go.
    /// </summary>
    private const double Slice = 0.01;

    /// <summary>
    /// The clock <see cref="_frame"/> is counted on; <c>null</c> for the machine.
    /// </summary>
    private IClock? _pace;

    /// <summary>
    /// When the last frame was due. The next one is counted from here, not from its end, so the lengths of the frames
    /// do not add up to a drift.
    /// </summary>
    private double _frame;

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

    // The seconds the frames are counted in. The machine does not wait for the time sources: one that stands, or moves
    // only with the frames, would never let the next frame come
    private double Now => _pace?.Elapsed ?? Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>
    /// Counts the frames on the clock the loop has now, if it was given another one. The next frame is then counted
    /// from this moment.
    /// </summary>
    private void FollowPace()
    {
        IClock? pace = loop.PaceClock is { IsRemoved: false } clock ? clock : null;
        if (!ReferenceEquals(pace, _pace))
        {
            _pace = pace;
            _frame = Now;
        }
    }

    /// <summary>
    /// Says that the first frame starts now.
    /// </summary>
    public void Start()
    {
        FollowPace();
        _frame = Now;
    }

    // How long to sleep, at most a second: a rate next to nothing asks for a wait no system can make
    private TimeSpan SleepFor(double remaining)
    {
        double seconds = _pace is null
            ? Math.Min(remaining, 1)
            : Math.Min(_pace.Rate > 0 ? remaining / _pace.Rate : Slice, Slice);
        return TimeSpan.FromSeconds(seconds);
    }

    /// <summary>
    /// Waits until the next frame is due, running the work posted meanwhile: a <c>Post</c> does not have to wait for a
    /// frame. The frame rate and the clock are looked at all the time, so a change made meanwhile counts at once.
    /// </summary>
    public void WaitForFrame()
    {
        double duration = 0;

        while (!loop.IsStopRequested)
        {
            FollowPace();

            double frameRate = loop.TargetFrameRate;
            duration = frameRate > 0 ? 1 / frameRate : 0;

            double remaining = _frame + duration - Now;
            if (duration <= 0 || remaining <= 0)
            {
                break;
            }

            if (dispatcher.WaitForWork(SleepFor(remaining)) && owns)
            {
                Drain();
            }
        }

        // Late by more than a frame: the missed ones are not run
        double now = Now;
        double due = _frame + duration;
        _frame = due < now - duration ? now : due;
    }
}
