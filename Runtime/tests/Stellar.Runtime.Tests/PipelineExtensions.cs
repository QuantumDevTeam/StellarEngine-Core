using Stellar.Kernel.Lifecycle;

namespace Stellar.Runtime.Tests;

/// <summary>
/// A whole frame, as a usual main loop makes it.
/// </summary>
internal static class PipelineExtensions
{
    public static void RunFrame(this IPipeline pipeline, CancellationToken stop = default)
    {
        pipeline.Begin(stop);
        foreach (PipelineStage stage in Enum.GetValues<PipelineStage>())
        {
            pipeline.Run(stage);
        }

        pipeline.End();
    }
}
