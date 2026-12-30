using System.Runtime.CompilerServices;

using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;
using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// The fixed steps of the participants. They follow the clocks: whoever calls <see cref="CatchUp"/> says what time it is, and the
/// steps due by then are made, in the order of their moments.
/// </summary>
/// <param name="owner">The pipeline.</param>
/// <param name="run">The run: a stop asked for ends the steps.</param>
/// <param name="stage">The stage of the fixed steps.</param>
/// <param name="waiter">Waits for what a step needs.</param>
/// <param name="failures">Takes the failures.</param>
/// <param name="calls">Calls the participants.</param>
internal sealed class FixedSteps(
    Pipeline owner, PipelineRun run, Stage stage, StageWaiter waiter, StageCalls calls, PipelineFailures failures)
{
    /// <summary>
    /// How much time the steps dropped so far, in microseconds.
    /// </summary>
    private readonly ProfilerCounter _dropped = new($"Loop.{owner.Label.Name}.FixedDropped", ProfilerCategory.Loop);

    /// <summary>
    /// The clocks somebody makes fixed steps on, in the order their first participants are called.
    /// </summary>
    private readonly List<StepClock> _clocks = [];

    /// <summary>
    /// The list <see cref="_clocks"/> were made for. There is another array after a change.
    /// </summary>
    private StageEntry[] _known = [];

    /// <summary>
    /// Sorts the participants by their clocks again, if some came or left. A clock that stays keeps its steps.
    /// </summary>
    private void Regroup()
    {
        StageEntry[] current = stage.Entries;
        if (ReferenceEquals(current, _known))
        {
            return;
        }

        _known = current;

        Dictionary<IClock, StepClock> before = new(ReferenceEqualityComparer.Instance);
        foreach (StepClock clock in _clocks)
        {
            before[clock.Clock] = clock;
        }

        _clocks.Clear();
        foreach (IGrouping<IClock, Participant> group in current
                     .Select(entry => entry.Participant)
                     .GroupBy<Participant, IClock>(participant => participant.Clock,
                         ReferenceEqualityComparer.Instance))
        {
            StepClock clock = before.GetValueOrDefault(group.Key) ?? new StepClock(group.Key);
            clock.Participants = [.. group];
            _clocks.Add(clock);
        }
    }

    /// <summary>
    /// Finds the clock whose step comes next: the earliest of those due. Of two at one moment, the first in
    /// <see cref="_clocks"/>.
    /// </summary>
    /// <returns><c>null</c> when no step is due, or every clock has made as many as one call may.</returns>
    private StepClock? FindNext()
    {
        StepClock? next = null;
        foreach (StepClock clock in _clocks)
        {
            if (clock.Made < owner.MaxFixedSteps
                && clock.IsDue
                && (next is null || clock.IsBefore(next)))
            {
                next = clock;
            }
        }

        return next;
    }

    /// <summary>
    /// Ends the steps of a clock for this call: drops what it could not catch up with, and shows the run how far it is
    /// to the next step.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="profiler">The recording, or <c>null</c>.</param>
    private void Finish(StepClock clock, IProfilerSession? profiler)
    {
        if (clock.Made >= owner.MaxFixedSteps)
        {
            clock.DropRest();
        }

        if (profiler is not null && clock.Dropped > 0)
        {
            _dropped.Set(profiler, (long)(clock.Dropped * 1_000_000));
        }

        clock.Participants[0].Reading!.FixedAlpha = clock.Alpha;
    }

    /// <summary>
    /// Makes one step of a clock, once what it needs has ended.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <param name="jobs">The job system, or <c>null</c> when there is none.</param>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    /// <returns><c>false</c> when a stop was asked for: the step was not made.</returns>
    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
    private async ValueTask<bool> RunStep(StepClock clock, IJobSystem? jobs, IProfilerSession? profiler)
    {
        if (run.IsStopRequested)
        {
            return false;
        }

        if (waiter.IsNeeded(stage))
        {
            await waiter.Before(stage, jobs, profiler);
        }

        if (run.IsStopRequested)
        {
            return false;
        }

        clock.Advance();
        calls.RunStep(stage, clock, profiler);
        stage.Followers.Start(stage, jobs, failures);
        return true;
    }

    /// <summary>
    /// Makes every step due by a moment.
    /// </summary>
    /// <param name="sources">What time it is.</param>
    /// <param name="jobs">The job system, or <c>null</c> when there is none.</param>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
    public async ValueTask CatchUp(SourceReadings sources, IJobSystem? jobs, IProfilerSession? profiler)
    {
        Regroup();
        foreach (StepClock clock in _clocks)
        {
            clock.Read(sources);
        }

        while (FindNext() is { } next)
        {
            if (!await RunStep(next, jobs, profiler))
            {
                return;
            }
        }

        foreach (StepClock clock in _clocks)
        {
            Finish(clock, profiler);
        }
    }

    /// <summary>
    /// Lets the steps due by a moment go by without making them: the pipeline is paused.
    /// </summary>
    /// <param name="sources">What time it is.</param>
    public void Skip(SourceReadings sources)
    {
        Regroup();
        foreach (StepClock clock in _clocks)
        {
            clock.Read(sources);
            clock.DropRest();
        }
    }
}
