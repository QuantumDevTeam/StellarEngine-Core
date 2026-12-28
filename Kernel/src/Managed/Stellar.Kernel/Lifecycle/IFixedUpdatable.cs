using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// Takes part in the fixed steps of a main loop: physics, a deterministic simulation.
/// </summary>
/// <remarks>
/// <para>An update like <see cref="IUpdatable.Update"/>, but at the pace of a clock instead of the frames: one step
/// each <see cref="Timing.IClock.EffectiveFixedStep"/> seconds of it. A frame runs the steps that are due right before
/// <see cref="FramePhase.Update"/>: none, one or several. A clock that is paused, or has no fixed step, makes
/// none.</para>
/// <para>Everyone on a clock makes a step before anyone makes the next one. The steps of different clocks go in the
/// order of their moments.</para>
/// <para>The number of steps per frame is limited (<see cref="MainLoopOptions.MaxFixedSteps"/>), so that a slow frame
/// does not make the next one slower. The time beyond is dropped: the steps fall behind the clock, but none of their
/// numbers is skipped.</para>
/// </remarks>
public interface IFixedUpdatable
    : IQuant
{
    /// <summary>
    /// Runs one fixed step.
    /// </summary>
    /// <param name="context">The step.</param>
    void FixedUpdate(in FixedContext context);
}
