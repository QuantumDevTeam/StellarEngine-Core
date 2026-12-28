using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Loop;

/// <summary>
/// What one clock shows in the current frame. Everything on that clock sees the same numbers for the whole frame.
/// </summary>
/// <remarks>
/// <see cref="LoopClocks"/> writes it at the start of a frame; <see cref="LoopPhases"/> reads it to call the
/// participants. Participants of one clock share one object. It lives from frame to frame: <see cref="Delta"/> is
/// counted from the <see cref="Elapsed"/> of the previous one.
/// </remarks>
internal sealed class ClockFrame
{
    /// <summary>
    /// The time of the clock in this frame, in seconds: <c>FrameContext.Time</c>.
    /// </summary>
    public double Time;

    /// <summary>
    /// How long the clock has run by this frame, in seconds. Unlike <see cref="Time"/>, nobody can set it.
    /// </summary>
    public double Elapsed;

    /// <summary>
    /// What the clock went by in this frame.
    /// </summary>
    public required ITimeSource Source;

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
    /// How far the clock is between two fixed steps: <c>FrameContext.FixedAlpha</c>. 0 until the steps of the frame are
    /// made (<see cref="FixedSteps"/>).
    /// </summary>
    public double FixedAlpha;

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
