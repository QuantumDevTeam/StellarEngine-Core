using System.Runtime.CompilerServices;

using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Pipelines;

/// <summary>
/// Runs a stage: calls the participants that have code for it, each caught on its own.
/// </summary>
/// <param name="owner">The pipeline, as the participants see it.</param>
/// <param name="participants">The participants.</param>
/// <param name="failures">Takes what they throw.</param>
internal sealed class StageCalls(IPipeline owner, Participants participants, PipelineFailures failures)
{
    /// <summary>
    /// The stages of a run, in the order they run.
    /// </summary>
    public static readonly PipelineStage[] All = Enum.GetValues<PipelineStage>();

    /// <summary>
    /// For each stage, its span in the profiler: <c>Loop.Update</c>, <c>Loop.Render</c> and so on.
    /// </summary>
    private static readonly ProfilerMarker[] Markers =
    [
        .. All.Select(stage => new ProfilerMarker($"Loop.{stage}",
            stage <= PipelineStage.PostUpdate
                ? ProfilerCategory.Update
                : ProfilerCategory.Render))
    ];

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
    /// <param name="clock">The clock, already at the step to be made.</param>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    public void RunStep(StepClock clock, IProfilerSession? profiler)
    {
        using ProfilerScope scope = Markers[(int)PipelineStage.FixedUpdate].Auto(profiler);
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
                    $"{PipelineStage.FixedUpdate} of {participant.Quant.GetType().FullName}, step {clock.Step},",
                    PipelineStage.FixedUpdate);
            }

            detailed?.Write(ProfilerEvent.Now(participant.Marker, ProfilerEventKind.End));
        }
    }

    /// <summary>
    /// Calls the method of a participant that belongs to a stage. The contract is there for sure: only participants
    /// with code for the stage come here (<see cref="Participants.In"/>).
    /// </summary>
    /// <param name="participant">Whom to call.</param>
    /// <param name="reading">Its clock in this run.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="runIndex">The number of the run.</param>
    /// <param name="unscaledDelta">The real time since the previous run.</param>
    /// <remarks>
    /// Inlined on purpose: it runs for every participant in every stage, and a call of its own costs about a tenth of
    /// that.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Call(
        Participant participant, ClockReading reading, PipelineStage stage,
        ulong runIndex, double unscaledDelta)
    {
        var context = new StageContext(owner, stage, runIndex,
            participant.Clock, reading.Time, reading.Delta, unscaledDelta, reading.FixedAlpha);

        switch (stage)
        {
            case PipelineStage.PreUpdate: participant.Updatable!.PreUpdate(in context); break;
            case PipelineStage.Update: participant.Updatable!.Update(in context); break;
            case PipelineStage.PostUpdate: participant.Updatable!.PostUpdate(in context); break;
            case PipelineStage.PreRender: participant.Renderable!.PreRender(in context); break;
            case PipelineStage.Render: participant.Renderable!.Render(in context); break;
            case PipelineStage.PostRender: participant.Renderable!.PostRender(in context); break;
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
    public void Run(PipelineStage stage, ulong runIndex, double unscaledDelta, IProfilerSession? profiler)
    {
        using ProfilerScope scope = Markers[(int)stage].Auto(profiler);
        IProfilerSession? detailed = profiler is { Detail: ProfilerDetail.Participants } ? profiler : null;

        foreach (Participant participant in participants.In(stage))
        {
            ClockReading reading = participant.Reading!;
            if (!reading.Running)
            {
                continue;
            }

            detailed?.Write(ProfilerEvent.Now(participant.Marker, ProfilerEventKind.Begin));

            try
            {
                Call(participant, reading, stage, runIndex, unscaledDelta);
            }
            catch (Exception exception)
            {
                failures.Report(exception, $"{stage} of {participant.Quant.GetType().FullName}", stage);
            }

            detailed?.Write(ProfilerEvent.Now(participant.Marker, ProfilerEventKind.End));
        }
    }
}
