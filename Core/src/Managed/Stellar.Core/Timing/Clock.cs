using Stellar.Core.Quantization;
using Stellar.Kernel.Timing;

namespace Stellar.Core.Timing;

/// <summary>
/// A clock of a <see cref="TimingSystem"/>: works the time out of what its <see cref="ClockMeta"/> remembers.
/// </summary>
/// <remarks>
/// Its time is a straight line between two changes: <c>time at the change + (now - moment of the change) * rate</c>.
/// A change of scale or pause first fixes the time reached so far, for the clock and every clock below it, then changes
/// the rate. So the time can be read at any moment, from any thread, and a change never makes it jump.
/// </remarks>
public sealed class Clock
    : Quant<ClockMeta>, IClock
{
    private readonly TimingSystem _system;
    private readonly Clock? _parent;
    private readonly List<Clock> _children = [];

    internal Clock(TimingSystem system, ClockMeta meta, Clock? parent)
        : base(meta)
    {
        _system = system;
        _parent = parent;
        parent?._children.Add(this);
    }

    /// <inheritdoc/>
    public event Action<IClock>? Changed;

    internal IReadOnlyList<Clock> Children => _children;

    // The members with this ending are called under the lock of the system
    private double RateUnlocked => MetaQuant.IsPaused || MetaQuant.IsRemoved
        ? 0
        : MetaQuant.Scale * (_parent?.RateUnlocked ?? 1);

    internal bool IsRemovedUnlocked => MetaQuant.IsRemoved || (_parent?.IsRemovedUnlocked ?? false);

    // A moment before the last change reads as the change itself: the rate from before it is not known any more
    private double ReadUnlocked(double now)
    {
        return MetaQuant.TimeAtChange + Math.Max(0, now - MetaQuant.ChangedAt) * RateUnlocked;
    }

    /// <inheritdoc/>
    public string Name => MetaQuant.Name;

    /// <inheritdoc/>
    public IClock? Parent => _parent;

    /// <inheritdoc/>
    public double Time
    {
        get
        {
            // The moment is taken under the lock: a change made while the reader waited would come after it otherwise
            lock (_system.Gate)
            {
                return ReadUnlocked(_system.Source.Now);
            }
        }
    }

    /// <inheritdoc/>
    public double TimeAt(double now)
    {
        lock (_system.Gate)
        {
            return ReadUnlocked(now);
        }
    }

    /// <inheritdoc/>
    public double Rate
    {
        get
        {
            lock (_system.Gate)
            {
                return RateUnlocked;
            }
        }
    }

    /// <inheritdoc/>
    public bool IsPaused => MetaQuant.IsPaused;

    /// <inheritdoc/>
    public bool IsRemoved
    {
        get
        {
            lock (_system.Gate)
            {
                return IsRemovedUnlocked;
            }
        }
    }

    /// <inheritdoc/>
    public bool IsRunning
    {
        get
        {
            lock (_system.Gate)
            {
                for (Clock? clock = this; clock is not null; clock = clock._parent)
                {
                    if (clock.MetaQuant.IsPaused || clock.MetaQuant.IsRemoved)
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }

    // Fixes the time reached so far, here and below: a change of the rate starts from there
    private void FixTime(double now)
    {
        MetaQuant.TimeAtChange = ReadUnlocked(now);
        MetaQuant.ChangedAt = now;

        foreach (Clock child in _children)
        {
            child.FixTime(now);
        }
    }

    /// <summary>
    /// Tells that the rate has changed, here and below. Outside the lock: whoever listens may read any clock.
    /// </summary>
    internal void TellChanged()
    {
        Clock[] below;
        lock (_system.Gate)
        {
            below = [.. _children];
        }

        Changed?.Invoke(this);

        foreach (Clock child in below)
        {
            child.TellChanged();
        }
    }

    /// <inheritdoc/>
    public double Scale
    {
        get => MetaQuant.Scale;
        set
        {
            if (value is < 0 or double.NaN)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            if (_parent is null)
            {
                throw new InvalidOperationException("The system clock is never scaled");
            }

            lock (_system.Gate)
            {
                FixTime(_system.Source.Now);
                MetaQuant.Scale = value;
            }

            TellChanged();
        }
    }

    private void SetPaused(bool paused)
    {
        if (_parent is null)
        {
            throw new InvalidOperationException("The system clock is never paused");
        }

        lock (_system.Gate)
        {
            if (MetaQuant.IsPaused == paused)
            {
                return;
            }

            FixTime(_system.Source.Now);
            MetaQuant.IsPaused = paused;
        }

        TellChanged();
    }

    /// <inheritdoc/>
    public void Pause()
    {
        SetPaused(true);
    }

    /// <inheritdoc/>
    public void Resume()
    {
        SetPaused(false);
    }

    /// <inheritdoc/>
    public double FixedStep
    {
        get => MetaQuant.FixedStep;
        set
        {
            if (value is < 0 or double.NaN)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            MetaQuant.FixedStep = value;
        }
    }

    /// <inheritdoc/>
    public double EffectiveFixedStep
    {
        get
        {
            for (Clock? clock = this; clock is not null; clock = clock._parent)
            {
                if (clock.MetaQuant.FixedStep > 0)
                {
                    return clock.MetaQuant.FixedStep;
                }
            }

            return 0;
        }
    }

    internal bool Belongs(TimingSystem system)
    {
        // ReSharper disable once InconsistentlySynchronizedField set once, in the constructor
        return ReferenceEquals(_system, system);
    }

    /// <summary>
    /// Takes the clock out of its parent: it stops at the time it reached, and so do the clocks below. Under the lock of
    /// the system.
    /// </summary>
    // ReSharper disable InconsistentlySynchronizedField the caller holds the lock
    internal void Detach()
    {
        FixTime(_system.Source.Now);
        MetaQuant.IsRemoved = true;
        _parent?._children.Remove(this);
    }
    // ReSharper restore InconsistentlySynchronizedField

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{Name} ({Time:0.###} s, x{Scale})";
    }
}
