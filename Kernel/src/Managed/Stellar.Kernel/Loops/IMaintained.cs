using System.Threading.Tasks;

using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Loops;

/// <summary>
/// Work the maintainer of the engine calls on the main thread when there is a reason: timers, the loading of assets.
/// </summary>
public interface IMaintained
    : IQuantumObject
{
    /// <summary>
    /// Does what there is to do now. Called after <see cref="IMaintainer.Wake"/>, and never again before the previous
    /// call has ended.
    /// </summary>
    /// <remarks>
    /// The main thread waits for everything up to the first <c>await</c>: read files with <c>await</c>, give long
    /// computations to jobs.
    /// </remarks>
    ValueTask Maintain();
}
