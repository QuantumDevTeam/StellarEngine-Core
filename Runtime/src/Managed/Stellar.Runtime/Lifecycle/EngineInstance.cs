using System.Collections.Concurrent;

using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Services;
using Stellar.Kernel.Threading;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Lifecycle;

/// <summary>
/// One engine run by a <see cref="Hosting.RuntimeHost"/>: its control, clocks, loops and services belong to it alone.
/// </summary>
public sealed class EngineInstance
    : IEngineInstance, IDisposable
{
    private static readonly ConcurrentDictionary<string, EngineInstance> Running = new(StringComparer.Ordinal);

    private const string NotYet = "They come with Stellar.Core, the first module to start: it has not started yet";

    private readonly Func<IServiceCatalog?> _services;
    private ITimingSystem? _timing;
    private IMainLoops? _loops;

    /// <summary>
    /// Initializes a new instance of the <see cref="EngineInstance"/> class.
    /// </summary>
    /// <param name="name">The name; made unique within the process if it is taken (<c>Demo#2</c>).</param>
    /// <param name="control">The control of the engine.</param>
    /// <param name="dispatcher">The dispatcher of the main thread.</param>
    /// <param name="services">The services of the engine, once there are any.</param>
    public EngineInstance(
        string name, EngineControl control,
        MainThreadDispatcher dispatcher, Func<IServiceCatalog?> services)
    {
        Control = control;
        Dispatcher = dispatcher;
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
    public IEngineControl Control { get; }

    /// <inheritdoc/>
    public ITimingSystem Timing => _timing ?? throw new InvalidOperationException($"No clocks. {NotYet}");

    /// <inheritdoc/>
    public IMainLoops Loops => _loops ?? throw new InvalidOperationException($"No loops. {NotYet}");

    /// <inheritdoc/>
    public IMainThreadDispatcher Dispatcher { get; }

    /// <inheritdoc/>
    public IServiceCatalog? Services => _services();

    /// <summary>
    /// Gives the engine its clocks and its loops, once the module that owns the services has started.
    /// </summary>
    /// <param name="timing">The clocks.</param>
    /// <param name="loops">The loops made on them.</param>
    internal void SetLoops(ITimingSystem timing, IMainLoops loops)
    {
        _timing = timing;
        _loops = loops;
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
