# Runtime

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Core#readme)

`Stellar.Runtime` starts and stops the engine. It reads the configuration of an application, loads the modules it was
built with, starts them, starts the application, runs the main loop, and takes everything down in the reverse
order. It starts before Stellar.Core and depends on the Kernel only: Stellar.Core is the first module it loads.

## From the executable to the game

An application is a module like any other: a library with an entry point class. What makes it executable is a
launcher Stellar.Sdk generates next to it:

| File | What it is |
|---|---|
| `Demo.exe` | The apphost of .NET, with the icon and the manifest of the game |
| `Demo.Launcher.dll` | `Main`: `StellarRuntime.Run("Demo", args)`, nothing else |
| `Demo.Launcher.deps.json` | The launcher, the runtime and the Kernel: what the process starts with |
| `Demo.Launcher.runtimeconfig.json` | The frameworks of the application |
| `Demo.dll`, `Demo.deps.json` | The application, and where everything it uses is |

Any module could get a launcher the same way. Only an application has a reason to.

```mermaid
flowchart LR
    Exe["Demo.exe"] --> Launcher["Demo.Launcher.dll"] --> Runtime["Stellar.Runtime"]
    Runtime --> Configuration["Configuration"] --> Loading["Module loading"] --> Engine["Engine start"]
    Engine --> Application["Application start"] --> Loop["Main loop"] --> Stop["Stop, in reverse"]
```

## The stages

The life of the engine is a list of stages (`IRuntimeStage`). They start in order. When one fails, or the engine is
asked to stop, the stages that started are stopped in the reverse order.

| Stage | Start | Stop | Caught at |
|---|---|---|---|
| Configuration | Reads the configuration of the application, the settings, the list of modules | | Runtime |
| Module loading | Loads every module and the application where it belongs, finds the entry points | Unloads the contexts | Runtime |
| Engine start | Creates the engine instance with its clocks and loops, starts the modules level by level, Stellar.Core first | Stops the modules in reverse | Initialization |
| Application start | Starts the application | Stops it | Initialization |
| Main loop | Runs the loops until the engine is asked to stop | Stops and joins every loop | Engine |

Nothing runs before the engine start stage: an application with a missing module fails before any of its code does.
`RuntimeHost` takes other stages, or the default ones with some replaced (`RuntimeHost.DefaultStages()`).

## The configuration

The assembly of an application says where its configuration is, with an attribute the SDK stamps on it:

```csharp
[assembly: StellarRuntimeConfiguration("Demo.stellar.runtime.config.json", "External")]
[assembly: StellarRuntimeConfiguration("Demo:Demo.stellar.runtime.config.json", "Embedded")]
```

`StellarRuntimeConfigType` in the project chooses: `Embedded` (the default), a resource of the assembly, or `External`,
a file next to it. A module has a configuration of its own the same way, from its own `.stellar.project`: the runtime
gives its entry point that one (`ModuleConfiguration`), with the keys `<module id>:Name` of the game over it. The runtime reads the attribute and the resource from the file, without loading the assembly, so it
knows how to load the application before any of it is loaded. A source of another kind is an
`IRuntimeConfigurationSource` given to `RuntimeConfigurationLocator`.

The configuration lists the modules the application loads (the `Modules` component), resolved at build time from the
dependencies of the application and the catalog of the installation, every module after the ones it depends on. The
runtime does not discover modules: it checks that they are there, and names every one that is missing.

## Where modules live

| Context | What |
|---|---|
| The default context | The launcher, the runtime, the Kernel, Stellar.Core and the wrapper of the native core, C++/CLI assemblies, the libraries the modules use. One copy of each, shared |
| One context per module | Every other module and the application |

A reference to a module always lands in the context of that module, whoever makes it: there is one copy of each
module, and its types are the same for everyone. `IAssemblyPlacementPolicy` decides where a module goes. The `.deps.json`
of the application says where every file is, the folder of the application is the fallback, native libraries
included.

## The engine instance

An engine is an object, `IEngineInstance`, not the process: its control, its clocks, its loops, its main thread and
its services belong to it. A module reaches the engine it runs in through `IRunContext.Engine`, never through
something global, so that several engines can live side by side, each started, paused, stopped and failing on its
own. Each `RuntimeHost` runs one; `EngineInstance.All` lists the engines of the process.

The runtime runs everything in the scope of its engine (`EngineScope`): the scope flows into `await`, `Task.Run` and
new threads, and whatever is reached without a context finds the right instance through it. Stellar.Core keeps one
`CoreEngine` per engine instance: services, failure levels, managed registries, and a native `CoreContext` with the
registries of the native core. `Stellar.Core.Global.Engine` is a static view of the current one. When the Core module
of an engine stops, its `CoreEngine` and native registries go with it. See [Native core](NativeAbi.md#contexts).

Code outside any engine is what `EngineScope.Detached` says: tools and tests get the default instance of the
process; an application run by `StellarRuntime.Run` gets an error instead (`DetachedPolicy.Throw`), since all its code
belongs to an engine. Code reached without the scope (a native callback, an event of the operating system, work
queued with an `Unsafe` API) enters the scope of its engine itself: `using (EngineScope.Enter(engine)) { ... }`.

## Registries

Each engine has one registry per type, made the first time it is asked for: `CoreEngine.Registry.Of<T>()`, or
`Engine.Registry.Of<T>()` for the current engine. A registry holds objects by their identifiers.

- **Only a registry registers.** `registry.Register(item)` and `registry.Pop(id)`; the registry tells the object,
  whose `Registrations` lists where it is. Disposing an object removes it from every registry it is in, of whatever
  engine. Any code can make a registry of its own: `new Registry<T>()`.
- **Base types.** The registry of a base class or a contract holds the derived objects: `class Actor :
  RegistrableQuant<Actor, ActorMeta>` puts a `Player : Actor` into the registry of actors, where
  `actors.Get(id)` finds it as an actor and `actors.Get<Player>(id)` as a player (or `null`, never a wrong cast).
- **Implicit registration.** A new `RegistrableQuant`, `RegistrableMetaQuant` or data container asks the registries
  of the current engine to take it: into the registry of its home type (the first type parameter), and of every
  type of its hierarchy marked `[StellarRegistry]`. `protected override bool RegistersImplicitly => false` turns it
  off for a class, which then registers its objects itself.

What is found by a key of its own (services by their contract, content types by extension, drivers by scheme) is a
catalog, `ICatalog<TKey, TValue>`, not a registry. The services of an engine are its `IServiceCatalog`.

The runtime publishes its part in two steps. Before Stellar.Core starts: `IEngineInstance`, `IEngineControl`,
`IMainThreadDispatcher` and `IMaintainer`. Right after it, once it has given the clocks (`ITimingSystem`): `IPipeline`,
made on those clocks. So `Timing`, `MainPipeline` and `Timers` of `IEngineInstance` throw in the entry point of Stellar.Core
itself, and are there for every module after it.

## Time

Every engine has a timing system (`ITimingSystem`, `IEngineInstance.Timing`): a tree of clocks (`IClock`). Who does what:

| Part | Has |
|---|---|
| Kernel | the contracts |
| Stellar.Core | the clocks, and nothing on top of them |
| Runtime | the maintainer, the pipeline, and the timers they run on the clocks |
| The Stellar.TimingSystem module | what a game does with a clock: `ITimingSystem.Effects`, `null` without the module |

```
System        never scaled, never paused
└── Engine    the time of the engine, the clock of its pipeline
    ├── Simulation   made by a game: paused while the menu is open
    │   └── Physics  slowed down for a slow-motion effect
    └── Interface    keeps running when the simulation is paused
```

A clock runs at `Scale` times the rate of its parent; a paused clock stops, and every clock below it with it. Its
time can be read at any moment from any thread, and pausing or scaling never makes it jump or go back, whichever thread
does it. Only [setting it](#setting-the-time) or its [source](#time-sources) does. Pausing a clock pauses what follows
it, nothing else: the participants on other clocks go on. `IClock.Changed` tells that the rate has changed or the time was set, here or above.

A removed clock (`ITimingSystem.Remove`, then `IClock.IsRemoved`) stops for good at the time it reached, and so
do the clocks below it: their participants and timers are not called any more, and no clock can be made under them.

A clock has a fixed step (`FixedStep`, or the nearest one above, the engine clock having `FixedTimeStep`): the step of
the fixed updates of the participants that follow it (see [Fixed steps](#fixed-steps)). A clock without one makes none.

### Setting the time

```csharp
game.Time = save.Time;       // a saved game
game.Time = timeline.Click;  // the timeline of an editor: a paused clock takes it too
```

The clocks below move by as much, each at its scale; one that is paused, or goes by another [source](#time-sources),
stays, and none goes below 0. Nothing runs because of it: the next frame has its usual `DeltaTime`, no fixed step is made
or missed, and a timer waits as long as it was asked to. All of them go by `IClock.Elapsed`, how long the clock has run,
which nobody can set. Measure with it too.

A clock does not bring the world back to that time: that is up to the game.

### Time sources

Every clock has a source of its seconds, an `ITimeSource`. The parent gives a clock its rate, the scale and the pauses;
the source gives the seconds. So the clocks of one tree can go by the machine, by the frames and by a server at once:

```csharp
IClock net = timing.CreateClock("Net", source: serverTime);  // shows the time of the server
IClock players = timing.CreateClock("Players", net);         // the source its parent has now

net.Source = otherServer;                                    // net alone: players keeps the first one
```

A clock that is given a source shows the time of that source. To go on from the time it had, set it back:

```csharp
double time = net.Time;
net.Source = otherServer;
net.Time = time;
```

`ITimingSystem.Sources` keeps sources by name, for others to find: `System`, the machine, is always there, and modules and
games add theirs. The setting `TimeSource` names the one for the system clock and the engine clock. The runtime gives it to
them as soon as a module has added it, before the next modules start; if nobody has by the first frame, the engine stops
and says which there are.

### The pace of the frames

`FrameLoopMeta.TargetFrameRate` counts in seconds of the machine, whatever the clocks go by. To slow the loop itself down,
not only the time the game sees, lower it, or give the loop a clock to count on:

```csharp
loop.Meta.TargetFrameRate = 60;
loop.Meta.PaceClock = pace;     // pace.Scale = 0.5: 30 frames a second
```

While that clock stands no frame comes; the work posted to the loop still runs. So do not give it a clock that moves with
the frames, and resume a paused one from outside them. `null` is the machine again.

## The main loop

The engine has no loop of its own: the application makes it, and the [maintainer](#the-maintainer) runs it. The template of
a game has one:

```csharp
public sealed class MainLoop(IPipeline pipeline)
    : FrameLoop<FrameLoopMeta>(new FrameLoopMeta("Main", LoopPlacement.MainThread))
{
    protected override async ValueTask Frame(ILoopContext context)
    {
        pipeline.Begin(context.StopToken);
        await pipeline.Run(pipeline.FixedUpdate);
        await pipeline.Run(pipeline.Update);
        await pipeline.Run(pipeline.Render);
        pipeline.End();
    }
}
```

```csharp
var loop = new MainLoop(engine.MainPipeline);
loop.Meta.Read(RuntimeConfiguration);   // TargetFrameRate and MaxFrames of the settings
engine.Maintainer.Main = loop;          // the engine stops when it ends
engine.Maintainer.Start(loop);
```

A loop started while the engine starts waits until every module and the application are up. An engine without a loop goes
on until it is asked to stop: the posted work, `IEngineInstance.Timers` and the maintained work run. If it has participants
of the pipeline and no loop, it warns that nobody calls it.

## The pipeline

A pipeline (`IPipeline`) calls everything that takes part in it, stage by stage. Each loop has its own;
`IEngineInstance.MainPipeline` is that of the main loop. A pipeline has no pace and no thread: whoever owns it says when a run begins and which stages it has. It knows nothing of the maintainer, nor the maintainer of it.

Nobody is in a pipeline by itself, an entry point neither: it adds its participants, or itself, in `Run`:

```csharp
public override int Run<TContext>(ref readonly TContext context)
{
    context.Engine!.MainPipeline.Add(this);   // the entry point is an IUpdatable here
    return 0;
}
```

The runtime takes an entry point out of `MainPipeline` when it stops; other participants are removed by the one who added
them. A participant is added with a clock (the engine clock by default) and an order. A module that has to run before the
application takes `ParticipantOrder.Engine`:

```csharp
var simulation = engine.Timing.CreateClock("Simulation");
pipeline.Add(world, simulation);           // stops when the simulation is paused
pipeline.Add(hud);                         // the engine clock
pipeline.Add(physics, simulation, -100);   // lower runs first
pipeline.Add(input, order: ParticipantOrder.Engine); // a module: before the application
pipeline.Schedule(2.5, Spawn, simulation); // in 2.5 seconds of simulation time
```

- **`Begin`** takes the participants added or removed meanwhile, reads the clocks once, so that every participant gets the
  step of its own clock, and runs the timers that are due. A repeating timer that missed runs makes one for all of them
  and stays on its grid: with a period of 1 it runs at 1, at 3.5 after a long frame, then at 4.
- **`Run`** waits for [what the stage needs](#what-a-stage-waits-for), then calls the participants of the stage, skipping
  those whose clock is paused. Await it before the next one. The usual order is `PreUpdate`,
  `FixedUpdate` (the [fixed steps](#fixed-steps) that are due), `Update`, `PostUpdate`, `PreRender`, `Render`, `PostRender`;
  any of them may be left out. A participant is not called for a stage it has only the empty default of (`PreUpdate`,
  `PostUpdate`, `PreRender`, `PostRender`).
- **`End`** raises `Ended`, for what comes after everyone.

A stage gets a `StageContext` (`in`): the stage, the number of the run (`RunIndex`), the clock of the participant, its time
and its step (`DeltaTime`), the real step (`UnscaledDeltaTime`), and how far it is to the next fixed step (`FixedAlpha`).
Adding, removing, scheduling and pausing are safe from any thread. `IsPaused` skips the stages; the runs
and the timers go on.

Any other loop makes a pipeline of its own, with its own participants, stages and timers:
`engine.CreatePipeline("Preview", clock)`.

### Stages of your own

A stage calls one method of an interface derived from `IParticipant`: `void`, with an `in StageContext`, under any name.

```csharp
public interface IPhysics : IParticipant
{
    void Step(in StageContext context);
}

IStage physics = pipeline.Create<IPhysics>("Physics");
pipeline.Add(body);              // takes part in every stage it has the contract of

await pipeline.Run(physics);     // in the loop, where it belongs
```

- An interface with several such methods needs the name of one:
  `pipeline.Create<IMy>("Early", nameof(IMy.Early))`.
- The order of adding does not matter: a new stage gets those added before from the next `Begin`. `Add` refuses an object
  that no stage calls yet.
- The method is looked up once, when the stage is made; a call costs a delegate. A method left with the empty default of
  the interface is not called.
- The profiler shows a stage as `Loop.<pipeline>.<stage>`: `Loop.Main.Update`.
- A stage belongs to one pipeline, and its name is one of a kind there. `pipeline.Stages` lists them all;
  `context.Stage` and `Failure.Stage` say which one it was.

### What a stage waits for

A stage can wait for jobs and tasks. They know nothing about it.

```csharp
pipeline.Render.WaitFor(job);        // before the next Render
pipeline.Render.WaitFor(task);
pipeline.Next.WaitFor(job);          // before whatever stage comes next
pipeline.Between(pipeline.Update, pipeline.Render, job); // given after Update, over before Render
```

- Each is for one time: the first run of that stage from now on. If the stage has already run in this frame, that is the
  one of the next frame.
- The thread helps with the jobs first, as `IJobScheduler.WaitForOnly` does. Then it is free until they have ended: posted
  work, `IEngineInstance.Timers` and other loops may run on it between two stages.
- The stage runs after a job or a task that failed, too. The failure of a task is reported.
- `FixedUpdate` waits before each step. A frame without steps does not wait, and the job is left for the next step.
- A stop of the engine or of the loop ends the wait, and the stage is not run.
- `Between` promises the end, not the beginning: the job starts once the stage has run, when the job system gets to it.
  What must come after another job belongs in `IJob.Dependencies`.
- Without a job system the stages do not wait for jobs, and `Between` throws.

## The maintainer

The maintainer (`IMaintainer`, `IEngineInstance.Maintainer`) leads the engine on its main thread. It starts and stops the loops, runs what is posted to
the main thread, and calls the work it maintains.

A loop (`ILoop`) is any work that goes on until it is asked to stop: frames are one kind of it. The base class is
`Loop<TMeta>`; the meta has the settings and the state.

```csharp
public sealed class Heartbeat() : Loop<LoopMeta>(new LoopMeta("Heartbeat", LoopPlacement.Async))
{
    public override async ValueTask Run(ILoopContext context)
    {
        while (await context.WaitAsync(TimeSpan.FromSeconds(1)))
        {
            context.Guard(Send, "the heartbeat");
        }
    }
}
```

| `LoopPlacement` | Runs | For |
|---|---|---|
| `Thread` | on a thread of its own; `await` comes back to it | frames, a simulation |
| `MainThread` | on the main thread; the maintainer works while the loop waits | simple applications |
| `Async` | on no thread of its own | network, files |

What a failure means:

| | |
|---|---|
| An exception gets out of `Run` | the engine stops |
| A failure in `ILoopContext.Guard` | the reaction decides: the loop goes on, stops, or the engine does. The main loop (`IMaintainer.Main`) takes the engine with it |
| `OperationCanceledException` | a usual end after a request to stop; a failure otherwise |

The main thread has one loop at a time: `IMaintainer.Start` throws for the second one, and names the first. Once the first
has ended (`await StopAsync(loop)`), another may start there.

A loop that runs in frames derives from `FrameLoop<TMeta>` and says what a frame is; the base waits until the next one is
due. The frames are counted from the moments they were due, so they do not drift, and the ones missed by a late frame are
not run.

```csharp
public sealed class Preview() : FrameLoop<FrameLoopMeta>(new FrameLoopMeta("Preview") { TargetFrameRate = 30 })
{
    protected override ValueTask Frame(ILoopContext context)
    {
        context.Guard(Draw, "the preview");
        return default;
    }
}
```

| `FrameLoopMeta` | |
|---|---|
| `TargetFrameRate` | frames per second; 0 for as fast as possible |
| `PaceClock` | the clock those seconds are counted on; the machine by default |
| `MaxFrames` | the loop ends after so many; 0 for no limit |
| `FrameIndex` | the current frame, from 0 on every run |

How a loop with a thread of its own waits for its next frame is up to the application, at any moment:
`Meta.Idle = IdleMode.Both`.

| `IdleMode` of a loop | | At 60 frames per second on Windows a frame takes |
|---|---|---|
| `Maintainer`, the default | sleeps, and is woken on time | 16.63–16.70 ms; one core for all such loops |
| `Wait` | sleeps | 15 or 31 ms, 16.7 on average; costs nothing |
| `Both` | sleeps, then spins for the last `ILoopMeta.SpinWindow` (16 ms) | 16.66–16.67 ms; a core for every such loop |
| `Spin` | never sleeps | 16.66–16.67 ms; a core for every such loop |

Who wakes the loops of the first row is another setting: see [How a loop is woken](#how-a-loop-is-woken). A loop of the main
thread waits as the maintainer does, and one without a thread as the system does: `Idle` means nothing to them.

Work without a loop of its own implements `IMaintained` and is added with `IMaintainer.Add`. It is called on the main
thread when it is added, and after that only when `IMaintainer.Wake` asks for it, now or in some time. The next call does not
come before the previous one has ended, so the work may `await` a file.

The timers of the engine (`IEngineInstance.Timers`) are such work: timers on any clock, run on the main thread whether there
is a loop or not.

```csharp
engine.Timers.Schedule(2, Save, period: 60);          // on the main thread, on time
engine.MainPipeline.Schedule(2, Spawn, simulation);         // at the beginning of a frame, where the game is
```

They sleep until the first one is due, and a clock that is paused or changes its rate tells them. That works for clocks that
go by the machine; the clocks of other sources are looked at every 10 ms. Both are `ITimers`.

The maintainer has no rate. While there is nothing to do it is idle, as `IMaintainer.Idle` says:

| `IdleMode` of the maintainer | | On Windows |
|---|---|---|
| `Maintainer` | an exception: it cannot wake itself | |
| `Wait`, or `Both`, the default | sleeps, then spins for the last `SpinWindow` (16 ms) | on time; something due every 16 ms or more often occupies a core |
| the same with a `SpinWindow` of zero | sleeps | costs nothing, up to 15 ms late, and so are the loops it wakes by the clock |
| `Spin` | never sleeps, occupies a core even when nothing runs | on time |

Several engines in one process, an editor and its preview, have a maintainer each: with `Spin` each occupies a core.

What is posted to the main thread wakes it at once in every mode. A stopping engine waits for its loops up to `StopTimeout`,
and still runs what they post meanwhile.

### How a loop is woken

A sleep of Windows ends up to 16 ms late, so a loop with `IdleMode.Maintainer` does not count on it: somebody wakes it.
`IMaintainer.WakeMode`, or the setting `WakeMode`, says who, and may be changed while the engine runs.

**`Clock`, the default: the maintainer.** Before it sleeps, the loop writes down when its next frame is due, and the maintainer
keeps the nearest of these moments. Before every posted work and every `IMaintained` it looks at the clock:

| Until the nearest moment | The maintainer |
|---|---|
| no loop sleeps | goes on, and does not even look at the clock |
| more than `IMaintainer.WakeAhead` (0.5 ms) | starts the next work |
| less | starts nothing, waits for the moment, wakes the loop, and comes back to the works |

- After every wake at least one work runs, so the loops never stop the works for good.
- A work that has begun is not interrupted. One that takes 30 ms may make a loop that much late; so may a loop placed on
  the main thread. If the maintainer does not come at all, the loop wakes by itself, up to 16 ms late.
- With nothing to do the maintainer sleeps too, and as it cannot trust the sleep either, it stops sleeping `SpinWindow` (16 ms)
  before the moment. So with 60 frames per second or more the main thread occupies a core.
- That is only for the time the loops really sleep. A loop that aims at 120 frames per second and makes 30 is late when its
  frame ends: it starts the next one at once and asks nobody to wake it, and the main thread sleeps.

**`Timer`, experimental: the system.** Every such loop has an exact timer of its own. It sleeps until 1 ms before the moment, and
spins for the rest. The main thread has no part in it: a long work there makes no loop late, and the maintainer sleeps
while it has nothing to do. What is posted to the loop still wakes it at once.

- Windows has such a timer since Windows 10 1803. Linux has one as well, but the engine does not use it yet.
- Where there is none, the engine warns once, and the loops are woken as with `Clock`.

### Posted work and the frames

`IMainThreadDispatcher.Post` and `InvokeAsync` leave work for a thread, and it runs when that thread comes to it. The loops
and the main thread go on independently: **nobody promises that the work runs within the frame that posted it.** It may run
after the next frame has begun, for one because the maintainer went to wake a loop first. What is promised:

- nothing is lost, and the works of one thread run in the order they were posted;
- a stopping engine still runs what its loops post.

A frame that needs the result waits for it, and lasts longer for that:

```csharp
Window window = await engine.Dispatcher.InvokeAsync(MakeWindow);
```

### A free main thread

The template of a game has one loop, on the main thread: it is the simplest. A bigger application does better with a thread
for every loop. The maintainer then only sorts what is posted and wakes the loops, the work is in jobs, and the main thread
gets only what has to be there, such as making a window.

In `MainLoop.cs` of the template the loop gets a name, and no place: a thread of its own is the default.

```csharp
public sealed class MainLoop(string name, IPipeline pipeline)
    : FrameLoop<FrameLoopMeta>(new FrameLoopMeta(name))            // was: "Main", LoopPlacement.MainThread
```

In `EntryPoint.cs` a second loop takes a pipeline of its own:

```csharp
var loop = new MainLoop("Main", engine.MainPipeline);
loop.Meta.Read(RuntimeConfiguration);
engine.Maintainer.Main = loop;
engine.Maintainer.Start(loop);

IPipeline preview = engine.CreatePipeline("Preview");
preview.Add(view);
engine.Maintainer.Start(new MainLoop("Preview", preview));
```

What runs where then:

| | Thread |
|---|---|
| `Run`, `RequestStop` and `Dispose` of an entry point | the main one |
| the participants of a pipeline, `pipeline.Schedule`, `pipeline.Ended`, an `await` in any of them | the one of its loop |
| `engine.Timers`, `engine.Dispatcher`, `IMaintained` | the main one |
| jobs | the job system; the thread of the loop helps with those its next stage waits for |

- Two loops share nothing by themselves: what both touch needs a lock, or goes from one to the other through
  `ILoopContext.Dispatcher`. The same goes for `engine.Timers` and `Update`: a timer that touches the game belongs in
  `engine.MainPipeline.Schedule`.
- To the main thread from a frame: `await engine.Dispatcher.InvokeAsync(MakeWindow)`, or without waiting.
- What is posted there should be short: see [How a loop is woken](#how-a-loop-is-woken). `loop.Meta.Idle = IdleMode.Both`
  makes a loop independent of the main thread, for a core of its own.

## Fixed steps

`FixedUpdate` is an update at the pace of a clock, not of the frames. The frame only says what time it is; the steps due
by then are made right before `Update`: none, one or several. The render comes after all the updates.

```csharp
public void Update(in StageContext context)
{
    _jump |= Input.JumpPressed;                // between two steps there may be many frames, or none
}

public void FixedUpdate(in FixedContext context)
{
    if (_jump && _onGround)
    {
        _speed = JumpSpeed;                    // set, not added: however many frames asked for it
    }

    _jump = false;
    _speed -= Gravity * context.DeltaTime;     // always the same length
    _previous = _position;
    _position += _speed * context.DeltaTime;
}

public void Render(in StageContext context)
{
    Draw(_previous + (_position - _previous) * context.FixedAlpha); // smooth between two steps
}
```

A step gets a `FixedContext`: its number (`Step`, from 1), its moment (`Time`: the number times the step), its length
(`DeltaTime`), the clock and the pipeline. It says nothing about the frame, so what is worked out from it comes out the same
at any frame rate.

- **Order.** Everyone on a clock makes a step before anyone makes the next one. The steps of different clocks go in the
  order of their moments; at the same moment, the clock whose participant is called first goes first.
- **Jobs.** Each step waits for what was given to `pipeline.FixedUpdate.WaitFor` or `pipeline.Next.WaitFor` before it.
  A frame without steps does not wait.
- **Pause.** A clock paused inside a step does not make the next one. A paused pipeline makes no steps and saves none for
  later.
- **Too slow.** A clock makes at most `MaxFixedSteps` steps in a frame. The time beyond is dropped: the steps fall behind
  the clock, their numbers go on without a gap. The counter `Loop.<pipeline>.FixedDropped` of the profiler shows how much, in
  microseconds.
- **Failures.** A participant that throws in a step stops neither the others nor its own next step.

The frame still decides when input is read, timers run and participants come and go. Which step that falls on depends on
the frame rate: a replay has to keep the number of the step with the input.

## Failures

Code of the engine works with failures (`Failure`): what went wrong, its kind (`FailureKind`, an open set such as
`filesystem`, or `audio` of a module), its level (`NonCritical`, `Warning`, `Error`, `CriticalError`), and what was done
about it (`FailureReaction`: log, stop the work, stop the engine). An error of the engine is a `FailureException`, which
carries its failure; any other exception is wrapped into one.

Each engine has its failure system (`IFailureSystem`), published by Stellar.Core in its services: reactions in two
catalogs, by level and by kind and level, and handlers that hear of failures. `Engine.Failures` is the one of the
current engine.

The `Catcher` catches around suspicious calls, as a scope with catch blocks of its own:

```csharp
using (var catcher = new Catcher(FailureKind.FileSystem, FailureLevel.Warning))
{
    catcher.Catch<FileNotFoundException>(_ => firstRun = true);

    var save = catcher.Try(() => LoadSave(slot), fallback: Save.Empty);
    catcher.Run(() => UpgradeSettings());
}
```

A call that fails is reported to the failure system of the current engine. If the reaction stops the work, the failure
is thrown on as a `FailureException`, as if the call had not been caught, and the whole `try` around it stops; otherwise
the call gives its fallback and the block goes on. A catch block handles its exceptions itself, without a report. A
failure is reported once, whichever catchers it goes through. Outside any engine a catcher stands alone. `Guard` and
`Report` never throw: they give the failure back, for code that decides itself.

The runtime catches with the same catchers (`RuntimeCatchers`), one per level, from before the failure system exists:

| Level | What | Outcome |
|---|---|---|
| `Runtime` | The configuration, the loading of assemblies | Fatal: exit code 2 |
| `Initialization` | The start of a module or of the application | Fatal: what is up is taken down |
| `Engine` | The run around the main loop, the stops | Fatal |
| `MainLoop` | One call of one participant in one stage, a timer, the work of the maintainer | Reported: the failure system decides |

The runtime catchers keep the last 16 failures (`Catcher.Keeps`): a failure that repeats on every frame costs no memory.

Before Stellar.Core is up, a failure is written to the log of the runtime. Once it
is, what the runtime catches goes to the failure system like any other failure; what the engine does not log is still
written to the log of the runtime.

## Profiling

The profiler is a module; the engine is ready for it. `Stellar.Kernel.Profiling` gives what code marks and what a
profiler implements:

- `ProfilerMarker`, made once in a static field, marks a span: `using (Step.Auto()) Simulate(delta);`.
  `ProfilerCounter` follows a value, `Instant` marks a moment. Names are numbered once for the process
  (`ProfilerMarkers`); categories (`ProfilerCategory`) are an open set, as the kinds of failures are.
- `IProfilerSession` is a recording of one engine: the module makes it and attaches it (`Profiler.Attach(engine,
  session)`); the engine writes `ProfilerEvent`s into it, on the thread of the work. An editor records the game it runs,
  not itself. Code outside any engine has a session of its own, attached for `null`.
- `ProfilerEvent` is 24 bytes, blittable, `StellarProfilerEvent` of `Profiling/Abi.h`: a session keeps the events of
  each thread in a native list, and native code writes the same events into the same lists, on the same clock
  (`Stopwatch.GetTimestamp`).

While nothing is recorded, a marker costs one check and the pipeline reads the session once a run. What the runtime marks:

| Detail | Marks |
|---|---|
| `Frames` | each run of a pipeline (a `Frame` event with its index, and a span), its stages and timers, the stages of the launch; counters a run: bytes allocated by the thread, collections of generation 0 |
| `Participants` | also every call of every participant, under the name of its type: about 17 ns an event, so for a while, not always |

## Threads

The thread that calls `StellarRuntime.Run` is the main thread of the engine. The stages run on it, the modules start
on it, the frames of a loop with `LoopPlacement.MainThread` run on it, and `await` there comes back to it (`MainThreadSynchronizationContext`).
`IMainThreadDispatcher.Post` and `InvokeAsync` bring work from other threads. `IEngineControl.RequestStop` works from
any thread, and the first request wins. Ctrl+C stops the engine properly, and a second Ctrl+C kills the process.

Loops placed on `LoopPlacement.Thread` run on threads of their own, each with its own dispatcher. With `ModuleInitializationParallelism` above 1, the modules of a level above the core
start side by side on worker threads, each once the ones it depends on and the ones it names in
[`After`](../Formats/ModuleDescriptor.md#dependencies-and-after) are ready. The levels still go one after another.

Once a module has published an `IJobSystem`, the next levels start as its jobs (`ModuleStartJob`): the setting then only
turns it on, and how many run at once is up to the threads of the job system. A module that fails cancels the ones that
start after it.

Before a stage a pipeline waits for [what the stage needs](#what-a-stage-waits-for), if there is a job system for the jobs.
It looks often whether the engine stops, so a job that does not end holds the frame, not the engine. The time is the marker
`Loop.<pipeline>.Jobs` of the profiler.

## Settings

From the `Runtime` section of the `.stellar.project` file, then from the command line (`--stellar:Name=Value`), which
wins:

| Setting | Default | Meaning |
|---|---|---|
| `MainLoop` | `true` | `false`: the engine stops as soon as the application has started, and no loop runs |
| `TargetFrameRate` | `0` | Frames per second, 0 for as fast as possible. For the loop that takes it (`FrameLoopMeta.Read`) |
| `MaxDeltaTime` | `0.25` | The longest time step a frame reports, in seconds |
| `MaxFrames` | `0` | The loop ends after this many frames, 0 for never. Taken as `TargetFrameRate` is |
| `WakeMode` | `Clock` | Who wakes the loops: `Clock` or `Timer`, see [How a loop is woken](#how-a-loop-is-woken) |
| `TimeSource` | `System` | The [time source](#time-sources) of the system clock and the engine clock |
| `FixedTimeStep` | `0.016666` | The fixed step of the engine clock, in seconds. 0: it makes none |
| `MaxFixedSteps` | `8` | The most fixed steps a clock makes in one frame; the time beyond is dropped |
| `CollectibleModules` | `true` | The contexts of modules can be unloaded |
| `ModuleInitializationParallelism` | `1` | How many modules of one level start at once |
| `Verbose` | `false` | The runtime tells every step on the error output |

The engine does not start with a value that cannot be read, and says which one it is.

These are the values to start with. While the engine runs: `FrameLoopMeta.TargetFrameRate`, `IPipeline.MaxDeltaTime` and
`MaxFixedSteps`, `IClock.FixedStep`, `IClock.Source`, `IMaintainer.WakeMode`.

Modules find all of them in `RuntimeConfiguration.Settings`, the command line included, by names in any case.

## Exit codes

| Code | When |
|---|---|
| 0 | The engine stopped normally |
| 1 | The engine stopped because of a failure |
| 2 | The engine could not start: the configuration or a module is missing or broken |
| other | An entry point returned it from `Run` |
