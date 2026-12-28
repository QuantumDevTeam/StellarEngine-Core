using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Services;
using Stellar.Kernel.Threading;

namespace Stellar.Runtime.Lifecycle;

/// <summary>
/// The services the runtime itself provides to the engine, in the registry of the module that owns the services: the
/// engine instance, its control and its main thread before that module runs, the loops after it, once it has given the
/// clocks (<see cref="Kernel.Timing.ITimingSystem"/>).
/// </summary>
public static class RuntimeServices
{
    /// <summary>
    /// Publishes the services that need nothing: before the module that owns the registry runs.
    /// </summary>
    /// <param name="context">The runtime.</param>
    /// <param name="services">The registry.</param>
    public static void Publish(RuntimeContext context, IServiceCatalog services)
    {
        services.Set<IEngineControl>(context.Control);
        services.Set<IMainThreadDispatcher>(context.Dispatcher);
        services.Set<IEngineInstance>(context.Engine);
    }

    /// <summary>
    /// Publishes the loops, if there are any: after the module that owns the registry has given the clocks.
    /// </summary>
    /// <param name="context">The runtime.</param>
    /// <param name="services">The registry.</param>
    public static void PublishLoops(RuntimeContext context, IServiceCatalog services)
    {
        if (context.Loops is { } loops)
        {
            services.Set<IMainLoops>(loops);
        }

        if (context.MainLoop is { } mainLoop)
        {
            services.Set<IMainLoop>(mainLoop);
        }
    }

    /// <summary>
    /// Withdraws the services of the runtime.
    /// </summary>
    /// <param name="services">The registry.</param>
    public static void Withdraw(IServiceCatalog services)
    {
        services.Remove<IMainLoop>();
        services.Remove<IMainLoops>();
        services.Remove<IEngineInstance>();
        services.Remove<IMainThreadDispatcher>();
        services.Remove<IEngineControl>();
    }
}
