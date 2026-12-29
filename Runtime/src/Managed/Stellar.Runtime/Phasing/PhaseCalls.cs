using System.Runtime.CompilerServices;

using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Phasing;

/// <summary>
/// Runs a phase of a frame: calls the participants that have code for it, each caught on its own.
/// </summary>
/// <param name="owner">The phases, as the participants see them.</param>
/// <param name="participants">The participants.</param>
/// <param name="failures">Takes what they throw.</param>
internal sealed class PhaseCalls(IPhases owner, Participants participants, PhaseFailures failures)
{
    /// <summary>
    /// The phases of a frame, in the order they run.
    /// </summary>
    public static readonly FramePhase[] All = Enum.GetValues<FramePhase>();

    /// <summary>
    /// For each phase, its span in the profiler: <c>Loop.Update</c>, <c>Loop.Render</c> and so on.
    /// </summary>
    private static readonly ProfilerMarker[] Markers =
    [
        .. All.Select(phase => new ProfilerMarker($"Loop.{phase}",
            phase <= FramePhase.PostUpdate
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
        using ProfilerScope scope = Markers[(int)FramePhase.FixedUpdate].Auto(profiler);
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
                    $"{FramePhase.FixedUpdate} of {participant.Quant.GetType().FullName}, step {clock.Step},",
                    FramePhase.FixedUpdate);
            }

            detailed?.Write(ProfilerEvent.Now(participant.Marker, ProfilerEventKind.End));
        }
    }

    /// <summary>
    /// Calls the method of a participant that belongs to a phase. The contract is there for sure: only participants
    /// with code for the phase come here (<see cref="Participants.In"/>).
    /// </summary>
    /// <param name="participant">Whom to call.</param>
    /// <param name="frame">Its clock in this frame.</param>
    /// <param name="phase">The phase.</param>
    /// <param name="frameIndex">The number of the frame.</param>
    /// <param name="unscaledDelta">The real time since the previous frame.</param>
    /// <remarks>
    /// Inlined on purpose: it runs for every participant in every phase, and a call of its own costs about a tenth of
    /// that.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Call(
        Participant participant, ClockFrame frame, FramePhase phase,
        ulong frameIndex, double unscaledDelta)
    {
        var context = new FrameContext(owner, phase, frameIndex,
            participant.Clock, frame.Time, frame.Delta, unscaledDelta, frame.FixedAlpha);

        switch (phase)
        {
            case FramePhase.PreUpdate: participant.Updatable!.PreUpdate(in context); break;
            case FramePhase.Update: participant.Updatable!.Update(in context); break;
            case FramePhase.PostUpdate: participant.Updatable!.PostUpdate(in context); break;
            case FramePhase.PreRender: participant.Renderable!.PreRender(in context); break;
            case FramePhase.Render: participant.Renderable!.Render(in context); break;
            case FramePhase.PostRender: participant.Renderable!.PostRender(in context); break;
        }
    }

    /// <summary>
    /// Runs a phase: calls everyone who has code for it, in order. One that throws does not stop the others; one whose
    /// clock is paused is skipped.
    /// </summary>
    /// <param name="phase">The phase; for the fixed steps there is <see cref="RunStep"/>.</param>
    /// <param name="frameIndex">The number of the frame.</param>
    /// <param name="unscaledDelta">The real time since the previous frame, in seconds, whatever the clocks do.</param>
    /// <param name="profiler">The recording, or <c>null</c> when nobody records.</param>
    public void Run(FramePhase phase, ulong frameIndex, double unscaledDelta, IProfilerSession? profiler)
    {
        using ProfilerScope scope = Markers[(int)phase].Auto(profiler);
        IProfilerSession? detailed = profiler is { Detail: ProfilerDetail.Participants } ? profiler : null;

        foreach (Participant participant in participants.In(phase))
        {
            ClockFrame frame = participant.Frame!;
            if (!frame.Running)
            {
                continue;
            }

            detailed?.Write(ProfilerEvent.Now(participant.Marker, ProfilerEventKind.Begin));

            try
            {
                Call(participant, frame, phase, frameIndex, unscaledDelta);
            }
            catch (Exception exception)
            {
                failures.Report(exception, $"{phase} of {participant.Quant.GetType().FullName}", phase);
            }

            detailed?.Write(ProfilerEvent.Now(participant.Marker, ProfilerEventKind.End));
        }
    }
}
