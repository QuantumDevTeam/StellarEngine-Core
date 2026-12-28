using Stellar.Kernel.Data.Context;
using Stellar.Kernel.Timing;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// What a participant of a main loop gets in a fixed step.
/// </summary>
/// <remarks>
/// It says nothing about the frame that happened to run the step: neither its number nor the real time. What is
/// worked out from this context alone comes out the same at any frame rate.
/// </remarks>
public interface IFixedContext
    : IContext
{
    /// <summary>
    /// Gets the number of the step: 1 for the first one, one more for each next, without gaps. The participants of one
    /// clock share it.
    /// </summary>
    ulong Step { get; }

    /// <summary>
    /// Gets the moment the step stands for, in seconds since the steps of the clock began: <see cref="Step"/> times
    /// <see cref="DeltaTime"/>, for as long as the fixed step of the clock does not change.
    /// </summary>
    double Time { get; }

    /// <summary>
    /// Gets the length of the step, in seconds of the clock (<see cref="IClock.EffectiveFixedStep"/>).
    /// </summary>
    double DeltaTime { get; }

    /// <summary>
    /// Gets the clock of the participant.
    /// </summary>
    IClock Clock { get; }

    /// <summary>
    /// Gets the loop running the step.
    /// </summary>
    IMainLoop Loop { get; }
}
