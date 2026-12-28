// ReSharper disable AutoPropertyCanBeMadeGetOnly.Global

using Stellar.Kernel.Configuration;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.LoggingSystem;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Services;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Configuration;
using Stellar.Runtime.Diagnostics;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Hosting;
using Stellar.Runtime.Loop;
using Stellar.Runtime.Modules;
using Stellar.Runtime.Modules.Loading;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Lifecycle;

/// <summary>
/// Everything the stages of the runtime share: what each one sets up, the next ones use.
/// </summary>
public sealed class RuntimeContext
    : IQuantumObject
{
    private readonly Lock _gate = new();
    private readonly List<LoadedModule> _started = [];
    private volatile int _timeSourceUsed;

    /// <summary>
    /// Gets what is run.
    /// </summary>
    public RuntimeLaunch Launch { get; }

    /// <summary>
    /// Gets the log of the runtime.
    /// </summary>
    public RuntimeLog Log { get; }

    /// <summary>
    /// Gets the dispatcher of the main thread.
    /// </summary>
    public MainThreadDispatcher Dispatcher { get; }

    /// <summary>
    /// Gets the control of the engine.
    /// </summary>
    public EngineControl Control { get; }

    /// <summary>
    /// Gets the catchers of the runtime.
    /// </summary>
    public RuntimeCatchers Catchers { get; }

    /// <summary>
    /// Gets or sets what reads runtime configurations.
    /// </summary>
    public RuntimeConfigurationLocator ConfigurationLocator { get; set; } = new();

    /// <summary>
    /// Gets or sets where the assemblies of modules live.
    /// </summary>
    public IAssemblyPlacementPolicy PlacementPolicy { get; set; } = new DefaultAssemblyPlacementPolicy();

    /// <summary>
    /// Gets or sets the runtime configuration of the application.
    /// </summary>
    public RuntimeConfiguration? Configuration { get; set; }

    /// <summary>
    /// Gets or sets the settings of the runtime.
    /// </summary>
    public RuntimeSettings Settings { get; set; }

    /// <summary>
    /// Gets or sets the modules of the application.
    /// </summary>
    public ModulePlan? Plan { get; set; }

    /// <summary>
    /// Gets or sets the contexts the assemblies are loaded in.
    /// </summary>
    public ModuleContexts? Contexts { get; set; }

    /// <summary>
    /// Gets the loaded modules, in load order, without the application.
    /// </summary>
    public List<LoadedModule> Modules { get; } = [];

    /// <summary>
    /// Gets or sets the application.
    /// </summary>
    public LoadedModule? Application { get; set; }

    /// <summary>
    /// Gets or sets the services of the engine, once the module that owns them is started.
    /// </summary>
    public IServiceCatalog? Services { get; set; }

    /// <summary>
    /// Gets the loops of the engine, once the module that owns the services has given the clocks.
    /// </summary>
    public MainLoops? Loops { get; private set; }

    /// <summary>
    /// Gets the primary loop, once there are loops.
    /// </summary>
    public MainLoop? MainLoop => Loops?.PrimaryLoop;

    /// <summary>
    /// Gets the engine: the runtime runs everything in its scope (<see cref="Kernel.Lifecycle.EngineScope"/>).
    /// </summary>
    public EngineInstance Engine { get; }

    /// <summary>
    /// Gets or sets the exit code an entry point asked for.
    /// </summary>
    public int? RequestedExitCode { get; set; }

    /// <summary>
    /// Gets the modules started so far, in the order they started.
    /// </summary>
    public IReadOnlyList<LoadedModule> Started
    {
        get
        {
            lock (_gate)
            {
                return [.. _started];
            }
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RuntimeContext"/> class.
    /// </summary>
    /// <param name="launch">What is run.</param>
    /// <param name="log">The log of the runtime.</param>
    /// <param name="dispatcher">The dispatcher of the main thread.</param>
    /// <param name="control">The control of the engine.</param>
    public RuntimeContext(
        RuntimeLaunch launch, RuntimeLog log,
        MainThreadDispatcher dispatcher, EngineControl control)
    {
        Launch = launch;
        Log = log;
        Dispatcher = dispatcher;
        Control = control;
        Settings = RuntimeSettings.Create(null, launch.Arguments);
        Catchers = new RuntimeCatchers(log,
            () => Services?.Find<IFailureSystem>(),
            () => Services?.Find<ILogger>() is not null);
        Engine = new EngineInstance(launch.ApplicationName, control, dispatcher, () => Services);
    }

    /// <summary>
    /// Makes the loops on the clocks of the engine. They only run in the last stage, but the modules add to them, and
    /// schedule on them, as they start.
    /// </summary>
    /// <param name="timing">The clocks, from the module that owns the services.</param>
    public void MakeLoops(ITimingSystem timing)
    {
        timing.Engine.FixedStep = Settings.FixedTimeStep;

        var primary = new MainLoopOptions
        {
            Name = "Main",
            TargetFrameRate = Settings.TargetFrameRate,
            MaxDeltaTime = Settings.MaxDeltaTime,
            MaxFixedSteps = Settings.MaxFixedSteps
        };
        Loops = new MainLoops(primary, timing, Dispatcher, Catchers.MainLoop, Control)
        {
            PrimaryLoop =
            {
                MaxFrames = Settings.MaxFrames,
                JobSystem = () => Services?.Find<IJobSystem>()
            }
        };
        Engine.SetLoops(timing, Loops);
    }

    /// <summary>
    /// Gives the system clock and the engine clock the time source of the settings, once: as soon as a module has added
    /// it, so that the clocks the modules after it make have it too. Safe from any thread.
    /// </summary>
    /// <returns><c>false</c> when nobody has added it yet.</returns>
    public bool UseTimeSource()
    {
        if (_timeSourceUsed != 0)
        {
            return true;
        }

        ITimingSystem timing = Engine.Timing;
        if (!timing.Sources.TryGet(Settings.TimeSource, out ITimeSource? source))
        {
            return false;
        }

        // To set a source is to take its time, so the one they have already is not set again
        if (Interlocked.Exchange(ref _timeSourceUsed, 1) == 0 && !ReferenceEquals(source, timing.System.Source))
        {
            timing.System.Source = source;
            timing.Engine.Source = source;
        }

        return true;
    }

    /// <summary>
    /// Records that a module started. Safe from any thread.
    /// </summary>
    /// <param name="module">The module.</param>
    public void MarkStarted(LoadedModule module)
    {
        lock (_gate)
        {
            _started.Add(module);
        }
    }

    /// <summary>
    /// Records that a module stopped. Safe from any thread.
    /// </summary>
    /// <param name="module">The module.</param>
    public void MarkStopped(LoadedModule module)
    {
        lock (_gate)
        {
            _started.Remove(module);
        }
    }
}
