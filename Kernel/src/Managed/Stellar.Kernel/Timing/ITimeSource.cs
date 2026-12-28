using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Timing;

/// <summary>
/// Where the seconds of a clock come from (<see cref="IClock.Source"/>). Many clocks may share one.
/// </summary>
/// <remarks>The machine by default; a test, a replay or a recording gives another.</remarks>
public interface ITimeSource
    : IQuantumObject
{
    /// <summary>
    /// Gets the seconds since the source started. Never goes back.
    /// </summary>
    double Now { get; }
}
