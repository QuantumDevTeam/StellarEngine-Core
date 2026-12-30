namespace Stellar.Kernel.Lifecycle;

// #<WIP>
/// <summary>
/// A stage of a pipeline: one method of a contract, called on everyone who implements it.
/// </summary>
/// <remarks>
/// Every pipeline has the usual ones (<see cref="IPipeline.Update"/> and the others) and those made by
/// <see cref="IPipeline.Create{TParticipant}"/>. A stage runs when the owner of the pipeline runs it.
/// </remarks>
public interface IStage
    : ILabeled, IStageGate
{
    /// <summary>
    /// Gets the pipeline the stage belongs to.
    /// </summary>
    IPipeline Pipeline { get; }
}
