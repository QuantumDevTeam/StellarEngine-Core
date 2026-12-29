using Stellar.Kernel;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Loops;

namespace Stellar.Runtime.Loops;

/// <summary>
/// The settings and the state any loop has.
/// </summary>
public class LoopMeta
    : ILoopMeta
{
    private volatile LoopPlacement _placement;
    private volatile LoopState _state;
    private volatile Failure? _failure;

    /// <inheritdoc/>
    public Identifier UID { get; } = Identifier.New();

    /// <inheritdoc/>
    public Label Label { get; }

    /// <inheritdoc/>
    public LoopPlacement Placement
    {
        get => _placement;
        set => _placement = value;
    }

    /// <inheritdoc/>
    public LoopState State => _state;

    /// <inheritdoc/>
    public Failure? Failure => _failure;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoopMeta"/> class.
    /// </summary>
    /// <param name="name">The name of the loop.</param>
    /// <param name="placement">Where the loop runs.</param>
    public LoopMeta(string name, LoopPlacement placement = LoopPlacement.Thread)
    {
        Label = new Label(UID, name);
        _placement = placement;
    }

    /// <inheritdoc/>
    public void Enter(LoopState state, Failure? failure = null)
    {
        _failure = failure;
        _state = state;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{Label.Name} ({State})";
    }
}
