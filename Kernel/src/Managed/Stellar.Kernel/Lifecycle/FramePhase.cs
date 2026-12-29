namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// The phases, in the usual order of a frame. Whoever runs them (<see cref="IPhases.Run"/>) may take another.
/// </summary>
public enum FramePhase
{
    /// <summary>Preparation before the update.</summary>
    PreUpdate,

    /// <summary>
    /// The fixed steps that are due, before the main update: none, one or several (<see cref="IFixedUpdatable"/>). They
    /// follow their clocks, not the frames.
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
