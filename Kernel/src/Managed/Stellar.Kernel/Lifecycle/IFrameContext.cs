using Stellar.Kernel.Data.Context;
using Stellar.Kernel.Timing;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// What a participant gets in a phase.
/// </summary>
/// <remarks>
/// The times are those of the clock of the participant (the one it was added with): a participant on a paused or
/// slowed clock gets what that clock gives, the others are not affected.
/// </remarks>
public interface IFrameContext
    : IContext
{
    /// <summary>
    /// Gets the phase being executed.
    /// </summary>
    FramePhase Phase { get; }

    /// <summary>
    /// Gets the number of the current frame (<see cref="IPhases.Index"/>).
    /// </summary>
    ulong FrameIndex { get; }

    /// <summary>
    /// Gets the time the clock of the participant advanced since the previous frame, in its seconds.
    /// </summary>
    double DeltaTime { get; }

    /// <summary>
    /// Gets the time since the previous frame, in seconds of the time source of
    /// <see cref="ITimers.Clock"/> of the phases: no scale, no
    /// pause.
    /// </summary>
    double UnscaledDeltaTime { get; }

    /// <summary>
    /// Gets the time of the clock of the participant at this frame.
    /// </summary>
    double Time { get; }

    /// <summary>
    /// Gets how far the clock of the participant is between its last fixed step and the next one, from 0 to 1. What
    /// moves in fixed steps is drawn smoothly at <c>previous + (current - previous) * FixedAlpha</c>.
    /// </summary>
    /// <value>0 in <see cref="FramePhase.PreUpdate"/>, before the steps of the frame, and when nobody makes fixed steps
    /// on that clock.</value>
    double FixedAlpha { get; }

    /// <summary>
    /// Gets the clock of the participant.
    /// </summary>
    IClock Clock { get; }

    /// <summary>
    /// Gets who runs the phase.
    /// </summary>
    IPhases Phases { get; }
}
