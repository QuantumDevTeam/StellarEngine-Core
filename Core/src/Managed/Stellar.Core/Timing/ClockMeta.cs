using Stellar.Core.Quantization;

namespace Stellar.Core.Timing;

/// <summary>
/// The meta of a clock: everything it remembers. <see cref="Clock"/> works the time out of it.
/// </summary>
/// <remarks>
/// Only the clock changes it, under the lock of its system. To read a clock while others change it, ask the clock:
/// here two values may be from before and after a change.
/// </remarks>
public sealed class ClockMeta
    : MetaQuant
{
    /// <summary>
    /// Gets the name of the clock.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets how fast the clock runs compared with its parent.
    /// </summary>
    public double Scale { get; internal set; }

    /// <summary>
    /// Gets the fixed step of the clock itself, in its seconds; 0 when it takes the one of its parent.
    /// </summary>
    public double FixedStep { get; internal set; }

    /// <summary>
    /// Gets whether the clock itself is paused.
    /// </summary>
    public bool IsPaused { get; internal set; }

    /// <summary>
    /// Gets whether the clock itself was removed.
    /// </summary>
    public bool IsRemoved { get; internal set; }

    /// <summary>
    /// Gets the moment of the last change of the rate, as the time source says it.
    /// </summary>
    public double ChangedAt { get; internal set; }

    /// <summary>
    /// Gets the time the clock had reached at that change.
    /// </summary>
    public double TimeAtChange { get; internal set; }

    internal ClockMeta(string name, double scale, double now)
    {
        if (scale is < 0 or double.NaN)
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        Name = name;
        Scale = scale;
        ChangedAt = now;
    }
}
