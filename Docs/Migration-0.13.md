# Migrating to 0.13

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Core#readme)

What changed for the code that uses the core, from 0.12. Not released yet: the list grows.

| Component | 0.12 | 0.13 | Why |
|---|---|---|---|
| Kernel | 0.11.0 | 0.12.0 | Breaking: `IFixedUpdatable.FixedUpdate` gets a `FixedContext`; `IFrameContext` gained `FixedAlpha` (see [Fixed steps](#fixed-steps)). Also the deadlines of jobs (`IJob.Deadline`) |
| Runtime | 0.11.0 | 0.12.0 | Breaking: the fixed steps follow their clocks, not the frames; `FixedTimeStep` 0 turns them off. Also modules start as jobs once there is a job system, and the loop keeps the deadlines of jobs |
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
