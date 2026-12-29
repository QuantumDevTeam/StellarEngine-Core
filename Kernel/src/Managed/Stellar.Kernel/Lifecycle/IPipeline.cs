using System;
using System.Threading;

using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// Calls its participants stage by stage. It has no pace and no thread of its own: whoever owns it, usually a loop,
/// says when a run begins, which stages it has and when it ends.
/// </summary>
/// <remarks>
/// <para>A participant takes part in the stages of the interfaces it implements (<see cref="IUpdatable"/>,
/// <see cref="IFixedUpdatable"/>, <see cref="IRenderable"/>); one whose clock is paused is skipped.</para>
/// <para>Adding, removing, scheduling and every setting are safe from any thread; a participant comes and goes at the
/// next <see cref="Begin"/>. <see cref="Begin"/>, <see cref="Run"/> and <see cref="End"/> are for one caller at a
/// time.</para>
/// <para>The timers of <see cref="ITimers.Schedule"/> run in <see cref="Begin"/>, on the thread of the caller: they
/// may touch what the participants do.</para>
/// </remarks>
/// <example>
/// <code>
/// pipeline.Begin(context.StopToken);
/// pipeline.Run(PipelineStage.Update);
/// pipeline.Run(PipelineStage.Render);
/// pipeline.End();
/// </code>
/// </example>
public interface IPipeline
    : ILabeled, ITimers
{
    /// <summary>
    /// Gets the number of the current run, from 0. Between two runs: how many there were.
    /// </summary>
    ulong Index { get; }

    /// <summary>
    /// Gets or sets whether the pipeline is skipped. The runs and the timers go on, the clocks are not paused. Counts
    /// from the next <see cref="Begin"/>.
    /// </summary>
    bool IsPaused { get; set; }

    /// <summary>
    /// Gets or sets the longest step a run reports, in seconds of the time source of each clock; 0 for no limit.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for a negative number, or not a number.</exception>
    double MaxDeltaTime { get; set; }

    /// <summary>
    /// Gets or sets the most fixed steps a clock makes in one run; the time beyond is dropped. 0: it makes none.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for a negative number.</exception>
    int MaxFixedSteps { get; set; }

    /// <summary>
    /// Raised in <see cref="End"/>, on the thread of the caller, after everyone was called. Not raised while paused.
    /// </summary>
    event Action? Ended;

    /// <summary>
    /// Adds a participant.
    /// </summary>
    /// <param name="participant">
    /// The participant: an <see cref="IUpdatable"/>, an <see cref="IFixedUpdatable"/>, an <see cref="IRenderable"/>, or
    /// several of them.
    /// </param>
    /// <param name="clock">The clock it follows; <see cref="ITimers.Clock"/> by default.</param>
    /// <param name="order">Lower runs first in every stage; equal orders run in the order they were added.</param>
    /// <exception cref="ArgumentException">Thrown if the participant takes part in no stage.</exception>
    void Add(IQuant participant, IClock? clock = null, int order = 0);

    /// <summary>
    /// Removes a participant.
    /// </summary>
    /// <param name="participant">The participant.</param>
    /// <returns><c>true</c> if it was there.</returns>
    bool Remove(IQuant participant);

    /// <summary>
    /// Begins a run: takes the participants added meanwhile, reads the clocks once for the whole run, runs the timers
    /// that are due.
    /// </summary>
    /// <param name="stop">Cancelled when the caller is asked to stop: the stages left are skipped.</param>
    /// <exception cref="InvalidOperationException">Thrown if the previous run has not ended.</exception>
    void Begin(CancellationToken stop = default);

    /// <summary>
    /// Runs a stage. Any stage may be left out, or run in another order.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <exception cref="InvalidOperationException">Thrown outside <see cref="Begin"/> and <see cref="End"/>.</exception>
    void Run(PipelineStage stage);

    /// <summary>
    /// Ends the run.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown if no run has begun.</exception>
    void End();
}
