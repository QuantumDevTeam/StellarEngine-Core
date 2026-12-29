using Stellar.Kernel.Lifecycle;

namespace Stellar.Runtime.Tests;

/// <summary>
/// A whole frame, as a usual main loop makes it.
/// </summary>
internal static class PhasesExtensions
{
    public static void RunFrame(this IPhases phases, CancellationToken stop = default)
    {
        phases.Begin(stop);
        foreach (FramePhase phase in Enum.GetValues<FramePhase>())
        {
            phases.Run(phase);
        }

        phases.End();
    }
}
