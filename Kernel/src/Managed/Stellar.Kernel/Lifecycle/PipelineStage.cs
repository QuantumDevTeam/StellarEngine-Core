namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// The stages of a pipeline, in their usual order. Whoever runs them (<see cref="IPipeline.Run"/>) may take another.
/// </summary>
public enum PipelineStage
{
    /// <summary>Preparation before the update.</summary>
    PreUpdate,

    /// <summary>
    /// The fixed steps that are due, before the main update: none, one or several (<see cref="IFixedUpdatable"/>). They
    /// follow their clocks, not the runs.
    /// </summary>
    FixedUpdate,

    /// <summary>The main update.</summary>
    Update,

    /// <summary>Post-processing after the update.</summary>
    PostUpdate,

    /// <summary>Synchronization with the native side before rendering.</summary>
    PreRender,

    /// <summary>The main render.</summary>
    Render,

    /// <summary>Flush and cleanup after rendering.</summary>
    PostRender
}
