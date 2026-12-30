using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// The clocks somebody follows, read once at the start of a run: everything in the run sees one time of each.
/// </summary>
/// <remarks>
/// A run calls <see cref="Begin"/>, then <see cref="ReadFollowed"/> and <see cref="Follow"/> for whatever needs a clock, then <see cref="End"/>, which
/// forgets the clocks nobody follows any more. Only the caller of the pipeline touches it.
/// </remarks>
internal sealed class ClockReadings
{
    /// <summary>
    /// What each clock shows in this run. The same object stays with a clock for as long as somebody follows it.
    /// </summary>
    private readonly Dictionary<IClock, ClockReading> _readings = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// The clocks <see cref="End"/> is about to forget. Kept between runs only to allocate nothing.
    /// </summary>
    private readonly List<IClock> _unused = [];

    /// <summary>
    /// The clocks of the participants, each once.
    /// </summary>
    private readonly List<ClockReading> _followed = [];

    /// <summary>
    /// What time it is in the run: <c>sources</c> of <see cref="Begin"/>.
    /// </summary>
    private SourceReadings _sources = new();

    /// <summary>
    /// The longest step a time source may make in a run; 0 for no limit.
    /// </summary>
    private double _maxDelta;

    /// <summary>
    /// Starts reading the clocks of a run.
    /// </summary>
    /// <param name="sources">What time it is in the run.</param>
    /// <param name="maxDelta"><c>MaxDeltaTime</c> of the pipeline.</param>
    public void Begin(SourceReadings sources, double maxDelta)
    {
        _sources = sources;
        _maxDelta = maxDelta;

        foreach (ClockReading reading in _readings.Values)
        {
            reading.Used = false;
        }
    }

    /// <summary>
    /// Finds what a clock shows, or starts following the clock: its first step is then 0.
    /// </summary>
    /// <param name="clock">The clock.</param>
    private ClockReading ReadingOf(IClock clock)
    {
        if (_readings.TryGetValue(clock, out ClockReading? reading))
        {
            return reading;
        }

        ClockState state = _sources.Read(clock, clock.Source);
        reading = new ClockReading { Clock = clock, Source = state.Source, Elapsed = state.Elapsed };
        _readings[clock] = reading;
        return reading;
    }

    /// <summary>
    /// Finds the part of a step that counts: below 1 when the run took longer than <c>MaxDeltaTime</c>.
    /// </summary>
    /// <param name="source">The time source of the step.</param>
    private double Shrink(ITimeSource source)
    {
        double step = _sources.StepOf(source);
        return _maxDelta > 0 && step > _maxDelta ? _maxDelta / step : 1;
    }

    /// <summary>
    /// Takes the reading of a clock, once a run however many follow it.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="reading">Where to write.</param>
    private void Read(IClock clock, ClockReading reading)
    {
        if (reading.Used)
        {
            return;
        }

        reading.Used = true;

        // The step is what the clock ran: a time or a source set meanwhile is not a step
        ClockState state = _sources.Read(clock, reading.Source);
        double shrink = Shrink(state.Source);
        if (!ReferenceEquals(state.Source, reading.Source))
        {
            // It ran by the one before for a part of the step
            shrink = Math.Min(shrink, Shrink(reading.Source));
        }

        reading.Delta = Math.Max(0, state.Elapsed - reading.Elapsed) * shrink;
        reading.Elapsed = state.Elapsed;
        reading.Time = state.Time;
        reading.Source = state.Source;
        reading.Running = state.IsRunning;
        reading.FixedAlpha = 0;
    }

    /// <summary>
    /// Finds the clocks of the participants again: some came or left. Between two changes each clock is read once a run,
    /// however many participants it has.
    /// </summary>
    /// <param name="participants">Everyone in the pipeline.</param>
    public void Regroup(List<Participant> participants)
    {
        foreach (Participant participant in participants)
        {
            participant.Reading = ReadingOf(participant.Clock);
        }

        _followed.Clear();
        _followed.AddRange(participants.Select(participant => participant.Reading!).Distinct());
    }

    /// <summary>
    /// Reads the clocks of the participants.
    /// </summary>
    public void ReadFollowed()
    {
        foreach (ClockReading reading in _followed)
        {
            Read(reading.Clock, reading);
        }
    }

    /// <summary>
    /// Reads a clock nobody else may follow: the one of a timer.
    /// </summary>
    /// <param name="clock">The clock.</param>
    public void Follow(IClock clock)
    {
        Read(clock, ReadingOf(clock));
    }

    /// <summary>
    /// Forgets the clocks nobody followed in this run.
    /// </summary>
    public void End()
    {
        foreach ((IClock clock, ClockReading reading) in _readings)
        {
            if (!reading.Used)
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
            _readings.Remove(clock);
        }

        _unused.Clear();
    }

    /// <summary>
    /// Finds how long a clock has gone by this run.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="elapsed">Its seconds; 0 when it is not found.</param>
    /// <returns><c>false</c> for a clock that was not followed when the run began.</returns>
    public bool TryGetElapsed(IClock clock, out double elapsed)
    {
        bool found = _readings.TryGetValue(clock, out ClockReading? reading);
        elapsed = found ? reading!.Elapsed : 0;
        return found;
    }
}
