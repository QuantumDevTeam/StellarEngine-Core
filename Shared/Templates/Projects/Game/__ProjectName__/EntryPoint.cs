using Stellar.Kernel.Configuration;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.Lifecycle;

namespace {{ProjectName}};

/// <summary>
/// The game. The runtime starts it once the engine is up; it starts <see cref="MainLoop"/> and adds itself to the pipeline
/// of it, so that <see cref="Update"/> is called in every frame. Ctrl+C, or <see cref="IEngineControl.RequestStop"/>, stops the engine.
/// </summary>
[StellarEntryPoint]
public sealed class EntryPoint(RuntimeConfiguration configuration)
    : StellarEntryPoint("{{ProjectName}}", configuration), IUpdatable
{
    public override int Run<TContext>(ref readonly TContext context)
    {
        Console.WriteLine($"{RuntimeConfiguration.ProjectName} is running on StellarEngine {RuntimeConfiguration.StellarEngineVersion}");
        if (context.Engine is not { } engine)
        {
            return 1;
        }

        // Nobody is added by itself. Others go the same way: an IUpdatable, with a clock and an order if needed
        engine.MainPipeline.Add(this);

        // The settings TargetFrameRate and MaxFrames. The engine stops when the main loop ends
        var loop = new MainLoop(engine.MainPipeline);
        loop.Meta.Read(RuntimeConfiguration);
        engine.Maintainer.Main = loop;
        engine.Maintainer.Start(loop);
        return 0;
    }

    public void Update(in StageContext context)
    {
    }

    public override void RequestStop<TContext>(ref readonly TContext context)
    {
        // The engine has taken this entry point out of MainPipeline already: Update is not called any more. The other
        // participants, those you added yourself, are yours to remove: engine.MainPipeline.Remove(...)
    }

    public override void Dispose()
    {
    }
}
