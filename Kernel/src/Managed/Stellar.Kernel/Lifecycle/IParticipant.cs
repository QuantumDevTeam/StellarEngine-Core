using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Lifecycle;

// #<WIP>
/// <summary>
/// A quant a pipeline calls. An interface derived from this one is what a stage calls
/// (<see cref="IPipeline.Create{TParticipant}"/>): whoever implements it takes part in the stage.
/// </summary>
/// <example>
/// <code>
/// public interface IPhysics : IParticipant { void Step(in StageContext context); }
/// </code>
/// </example>
public interface IParticipant
    : IQuant
{
}
