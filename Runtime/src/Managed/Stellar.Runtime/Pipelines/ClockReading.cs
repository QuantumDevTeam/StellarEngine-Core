using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Pipelines;

/// <summary>
/// What one clock shows in the current run. Everything on that clock sees the same numbers for the whole run.
/// </summary>
/// <remarks>
/// <see cref="ClockReadings"/> writes it at the start of a run; <see cref="StageCalls"/> reads it to call the
/// participants. Participants of one clock share one object. It lives from run to run: <see cref="Delta"/> is
/// counted from the <see cref="Elapsed"/> of the previous one.
/// </remarks>
internal sealed class ClockReading
{
    /// <summary>
    /// The time of the clock in this run, in seconds: <c>StageContext.Time</c>.
    /// </summary>
    public double Time;

    /// <summary>
    /// How long the clock has gone by this run, in seconds. Unlike <see cref="Time"/>, nobody can set it.
    /// </summary>
    public double Elapsed;

    /// <summary>
    /// What the clock went by in this run.
    /// </summary>
    public required ITimeSource Source;

    /// <summary>
    /// How far the clock went since the previous run, in seconds: <c>StageContext.DeltaTime</c>. Shortened when the
    /// run took longer than <c>MaxDeltaTime</c>.
    /// </summary>
    public double Delta;

    /// <summary>
    /// Whether the clock runs. The participants of a paused clock are not called.
    /// </summary>
    public bool Running;

    /// <summary>
    /// How far the clock is between two fixed steps: <c>StageContext.FixedAlpha</c>. 0 until the steps of the run are
    /// made (<see cref="FixedSteps"/>).
    /// </summary>
    public double FixedAlpha;

    /// <summary>
    /// Whether the clock was read in this run. It keeps a clock with many participants from being read twice, and
    /// shows <see cref="ClockReadings.End"/> which clocks nobody needs any more.
    /// </summary>
    public bool Used;

    /// <summary>
    /// Set when the clock was dropped. A participant that still holds this object has to take a new one.
    /// </summary>
    public bool Forgotten;
}
