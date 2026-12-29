using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Phasing;

/// <summary>
/// The clocks somebody follows, read once at the start of a frame: everything in the frame sees one time of each.
/// </summary>
/// <remarks>
/// A frame calls <see cref="Begin"/>, then <c>Follow</c> for whatever needs a clock, then <see cref="End"/>, which
/// forgets the clocks nobody follows any more. Only the caller of the phases touches it.
/// </remarks>
internal sealed class PhaseClocks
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
    /// What time it is in the frame: <c>moments</c> of <see cref="Begin"/>.
    /// </summary>
    private FrameMoments _moments = new();

    /// <summary>
    /// The longest step a time source may make in a frame; 0 for no limit.
    /// </summary>
    private double _maxDelta;

    /// <summary>
    /// Starts reading the clocks of a frame.
    /// </summary>
    /// <param name="moments">What time it is in the frame.</param>
    /// <param name="maxDelta"><c>MaxDeltaTime</c> of the phases.</param>
    public void Begin(FrameMoments moments, double maxDelta)
    {
        _moments = moments;
        _maxDelta = maxDelta;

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

        ITimeSource source = _moments.Read(clock, out double elapsed, out _);
        frame = new ClockFrame { Source = source, Elapsed = elapsed };
        _frames[clock] = frame;
        return frame;
    }

    /// <summary>
    /// Finds the part of a step that counts: below 1 when the frame took longer than <c>MaxDeltaTime</c>.
    /// </summary>
    /// <param name="source">The time source of the step.</param>
    private double Shrink(ITimeSource source)
    {
        double step = _moments.StepOf(source);
        return _maxDelta > 0 && step > _maxDelta ? _maxDelta / step : 1;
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

        // The step is what the clock ran: a time or a source set meanwhile is not a step
        ITimeSource source = _moments.Read(clock, out double elapsed, out double time);
        double shrink = Shrink(source);
        if (!ReferenceEquals(source, frame.Source))
        {
            // It ran by the one before for a part of the step
            shrink = Math.Min(shrink, Shrink(frame.Source));
        }

        frame.Delta = Math.Max(0, elapsed - frame.Elapsed) * shrink;
        frame.Elapsed = elapsed;
        frame.Time = time;
        frame.Source = source;
        frame.Running = clock.IsRunning;
        frame.FixedAlpha = 0;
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
    /// Forgets the clocks nobody followed in this frame.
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
    /// Finds how long a clock has run by this frame.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="elapsed">Its seconds; 0 when it is not found.</param>
    /// <returns><c>false</c> for a clock that was not followed when the frame began.</returns>
    public bool TryGetElapsed(IClock clock, out double elapsed)
    {
        bool found = _frames.TryGetValue(clock, out ClockFrame? frame);
        elapsed = found ? frame!.Elapsed : 0;
        return found;
    }
}
