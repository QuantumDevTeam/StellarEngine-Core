using Stellar.Kernel.Lifecycle;

namespace Stellar.Kernel.JobSystem;

/// <summary>
/// By when a frame needs a job: the primary loop waits for it right before that phase, and helps with it.
/// </summary>
/// <remarks>
/// A phase that has passed when the job is given is the one of the next frame. The phases have the names of
/// <see cref="FramePhase"/>.
/// </remarks>
public enum JobDeadline
{
    /// <summary>The deadline the job system gives to jobs that name none: its setting, <see cref="None"/> at first.</summary>
    Default = 0,

    /// <summary>No frame waits for the job: it may live longer than one, as the loading of a level does.</summary>
    None,

    /// <summary>Before whatever phase comes next.</summary>
    NextPhase,

    /// <summary>Before <see cref="FramePhase.PreUpdate"/>: the start of the next frame.</summary>
    PreUpdate,

    /// <summary>Before <see cref="FramePhase.FixedUpdate"/>.</summary>
    FixedUpdate,

    /// <summary>Before <see cref="FramePhase.Update"/>.</summary>
    Update,

    /// <summary>Before <see cref="FramePhase.PostUpdate"/>.</summary>
    PostUpdate,

    /// <summary>Before <see cref="FramePhase.PreRender"/>.</summary>
    PreRender,

    /// <summary>Before <see cref="FramePhase.Render"/>.</summary>
    Render,

    /// <summary>Before <see cref="FramePhase.PostRender"/>.</summary>
    PostRender
}
