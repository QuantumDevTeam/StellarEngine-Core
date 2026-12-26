using Stellar.Kernel.Timing;
using Stellar.Runtime.Timing;

namespace Stellar.Runtime.Loop;

/// <summary>
/// The clocks a loop follows, read once at the start of a frame: everything in the frame sees one time of each.
/// </summary>
/// <remarks>
/// A frame calls <see cref="Begin"/>, then <c>Follow</c> for whatever needs a clock, then <see cref="End"/>, which
/// forgets the clocks nobody follows any more. Only the thread of the loop touches it.
/// </remarks>
internal sealed class LoopClocks
{
    /// <summary>
    /// What each clock shows in this frame. The same object stays with a clock for as long as somebody follows it.
    /// </summary>
    private readonly Dictionary<IClock, ClockFrame> _frames = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// The clocks <see cref="End"/> is about to forget. Kept between frames only to allocate nothing.
    /// </summary>
    private readonly List<IClock> _unused = [];

    /// <summary>
    /// The moment of the frame on the time source: <c>now</c> of <see cref="Begin"/>.
    /// </summary>
    private double _now;

    /// <summary>
    /// What the steps of the clocks are multiplied by: below 1 when the frame took longer than <c>MaxDeltaTime</c>.
    /// </summary>
    private double _shrink;

    /// <summary>
    /// The most fixed steps a clock may ask for in one frame.
    /// </summary>
    private int _maxFixedSteps;

    /// <summary>
    /// Reads a clock at a moment of the time source. A clock of the engine is asked for exactly that moment, so all of
    /// them agree; a clock of somebody else only knows its time now.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="now">The moment, in seconds.</param>
    /// <returns>The time of the clock, in seconds.</returns>
    public static double Sample(IClock clock, double now)
    {
        return clock is Clock own ? own.TimeAt(now) : clock.Time;
    }

    /// <summary>
    /// Starts reading the clocks of a frame.
    /// </summary>
    /// <param name="now">The moment of the frame.</param>
    /// <param name="shrink">The part of the real step that counts, when the frame took too long.</param>
    /// <param name="maxFixedSteps">The most fixed steps of one frame.</param>
    public void Begin(double now, double shrink, int maxFixedSteps)
    {
        _now = now;
        _shrink = shrink;
        _maxFixedSteps = maxFixedSteps;

        foreach (ClockFrame frame in _frames.Values)
        {
            frame.Used = false;
        }
    }

    /// <summary>
    /// Finds what a clock shows, or starts following the clock: its first step is then 0.
    /// </summary>
    /// <param name="clock">The clock.</param>
    private ClockFrame FrameOf(IClock clock)
    {
        if (_frames.TryGetValue(clock, out ClockFrame? frame))
        {
            return frame;
        }

        frame = new ClockFrame { Time = Sample(clock, _now) };
        _frames[clock] = frame;
        return frame;
    }

    /// <summary>
    /// Works out how many fixed steps fit into the frame, and keeps the rest of the time for the next one.
    /// </summary>
    /// <param name="frame">The clock in this frame, its step and delta already read.</param>
    private void StepFixed(ClockFrame frame)
    {
        if (frame.FixedStep <= 0 || !frame.Running)
        {
            frame.FixedSteps = frame.Running ? 1 : 0;
            return;
        }

        frame.Accumulator += frame.Delta;
        frame.FixedSteps = (int)Math.Min(Math.Floor(frame.Accumulator / frame.FixedStep), _maxFixedSteps);
        frame.Accumulator -= frame.FixedSteps * frame.FixedStep;

        // Too far behind: drop what cannot be caught up, instead of slowing down every next frame
        if (frame.FixedSteps == _maxFixedSteps && frame.Accumulator > frame.FixedStep)
        {
            frame.Accumulator = frame.FixedStep;
        }
    }

    /// <summary>
    /// Reads a clock into its frame, once a frame however many follow it.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="frame">Where to write.</param>
    private void Read(IClock clock, ClockFrame frame)
    {
        if (frame.Used)
        {
            return;
        }

        frame.Used = true;

        double time = Sample(clock, _now);
        frame.Delta = Math.Max(0, time - frame.Time) * _shrink;
        frame.Time = time;
        frame.Running = clock.IsRunning;
        frame.FixedStep = clock.EffectiveFixedStep;
        StepFixed(frame);
    }

    /// <summary>
    /// Reads the clock of a participant and gives it the result (<see cref="Participant.Frame"/>). The participant
    /// keeps it, so the next frames need no lookup.
    /// </summary>
    /// <param name="participant">The participant.</param>
    public void Follow(Participant participant)
    {
        ClockFrame? frame = participant.Frame;
        if (frame is null || frame.Forgotten)
        {
            participant.Frame = frame = FrameOf(participant.Clock);
        }

        Read(participant.Clock, frame);
    }

    /// <summary>
    /// Reads a clock nobody else may follow: the one of a timer.
    /// </summary>
    /// <param name="clock">The clock.</param>
    public void Follow(IClock clock)
    {
        Read(clock, FrameOf(clock));
    }

    /// <summary>
    /// Forgets the clocks nobody followed in this frame, and their accumulated steps with them.
    /// </summary>
    public void End()
    {
        foreach ((IClock clock, ClockFrame frame) in _frames)
        {
            if (!frame.Used)
            {
                _unused.Add(clock);
            }
        }

        if (_unused.Count == 0)
        {
            return;
        }

        foreach (IClock clock in _unused)
        {
            if (_frames.Remove(clock, out ClockFrame? frame))
            {
                frame.Forgotten = true;
            }
        }

        _unused.Clear();
    }

    /// <summary>
    /// Finds the time of a clock in this frame.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="time">Its time, in seconds; 0 when it is not found.</param>
    /// <returns><c>false</c> for a clock that was not followed when the frame began.</returns>
    public bool TryGetTime(IClock clock, out double time)
    {
        bool found = _frames.TryGetValue(clock, out ClockFrame? frame);
        time = found ? frame!.Time : 0;
        return found;
    }
}
