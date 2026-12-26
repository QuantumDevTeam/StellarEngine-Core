using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Lifecycle;

namespace Stellar.Runtime.Loop;

/// <summary>
/// What a loop does with a failure in a frame: tells the failure system, which decides whether the engine stops.
/// </summary>
/// <param name="loop">The loop.</param>
/// <param name="catcher">Catches what runs in the loop.</param>
/// <param name="control">The control of the engine.</param>
internal sealed class LoopFailures(IMainLoop loop, Catcher catcher, EngineControl control)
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
    /// <param name="what">What threw it, without the name of the loop.</param>
    /// <param name="phase">The phase.</param>
    public void Report(Exception exception, string what, FramePhase phase)
    {
        Decide(catcher.Report(exception, $"{what} in {loop.Name}", sender: loop, phase: phase));
    }

    /// <summary>
    /// Runs a callback and tells the failure system what it throws; nothing gets out of here.
    /// </summary>
    /// <param name="callback">The callback.</param>
    /// <param name="what">What it is, for the message.</param>
    public void Guard(Action callback, string what)
    {
        Decide(catcher.Guard(callback, what, FailureKind.Engine, loop));
    }
}
