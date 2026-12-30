using System;
using System.Threading.Tasks;

using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Threading;

/// <summary>
/// Runs work on the main thread of the engine.
/// </summary>
/// <remarks>
/// The engine starts, runs its frames and stops on one thread. Work posted from other threads runs there between the
/// steps of the startup and at the start of every frame, and <c>await</c> on the main thread comes back to it.
/// </remarks>
public interface IMainThreadDispatcher
    : IQuantumObject
{
    /// <summary>
    /// Gets whether the calling thread is the main thread.
    /// </summary>
    bool IsMainThread { get; }

    /// <summary>
    /// Queues work for the main thread.
    /// </summary>
    /// <param name="action">The work.</param>
    void Post(Action action);

    /// <summary>
    /// Runs work on the main thread: at once if called from it, queued otherwise.
    /// </summary>
    /// <param name="action">The work.</param>
    /// <returns>A task that completes when the work has run.</returns>
    Task InvokeAsync(Action action);

    /// <summary>
    /// Runs work on the main thread and gives back its result: at once if called from it, queued otherwise.
    /// </summary>
    /// <param name="function">The work.</param>
    /// <typeparam name="T">The result.</typeparam>
    /// <returns>A task with the result, or with what the work threw.</returns>
    Task<T> InvokeAsync<T>(Func<T> function);

    /// <summary>
    /// Runs work that waits on the main thread. The thread is free while it waits, and every <c>await</c> comes back to
    /// it.
    /// </summary>
    /// <param name="work">The work.</param>
    /// <returns>A task that completes when the whole work has ended, not at its first <c>await</c>.</returns>
    Task InvokeAsync(Func<Task> work);

    /// <summary>
    /// Runs work that waits on the main thread and gives back its result, as <see cref="InvokeAsync(Func{Task})"/>.
    /// </summary>
    /// <param name="work">The work.</param>
    /// <typeparam name="T">The result.</typeparam>
    /// <returns>A task with the result, once the whole work has ended.</returns>
    Task<T> InvokeAsync<T>(Func<Task<T>> work);
}
