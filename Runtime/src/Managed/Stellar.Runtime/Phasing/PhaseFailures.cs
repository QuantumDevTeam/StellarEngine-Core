using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Lifecycle;

namespace Stellar.Runtime.Phasing;

/// <summary>
/// What happens to a failure in a phase: the failure system is told, and decides whether the engine stops.
/// </summary>
/// <param name="owner">The phases.</param>
/// <param name="catcher">Catches what they run.</param>
/// <param name="control">The control of the engine.</param>
internal sealed class PhaseFailures(IPhases owner, Catcher catcher, EngineControl control)
{
    /// <summary>
    /// Stops the engine if the failure system said so.
    /// </summary>
    /// <param name="failure">The failure, or <c>null</c> when nothing failed.</param>
    private void Decide(Failure? failure)
    {
        if (RuntimeCatchers.MustStop(CatchLevel.MainLoop, failure))
        {
            control.RequestStop(failure!);
        }
    }

    /// <summary>
    /// Tells the failure system about an exception already caught in a phase.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <param name="what">What threw it, without the name of the phases.</param>
    /// <param name="phase">The phase.</param>
    public void Report(Exception exception, string what, FramePhase phase)
    {
        Decide(catcher.Report(exception, $"{what} in {owner.Label.Name}", sender: owner, phase: phase));
    }

    /// <summary>
    /// Runs a callback and tells the failure system what it throws; nothing gets out of here.
    /// </summary>
    /// <param name="callback">The callback.</param>
    /// <param name="what">What it is, for the message.</param>
    public void Guard(Action callback, string what)
    {
        Decide(catcher.Guard(callback, what, FailureKind.Engine, owner));
    }
}
