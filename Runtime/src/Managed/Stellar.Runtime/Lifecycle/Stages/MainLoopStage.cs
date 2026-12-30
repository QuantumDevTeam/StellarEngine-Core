using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Runtime.Failures;

namespace Stellar.Runtime.Lifecycle.Stages;

/// <summary>
/// Gives the main thread to the maintainer until the engine is asked to stop. The loops started meanwhile run from
/// here on. With the <c>MainLoop</c> setting off, the engine stops as soon as the application has started.
/// </summary>
public sealed class MainLoopStage
    : IRuntimeStage
{
    /// <inheritdoc/>
    public string Name => "Main loop";

    /// <inheritdoc/>
    public CatchLevel CatchLevel => CatchLevel.Engine;

    /// <inheritdoc/>
    public ValueTask StartAsync(RuntimeContext context)
    {
        if (!context.Settings.MainLoop)
        {
            context.Control.RequestStop(StopReason.Regular);
            return ValueTask.CompletedTask;
        }

        if (context.MainPipeline is null)
        {
            throw new InvalidOperationException(
                "There are no clocks: no module gave them (ITimingSystem). Stellar.Core gives them");
        }

        if (!context.UseTimeSource())
        {
            throw new InvalidOperationException(
                $"No module has added the time source of the setting TimeSource, {context.Settings.TimeSource}. "
                + $"There are: {string.Join(", ", context.Engine.Timing.Sources.Keys)}");
        }

        if (context.Maintainer.Loops.Count == 0 && context.MainPipeline.HasParticipants)
        {
            context.Catchers.MainLoop.Report(
                "There is a participant of the pipeline, but no loop was started: nobody calls it. Start one in the entry "
                + "point: engine.Maintainer.Start",
                FailureLevel.Warning);
        }

        context.Control.SetState(EngineState.Running);
        context.Maintainer.Run();
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask StopAsync(RuntimeContext context)
    {
        return ValueTask.CompletedTask;
    }
}
