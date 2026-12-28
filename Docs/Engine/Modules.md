# Modules

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Mono#readme)

A module is a folder with a [`<Id>.stellar.module`](../Formats/ModuleDescriptor.md) file. Everything else follows from
it: the installation finds it, the SDK builds it, the analyzers keep its architecture, the packages carry it. The rule
of the whole engine applies: everything that can be automatic is, and everything automatic can be changed.

## The life of a module

```bash
stellar modules new Managed Stellar.Logging --level CoreModule -d "Logging for the engine"
stellar modules new Native.PInvoke Stellar.Graphic --level HighLevel
stellar modules new Native.Cli Stellar.Graphic      # the same module again: adds the C++/CLI wrapper
# Stellar.Graphic.stellar.module: "Dependencies": ["Stellar.Logging"]
stellar modules sync
stellar modules build --tests --pack
```

| Step | What happens |
|---|---|
| `modules new` | Renders `Shared/Templates/Modules/<template>` into `modules/<Id>/`, with its documentation (`Docs/`, `prometheus.json`, `docfx.json`, the docs workflow, a placeholder icon in `Branding/`) and the code style (`.editorconfig`), and syncs. On a module that exists it adds only the files of the template it is missing, and keeps the others |
| `modules sync` | Finds the modules, applies the manifest, checks the rules, writes the catalog |
| `modules build` | For each module in load order, with the dependencies of the selected ones: native projects (MSBuild of Visual Studio), the managed project, the package (`--pack`), the tests (`--tests`) |
| `modules list` | The modules in load order, where each came from, how it is linked |
| `modules disable` / `enable` | Turn a module off and on: it stays on the disk, the catalog leaves it out, and `scripts/solution.ps1` shows it as an empty folder `<Id> (disabled)` |
| `modules reset` | Drop what the manifest changes in a module (path, version, link, switch): the module itself stays |
| `modules remove` | Forget a module: its entry of the manifest goes, and the catalog is written without it; the disk is not touched. `--delete-files` also deletes its folder, its build output in `artifacts/` and its packages (asked first, `-y` not to ask). A module of `modules/` is found again by its folder: forget it with `--delete-files`, or keep it with `modules disable`. Refused while another module depends on it |

`modules build --plan` shows the commands without running them; `--no-native`, `--wrapper Managed`,
`-c Release` change what is built. The order of `--tests` and `--pack` means nothing: the package always goes first.
In Debug the tests take the module from its sources; in Release they take the package, so `-c Release --tests` needs
`--pack` with it, or it fails without a package and tests the one packed last time when there is one.

A module developed in its own repository stays there:

```bash
stellar modules add ../Stellar.Logging
```

It is then part of the installation exactly like a folder of `modules/`, and gets a `NuGet.config` pointing at the
local feed if it has none.

A game's own libraries are modules too, of the solution of the game and not of the installation: see
[Modules of a solution](../Formats/SolutionFile.md#modules-of-a-solution).

## What a module project gets

The project of a module is nearly empty:

```xml
<Project Sdk="Stellar.Sdk">
</Project>
```

The SDK finds the project in the catalog by `$(StellarModuleId)` (the assembly name), and fills in what the project
left empty:

| What | From | Switch it off |
|---|---|---|
| `StellarSdkUsage` | the level: `CoreModule` is `EngineCoreModule`, `Runtime` and `HighLevel` are `EngineModule`, `EndPoint` is `Module` | `StellarModuleAutoUsage=false`, or set it |
| `Version` | the descriptor | `StellarModuleAutoVersion=false`, or set it |
| `ModuleDescription`, `PackageProjectUrl` | `Description`, `Repository` | set them |
| `StellarDependency` items | `Dependencies` | `StellarModuleAutoDependencies=false`, or `<StellarDependency Remove="..."/>` |
| references to `Stellar.Kernel`, `Stellar.Core` | always | `StellarImplicitKernelReference=false`, `StellarImplicitCoreReference=false` |
| the wrapper of the native core | `StellarNativeWrapper` | `StellarReferenceNativeWrapper=false` |
| the wrapper of its own native part (below), and of the modules it takes from their sources | `StellarNativeWrapper`, the wrappers the catalog lists | `StellarModuleReferenceWrapper=false`, or `StellarModuleWrapper` |
| the DLLs of its native projects, next to the assembly and in the package | `NativeProjects` | `StellarModuleCopyNativeLibraries=false` |
| `[AssemblyMetadata]` with its id, level and dependencies | | `StellarStampMetadata=false` |

Every property: [Sdk.Properties](../Reference/Sdk.Properties.md).

## How references are made

A game lists its modules in its `.stellar.project`, `"Dependencies": ["Stellar.FileSystem", "Stellar.Audio"]`, a module in
its descriptor: both become `StellarDependency` items. The project file may add to them, with the property
`StellarDependencies` or a `<PackageReference Include="Stellar.FileSystem"/>`. Each is looked up in the catalog, and
becomes:

| | `Link` of the manifest | `StellarPrecompiled` |
|---|---|---|
| `ProjectReference` | `Sources` | `false` (the default of Debug) |
| `PackageReference` | `Package` | `true` (the default of the other configurations) |

So a game in Debug builds against the sources of the modules, in Release against their packages, and one module can
be pinned either way for the whole installation.

## At runtime

The build of an application writes the modules it loads into its runtime configuration: every module it depends
on, directly or not, every module after the ones it depends on. `Stellar.Runtime` loads them in that order, each module
above the core into a load context of its own, starts their entry points level by level, then the application. See
[Runtime](../Architecture/Runtime.md).

An entry point (a `StellarEntryPoint` marked `[StellarEntryPoint]`) is optional for a module: one without it is a
library, loaded for the modules that use it, and takes no part in the start, the stop or the loops of the engine.
The application must have one.

## The native part

A native project of a module imports two shared files:

```xml
<Import Project="$(StellarRoot)Shared\Build\Stellar.Native.props"/>          <!-- the toolchain of the engine -->
<Import Project="$(StellarRoot)Shared\Build\Stellar.Native.Module.props"/>   <!-- the headers and the libraries of the native core -->
```

It builds into `artifacts/bin/<project>/<configuration>/`, like every project of the installation, links the native
core as it was built (it never rebuilds the engine), and exports `StellarModule_GetInfo` (see [Native core](../Architecture/NativeAbi.md)). The managed project of the module
then gets the DLL by itself.

`StellarNativeLinkCore=false` makes a plain C ABI module, with the Kernel headers only.

A module outside the installation (`modules new -o`, `modules add`) gets from `modules sync` what `modules/` gives the
modules inside it: a `NuGet.config` with the local feed, and a `Directory.Build.props` that takes its projects, its
tests included, from the sources in Debug. Both are written once, when missing, and are yours to edit. A module whose
folder was deleted is left out with a warning, until `modules remove` or `modules reset` forgets it.

### Templates and wrappers

The native part is laid out like the native core, and reached from C# the same way: through one of two wrappers that
expose the same classes.

| Template | What it adds |
|---|---|
| `Native` | `src/Native/Stellar.Native.<Name>/`: the C++ classes, the umbrellas of `include/<Name>/`, `Module.cpp`, `HeadersCheck.cpp`. No way from C# yet: the base of the two below |
| `Native.PInvoke` | `src/NativeInterop/Stellar.Native.<Name>.Wrapper.PInvoke/` (flat exports) and `...Wrapper.Managed/` (C# classes over them) |
| `Native.Cli` | `src/NativeInterop/Stellar.Native.<Name>.Wrapper.Cli/`: the same classes in C++/CLI, over the C++ ones (Windows) |

A module with both wrappers runs `modules new` twice, once with each template. The SDK references the wrapper
`StellarNativeWrapper` names when the module has both, and the one it has otherwise, as it does for the wrapper of the
core; the wrapper goes into the package of the module. Projects take their files by pattern, so a new `.h`, `.cpp` or
`.cs` is part of its project without editing it.

## The rules, and who checks them

| Rule | Checked by |
|---|---|
| A module depends only on strictly lower levels, an end point also on end points | `modules sync` (descriptors), STLR0201 (the compiled references) |
| A module uses only the modules its descriptor lists | STLR0202 |
| The descriptor names the project it belongs to | STLR0203, and `modules sync` for the file name |
| The descriptor and the project file are well-formed | STLR0301 |
| The catalog knows the module, and is up to date | STLRB101, STLRB102 at build time |
| The project says what it is | STLRB001 to STLRB003 |

Every diagnostic: [Diagnostics](../Reference/Diagnostics.md). Their severity is set in `.editorconfig`, like any
Roslyn rule.

## Settings of the installation

`stellar install` creates `config/`, and never overwrites it:

| File | Applies to | When |
|---|---|---|
| `config/Stellar.Sdk.props` | every SDK project of the installation | before the project body: defaults the project may still change |
| `config/Stellar.Sdk.targets` | every SDK project of the installation | after everything: steps of your own, decisions by kind of project |
| `config/Stellar.Native.props` | every native project, of the core and of the modules | after the defaults of `Stellar.Native.props` |

The order of precedence, from the strongest: the project, `config/`, the defaults of the SDK. For a module: the
project, the manifest, the descriptor, the conventions.
