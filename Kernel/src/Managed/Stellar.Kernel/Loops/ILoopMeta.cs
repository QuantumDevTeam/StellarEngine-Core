using System;

using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Loops;

/// <summary>
/// The settings and the state of a loop. A kind of loop adds settings of its own.
/// </summary>
/// <remarks>The name in the label is unique among the loops that run in one engine.</remarks>
public interface ILoopMeta
    : IMetaQuant, ILabeled
{
    /// <summary>
    /// Gets or sets where the loop runs. Read when the loop starts: a change counts from the next start.
    /// </summary>
    LoopPlacement Placement { get; set; }

    /// <summary>
    /// Gets or sets how the thread of the loop waits; <see cref="IdleMode.Maintainer"/> by default. A change counts from
    /// the next wait.
    /// </summary>
    /// <remarks>
    /// Only for <see cref="LoopPlacement.Thread"/>. On the main thread the maintainer waits, by its own
    /// <see cref="IMaintainer.Idle"/>, and a loop without a thread has nothing to wait with.
    /// </remarks>
    IdleMode Idle { get; set; }

    /// <summary>
    /// Gets or sets how long before the moment <see cref="IdleMode.Both"/> stops sleeping.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for a negative time.</exception>
    TimeSpan SpinWindow { get; set; }

    /// <summary>
    /// Gets what the loop is doing.
    /// </summary>
    LoopState State { get; }

    /// <summary>
    /// Gets the failure the loop ended with, if any.
    /// </summary>
    Failure? Failure { get; }

    /// <summary>
    /// Moves the loop to a state. Only for the one who runs the loop.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="failure">The failure it ended with, if any.</param>
    void Enter(LoopState state, Failure? failure = null);
}
