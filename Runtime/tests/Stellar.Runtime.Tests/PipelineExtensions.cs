using Stellar.Kernel.Lifecycle;

namespace Stellar.Runtime.Tests;

/// <summary>
/// A whole frame, as a usual main loop makes it.
/// </summary>
internal static class PipelineExtensions
{
    /// <summary>
    /// Runs one stage and holds the thread until it has ended.
    /// </summary>
    public static void RunStage(this IPipeline pipeline, IStage stage)
    {
        pipeline.Run(stage).AsTask().GetAwaiter().GetResult();
    }

    public static void RunFrame(this IPipeline pipeline, CancellationToken stop = default)
    {
        pipeline.Begin(stop);
        foreach (IStage stage in pipeline.Stages)
        {
            pipeline.RunStage(stage);
        }

        pipeline.End();
    }
}
