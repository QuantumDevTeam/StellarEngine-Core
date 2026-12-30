using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Loops;

/// <summary>
/// Leads the engine on its main thread: starts and stops the loops, runs the work posted to the main thread, and calls
/// the work it maintains.
/// </summary>
/// <remarks>
/// It has no step of its own: it acts when there is a reason, and is idle otherwise. Every member may be used from any
/// thread, and every setting changed while it runs.
/// </remarks>
public interface IMaintainer
    : IQuantumObject
{
    /// <summary>
    /// Gets the loops that run.
    /// </summary>
    IReadOnlyList<ILoop> Loops { get; }

    /// <summary>
    /// Gets or sets the main loop: the engine stops when it ends. <c>null</c>: the engine goes on until it is asked to
    /// stop.
    /// </summary>
    ILoop? Main { get; set; }

    /// <summary>
    /// Gets or sets what the maintainer does while there is nothing to do; <see cref="IdleMode.Both"/> by default.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Thrown for <see cref="IdleMode.Maintainer"/>: it cannot wake itself.
    /// </exception>
    IdleMode Idle { get; set; }

    /// <summary>
    /// Gets or sets how long before something is due the maintainer stops sleeping; zero to sleep to the end, and
    /// maybe be late. Nothing to <see cref="IdleMode.Spin"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for a negative time.</exception>
    TimeSpan SpinWindow { get; set; }

    /// <summary>
    /// Gets or sets who wakes the loops that sleep with <see cref="IdleMode.Maintainer"/>;
    /// <see cref="Stellar.Kernel.Loops.WakeMode.Clock"/> by default. A change counts from the next wait of a loop.
    /// </summary>
    WakeMode WakeMode { get; set; }

    /// <summary>
    /// Gets or sets how long before a loop is due the maintainer starts no other work, so as to wake it on time; 0.5 ms by
    /// default. Only for <see cref="Stellar.Kernel.Loops.WakeMode.Clock"/>.
    /// </summary>
    /// <remarks>After every wake at least one work runs, however long this is.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for a negative time.</exception>
    TimeSpan WakeAhead { get; set; }

    /// <summary>
    /// Gets or sets how long a stopping engine waits for its loops and for the work it maintains. Counted from the
    /// request to stop.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for a negative time.</exception>
    TimeSpan StopTimeout { get; set; }

    /// <summary>
    /// Starts a loop where its <see cref="ILoopMeta.Placement"/> says. A loop started while the engine itself starts
    /// waits until every module and the application are up.
    /// </summary>
    /// <param name="loop">The loop.</param>
    /// <exception cref="ArgumentException">Thrown if it runs already, or another loop with its name does.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown if the engine is stopping, or another loop has the main thread already.
    /// </exception>
    void Start(ILoop loop);

    /// <summary>
    /// Asks a loop to stop.
    /// </summary>
    /// <param name="loop">The loop.</param>
    /// <returns>A task that completes when the loop has ended; at once if it does not run.</returns>
    Task StopAsync(ILoop loop);

    /// <summary>
    /// Adds work to maintain. It is called for the first time as soon as possible.
    /// </summary>
    /// <param name="work">The work.</param>
    /// <exception cref="ArgumentException">Thrown if it is there already.</exception>
    void Add(IMaintained work);

    /// <summary>
    /// Removes work. A call that runs goes on to its end.
    /// </summary>
    /// <param name="work">The work.</param>
    /// <returns><c>true</c> if it was there.</returns>
    bool Remove(IMaintained work);

    /// <summary>
    /// Asks to call work, now or later. Of several requests the earliest counts, and the call answers all of them: the
    /// work asks again for what is left.
    /// </summary>
    /// <param name="work">The work. Nothing happens if it was removed.</param>
    /// <param name="delay">In how long; as soon as possible by default.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for a negative time.</exception>
    void Wake(IMaintained work, TimeSpan delay = default);
}
