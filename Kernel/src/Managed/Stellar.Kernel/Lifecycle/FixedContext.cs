using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// What a participant of a main loop gets in a fixed step. One concrete type, passed by reference, as
/// <see cref="FrameContext"/> is.
/// </summary>
/// <param name="loop">The loop.</param>
/// <param name="clock">The clock of the participant.</param>
/// <param name="step">The number of the step, from 1.</param>
/// <param name="time">The moment the step stands for.</param>
/// <param name="deltaTime">The length of the step.</param>
public readonly ref struct FixedContext(
    IMainLoop loop,
    IClock clock,
    ulong step,
    double time,
    double deltaTime) : IFixedContext
{
    /// <inheritdoc/>
    public IQuantumObject? Sender => Loop;

    /// <inheritdoc/>
    public IMainLoop Loop { get; } = loop;

    /// <inheritdoc/>
    public IClock Clock { get; } = clock;

    /// <inheritdoc/>
    public ulong Step { get; } = step;

    /// <inheritdoc/>
    public double Time { get; } = time;

    /// <inheritdoc/>
    public double DeltaTime { get; } = deltaTime;
}
