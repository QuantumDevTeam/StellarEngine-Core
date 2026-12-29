using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Quantization;
using Stellar.Runtime.Lifecycle;

namespace Stellar.Runtime.Loops;

/// <summary>
/// Tells the failure system what the loops and the work of a maintainer throw, and stops the engine if it says so.
/// </summary>
/// <param name="catcher">Reports the failures.</param>
/// <param name="control">The control of the engine.</param>
internal sealed class MaintainerFailures(Catcher catcher, EngineControl control)
{
    /// <summary>
    /// Reports an exception.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <param name="operation">What threw it.</param>
    /// <param name="sender">Where.</param>
    /// <param name="isStopping">Whether it was asked to stop: a cancellation is a usual end then.</param>
    /// <returns>
    /// The failure if the work that threw it must stop; <c>null</c> if it goes on. The engine was asked to stop already
    /// if it has to.
    /// </returns>
    public Failure? Report(Exception exception, string operation, IQuantumObject sender, bool isStopping)
    {
        bool isCancelled = exception is OperationCanceledException;
        if (isCancelled && isStopping)
        {
            return null;
        }

        Failure? failure = catcher.Report(exception,
            operation,
            isCancelled ? FailureLevel.Warning : null,
            sender: sender);

        if (failure?.Reaction is not { } reaction || !reaction.Stops())
        {
            return null;
        }

        if ((reaction & FailureReaction.StopEngine) != 0)
        {
            control.RequestStop(failure);
        }

        return failure;
    }

    /// <summary>
    /// Reports what got out of a loop: it always stops the engine.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <param name="operation">The loop.</param>
    /// <param name="sender">The loop.</param>
    /// <returns>The failure.</returns>
    public Failure? ReportFatal(Exception exception, string operation, IQuantumObject sender)
    {
        Failure? failure = catcher.Report(exception,
            operation,
            FailureLevel.CriticalError,
            sender: sender);

        if (failure is null)
        {
            control.RequestStop(exception);
        }
        else
        {
            control.RequestStop(failure);
        }

        return failure;
    }

    /// <summary>
    /// Reports something that went wrong without an exception, and goes on.
    /// </summary>
    /// <param name="message">What.</param>
    public void Warn(string message)
    {
        catcher.Report(message, FailureLevel.Warning);
    }

    /// <summary>
    /// Runs work posted to a thread. A failure that must stop it stops the engine: the work belongs to nobody else.
    /// </summary>
    /// <param name="action">The work.</param>
    /// <param name="sender">Whose thread it is.</param>
    public void RunPosted(Action action, IQuantumObject sender)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            if (Report(exception, "work posted to a thread of the engine",
                    sender, control.IsStopRequested) is { } failure)
            {
                control.RequestStop(failure);
            }
        }
    }
}
