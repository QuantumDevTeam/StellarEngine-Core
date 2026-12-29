using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Loops;
using Stellar.Runtime.Loops;

namespace {{ProjectName}};

/// <summary>
/// The main loop: what a frame is. It is yours: leave phases out, change their order, put your own work between them.
/// </summary>
public sealed class MainLoop(IPhases phases)
    : FrameLoop<FrameLoopMeta>(new FrameLoopMeta("Main", LoopPlacement.MainThread))
{
    protected override ValueTask Frame(ILoopContext context)
    {
        phases.Begin(context.StopToken);

        phases.Run(FramePhase.PreUpdate);
        phases.Run(FramePhase.FixedUpdate);
        phases.Run(FramePhase.Update);
        phases.Run(FramePhase.PostUpdate);

        phases.Run(FramePhase.PreRender);
        phases.Run(FramePhase.Render);
        phases.Run(FramePhase.PostRender);

        phases.End();
        return default;
    }
}
