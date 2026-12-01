# Migrating to 0.12

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Core#readme)

What changed for the code that uses the core, from 0.11.

| Component | 0.11 | 0.12 | Why |
|---|---|---|---|
| Orchester | 0.11.0 | 0.12.0 | Module templates with a native part |
| Kernel | 0.10.1 | 0.11.0 | Breaking: `IJobScheduler` gained `GetState` and `WaitFor`, the job state moved into the Kernel; also what the wrappers of the native core share |
| Core | 0.10.0 | 0.10.1 | Compatible: what the wrappers of the native core share |
| Stellar.Tools | 0.3.3 | 0.3.4 | Compatible: module templates with a native part, its C ABI and C# wrapper |
| `stellar` (CLI) | 0.2.4 | 0.2.5 | `stellar project new` creates the project where you are |
| Stellar.Sdk | 0.4.2 | 0.4.3 | Compatible: the wrappers of the native part of modules |
| Runtime | 0.10.1 | the same | Nothing changed |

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
