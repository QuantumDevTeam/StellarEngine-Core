using System.Collections.Concurrent;

using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Loops;
using Stellar.Kernel.Services;
using Stellar.Kernel.Threading;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Loops;
using Stellar.Runtime.Pipelines;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Lifecycle;

/// <summary>
/// One engine run by a <see cref="Hosting.RuntimeHost"/>: its control, clocks, pipeline, loops and services belong to it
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
    private Pipeline? _pipeline;
    private MaintainerTimers? _timers;

    /// <summary>
    /// Initializes a new instance of the <see cref="EngineInstance"/> class.
    /// </summary>
    /// <param name="name">The name; made unique within the process if it is taken (<c>Demo#2</c>).</param>
    /// <param name="control">The control of the engine.</param>
    /// <param name="maintainer">The maintainer; its dispatcher is the one of the main thread.</param>
    /// <param name="catcher">Catches what runs in the pipeline and in the timers.</param>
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
    public IPipeline MainPipeline => _pipeline ?? throw new InvalidOperationException($"No pipeline. {NotYet}");

    /// <inheritdoc/>
    public ITimers Timers => _timers ?? throw new InvalidOperationException($"No timers. {NotYet}");

    /// <inheritdoc/>
    public IMainThreadDispatcher Dispatcher { get; }

    /// <inheritdoc/>
    public IServiceCatalog? Services => _services();

    private Pipeline MakePipeline(string name, IClock clock)
    {
        return new Pipeline(name, clock, _catcher, _control) { JobSystem = () => Services?.Find<IJobSystem>() };
    }

    /// <summary>
    /// Gives the engine its clocks, once the module that owns the services has started, and makes the pipeline and the
    /// timers on them.
    /// </summary>
    /// <param name="timing">The clocks.</param>
    /// <returns>The pipeline.</returns>
    internal Pipeline SetTiming(ITimingSystem timing)
    {
        timing.Sources.TryGet(ITimingSystem.SystemSourceName, out ITimeSource? machine);

        _timing = timing;
        _pipeline = MakePipeline("Main", timing.Engine);
        _timers = new MaintainerTimers(Maintainer, timing.Engine, _catcher, _control, machine);
        Maintainer.Add(_timers);
        return _pipeline;
    }

    /// <inheritdoc/>
    public IPipeline CreatePipeline(string name, IClock? clock = null)
    {
        return MakePipeline(name, clock ?? Timing.Engine);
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
