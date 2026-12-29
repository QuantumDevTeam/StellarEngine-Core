using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// A quant that takes part in the update stages.
/// </summary>
public interface IUpdatable
    : IQuant
{
    /// <summary>
    /// Called before <see cref="Update"/>. Does nothing by default.
    /// </summary>
    /// <param name="context">The context of the stage.</param>
    void PreUpdate(in StageContext context)
    {
    }

    /// <summary>
    /// The main update of the quant.
    /// </summary>
    /// <param name="context">The context of the stage.</param>
    void Update(in StageContext context);

    /// <summary>
    /// Called after <see cref="Update"/>. Does nothing by default.
    /// </summary>
    /// <param name="context">The context of the stage.</param>
    void PostUpdate(in StageContext context)
    {
    }
}
