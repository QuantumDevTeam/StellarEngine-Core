using Stellar.Kernel.Lifecycle;

namespace Stellar.Kernel.JobSystem;

/// <summary>
/// By when a frame needs a job: the pipeline of the main loop waits for it right before that one, and helps with it.
/// </summary>
/// <remarks>
/// A stage that has passed when the job is given is the one of the next frame. The stages have the names of
/// <see cref="PipelineStage"/>.
/// </remarks>
public enum JobDeadline
{
    /// <summary>The deadline the job system gives to jobs that name none: its setting, <see cref="None"/> at first.</summary>
    Default = 0,

    /// <summary>No frame waits for the job: it may live longer than one, as the loading of a level does.</summary>
    None,

    /// <summary>Before whatever stage comes next. Between two fixed steps, that is the next step.</summary>
    NextPhase,

    /// <summary>Before <see cref="PipelineStage.PreUpdate"/>: the start of the next frame.</summary>
    PreUpdate,

    /// <summary>
    /// Before the next fixed step (<see cref="IFixedUpdatable"/>): each of them waits for its jobs, and a frame without
    /// steps does not.
    /// </summary>
    FixedUpdate,

    /// <summary>Before <see cref="PipelineStage.Update"/>.</summary>
    Update,

    /// <summary>Before <see cref="PipelineStage.PostUpdate"/>.</summary>
    PostUpdate,

    /// <summary>Before <see cref="PipelineStage.PreRender"/>.</summary>
    PreRender,

    /// <summary>Before <see cref="PipelineStage.Render"/>.</summary>
    Render,

    /// <summary>Before <see cref="PipelineStage.PostRender"/>.</summary>
    PostRender
}
