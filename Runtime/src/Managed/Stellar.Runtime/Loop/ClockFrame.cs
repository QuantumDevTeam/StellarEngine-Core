namespace Stellar.Runtime.Loop;

/// <summary>
/// What one clock shows in the current frame. Everything on that clock sees the same numbers for the whole frame.
/// </summary>
/// <remarks>
/// <see cref="LoopClocks"/> writes it at the start of a frame; <see cref="LoopPhases"/> reads it to call the
/// participants. Participants of one clock share one object. It lives from frame to frame, because
/// <see cref="Accumulator"/> does.
/// </remarks>
internal sealed class ClockFrame
{
    /// <summary>
    /// The time of the clock in this frame, in seconds: <c>FrameContext.Time</c>.
    /// </summary>
    public double Time;

    /// <summary>
    /// How far the clock went since the previous frame, in seconds: <c>FrameContext.DeltaTime</c>. Shortened when the
    /// frame took longer than <c>MaxDeltaTime</c>.
    /// </summary>
    public double Delta;

    /// <summary>
    /// Whether the clock runs. The participants of a paused clock are not called.
    /// </summary>
    public bool Running;

    /// <summary>
    /// The length of one fixed step, in seconds; 0 when the clock has none: then there is one fixed update a frame, as
    /// long as <see cref="Delta"/>.
    /// </summary>
    public double FixedStep;

    /// <summary>
    /// The time not yet spent on fixed steps, in seconds: it is carried into the next frame.
    /// </summary>
    public double Accumulator;

    /// <summary>
    /// How many times <c>FixedUpdate</c> is called in this frame: 0, 1 or several.
    /// </summary>
    public int FixedSteps;

    /// <summary>
    /// Whether the clock was read in this frame. It keeps a clock with many participants from being read twice, and
    /// shows <see cref="LoopClocks.End"/> which clocks nobody needs any more.
    /// </summary>
    public bool Used;

    /// <summary>
    /// Set when the loop has dropped the clock. A participant that still holds this object has to take a new one.
    /// </summary>
    public bool Forgotten;
}
