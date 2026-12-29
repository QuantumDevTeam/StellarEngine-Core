using Stellar.Kernel.Loops;

namespace Stellar.Runtime.Loops;

/// <summary>
/// The base of loops that run in frames: does a frame, then waits until the next one is due
/// (<see cref="FrameLoopMeta.TargetFrameRate"/>). What a frame is, is up to <see cref="Frame"/>.
/// </summary>
/// <typeparam name="TMeta">The settings of this kind of loop.</typeparam>
/// <param name="meta">The settings.</param>
public abstract class FrameLoop<TMeta>(TMeta meta)
    : Loop<TMeta>(meta)
    where TMeta : FrameLoopMeta
{
    // Looks at least once at what was posted, however late the frame is
    private static async ValueTask<bool> WaitForFrame(ILoopContext context, FramePace pace)
    {
        TimeSpan left;
        do
        {
            left = pace.Left();
            bool goesOn = context.Dispatcher is null
                ? await context.WaitAsync(left)
                // ReSharper disable once MethodHasAsyncOverload
                : context.Wait(left);
            if (!goesOn)
            {
                return false;
            }
        } while (left > TimeSpan.Zero);

        pace.Next();
        return true;
    }

    /// <summary>
    /// Does one frame. The next one does not start before it has ended.
    /// </summary>
    /// <param name="context">What the loop got for this run.</param>
    /// <remarks>
    /// An exception that gets out of here stops the engine: use <see cref="ILoopContext.Guard"/> for what may fail.
    /// </remarks>
    protected abstract ValueTask Frame(ILoopContext context);

    /// <inheritdoc/>
    public override async ValueTask Run(ILoopContext context)
    {
        var pace = new FramePace(Meta);
        Meta.FrameIndex = 0;
        pace.Start();

        do
        {
            await Frame(context);
            Meta.FrameIndex++;

            if (Meta.MaxFrames is > 0 and var limit && Meta.FrameIndex >= limit)
            {
                return;
            }
        } while (await WaitForFrame(context, pace));
    }
}
