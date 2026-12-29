using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// What a participant gets in a phase. One concrete type, passed by reference: a call of a phase is a
/// plain interface call, not a generic one, made for every participant of every frame.
/// </summary>
/// <param name="phases">Who calls it.</param>
/// <param name="phase">The phase.</param>
/// <param name="frameIndex">The frame.</param>
/// <param name="clock">The clock of the participant.</param>
/// <param name="time">The time of that clock at this frame.</param>
/// <param name="deltaTime">The step of that clock.</param>
/// <param name="unscaledDeltaTime">The real time since the previous frame.</param>
/// <param name="fixedAlpha">How far that clock is between two fixed steps.</param>
public readonly ref struct FrameContext(
    IPhases phases,
    FramePhase phase,
    ulong frameIndex,
    IClock clock,
    double time,
    double deltaTime,
    double unscaledDeltaTime,
    double fixedAlpha) : IFrameContext
{
    /// <inheritdoc/>
    public IQuantumObject? Sender => Phases;

    /// <inheritdoc/>
    public IPhases Phases { get; } = phases;

    /// <inheritdoc/>
    public FramePhase Phase { get; } = phase;

    /// <inheritdoc/>
    public ulong FrameIndex { get; } = frameIndex;

    /// <inheritdoc/>
    public IClock Clock { get; } = clock;

    /// <inheritdoc/>
    public double Time { get; } = time;

    /// <inheritdoc/>
    public double DeltaTime { get; } = deltaTime;

    /// <inheritdoc/>
    public double UnscaledDeltaTime { get; } = unscaledDeltaTime;

    /// <inheritdoc/>
    public double FixedAlpha { get; } = fixedAlpha;
}
