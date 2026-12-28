using Stellar.Core.Data.Catalog;
using Stellar.Core.Quantization;
using Stellar.Core.Timing.Sources;
using Stellar.Kernel.Data.Catalog;
using Stellar.Kernel.Timing;

namespace Stellar.Core.Timing;

/// <summary>
/// The clocks of one engine: the system clock, the engine clock below it, and the clocks made by modules and games.
/// </summary>
/// <remarks>
/// Stellar.Core makes one per engine and publishes it in the services of the engine; the runtime then makes the loops on
/// it. It has no effects of its own: the module that brings them sets <see cref="Effects"/>.
/// </remarks>
public sealed class TimingSystem
    : Quant<MetaQuant>, ITimingSystem
{
    private readonly Clock _systemClock;
    private readonly Clock _engineClock;
    private readonly Dictionary<string, Clock> _clocks = new(StringComparer.Ordinal);
    private readonly Catalog<string, ITimeSource> _sources = new(StringComparer.OrdinalIgnoreCase);
    private IClockEffects? _effects;

    /// <summary>
    /// Makes the clocks of an engine.
    /// </summary>
    /// <param name="source">What the clocks go by at first, the source named
    /// <see cref="ITimingSystem.SystemSourceName"/>; the machine by default.</param>
    /// <param name="fixedStep">The fixed step of the engine clock, in seconds.</param>
    public TimingSystem(ITimeSource? source = null, double fixedStep = 1.0 / 60)
        : base(new MetaQuant())
    {
        source ??= new StopwatchTimeSource();
        _sources.Set(ITimingSystem.SystemSourceName, source);

        _systemClock = new Clock(this, new ClockMeta(ITimingSystem.SystemClockName, 1, source), null);
        _engineClock = new Clock(this, new ClockMeta(ITimingSystem.EngineClockName, 1, source), _systemClock)
        {
            FixedStep = fixedStep
        };

        _clocks[_systemClock.Name] = _systemClock;
        _clocks[_engineClock.Name] = _engineClock;
    }

    /// <summary>
    /// Guards every clock of the system: they are one tree, and a change of one is a change of all below it.
    /// </summary>
    internal Lock Gate { get; } = new();

    /// <inheritdoc/>
    public ICatalog<string, ITimeSource> Sources => _sources;

    /// <inheritdoc/>
    public IClock System => _systemClock;

    /// <inheritdoc/>
    public IClock Engine => _engineClock;

    /// <inheritdoc/>
    public IClockEffects? Effects
    {
        get => Volatile.Read(ref _effects);
        set => Volatile.Write(ref _effects, value);
    }

    /// <inheritdoc/>
    public IReadOnlyCollection<IClock> Clocks
    {
        get
        {
            lock (Gate)
            {
                return [.. _clocks.Values];
            }
        }
    }

    /// <inheritdoc/>
    public IClock CreateClock(string name, IClock? parent = null, double scale = 1, ITimeSource? source = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        Clock parentClock = parent switch
        {
            null => _engineClock,
            Clock clock when clock.Belongs(this) => clock,
            _ => throw new ArgumentException("The parent clock belongs to another timing system", nameof(parent))
        };

        double time = 0;
        if (source is not null)
        {
            time = source.Now;
            Clock.CheckTime(time, nameof(source));
        }

        lock (Gate)
        {
            if (parentClock.IsRemovedUnlocked)
            {
                throw new ArgumentException($"The clock {parentClock.Name} was removed", nameof(parent));
            }

            if (_clocks.ContainsKey(name))
            {
                throw new ArgumentException($"There is a clock named {name} already", nameof(name));
            }

            var meta = new ClockMeta(name, scale, source ?? parentClock.MetaQuant.Source, time);
            return _clocks[name] = new Clock(this, meta, parentClock);
        }
    }

    /// <inheritdoc/>
    public IClock? Find(string name)
    {
        lock (Gate)
        {
            return _clocks.GetValueOrDefault(name);
        }
    }

    private void ForgetTree(Clock clock)
    {
        foreach (Clock child in clock.Children)
        {
            ForgetTree(child);
        }

        _clocks.Remove(clock.Name);
    }

    /// <inheritdoc/>
    public bool Remove(IClock clock)
    {
        if (clock is not Clock removed
            || ReferenceEquals(removed, _systemClock)
            || ReferenceEquals(removed, _engineClock))
        {
            return false;
        }

        lock (Gate)
        {
            if (!_clocks.TryGetValue(removed.Name, out Clock? known) || !ReferenceEquals(known, removed))
            {
                return false;
            }

            ForgetTree(removed);
            removed.Detach();
        }

        removed.TellChanged();
        return true;
    }
}
