using Stellar.Runtime.Timing;

namespace Stellar.Runtime.Phasing;

/// <summary>
/// The timers of the phases. They are added from any thread and run at the start of a frame, on the thread of the caller.
/// </summary>
/// <param name="failures">Takes what the callbacks throw.</param>
internal sealed class PhaseTimers(PhaseFailures failures)
{
    /// <summary>
    /// Guards <see cref="_timers"/>: timers are added from any thread.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    /// Every timer that has not ended. The ended and the canceled ones are dropped in <see cref="FindDue"/>.
    /// </summary>
    private readonly List<ClockTimer> _timers = [];

    /// <summary>
    /// The timers to run in this frame, each with how long its clock has run. A list apart, so the callbacks run
    /// outside the lock and may add timers. Empty between frames.
    /// </summary>
    private readonly List<(ClockTimer Timer, double Elapsed)> _due = [];

    /// <summary>
    /// Adds a timer: it may run from the next frame on. From any thread.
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
    /// Has the clocks of the timers read for this frame: a timer may be the only one on its clock.
    /// </summary>
    /// <param name="clocks">The clocks of the frame.</param>
    public void Follow(PhaseClocks clocks)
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
    /// were read may have a clock this frame does not know: its turn is the next frame.
    /// </summary>
    /// <param name="clocks">The clocks of the frame.</param>
    private void FindDue(PhaseClocks clocks)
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
    /// Runs the timers that are due. A callback may add timers, or cancel one that is due in the same frame.
    /// </summary>
    /// <param name="clocks">The clocks of the frame, already read.</param>
    public void Run(PhaseClocks clocks)
    {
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
