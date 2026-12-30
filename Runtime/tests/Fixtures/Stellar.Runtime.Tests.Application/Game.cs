using System.Runtime.Loader;

using Stellar.Kernel.Configuration;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Loops;
using Stellar.Kernel.Services;
using Stellar.Kernel.Threading;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Loops;
using Stellar.Runtime.Tests.Host;

namespace Stellar.Runtime.Tests.Application;

/// <summary>
/// Runs three frames and stops the engine. What it does is set by the test through the data of the process.
/// </summary>
public sealed class Game(RuntimeConfiguration configuration)
    : StellarEntryPoint("Tests/Game", configuration), IUpdatable, IRenderable
{
    public const string BehaviorKey = "Stellar.Runtime.Tests.Behavior";

    private IEngineControl? _engine;
    private int _frames;
    private IMainThreadDispatcher? _dispatcher;

    private static string Behavior => AppContext.GetData(BehaviorKey) as string ?? string.Empty;

    public override int Run<TContext>(ref readonly TContext context)
    {
        _engine = context.Services?.Find<IEngineControl>();

        Events.Add($"app:run context={AssemblyLoadContext.GetLoadContext(GetType().Assembly)?.Name} "
                   + $"host={AssemblyLoadContext.GetLoadContext(typeof(Events).Assembly)?.Name} "
                   + $"pipeline={context.Services?.Find<IPipeline>() is not null} "
                   + $"main={context.Services?.Find<IMainThreadDispatcher>()?.IsMainThread} "
                   + $"engine={context.Engine?.Name} clock={context.Services?.Find<ITimingSystem>()?.Engine.Name}");

        if (Behavior == "add-source")
        {
            context.Engine!.Timing.Sources.Set("Game", new StandingTime());
        }

        if (Behavior != "not-added")
        {
            context.Services?.Find<IPipeline>()?.Add(this);
        }

        if (Behavior == "no-loop")
        {
            context.Engine!.Timers.Schedule(0.05, () => _engine?.RequestStop(StopReason.Regular));
        }
        else if (context.Services?.Find<IPipeline>() is { } pipeline)
        {
            bool hasThread = Behavior == "threads";
            var loop = new GameLoop("Main", pipeline, hasThread ? LoopPlacement.Thread : LoopPlacement.MainThread);
            loop.Meta.Read(RuntimeConfiguration);
            context.Engine!.Maintainer.Main = loop;
            context.Engine!.Maintainer.Start(loop);
            if (hasThread)
            {
                _dispatcher = context.Engine!.Dispatcher;
                context.Engine!.Maintainer.Start(
                    new GameLoop("Preview", context.Engine!.CreatePipeline("Preview"), LoopPlacement.Thread));
            }
        }

        return Behavior switch
        {
            "fail-run" => 3,
            "throw-run" => throw new InvalidOperationException("the game cannot start"),
            _ => 0
        };
    }

    public void Update(in StageContext context)
    {
        _frames++;
        Events.Add($"app:update {context.RunIndex}");
        if (_dispatcher is { } dispatcher)
        {
            // Blocks on purpose: it would never end if the main thread were not free
            bool isMain = dispatcher.InvokeAsync(() => dispatcher.IsMainThread).GetAwaiter().GetResult();
            Events.Add($"app:thread update={dispatcher.IsMainThread} posted={isMain}");
        }

        if (Behavior == "add-source" && _frames == 1)
        {
            Events.Add($"app:time {context.Time}");
        }

        if (Behavior == "throw-update" && _frames == 1)
        {
            throw new InvalidOperationException("a bad frame");
        }

        if (_frames == 3)
        {
            _engine?.RequestStop(StopReason.Regular);
        }
    }

    public void Render(in StageContext context)
    {
        Events.Add($"app:render {context.RunIndex}");
    }

    public override void RequestStop<TContext>(ref readonly TContext context)
    {
        Events.Add($"app:stop {context.Reason}");
    }

    public override void Dispose()
    {
        Events.Add("app:dispose");
    }

    private sealed class GameLoop(string name, IPipeline pipeline, LoopPlacement placement)
        : FrameLoop<FrameLoopMeta>(new FrameLoopMeta(name, placement))
    {
        protected override async ValueTask Frame(ILoopContext context)
        {
            pipeline.Begin(context.StopToken);
            await pipeline.Run(pipeline.Update);
            await pipeline.Run(pipeline.Render);
            pipeline.End();
        }
    }

    private sealed class StandingTime
        : ITimeSource
    {
        public double Now => 100;
    }
}
