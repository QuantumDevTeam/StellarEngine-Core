using Stellar.Core.Quantization;
using Stellar.Kernel.Timing;

namespace Stellar.Core.Timing;

/// <summary>
/// A clock of a <see cref="TimingSystem"/>: works the time out of what its <see cref="ClockMeta"/> remembers.
/// </summary>
/// <remarks>
/// Its time is a straight line between two changes: <c>time at the change + (now - moment of the change) * rate</c>.
/// A change of scale or pause first fixes the time reached so far, for the clock and every clock below it, then changes
/// the rate. So the time can be read at any moment, from any thread, and a change never makes it jump. Only setting
/// the time or the source does.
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

    private bool IsRunningUnlocked => MetaQuant is { IsPaused: false, IsRemoved: false }
                                      && (_parent?.IsRunningUnlocked ?? true);

    internal bool IsRemovedUnlocked => MetaQuant.IsRemoved || (_parent?.IsRemovedUnlocked ?? false);

    private double SinceChange(double now)
    {
        return Math.Max(0, now - MetaQuant.ChangedAt) * RateUnlocked;
    }

    // A moment before the last change reads as the change itself: the rate from before it is not known any more
    private double ReadUnlocked(double now)
    {
        return MetaQuant.TimeAtChange + SinceChange(now);
    }

    private double ElapsedUnlocked(double now)
    {
        return MetaQuant.ElapsedAtChange + SinceChange(now);
    }

    /// <inheritdoc/>
    public string Name => MetaQuant.Name;

    /// <inheritdoc/>
    public IClock? Parent => _parent;

    /// <inheritdoc/>
    public double TimeAt(double now)
    {
        lock (_system.Gate)
        {
            return ReadUnlocked(now);
        }
    }

    /// <inheritdoc/>
    public double ElapsedAt(double now)
    {
        lock (_system.Gate)
        {
            return ElapsedUnlocked(now);
        }
    }

    /// <inheritdoc/>
    public ClockState StateAt(double now)
    {
        lock (_system.Gate)
        {
            double run = SinceChange(now);
            return new ClockState(
                MetaQuant.Source,
                MetaQuant.TimeAtChange + run,
                MetaQuant.ElapsedAtChange + run,
                IsRunningUnlocked);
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
                return IsRunningUnlocked;
            }
        }
    }

    // Fixes the time reached so far, here and below: a change of the rate starts from there. The clocks of one source
    // are fixed at one moment
    private void FixTime(ITimeSource source, double now)
    {
        if (!ReferenceEquals(source, MetaQuant.Source))
        {
            source = MetaQuant.Source;
            now = source.Now;
        }

        MetaQuant.TimeAtChange = ReadUnlocked(now);
        MetaQuant.ElapsedAtChange = ElapsedUnlocked(now);
        MetaQuant.ChangedAt = now;

        foreach (Clock child in _children)
        {
            child.FixTime(source, now);
        }
    }

    private void FixTime()
    {
        FixTime(MetaQuant.Source, MetaQuant.Source.Now);
    }

    // Moves the clocks below by some seconds of this one, once the time is fixed. One that stands, or goes by another
    // source, stays, and so does all below it
    private void MoveBelow(double seconds)
    {
        foreach (Clock child in _children)
        {
            ClockMeta meta = child.MetaQuant;
            if (meta.IsPaused || !ReferenceEquals(meta.Source, MetaQuant.Source))
            {
                continue;
            }

            double moved = seconds * meta.Scale;
            meta.TimeAtChange = Math.Max(0, meta.TimeAtChange + moved);
            child.MoveBelow(moved);
        }
    }

    private void ThrowIfRemoved()
    {
        if (IsRemovedUnlocked)
        {
            throw new InvalidOperationException($"The clock {Name} was removed: it has stopped for good");
        }
    }

    /// <summary>
    /// Refuses what is not a time.
    /// </summary>
    internal static void CheckTime(double time, string name)
    {
        if (!double.IsFinite(time) || time < 0)
        {
            throw new ArgumentOutOfRangeException(name);
        }
    }

    /// <summary>
    /// Tells that the rate or the time has changed, here and below. Outside the lock: whoever listens may read any
    /// clock.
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
    public double Time
    {
        get
        {
            // The moment is taken under the lock: a change made while the reader waited would come after it otherwise
            lock (_system.Gate)
            {
                return ReadUnlocked(MetaQuant.Source.Now);
            }
        }
        set
        {
            CheckTime(value, nameof(value));

            lock (_system.Gate)
            {
                ThrowIfRemoved();
                FixTime();

                double moved = value - MetaQuant.TimeAtChange;
                MetaQuant.TimeAtChange = value;
                MoveBelow(moved);
            }

            TellChanged();
        }
    }

    /// <inheritdoc/>
    public double Elapsed
    {
        get
        {
            lock (_system.Gate)
            {
                return ElapsedUnlocked(MetaQuant.Source.Now);
            }
        }
    }

    /// <inheritdoc/>
    public ITimeSource Source
    {
        get
        {
            lock (_system.Gate)
            {
                return MetaQuant.Source;
            }
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            lock (_system.Gate)
            {
                ThrowIfRemoved();

                double shown = value.Now;
                CheckTime(shown, nameof(value));

                // Only this clock: those below have sources of their own
                MetaQuant.ElapsedAtChange = ElapsedUnlocked(MetaQuant.Source.Now);
                MetaQuant.TimeAtChange = shown;
                MetaQuant.ChangedAt = shown;
                MetaQuant.Source = value;
            }

            Changed?.Invoke(this);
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
                FixTime();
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

            FixTime();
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
        FixTime();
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
