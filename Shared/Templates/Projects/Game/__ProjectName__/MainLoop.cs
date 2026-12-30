using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Loops;
using Stellar.Runtime.Loops;

namespace {{ProjectName}};

/// <summary>
/// The main loop: what a frame is. It is yours: leave stages out, change their order, put your own work between them.
/// </summary>
/// <remarks>
/// <para>The loop is given a pipeline and does not know whose it is. <c>engine.MainPipeline</c> is the simple choice:
/// the modules add their participants to it, as <see cref="EntryPoint"/> does with itself. A second loop takes a pipeline of its own:
/// <c>engine.CreatePipeline("Preview")</c>.</para>
/// <para>Simplified here: one loop, on the main thread, with the usual stages only. A stage of your own is an interface
/// and a line: <c>IStage physics = pipeline.Create&lt;IPhysics&gt;("Physics");</c>, then
/// <c>await pipeline.Run(physics);</c> where it belongs.</para>
/// </remarks>
public sealed class MainLoop(IPipeline pipeline)
    : FrameLoop<FrameLoopMeta>(new FrameLoopMeta("Main", LoopPlacement.MainThread))
{
    protected override async ValueTask Frame(ILoopContext context)
    {
        pipeline.Begin(context.StopToken);

        await pipeline.Run(pipeline.PreUpdate);
        await pipeline.Run(pipeline.FixedUpdate);
        await pipeline.Run(pipeline.Update);
        await pipeline.Run(pipeline.PostUpdate);

        await pipeline.Run(pipeline.PreRender);
        await pipeline.Run(pipeline.Render);
        await pipeline.Run(pipeline.PostRender);

        pipeline.End();
    }
}
