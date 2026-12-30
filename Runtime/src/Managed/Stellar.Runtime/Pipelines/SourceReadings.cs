using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// The moments of one run: every time source is asked once, so the clocks of one source agree for the whole run.
/// </summary>
/// <remarks>Only the caller of the pipeline touches it.</remarks>
internal sealed class SourceReadings
{
    private Dictionary<ITimeSource, double> _current = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// The moments of the run before. A source nobody read then is not here: its step is not known.
    /// </summary>
    private Dictionary<ITimeSource, double> _previous = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Starts a run.
    /// </summary>
    public void Begin()
    {
        (_previous, _current) = (_current, _previous);
        _current.Clear();
    }

    /// <summary>
    /// Gets the moment of the run on a time source.
    /// </summary>
    /// <param name="source">The source.</param>
    public double Of(ITimeSource source)
    {
        if (!_current.TryGetValue(source, out double now))
        {
            now = source.Now;
            _current[source] = now;
        }

        return now;
    }

    /// <summary>
    /// Gets how far a time source went since the previous run; 0 if it was not read then.
    /// </summary>
    /// <param name="source">The source.</param>
    public double StepOf(ITimeSource source)
    {
        return _previous.TryGetValue(source, out double before) ? Math.Max(0, Of(source) - before) : 0;
    }

    /// <summary>
    /// Reads a clock at the moment of the run.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="elapsed">How long it has run.</param>
    /// <param name="time">Its time.</param>
    /// <returns>The source it goes by.</returns>
    public ITimeSource Read(IClock clock, out double elapsed, out double time)
    {
        ITimeSource source;

        do
        {
            source = clock.Source;
            double now = Of(source);
            elapsed = clock.ElapsedAt(now);
            time = clock.TimeAt(now);
        }
        while (!ReferenceEquals(source, clock.Source)); // Another thread gave it another source meanwhile: once more

        return source;
    }
}
