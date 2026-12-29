using System.Collections.Concurrent;

using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Loops;
using Stellar.Kernel.Services;
using Stellar.Kernel.Threading;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Loops;
using Stellar.Runtime.Phasing;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Lifecycle;

/// <summary>
/// One engine run by a <see cref="Hosting.RuntimeHost"/>: its control, clocks, phases, loops and services belong to it
/// alone.
/// </summary>
public sealed class EngineInstance
    : IEngineInstance, IDisposable
{
    private static readonly ConcurrentDictionary<string, EngineInstance> Running = new(StringComparer.Ordinal);

    private const string NotYet = "They come with Stellar.Core, the first module to start: it has not started yet";

    private readonly Func<IServiceCatalog?> _services;
    private readonly EngineControl _control;
    private readonly Catcher _catcher;
    private ITimingSystem? _timing;
    private Phases? _phases;
    private MaintainedTimers? _timers;

    /// <summary>
    /// Initializes a new instance of the <see cref="EngineInstance"/> class.
    /// </summary>
    /// <param name="name">The name; made unique within the process if it is taken (<c>Demo#2</c>).</param>
    /// <param name="control">The control of the engine.</param>
    /// <param name="maintainer">The maintainer; its dispatcher is the one of the main thread.</param>
    /// <param name="catcher">Catches what runs in the phases and in the timers.</param>
    /// <param name="services">The services of the engine, once there are any.</param>
    public EngineInstance(
        string name, EngineControl control,
        LoopMaintainer maintainer, Catcher catcher, Func<IServiceCatalog?> services)
    {
        _control = control;
        _catcher = catcher;
        Maintainer = maintainer;
        Dispatcher = maintainer.Dispatcher;
        _services = services;
        Name = Register(name);
    }

    /// <summary>
    /// Gets the engines of the process that are not disposed.
    /// </summary>
    public static IReadOnlyCollection<IEngineInstance> All => [.. Running.Values];

    /// <inheritdoc/>
    public string Name { get; }

    /// <inheritdoc/>
    public IEngineControl Control => _control;

    /// <inheritdoc/>
    public ITimingSystem Timing => _timing ?? throw new InvalidOperationException($"No clocks. {NotYet}");

    /// <inheritdoc/>
    public IMaintainer Maintainer { get; }

    /// <inheritdoc/>
    public IPhases MainPhases => _phases ?? throw new InvalidOperationException($"No phases. {NotYet}");

    /// <inheritdoc/>
    public ITimers Timers => _timers ?? throw new InvalidOperationException($"No timers. {NotYet}");

    /// <inheritdoc/>
    public IMainThreadDispatcher Dispatcher { get; }

    /// <inheritdoc/>
    public IServiceCatalog? Services => _services();

    /// <summary>
    /// Gives the engine its clocks, once the module that owns the services has started, and makes the phases and the
    /// timers on them.
    /// </summary>
    /// <param name="timing">The clocks.</param>
    /// <returns>The phases.</returns>
    internal Phases SetTiming(ITimingSystem timing)
    {
        timing.Sources.TryGet(ITimingSystem.SystemSourceName, out ITimeSource? machine);

        _timing = timing;
        _phases = new Phases("Main", timing.Engine, _catcher, _control);
        _timers = new MaintainedTimers(Maintainer, timing.Engine, _catcher, _control, machine);
        Maintainer.Add(_timers);
        return _phases;
    }

    /// <inheritdoc/>
    public IPhases CreatePhases(string name, IClock? clock = null)
    {
        return new Phases(name, clock ?? Timing.Engine, _catcher, _control);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Running.TryRemove(new KeyValuePair<string, EngineInstance>(Name, this));
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"Engine {Name}";
    }

    private string Register(string name)
    {
        string candidate = string.IsNullOrEmpty(name) ? "Engine" : name;

        for (int index = 2; !Running.TryAdd(candidate, this); index++)
        {
            candidate = $"{name}#{index}";
        }

        return candidate;
    }
}
