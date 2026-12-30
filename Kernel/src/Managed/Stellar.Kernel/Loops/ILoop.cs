using System;
using System.Threading.Tasks;

using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Loops;

/// <summary>
/// Work that goes on until it is asked to stop. What it does, and at which pace, is up to it.
/// </summary>
/// <example>
/// <code>
/// public override async ValueTask Run(ILoopContext context)
/// {
///     while (await context.WaitAsync(TimeSpan.FromSeconds(1)))
///     {
///         context.Guard(SendState, "the state for the server");
///     }
/// }
/// </code>
/// </example>
public interface ILoop
    : IQuant
{
    /// <summary>
    /// Gets the settings and the state of the loop.
    /// </summary>
    new ILoopMeta Meta { get; }

    /// <summary>
    /// Runs the loop. It ends when this method does.
    /// </summary>
    /// <param name="context">What the loop gets for this run.</param>
    /// <remarks>
    /// An exception that gets out of here stops the engine: use <see cref="ILoopContext.Guard"/> for what may fail.
    /// An <see cref="OperationCanceledException"/> after a request to stop is a usual end.
    /// </remarks>
    ValueTask Run(ILoopContext context);
}
