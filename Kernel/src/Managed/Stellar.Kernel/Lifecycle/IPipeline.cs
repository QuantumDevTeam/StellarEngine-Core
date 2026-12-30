using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;

namespace Stellar.Kernel.Lifecycle;

// #<WIP>
/// <summary>
/// Calls its participants stage by stage. It has no pace and no thread of its own: whoever owns it, usually a loop,
/// says when a run begins, which stages it has and when it ends.
/// </summary>
/// <remarks>
/// <para>A participant takes part in the stages of the interfaces it implements (<see cref="IUpdatable"/>,
/// <see cref="IFixedUpdatable"/>, <see cref="IRenderable"/>, and the contracts of the stages made by
/// <see cref="Create{TParticipant}"/>); one whose clock is paused is skipped.</para>
/// <para>A stage may wait for jobs and tasks (<see cref="IStageGate.WaitFor(IJob)"/>). The thread is free meanwhile, so
/// posted work, timers of the engine and other loops may run on it between two stages.</para>
/// <para>Adding, removing, scheduling and every setting are safe from any thread; a participant comes and goes at the
/// next <see cref="Begin"/>. <see cref="Begin"/>, <see cref="Run"/> and <see cref="End"/> are for one caller at a
/// time.</para>
/// <para>The timers of <see cref="ITimers.Schedule"/> run in <see cref="Begin"/>, on the thread of the caller: they
/// may touch what the participants do.</para>
/// </remarks>
/// <example>
/// <code>
/// pipeline.Begin(context.StopToken);
/// await pipeline.Run(pipeline.Update);
/// await pipeline.Run(pipeline.Render);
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
    /// Gets every stage: the usual ones in their usual order, then the others in the order they were made.
    /// </summary>
    IReadOnlyList<IStage> Stages { get; }

    /// <summary>
    /// Gets whatever stage runs next: <c>pipeline.Next.WaitFor(job)</c>. Between two fixed steps, that is the next step.
    /// </summary>
    IStageGate Next { get; }

    /// <summary>Gets the preparation before the update: <see cref="IUpdatable.PreUpdate"/>.</summary>
    IStage PreUpdate { get; }

    /// <summary>
    /// Gets the fixed steps that are due: none, one or several (<see cref="IFixedUpdatable"/>). They follow their clocks,
    /// not the runs. Each step waits by itself, and a run without steps waits for nothing.
    /// </summary>
    IStage FixedUpdate { get; }

    /// <summary>Gets the main update: <see cref="IUpdatable.Update"/>.</summary>
    IStage Update { get; }

    /// <summary>Gets what comes after the update: <see cref="IUpdatable.PostUpdate"/>.</summary>
    IStage PostUpdate { get; }

    /// <summary>Gets the preparation before the render: <see cref="IRenderable.PreRender"/>.</summary>
    IStage PreRender { get; }

    /// <summary>Gets the main render: <see cref="IRenderable.Render"/>.</summary>
    IStage Render { get; }

    /// <summary>Gets what comes after the render: <see cref="IRenderable.PostRender"/>.</summary>
    IStage PostRender { get; }

    /// <summary>
    /// Raised in <see cref="End"/>, on the thread of the caller, after everyone was called. Not raised while paused.
    /// </summary>
    event Action? Ended;

    /// <summary>
    /// Makes a stage of one's own. It runs when it is given to <see cref="Run"/>; those added before take part too, from
    /// the next <see cref="Begin"/>.
    /// </summary>
    /// <typeparam name="TParticipant">
    /// The interface whose method the stage calls: <c>void Step(in StageContext context)</c>, under any name.
    /// </typeparam>
    /// <param name="name">The name, for people and the profiler; one of a kind in the pipeline.</param>
    /// <param name="method">The name of the method, if the interface has several.</param>
    /// <returns>The stage.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown if the name is taken, <typeparamref name="TParticipant"/> is not an interface, or it is not clear which
    /// method to call.
    /// </exception>
    IStage Create<TParticipant>(string name, string? method = null)
        where TParticipant : class, IParticipant;

    /// <summary>
    /// Runs a job between two stages: it is given to the job system once everyone was called in the first, and the second
    /// waits for it. For one time.
    /// </summary>
    /// <param name="after">The stage it starts after.</param>
    /// <param name="before">The stage that waits for it, or <see cref="Next"/>.</param>
    /// <param name="job">The job, not given to the job system yet.</param>
    /// <exception cref="ArgumentException">Thrown for a stage of another pipeline.</exception>
    /// <exception cref="InvalidOperationException">Thrown if the engine has no job system.</exception>
    void Between(IStage after, IStageGate before, IJob job);

    /// <summary>
    /// Adds a participant.
    /// </summary>
    /// <param name="participant">
    /// The participant: an <see cref="IUpdatable"/>, an <see cref="IFixedUpdatable"/>, an <see cref="IRenderable"/>, the
    /// contract of another stage, or several of them.
    /// </param>
    /// <param name="clock">The clock it follows; <see cref="ITimers.Clock"/> by default.</param>
    /// <param name="order">
    /// Lower runs first in every stage; equal orders run in the order they were added. The usual ones are in
    /// <see cref="ParticipantOrder"/>.
    /// </param>
    /// <exception cref="ArgumentException">Thrown if the participant takes part in no stage.</exception>
    void Add(IParticipant participant, IClock? clock = null, int order = 0);

    /// <summary>
    /// Removes a participant.
    /// </summary>
    /// <param name="participant">The participant.</param>
    /// <returns><c>true</c> if it was there.</returns>
    bool Remove(IParticipant participant);

    /// <summary>
    /// Begins a run: takes the participants added meanwhile, reads the clocks once for the whole run, runs the timers
    /// that are due.
    /// </summary>
    /// <param name="stop">Cancelled when the caller is asked to stop: the stages left are skipped.</param>
    /// <exception cref="InvalidOperationException">Thrown if the previous run has not ended.</exception>
    void Begin(CancellationToken stop = default);

    /// <summary>
    /// Runs a stage, once what it waits for has ended. Any stage may be left out, or run in another order.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <returns>
    /// A task to await before anything else is run. It has completed already when there was nothing to wait for; else the
    /// caller goes on in its <see cref="SynchronizationContext"/>: a loop on its own thread.
    /// </returns>
    /// <exception cref="ArgumentException">Thrown for a stage of another pipeline.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown outside <see cref="Begin"/> and <see cref="End"/>, or while another stage has not ended.
    /// </exception>
    ValueTask Run(IStage stage);

    /// <summary>
    /// Ends the run.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown if no run has begun, or a stage has not ended.</exception>
    void End();
}
