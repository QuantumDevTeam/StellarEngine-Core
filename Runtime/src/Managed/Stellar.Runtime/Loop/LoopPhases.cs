using System.Runtime.CompilerServices;

using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;

namespace Stellar.Runtime.Loop;

/// <summary>
/// Runs a phase of a frame: calls the participants that have code for it, each caught on its own.
/// </summary>
/// <param name="loop">The loop, as the participants see it.</param>
/// <param name="participants">The participants.</param>
/// <param name="failures">Takes what they throw.</param>
internal sealed class LoopPhases(IMainLoop loop, Participants participants, LoopFailures failures)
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
    /// Calls <c>FixedUpdate</c> of a participant as many times as its clock asks for in this frame. Apart from
    /// <see cref="Call"/> to keep that one small: it runs far more often.
    /// </summary>
    /// <param name="participant">Whom to call.</param>
    /// <param name="frame">Its clock in this frame.</param>
    /// <param name="frameIndex">The number of the frame.</param>
    /// <param name="unscaledDelta">The real time since the previous frame.</param>
    private void CallFixed(
        Participant participant, ClockFrame frame,
        ulong frameIndex, double unscaledDelta)
    {
        double step = frame.FixedStep > 0 ? frame.FixedStep : frame.Delta;
        var context = new FrameContext(loop, FramePhase.FixedUpdate, frameIndex, participant.Clock, frame.Time, step,
            unscaledDelta);

        for (int index = 0; index < frame.FixedSteps; index++)
        {
            participant.FixedUpdatable!.FixedUpdate(in context);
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
        if (phase == FramePhase.FixedUpdate)
        {
            CallFixed(participant, frame, frameIndex, unscaledDelta);
            return;
        }

        var context = new FrameContext(loop, phase, frameIndex, participant.Clock, frame.Time, frame.Delta,
            unscaledDelta);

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
    /// <param name="phase">The phase.</param>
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
