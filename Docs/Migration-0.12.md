# Migrating to 0.12

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Core#readme)

What changed for the code that uses the core, from 0.11.

| Component | 0.11 | 0.12 | Why |
|---|---|---|---|
| Orchester | 0.11.0 | 0.12.0 | Module templates with a native part; `Stellar.LoggingSystem` and `Stellar.JobSystem` enter the orchestra (see [The orchestra](#the-orchestra)) |
| Kernel | 0.10.1 | 0.11.0 | Breaking: `IJobScheduler` gained `GetState` and `WaitFor`, the job state moved into the Kernel; `IParallelJob` is gone, `IJob` is a range as in C++ (`Count`, `Grain`, `Execute(context, begin, end)`); the contracts of settings (`Stellar.Kernel.Settings`: `OptionSet`, `[Option]`, `OptionKind`, `ISettingsSource`; read by `OptionReader` of Core); the job system is one service, `IJobSystem` (managed and native), whose parts (`IJobScheduler`, `IThreadPool`, `IJobQueue`) are no longer `IDisposable`; `Pause` and `SetImportant` are gone, `WaitForCompletion` returns whether everything ended, `IJobContext.Task` is `Job`, `IJobQueue.TaskCount` is `JobCount`; the native `IJob` is told its end (`OnEnded`); also what the wrappers of the native core share |
| Core | 0.10.0 | 0.10.1 | Compatible: what the wrappers of the native core share; `Stellar.Core.Settings`: `OptionReader` reads an `OptionSet` from any `ISettingsSource` (`SettingsSource`: a runtime configuration, a dictionary, JSON, layers) |
| Stellar.Tools | 0.3.3 | 0.3.4 | Compatible: module templates with a native part, its C ABI and C# wrapper |
| `stellar` (CLI) | 0.2.4 | 0.2.5 | `stellar project new` creates the project where you are |
| Stellar.Sdk | 0.4.2 | 0.4.3 | Compatible: the wrappers of the native part of modules |
| Runtime | 0.10.1 | 0.11.0 | Breaking: an entry point gets the runtime configuration of its own module (baked into its assembly from its `.stellar.project`), not the one of the game; the game changes a setting of a module with `<module id>:Name` (`--stellar:Stellar.JobSystem:Threads=4`) |

Build the engine again and install it (`scripts/build.ps1 -Configuration Release -Install`). `global.json` pins an exact version of
Stellar.Sdk, so change `0.4.2` to `0.4.3` in that of every solution:

```json
{ "msbuild-sdks": { "Stellar.Sdk": "0.4.3" } }
```

## Projects

`stellar project new` creates the project where you are, as `dotnet new` does: `<name>` in the current directory.
Before, it went to `projects/` of the installation; `--installation` still puts it there. Inside the installation
anywhere but `projects/` it refuses: a project there would be built as a part of the engine.

## Modules

`stellar modules add` refuses a module whose identifier the manifest already takes from another folder:
`stellar modules reset <id>` forgets that folder first. Replacing a module found in `modules/` still works, and is said.

`stellar modules new --level` takes the levels of a module only: `CoreModule`, `Runtime`, `HighLevel`, `EndPoint`.

## The orchestra

The release 0.12 of the engine (the mirror) is made of the core and three modules:

| Module | Version | What changed |
|---|---|---|
| `Stellar.LoggingSystem` | 0.11.0 → 0.11.1 | Its settings are its own, in `Stellar.LoggingSystem.stellar.project`, read by `OptionReader`: `Path`, `Level`, `FileLevel`; Stellar.Sdk 0.4.3 |
| `Stellar.FileSystem` | 0.11.0 → 0.11.1 | Its settings are its own, `FileSystemSettings` in `Stellar.FileSystem.stellar.project`; Stellar.Sdk 0.4.3 |
| `Stellar.JobSystem` | new, 0.11.0 | The job system on the contracts of the Kernel: a native core (pool of worker threads, ready queue, planner of dependencies), its P/Invoke wrapper and C# classes; one service, `IJobSystem`. Released, but nothing of the engine uses it yet: the runtime does not give it jobs |

A game changes a setting of a module with `<module id>:Name` (see Runtime 0.11.0 in the table above).
