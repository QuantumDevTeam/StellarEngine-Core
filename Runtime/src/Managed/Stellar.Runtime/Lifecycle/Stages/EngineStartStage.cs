using Stellar.Kernel;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Modules;
using Stellar.Kernel.Services;
using Stellar.Runtime.Configuration;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Loop;
using Stellar.Runtime.Modules;

namespace Stellar.Runtime.Lifecycle.Stages;

/// <summary>
/// Starts the engine: the engine instance is created with its clocks and loops, then the modules start level by
/// level, Stellar.Core first.
/// </summary>
/// <remarks>
/// Modules of one level never depend on each other: with <c>ModuleInitializationParallelism</c> above 1 those
/// above the core start side by side, on worker threads. By default, every module starts on the main thread, in order.
/// The modules stop in the reverse order they started.
/// </remarks>
public sealed class EngineStartStage
    : IRuntimeStage
{
    /// <inheritdoc/>
    public string Name => "Engine start";

    /// <inheritdoc/>
    public CatchLevel CatchLevel => CatchLevel.Initialization;

    private static async Task StartAsJobs(
        IJobSystem system,
        RuntimeContext context, List<LoadedModule> modules)
    {
        Dictionary<string, ModuleStartJob> jobs = new();

        // create
        foreach (LoadedModule module in modules)
        {
            Identifier[] earlier =
            [
                .. module.Data.After
                    .Where(jobs.ContainsKey)
                    .Select(id => jobs[id].UID)
            ];
            jobs[module.Id] = new ModuleStartJob(context, module, earlier);
        }

        // describe
        foreach (ModuleStartJob job in jobs.Values)
        {
            system.Ended += job.OnEnded;
        }

        try
        {
            // schedule
            foreach (ModuleStartJob job in jobs.Values)
            {
                system.Scheduler.Schedule(job);
            }

            // wait. Everyone first: nothing may still be starting when the engine stops because of a failure
            await Task.WhenAll(jobs.Values.Select(job => job.Ready)).ConfigureAwait(
                ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);

            // Then in order: WhenAll throws whichever ended first, perhaps a canceled module instead of the cause
            foreach (ModuleStartJob job in jobs.Values)
            {
                await job.Ready;
            }
        }
        finally
        {
            // undescribe
            foreach (ModuleStartJob job in jobs.Values)
            {
                system.Ended -= job.OnEnded;
            }
        }
    }

    private static async Task StartAsTasks(RuntimeContext context, List<LoadedModule> modules)
    {
        using var slots = new SemaphoreSlim(context.Settings.ModuleInitializationParallelism);
        Dictionary<string, Task> started = new();

        foreach (LoadedModule module in modules)
        {
            // create
            Task[] earlier =
            [
                .. module.Data.After
                    .Where(started.ContainsKey)
                    .Select(id => started[id])
            ];

            // schedule
            started[module.Id] = StartAfter(earlier, module);
        }

        // wait
        await Task.WhenAll(started.Values);

        return; // UTILS

        // start
        async Task StartAfter(Task[] earlier, LoadedModule module)
        {
            await Task.WhenAll(earlier);
            // ReSharper disable once AccessToDisposedClosure
            await slots.WaitAsync();

            try
            {
                await Task.Run(() => ModuleStarter.Start(context, module));
            }
            finally
            {
                // ReSharper disable once AccessToDisposedClosure
                slots.Release();
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask StartAsync(RuntimeContext context)
    {
        RuntimeSettings settings = context.Settings;
        context.Time.EngineClock.FixedStep = settings.FixedTimeStep;

        // create and configure loop is require
        context.Loops ??= new MainLoops(
            new MainLoopOptions { Name = "Main" },
            context.Time, context.Dispatcher,
            context.Catchers.MainLoop, context.Control);
        context.Loops.ConfigurePrimary(new MainLoopOptions
        {
            TargetFrameRate = settings.TargetFrameRate,
            MaxDeltaTime = settings.MaxDeltaTime,
            MaxFixedSteps = settings.MaxFixedSteps
        });
        context.Loops.PrimaryLoop.MaxFrames = settings.MaxFrames;
        context.Loops.PrimaryLoop.JobSystem = () => context.Services?.Find<IJobSystem>();

        // creating engine is required
        context.Engine ??= new EngineInstance(
            context.Launch.ApplicationName, context.Control,
            context.Time, context.Loops, context.Dispatcher,
            () => context.Services);

        // starting by groups
        foreach (IGrouping<ModuleLevel, LoadedModule> level in context.Modules
                     .GroupBy(module => module.Data.Level)
                     .OrderBy(group => group.Key))
        {
            if (context.Control.IsStopRequested)
            {
                return;
            }

            List<LoadedModule> modules = [.. level];

            // if parallelism is not require
            if (context.Settings.ModuleInitializationParallelism == 1
                || modules.Count == 1
                || level.Key <= ModuleLevel.Core)
            {
                foreach (LoadedModule module in modules)
                {
                    ModuleStarter.Start(context, module);
                }

                continue;
            }

            // as jobs (after IJobSystem service adding)
            if (context.Services?.Find<IJobSystem>() is { } system)
            {
                await StartAsJobs(system, context, modules);
                continue;
            }

            // as tasks (before IJobSystem service adding)
            await StartAsTasks(context, modules);
        }
    }

    /// <inheritdoc/>
    public ValueTask StopAsync(RuntimeContext context)
    {
        // stop in reverse order 1 by 1
        foreach (LoadedModule module in context.Started
                     .Where(module => !module.IsApplication)
                     .Reverse())
        {
            ModuleStarter.Stop(context, module);
        }

        // stop loop and exit
        context.Loops?.Stop();
        return ValueTask.CompletedTask;
    }
}
