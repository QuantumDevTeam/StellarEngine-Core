using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Loops;
using Stellar.Runtime.Loops;

namespace {{ProjectName}};

/// <summary>
/// The main loop: what a frame is. It is yours: leave stages out, change their order, put your own work between them.
/// </summary>
public sealed class MainLoop(IPipeline pipeline)
    : FrameLoop<FrameLoopMeta>(new FrameLoopMeta("Main", LoopPlacement.MainThread))
{
    protected override ValueTask Frame(ILoopContext context)
    {
        pipeline.Begin(context.StopToken);

        pipeline.Run(PipelineStage.PreUpdate);
        pipeline.Run(PipelineStage.FixedUpdate);
        pipeline.Run(PipelineStage.Update);
        pipeline.Run(PipelineStage.PostUpdate);

        pipeline.Run(PipelineStage.PreRender);
        pipeline.Run(PipelineStage.Render);
        pipeline.Run(PipelineStage.PostRender);

        pipeline.End();
        return default;
    }
}
