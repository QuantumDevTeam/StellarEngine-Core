using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// What a participant gets in a stage. One concrete type, passed by reference: a call of a stage is a
/// plain interface call, not a generic one, made for every participant of every run.
/// </summary>
/// <param name="pipeline">Who calls it.</param>
/// <param name="stage">The stage.</param>
/// <param name="runIndex">The number of the run.</param>
/// <param name="clock">The clock of the participant.</param>
/// <param name="time">The time of that clock at this run.</param>
/// <param name="deltaTime">The step of that clock.</param>
/// <param name="unscaledDeltaTime">The real time since the previous run.</param>
/// <param name="fixedAlpha">How far that clock is between two fixed steps.</param>
public readonly ref struct StageContext(
    IPipeline pipeline,
    PipelineStage stage,
    ulong runIndex,
    IClock clock,
    double time,
    double deltaTime,
    double unscaledDeltaTime,
    double fixedAlpha) : IStageContext
{
    /// <inheritdoc/>
    public IQuantumObject? Sender => Pipeline;

    /// <inheritdoc/>
    public IPipeline Pipeline { get; } = pipeline;

    /// <inheritdoc/>
    public PipelineStage Stage { get; } = stage;

    /// <inheritdoc/>
    public ulong RunIndex { get; } = runIndex;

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
