# Migrating to 0.13

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Core#readme)

What changed for the code that uses the core, from 0.12. Not released yet: the list grows.

| Component | 0.12 | 0.13 | Why |
|---|---|---|---|
| Kernel | 0.11.0 | 0.12.0 | Breaking: `IFixedUpdatable.FixedUpdate` gets a `FixedContext`; `IFrameContext` gained `FixedAlpha` (see [Fixed steps](#fixed-steps)); `ITimeSystem` is `ITimingSystem`, `IClock` gained members (see [Clocks and timers](#clocks-and-timers)). Also the deadlines of jobs (`IJob.Deadline`) |
| Core | 0.10.1 | 0.10.2 | Compatible: gives the clocks of the engine (`Stellar.Core.Timing`), which were in the runtime |
| Runtime | 0.11.0 | 0.12.0 | Breaking: the fixed steps follow their clocks, not the frames; `FixedTimeStep` 0 turns them off; the clocks are no longer here, the loops are made once Stellar.Core has given them. Also modules start as jobs once there is a job system, and the loop keeps the deadlines of jobs |
| Stellar.Sdk | 0.4.3 | 0.4.4 | A game names its modules in its `.stellar.project` |
| `stellar` (CLI) | 0.2.5 | 0.2.6 | `stellar tool`: tools of your own |

## Fixed steps

```csharp
public void FixedUpdate(in FrameContext context)   // 0.12
public void FixedUpdate(in FixedContext context)   // 0.13
```

| 0.12 | 0.13 |
|---|---|
| `context.DeltaTime` | the same |
| `context.Time`: the time of the frame | `context.Time`: the moment of the step, `Step * DeltaTime` |
| `context.FrameIndex` | `context.Step`: the number of the step, from 1 |
| `context.UnscaledDeltaTime`, `context.Phase` | gone: a step does not know its frame |

- One participant made all its steps of a frame, then the next one did. Now everyone makes a step before anyone makes the
  next.
- `FixedTimeStep` 0 meant one fixed update a frame. Now it means none: what has to run once a frame belongs in `Update`.
- `MaxDeltaTime` no longer shortens the time of the fixed steps: `MaxFixedSteps` alone limits them.

How they work: [Fixed steps](Architecture/Runtime.md#fixed-steps).

## Clocks and timers

| 0.12 | 0.13 |
|---|---|
| The time of a clock could go back while another thread, or work posted to the loop, changed its scale | It never goes back |
| A removed clock went on, and jumped when its former parent changed | It stops for good, with the clocks below; its participants and timers are not called any more |
| `CreateClock` took a removed clock as a parent | It throws an `ArgumentException` |
| A repeating timer that missed runs began a new grid: 1, 3.5, 4.5 | It stays on its grid: 1, 3.5, 4 |

`Time` is a number, `Timing` is the system:

| 0.12 | 0.13 |
|---|---|
| `ITimeSystem` | `ITimingSystem` |
| `IEngineInstance.Time` | `IEngineInstance.Timing` |
| `Stellar.Runtime.Timing`: `TimeSystem`, `Clock`, `StopwatchTimeSource` | `Stellar.Core.Timing`: `TimingSystem`, `Clock`; `Stellar.Core.Timing.Sources`: `StopwatchTimeSource` |
| `Stellar.Runtime.Timing.Timer` | `Stellar.Runtime.Loop.Timer` |

New in the contracts:

- `IClock.TimeAt(now)`: the time at a moment of the time source. Clocks read at one moment agree.
- `IClock.Changed`: raised after the rate of the clock changed, and after it was removed.
- `IClock.IsRemoved`.
- `ITimingSystem.Effects` (`IClockEffects`): holds, freezes and smooth changes of scale; `null` until a module
  sets them.
- A clock is a quant: `ClockMeta` is what it remembers.

`IEngineInstance.Timing` and `Loops` throw an `InvalidOperationException` until Stellar.Core has started. An engine
without Stellar.Core has no clocks: its own module that owns the services has to publish an `ITimingSystem`, or the main
loop does not run.

Remove a clock only once nothing on it has to run, or move the participants to another clock first.
