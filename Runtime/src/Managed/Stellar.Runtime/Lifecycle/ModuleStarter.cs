using System.Reflection;
using System.Runtime.ExceptionServices;

using Stellar.Kernel.Configuration;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.LoggingSystem;
using Stellar.Kernel.Services;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Configuration;
using Stellar.Runtime.Modules;

namespace Stellar.Runtime.Lifecycle;

/// <summary>
/// Starts and stops the entry point of a module.
/// </summary>
/// <remarks>
/// <para>Nobody joins the pipeline of the main loop by itself: an entry point adds whom it wants there. If that is the
/// entry point too, it is taken out before it stops.</para>
/// <para>The first entry point that owns the services of the engine (<see cref="IServiceHost"/>, Stellar.Core) gets
/// the services of the runtime before it runs, and from then on every entry point gets the services, the logger and
/// the failure dispatcher. It also gives the clocks (<see cref="ITimingSystem"/>): the pipeline is made on them right
/// after it.</para>
/// </remarks>
public static class ModuleStarter
{
    /// <summary>
    /// Starts a module.
    /// </summary>
    /// <param name="context">The runtime.</param>
    /// <param name="module">The module.</param>
    /// <exception cref="ModuleLoadException">Thrown if the entry point returns a code other than 0.</exception>
    public static void Start(RuntimeContext context, LoadedModule module)
    {
        context.Log.Step($"Starting {module}");
        context.MarkStarted(module);

        if (module.EntryPointType is null)
        {
            return;
        }

        RuntimeConfiguration configuration = ModuleConfiguration.For(
            context.Configuration ?? new RuntimeConfiguration(),
            module, context.ConfigurationLocator);
        StellarEntryPoint entryPoint = Create(module.EntryPointType, configuration);
        module.EntryPoint = entryPoint;

        if (entryPoint is IServiceHost host && context.Services is null)
        {
            context.Services = host.Services;
            RuntimeServices.Publish(context, host.Services);
        }

        IServiceCatalog? services = context.Services;
        var runContext = new RuntimeRunContext(context, services?.Find<ILogger>(),
            services?.Find<IFailureSystem>(), services, context.Engine);

        int code = entryPoint.Run(in runContext);

        // The module that owns the services may have brought a logger
        context.Log.Logger ??= context.Services?.Find<ILogger>();

        if (code != 0)
        {
            context.RequestedExitCode ??= code;
            throw new ModuleLoadException($"The module {module.Id} did not start: its entry point returned {code}");
        }

        // The clocks come with the owner of the services, and the pipeline needs them before anybody else starts
        if (context.MainPipeline is null
            && entryPoint is IServiceHost
            && services?.Find<ITimingSystem>() is { } timing)
        {
            context.MakePipeline(timing);
            RuntimeServices.PublishPipeline(context, services);
        }

        if (context.MainPipeline is not null)
        {
            context.UseTimeSource();
        }
    }

    /// <summary>
    /// Stops a module. What fails while stopping is caught and logged, the module is stopped anyway.
    /// </summary>
    /// <param name="context">The runtime.</param>
    /// <param name="module">The module.</param>
    public static void Stop(RuntimeContext context, LoadedModule module)
    {
        context.Log.Step($"Stopping {module}");

        if (module.EntryPoint is { } entryPoint)
        {
            // ReSharper disable once SuspiciousTypeConversion.Global
            if (entryPoint is IParticipant participant)
            {
                context.MainPipeline?.Remove(participant);
            }

            StopReason reason = context.Control.IsStopRequested ? context.Control.StopReason : StopReason.Regular;

            context.Catchers.Engine.Guard(() =>
                {
                    var stopContext = new RuntimeStopContext(context, reason);
                    entryPoint.RequestStop(in stopContext);
                }, $"the stop of {module.Id}", FailureKind.Module, context);

            context.Catchers.Engine.Guard(entryPoint.Dispose, $"the disposal of {module.Id}", FailureKind.Module,
                context);

            if (entryPoint is IServiceHost host && ReferenceEquals(host.Services, context.Services))
            {
                RuntimeServices.Withdraw(host.Services);
                context.Services = null;
            }

            module.EntryPoint = null;

            context.Log.Logger = context.Services?.Find<ILogger>();
        }

        context.MarkStopped(module);
    }

    private static StellarEntryPoint Create(Type type, RuntimeConfiguration configuration)
    {
        try
        {
            return (StellarEntryPoint)Activator.CreateInstance(type, configuration)!;
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
        catch (MissingMethodException exception)
        {
            throw new ModuleLoadException(
                $"The entry point {type.FullName} needs a public constructor that takes a {nameof(RuntimeConfiguration)}",
                exception);
        }
    }
}
