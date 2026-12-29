using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// A quant that takes part in the render stages.
/// </summary>
public interface IRenderable
    : IQuant
{
    /// <summary>
    /// Called before <see cref="Render"/>. Does nothing by default.
    /// </summary>
    /// <param name="context">The context of the stage.</param>
    void PreRender(in StageContext context)
    {
    }

    /// <summary>
    /// The main render of the quant.
    /// </summary>
    /// <param name="context">The context of the stage.</param>
    void Render(in StageContext context);

    /// <summary>
    /// Called after <see cref="Render"/>. Does nothing by default.
    /// </summary>
    /// <param name="context">The context of the stage.</param>
    void PostRender(in StageContext context)
    {
    }
}
