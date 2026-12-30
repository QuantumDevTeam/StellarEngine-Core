using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// The fixed steps of one clock: how many are made, when the next one is due, and who makes them.
/// </summary>
/// <param name="clock">The clock.</param>
/// <remarks>
/// It does not add up the times of the runs: a step has a number, and its moment is worked out from that number. So the
/// moments are the same at any frame rate, and no error piles up. <see cref="FixedSteps"/> keeps one for each clock
/// somebody makes fixed steps on; it starts from step 1 again if everyone leaves the clock and comes back.
/// </remarks>
internal sealed class StepClock(IClock clock)
{
    /// <summary>
    /// Moments closer than this, in seconds, are one moment. Two clocks that step together may differ in the last bits,
    /// and which of them comes first must not hang on that.
    /// </summary>
    private const double Tolerance = 1e-9;

    /// <summary>
    /// How long the clock had run when the steps began to count; not a number until the first <see cref="Read"/>. Moves
    /// on when time is dropped.
    /// </summary>
    private double _origin = double.NaN;

    /// <summary>
    /// The number of the step at which <see cref="Length"/> last changed.
    /// </summary>
    private ulong _baseStep;

    /// <summary>
    /// The moment of <see cref="_baseStep"/>.
    /// </summary>
    private double _baseTime;

    /// <summary>
    /// How long the clock has run (<see cref="IClock.Elapsed"/>) at the last <see cref="Read"/>.
    /// </summary>
    private double _now;

    /// <summary>
    /// How fast the clock ran at the last <see cref="Read"/>, compared with its time source.
    /// </summary>
    private double _rate;

    /// <summary>
    /// Gets the clock.
    /// </summary>
    public IClock Clock { get; } = clock;

    /// <summary>
    /// Gets or sets those who make the steps, in the order they are called.
    /// </summary>
    public Participant[] Participants { get; set; } = [];

    /// <summary>
    /// Gets the number of the last step made; 0 before the first one.
    /// </summary>
    public ulong Step { get; private set; }

    /// <summary>
    /// Gets how many steps were made since the last <see cref="Read"/>.
    /// </summary>
    public int Made { get; private set; }

    /// <summary>
    /// Gets the length of a step, in seconds of the clock; 0 when the clock has no fixed step.
    /// </summary>
    public double Length { get; private set; }

    /// <summary>
    /// Gets the seconds of the clock dropped so far, because the steps could not keep up.
    /// </summary>
    public double Dropped { get; private set; }

    /// <summary>
    /// Gets the moment of the last step made, in seconds since the steps began.
    /// </summary>
    public double Time => TimeOf(Step);

    /// <summary>
    /// Gets how long ago the next step was due, in seconds of the time source; negative when it is still ahead.
    /// </summary>
    private double Lateness => _rate > 0 && Length > 0
        ? (_now - _origin - TimeOf(Step + 1)) / _rate
        : double.NegativeInfinity;

    /// <summary>
    /// Gets whether the next step is due. Looks at the clock itself, so a pause made in a step holds the very next one.
    /// </summary>
    public bool IsDue => Lateness >= -Tolerance && Clock.IsRunning;

    /// <summary>
    /// Gets how far the clock is between the last step and the next one, from 0 to 1.
    /// </summary>
    public double Alpha => Length > 0 ? Math.Clamp((_now - _origin - Time) / Length, 0, 1) : 0;

    /// <summary>
    /// Works out the moment of a step from its number.
    /// </summary>
    /// <param name="step">The number.</param>
    private double TimeOf(ulong step)
    {
        return _baseTime + (step - _baseStep) * Length;
    }

    /// <summary>
    /// Takes another length for the steps to come. Those already made keep their moments.
    /// </summary>
    /// <param name="length">The length, in seconds of the clock.</param>
    private void ChangeLength(double length)
    {
        _baseTime = Time;
        _baseStep = Step;
        Length = length;
    }

    /// <summary>
    /// Reads the clock. The first time, the steps begin to count from there.
    /// </summary>
    /// <param name="sources">What time it is.</param>
    public void Read(SourceReadings sources)
    {
        _now = sources.Read(Clock, Clock.Source).Elapsed;
        _rate = Clock.Rate;
        Made = 0;

        double length = Clock.EffectiveFixedStep;

        // Without a step there is nothing to catch up with later
        if (double.IsNaN(_origin) || Length <= 0)
        {
            _origin = _now - Time;
        }

        // ReSharper disable once CompareOfFloatsByEqualityOperator
        if (length != Length)
        {
            ChangeLength(length);
        }
    }

    /// <summary>
    /// Goes on to the next step: it is the one to be made now.
    /// </summary>
    public void Advance()
    {
        Step++;
        Made++;
    }

    /// <summary>
    /// Tells whether the next step here comes before the next one of another clock.
    /// </summary>
    /// <param name="other">The other clock.</param>
    public bool IsBefore(StepClock other)
    {
        return Lateness > other.Lateness + Tolerance;
    }

    /// <summary>
    /// Drops the whole steps still due: they cannot be caught up. The steps go on from here with the next number,
    /// behind the clock by that time.
    /// </summary>
    public void DropRest()
    {
        double lost = Math.Floor((_now - _origin - Time) / Length) * Length;
        if (lost > 0)
        {
            _origin += lost;
            Dropped += lost;
        }
    }
}
