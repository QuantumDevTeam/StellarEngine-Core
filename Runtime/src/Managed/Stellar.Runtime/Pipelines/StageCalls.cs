using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// Runs a stage: calls the participants that have code for it, each caught on its own.
/// </summary>
/// <param name="owner">The pipeline, as the participants see it.</param>
/// <param name="failures">Takes what they throw.</param>
internal sealed class StageCalls(IPipeline owner, PipelineFailures failures)
{
    /// <summary>
    /// Calls <c>FixedUpdate</c> of a participant for one fixed step.
    /// </summary>
    /// <param name="participant">Whom to call.</param>
    /// <param name="clock">Its clock, already at the step to be made.</param>
    private void CallFixed(Participant participant, StepClock clock)
    {
        var context = new FixedContext(owner, clock.Clock, clock.Step, clock.Time, clock.Length);

        participant.FixedUpdatable!.FixedUpdate(in context);
    }

    /// <summary>
    /// Runs one fixed step of a clock: calls everyone who makes it, in order. One that throws does not stop the others,
    /// and is called again in the next step.
    /// </summary>
    /// <param name="stage">The stage of the fixed steps.</param>
    /// <param name="clock">The clock, already at the step to be made.</param>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    public void RunStep(Stage stage, StepClock clock, IProfilerSession? profiler)
    {
        using ProfilerScope scope = stage.Marker.Auto(profiler);
        IProfilerSession? detailed = profiler is { Detail: ProfilerDetail.Participants } ? profiler : null;

        foreach (Participant participant in clock.Participants)
        {
            detailed?.Write(ProfilerEvent.Now(participant.Marker, ProfilerEventKind.Begin));

            try
            {
                CallFixed(participant, clock);
            }
            catch (Exception exception)
            {
                failures.Report(exception,
                    $"{stage} of {participant.Quant.GetType().FullName}, step {clock.Step},",
                    stage);
            }

            detailed?.Write(ProfilerEvent.Now(participant.Marker, ProfilerEventKind.End));
        }
    }

    /// <summary>
    /// Runs a stage: calls everyone who has code for it, in order. One that throws does not stop the others; one whose
    /// clock is paused is skipped.
    /// </summary>
    /// <param name="stage">The stage; for the fixed steps there is <see cref="RunStep"/>.</param>
    /// <param name="runIndex">The number of the run.</param>
    /// <param name="unscaledDelta">The real time since the previous run, in seconds, whatever the clocks do.</param>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    public void Run(Stage stage, ulong runIndex, double unscaledDelta, IProfilerSession? profiler)
    {
        using ProfilerScope scope = stage.Marker.Auto(profiler);
        IProfilerSession? detailed = profiler is { Detail: ProfilerDetail.Participants } ? profiler : null;

        ClockReading? current = null;
        StageContext context = default;
        foreach (StageEntry entry in stage.Entries)
        {
            Participant participant = entry.Participant;
            ClockReading reading = participant.Reading!;
            if (!reading.Running)
            {
                continue;
            }

            // Most are on one clock: the context is made again only for another one
            if (!ReferenceEquals(reading, current))
            {
                current = reading;
                context = new StageContext(owner, stage, runIndex,
                    participant.Clock, reading.Time, reading.Delta, unscaledDelta, reading.FixedAlpha);
            }

            detailed?.Write(ProfilerEvent.Now(participant.Marker, ProfilerEventKind.Begin));

            try
            {
                entry.Call!(in context);
            }
            catch (Exception exception)
            {
                failures.Report(exception, $"{stage} of {participant.Quant.GetType().FullName}", stage);
            }

            detailed?.Write(ProfilerEvent.Now(participant.Marker, ProfilerEventKind.End));
        }
    }
}
