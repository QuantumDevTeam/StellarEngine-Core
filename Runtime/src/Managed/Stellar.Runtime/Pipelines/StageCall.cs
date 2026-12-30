using Stellar.Kernel.Lifecycle;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// The method of one participant that belongs to one stage.
/// </summary>
/// <param name="context">What the participant gets.</param>
internal delegate void StageCall(in StageContext context);
