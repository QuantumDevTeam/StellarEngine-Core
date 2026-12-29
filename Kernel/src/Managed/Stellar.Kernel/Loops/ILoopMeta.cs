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
