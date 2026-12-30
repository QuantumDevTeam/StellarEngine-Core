using Stellar.Kernel;
using Stellar.Kernel.Loops;
using Stellar.Kernel.Quantization;

namespace Stellar.Runtime.Loops;

/// <summary>
/// The base of loops: a quant whose primary meta has the settings and the state. What the loop does is
/// <see cref="Run"/>.
/// </summary>
/// <typeparam name="TMeta">The settings of this kind of loop.</typeparam>
public abstract class Loop<TMeta>
    : ILoop
    where TMeta : class, ILoopMeta
{
    private readonly IMetaQuant[] _metas;

    /// <inheritdoc/>
    public IReadOnlyList<IMetaQuant> Metas => _metas;

    /// <summary>
    /// Gets the settings and the state of the loop.
    /// </summary>
    public TMeta Meta { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Loop{TMeta}"/> class.
    /// </summary>
    /// <param name="meta">The settings.</param>
    protected Loop(TMeta meta)
    {
        ArgumentNullException.ThrowIfNull(meta);

        Meta = meta;
        _metas = [meta];
    }

    /// <inheritdoc/>
    public Identifier UID => Meta.UID;

    /// <inheritdoc/>
    IMetaQuant IQuant.Meta => Meta;

    /// <inheritdoc/>
    ILoopMeta ILoop.Meta => Meta;

    /// <inheritdoc/>
    public TWanted? FindMeta<TWanted>()
        where TWanted : class, IMetaQuant
    {
        return Meta as TWanted;
    }

    /// <inheritdoc/>
    public abstract ValueTask Run(ILoopContext context);

    /// <inheritdoc/>
    public override string ToString()
    {
        return Meta.ToString() ?? Meta.Label.Name;
    }
}
