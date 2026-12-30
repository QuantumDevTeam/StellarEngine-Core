using System.Collections.Concurrent;

using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Threading;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Threading.Precise;

namespace Stellar.Runtime.Threading;

/// <summary>
/// The queue of work for one thread: the one that created it, or the one it was bound to (<see cref="Bind"/>).
/// </summary>
public sealed class MainThreadDispatcher
    : IMainThreadDispatcher, IDisposable
{
    private readonly ConcurrentQueue<Action> _queue = new();
    private readonly AutoResetEvent _signal = new(false);
    private volatile int _threadId = Environment.CurrentManagedThreadId;

    /// <inheritdoc/>
    public bool IsMainThread => Environment.CurrentManagedThreadId == _threadId;

    /// <summary>
    /// Makes the calling thread the one this dispatcher runs work on: for a loop on a thread of its own, created
    /// before its thread.
    /// </summary>
    public void Bind()
    {
        _threadId = Environment.CurrentManagedThreadId;
    }

    /// <summary>
    /// Gets whether work is waiting.
    /// </summary>
    public bool HasWork => !_queue.IsEmpty;

    /// <summary>
    /// Ends the wait of the thread (<see cref="WaitForWork(TimeSpan)"/>), or the next one if it does not wait now.
    /// </summary>
    public void Wake()
    {
        try
        {
            _signal.Set();
        }
        catch (ObjectDisposedException)
        {
            // The engine is gone: nobody will run the work, and a late poster must not crash the process
        }
    }

    /// <inheritdoc/>
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        _queue.Enqueue(action);
        Wake();
    }

    /// <inheritdoc/>
    public Task InvokeAsync(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (IsMainThread)
        {
            try
            {
                action();
                return Task.CompletedTask;
            }
            catch (Exception exception)
            {
                return Task.FromException(exception);
            }
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Post(() =>
        {
            try
            {
                action();
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });

        return completion.Task;
    }

    private static async Task Complete<T>(Func<Task<T>> work, TaskCompletionSource<T> completion)
    {
        try
        {
            completion.SetResult(await work());
        }
        catch (OperationCanceledException exception)
        {
            completion.SetCanceled(exception.CancellationToken);
        }
        catch (Exception exception)
        {
            completion.SetException(exception);
        }
    }

    /// <inheritdoc/>
    public Task<T> InvokeAsync<T>(Func<T> function)
    {
        ArgumentNullException.ThrowIfNull(function);

        return InvokeAsync(() => Task.FromResult(function()));
    }

    /// <inheritdoc/>
    public Task InvokeAsync(Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        return InvokeAsync(async () =>
        {
            await work();
            return true;
        });
    }

    /// <inheritdoc/>
    public Task<T> InvokeAsync<T>(Func<Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        // Whoever waits for it goes on elsewhere, not inside the work of the main thread
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        if (IsMainThread)
        {
            _ = Complete(work, completion);
        }
        else
        {
            Post(() => _ = Complete(work, completion));
        }

        return completion.Task;
    }

    /// <summary>
    /// Runs the work that is waiting. Work posted meanwhile waits for the next call.
    /// </summary>
    /// <param name="catcher">Catches what the work throws.</param>
    /// <param name="level">Where the work runs: whether a failure is fatal.</param>
    /// <returns><c>true</c> if the engine must stop because of something the work threw.</returns>
    /// <exception cref="InvalidOperationException">Thrown if called from another thread.</exception>
    public bool Drain(Catcher catcher, CatchLevel level)
    {
        if (!IsMainThread)
        {
            throw new InvalidOperationException("The work of the main thread runs on the main thread only");
        }

        if (_queue.IsEmpty)
        {
            return false;
        }

        bool mustStop = false;

        for (int count = _queue.Count; count > 0 && _queue.TryDequeue(out Action? action); count--)
        {
            mustStop |= RuntimeCatchers.MustStop(level, catcher.Guard(action, "work posted to the main thread"));
        }

        return mustStop;
    }

    /// <summary>
    /// Runs the work that is waiting, through a function that catches what it throws. Work posted meanwhile waits for
    /// the next call.
    /// </summary>
    /// <param name="run">Runs one work.</param>
    /// <exception cref="InvalidOperationException">Thrown if called from another thread.</exception>
    public void Drain(Action<Action> run)
    {
        if (!IsMainThread)
        {
            throw new InvalidOperationException("The work of a thread runs on that thread only");
        }

        for (int count = _queue.Count; count > 0 && _queue.TryDequeue(out Action? action); count--)
        {
            run(action);
        }
    }

    /// <summary>
    /// Waits until work is posted, or <see cref="Wake"/> is called.
    /// </summary>
    /// <param name="timeout">The longest wait.</param>
    /// <returns><c>true</c> if the wait ended before that.</returns>
    public bool WaitForWork(TimeSpan timeout)
    {
        return HasWork || _signal.WaitOne(timeout);
    }

    /// <summary>
    /// Waits as <see cref="WaitForWork(TimeSpan)"/>, and ends on time.
    /// </summary>
    /// <param name="timer">The timer of the calling thread.</param>
    /// <param name="time">The longest wait, above zero.</param>
    /// <returns><c>true</c> if the wait ended before that.</returns>
    internal bool WaitForWork(PreciseTimer timer, TimeSpan time)
    {
        return HasWork || timer.Sleep(_signal, time);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _signal.Dispose();
    }
}
