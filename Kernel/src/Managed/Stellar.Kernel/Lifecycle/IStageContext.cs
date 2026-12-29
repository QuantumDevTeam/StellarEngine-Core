using Stellar.Kernel.Data.Context;
using Stellar.Kernel.Timing;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// What a participant gets in a stage.
/// </summary>
/// <remarks>
/// The times are those of the clock of the participant (the one it was added with): a participant on a paused or
/// slowed clock gets what that clock gives, the others are not affected.
/// </remarks>
public interface IStageContext
    : IContext
{
    /// <summary>
    /// Gets the stage being executed.
    /// </summary>
    PipelineStage Stage { get; }

    /// <summary>
    /// Gets the number of the current run (<see cref="IPipeline.Index"/>).
    /// </summary>
    ulong RunIndex { get; }

    /// <summary>
    /// Gets the time the clock of the participant advanced since the previous run, in its seconds.
    /// </summary>
    double DeltaTime { get; }

    /// <summary>
    /// Gets the time since the previous run, in seconds of the time source of
    /// <see cref="ITimers.Clock"/> of the pipeline: no scale, no
    /// pause.
    /// </summary>
    double UnscaledDeltaTime { get; }

    /// <summary>
    /// Gets the time of the clock of the participant at this run.
    /// </summary>
    double Time { get; }

    /// <summary>
    /// Gets how far the clock of the participant is between its last fixed step and the next one, from 0 to 1. What
    /// moves in fixed steps is drawn smoothly at <c>previous + (current - previous) * FixedAlpha</c>.
    /// </summary>
    /// <value>0 in <see cref="PipelineStage.PreUpdate"/>, before the steps of the run, and when nobody makes fixed steps
    /// on that clock.</value>
    double FixedAlpha { get; }

    /// <summary>
    /// Gets the clock of the participant.
    /// </summary>
    IClock Clock { get; }

    /// <summary>
    /// Gets who runs the stage.
    /// </summary>
    IPipeline Pipeline { get; }
}
