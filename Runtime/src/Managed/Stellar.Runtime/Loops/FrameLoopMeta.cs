using Stellar.Kernel.Loops;
using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Loops;

/// <summary>
/// The settings and the state of a loop that runs in frames. Every setting may be changed from any thread while the
/// loop runs.
/// </summary>
/// <param name="name">The name of the loop.</param>
/// <param name="placement">Where the loop runs.</param>
public class FrameLoopMeta(string name, LoopPlacement placement = LoopPlacement.Thread)
    : LoopMeta(name, placement)
{
    private double _targetFrameRate;
    private IClock? _paceClock;
    private ulong _maxFrames;
    private ulong _frameIndex;

    /// <summary>
    /// Gets or sets the frames per second the loop aims at, in seconds of <see cref="PaceClock"/>; 0 for as fast as
    /// possible.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for a negative number, or not a number.</exception>
    public double TargetFrameRate
    {
        get => Volatile.Read(ref _targetFrameRate);
        set
        {
            if (!(value >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            Volatile.Write(ref _targetFrameRate, value);
        }
    }

    /// <summary>
    /// Gets or sets the clock whose seconds <see cref="TargetFrameRate"/> counts; <c>null</c>, the default, for the time
    /// of the machine.
    /// </summary>
    /// <remarks>
    /// While the clock stands no frame comes: do not give a clock that moves with the frames of this loop. Once the
    /// clock is removed the loop goes by the machine again.
    /// </remarks>
    public IClock? PaceClock
    {
        get => Volatile.Read(ref _paceClock);
        set => Volatile.Write(ref _paceClock, value);
    }

    /// <summary>
    /// Gets or sets the number of frames after which the loop ends; 0 for no limit.
    /// </summary>
    public ulong MaxFrames
    {
        get => Volatile.Read(ref _maxFrames);
        set => Volatile.Write(ref _maxFrames, value);
    }

    /// <summary>
    /// Gets the number of the current frame, from 0 on every run. After the run: how many frames there were.
    /// </summary>
    public ulong FrameIndex
    {
        get => Volatile.Read(ref _frameIndex);
        internal set => Volatile.Write(ref _frameIndex, value);
    }
}
