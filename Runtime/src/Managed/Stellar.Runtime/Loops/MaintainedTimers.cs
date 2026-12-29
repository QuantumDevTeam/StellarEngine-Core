using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Loops;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Timing;

using ITimer = Stellar.Kernel.Timing.ITimer;

namespace Stellar.Runtime.Loops;

/// <summary>
/// Timers as work of the maintainer: they run on the main thread, and nobody looks at them before the first is due.
/// Add it with <see cref="IMaintainer.Add"/>. Timers are scheduled from any thread.
/// </summary>
/// <remarks>
/// A clock tells when its rate changes (<see cref="IClock.Changed"/>): a paused one costs nothing.
/// </remarks>
public sealed class MaintainedTimers
    : IMaintained, ITimers
{
    // How often a clock is looked at whose source nobody can foresee: frames, a server
    private const double Slice = 0.01;

    // The longest sleep: a time span does not hold any number of seconds
    private const double Longest = 86400;

    private readonly IMaintainer _maintainer;
    private readonly EngineControl _control;
    private readonly ITimeSource? _machine;
    private readonly MaintainerFailures _failures;
    private readonly Action<IClock> _wake;

    private readonly Lock _gate = new();
    private readonly List<ClockTimer> _timers = [];

    // How many timers follow each clock: it is listened to while there is one
    private readonly Dictionary<IClock, int> _clocks = new(ReferenceEqualityComparer.Instance);

    // The timers to run in this call. A list apart: the callbacks run outside the lock and may add timers
    private readonly List<(ClockTimer Timer, double Elapsed)> _due = [];

    /// <inheritdoc/>
    public IClock Clock { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="MaintainedTimers"/> class.
    /// </summary>
    /// <param name="maintainer">Who calls it.</param>
    /// <param name="clock">The clock of the timers scheduled without one.</param>
    /// <param name="catcher">Reports what the callbacks throw.</param>
    /// <param name="control">The control of the engine.</param>
    /// <param name="machine">The time source that goes with the machine: a timer on it sleeps until it is due. A clock
    /// of any other source is looked at every 10 ms; without this one, every clock is.</param>
    public MaintainedTimers(
        IMaintainer maintainer, IClock clock, Catcher catcher, EngineControl control, ITimeSource? machine = null)
    {
        ArgumentNullException.ThrowIfNull(maintainer);
        ArgumentNullException.ThrowIfNull(clock);

        Clock = clock;
        _maintainer = maintainer;
        _control = control;
        _machine = machine;
        _failures = new MaintainerFailures(catcher, control);
        _wake = _ => _maintainer.Wake(this);
    }

    // Seconds of the machine until a timer is worth looking at; infinity while its clock stands
    private double Left(ClockTimer timer)
    {
        double rate = timer.Clock.Rate;
        if (rate <= 0)
        {
            return double.PositiveInfinity;
        }

        double left = Math.Max(0, timer.DueElapsed - timer.Clock.Elapsed) / rate;
        return ReferenceEquals(timer.Clock.Source, _machine) ? left : Math.Min(left, Slice);
    }

    private void Follow(IClock clock)
    {
        int timers = _clocks.GetValueOrDefault(clock);
        _clocks[clock] = timers + 1;
        if (timers == 0)
        {
            clock.Changed += _wake;
        }
    }

    private void Unfollow(IClock clock)
    {
        int timers = _clocks[clock] - 1;
        if (timers > 0)
        {
            _clocks[clock] = timers;
            return;
        }

        _clocks.Remove(clock);
        clock.Changed -= _wake;
    }

    private void DropEnded()
    {
        for (int index = _timers.Count - 1; index >= 0; index--)
        {
            if (!_timers[index].IsActive)
            {
                Unfollow(_timers[index].Clock);
                _timers.RemoveAt(index);
            }
        }
    }

    private void FindDue()
    {
        lock (_gate)
        {
            DropEnded();
            foreach (ClockTimer timer in _timers)
            {
                double elapsed = timer.Clock.Elapsed;
                if (elapsed >= timer.DueElapsed)
                {
                    _due.Add((timer, elapsed));
                }
            }
        }
    }

    private void Run(ClockTimer timer, double elapsed)
    {
        try
        {
            timer.Callback();
        }
        catch (Exception exception)
        {
            string operation = $"a timer on {timer.Clock.Name}";
            if (_failures.Report(exception, operation, this, _control.IsStopRequested) is not null)
            {
                timer.Cancel();
            }
        }

        timer.Ran(elapsed);
    }

    private void AskForNext()
    {
        double left = double.PositiveInfinity;
        lock (_gate)
        {
            DropEnded();
            foreach (ClockTimer timer in _timers)
            {
                left = Math.Min(left, Left(timer));
            }
        }

        if (!double.IsPositiveInfinity(left))
        {
            double ticks = Math.Min(left, Longest) * TimeSpan.TicksPerSecond;
            _maintainer.Wake(this, TimeSpan.FromTicks((long)Math.Ceiling(ticks)));
        }
    }

    /// <inheritdoc/>
    public ValueTask Maintain()
    {
        FindDue();

        foreach ((ClockTimer timer, double elapsed) in _due)
        {
            // One before it may have canceled it
            if (timer.IsActive)
            {
                Run(timer, elapsed);
            }
        }

        _due.Clear();
        AskForNext();
        return default;
    }

    /// <inheritdoc/>
    /// <remarks>It runs on the main thread. A failure that must stop it cancels this timer, the others go on.</remarks>
    public ITimer Schedule(double delay, Action callback, IClock? clock = null, double period = 0)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (!(delay >= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(delay));
        }

        var timer = new ClockTimer(clock ?? Clock, delay, period, callback);
        lock (_gate)
        {
            Follow(timer.Clock);
            _timers.Add(timer);
        }

        _maintainer.Wake(this);
        return timer;
    }
}
