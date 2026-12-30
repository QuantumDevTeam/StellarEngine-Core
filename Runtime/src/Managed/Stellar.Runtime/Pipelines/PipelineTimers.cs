using Stellar.Kernel.Profiling;
using Stellar.Runtime.Timing;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// The timers of a pipeline: added from any thread, called at the start of a run, on the thread of the loop. The timers of
/// the main thread are apart: <see cref="Loops.MaintainerTimers"/>.
/// </summary>
/// <param name="name">The name of the pipeline.</param>
/// <param name="failures">Takes what the callbacks throw.</param>
internal sealed class PipelineTimers(string name, PipelineFailures failures)
{
    /// <summary>
    /// The span of the timers in the profiler.
    /// </summary>
    private readonly ProfilerMarker _marker = new($"Loop.{name}.Timers", ProfilerCategory.Loop);

    /// <summary>
    /// Guards <see cref="_timers"/>: timers are added from any thread.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    /// Every timer that has not ended. The ended and the canceled ones are dropped in <see cref="FindDue"/>.
    /// </summary>
    private readonly List<ClockTimer> _timers = [];

    /// <summary>
    /// The timers due in this run, each with how long its clock has gone. A list apart, so the callbacks run
    /// outside the lock and may add timers. Empty between runs.
    /// </summary>
    private readonly List<(ClockTimer Timer, double Elapsed)> _due = [];

    /// <summary>
    /// Adds a timer: it may run from the next run on. From any thread.
    /// </summary>
    /// <param name="timer">The timer.</param>
    public void Add(ClockTimer timer)
    {
        lock (_gate)
        {
            _timers.Add(timer);
        }
    }

    /// <summary>
    /// Has the clocks of the timers read for this run: a timer may be the only one on its clock.
    /// </summary>
    /// <param name="clocks">The clocks of the run.</param>
    public void Follow(ClockReadings clocks)
    {
        lock (_gate)
        {
            foreach (ClockTimer timer in _timers)
            {
                clocks.Follow(timer.Clock);
            }
        }
    }

    /// <summary>
    /// Drops the timers that have ended and moves the due ones to <see cref="_due"/>. A timer added after the clocks
    /// were read may have a clock this run does not know: its turn is the next run.
    /// </summary>
    /// <param name="clocks">The clocks of the run.</param>
    private void FindDue(ClockReadings clocks)
    {
        lock (_gate)
        {
            if (_timers.Count == 0)
            {
                return;
            }

            _timers.RemoveAll(static timer => !timer.IsActive);
            foreach (ClockTimer timer in _timers)
            {
                if (clocks.TryGetElapsed(timer.Clock, out double elapsed) && elapsed >= timer.DueElapsed)
                {
                    _due.Add((timer, elapsed));
                }
            }
        }
    }

    /// <summary>
    /// Runs the timers that are due. A callback may add timers, or cancel one that is due in the same run.
    /// </summary>
    /// <param name="clocks">The clocks of the run, already read.</param>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    public void Run(ClockReadings clocks, IProfilerSession? profiler)
    {
        using ProfilerScope scope = _marker.Auto(profiler);
        FindDue(clocks);

        try
        {
            foreach ((ClockTimer timer, double elapsed) in _due)
            {
                if (!timer.IsActive)
                {
                    continue;
                }

                failures.Guard(timer.Callback, $"a timer on {timer.Clock.Name}");
                timer.Ran(elapsed);
            }
        }
        finally
        {
            _due.Clear();
        }
    }
}
