# Stellar.Sdk: properties and items

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Core#readme)

Everything Stellar.Sdk does by itself, and how to change it. A property is set in the project, in
`config/Stellar.Sdk.props` of the installation (for every project of it), or on the command line (`-p:Name=Value`).
The project wins over `config/`, `config/` over the defaults.

## What the project is

| Property | Default | Meaning |
|---|---|---|
| `StellarSdkUsage` | from the level, for a module | `ExecutableModule`, `Module`, `EngineModule`, `EngineCoreModule`, `Tests` (`EngineCore` is Stellar.Core itself) |
| `StellarModuleId` | `$(AssemblyName)` | The module this project is, looked up in the catalog |
| `StellarProjectName` | `$(AssemblyName)` | The name of the `.stellar.project` file and of the package |
| `StellarProjectConfigurationFile` | `$(StellarProjectName).stellar.project` | The project configuration |
| `StellarRequireProjectFile` | `true` for `ExecutableModule` | Whether a missing `.stellar.project` is an error |
| `StellarOutputType` | `Exe` in Debug, `WinExe` otherwise | The executable of a game: a console window or none. The game itself is a library |
| `StellarGameIcon`, `StellarGameManifest` | `<name>.ico`, `<name>.manifest` | Taken by the executable when the files exist |
| `StellarLauncherName` | `$(AssemblyName)` | The name of the executable of a game |
| `StellarLauncherAssemblyName` | `$(AssemblyName).Launcher` | The name of the launcher assembly behind it |

## Where the installation is

| Property | Default | Meaning |
|---|---|---|
| `StellarRoot` | `STELLAR_ROOT`, a `manifests/` above, the user registry | The root of the installation |
| `StellarHome` | `STELLAR_HOME`, or `~/.stellar` | The registry of the user, read only when nothing else gave `StellarRoot` |
| `StellarPackagesDir` | `$(StellarRoot)packages/` | The local feed |
| `StellarArtifactsDir` | `$(StellarRoot)artifacts/` | Everything built: `bin/` and `obj/`, see [the layout](../Engine/Repository.md) |
| `StellarIsEngineProject` | `true` under `$(StellarRoot)`, but in `projects/` | The engine side (modules, tools): sources in Debug, `artifacts/`. A game or a library is not |
| `StellarUseArtifactsOutput` | `true` on the engine side, `false` for games | `false`: the plain `bin/` and `obj/` next to the project |
| `StellarArtifactsName` | `$(MSBuildProjectName)` | The folder of the project in `artifacts/bin` and `artifacts/obj` |
| `StellarModuleCatalog` | `$(StellarRoot)manifests/.generated/stellar.modules.props` | The catalog of modules |
| `StellarSolutionModuleCatalog` | `.stellar/stellar.modules.props` of the solution above the project, if there is one | The catalog of the modules of the solution, imported after `StellarModuleCatalog`. `StellarUseSolutionModuleCatalog=false` finds none |
| `StellarUseModuleCatalog` | `true` | `false`: only the modules of the core exist |
| `StellarUseLocalFeed` | `true` | `false`: the local feed is not added to restore |
| `StellarImportCustomizations` | `true` | `false`: `config/` of the installation is not imported |
| `StellarCustomBeforeSdkProps` | `$(StellarRoot)config/Stellar.Sdk.props` | Imported before the project body |
| `StellarCustomAfterSdkTargets` | `$(StellarRoot)config/Stellar.Sdk.targets` | Imported after everything |

## Modules and references

| Property / item | Default | Meaning |
|---|---|---|
| `StellarProjectAutoDependencies` | `true` | Take `StellarDependency` items from `Dependencies` of the `.stellar.project`: how a game declares its modules |
| `StellarDependencies` | | The modules the project depends on, separated by `;`, in the project file: older projects |
| `<PackageReference Include="Id"/>` | | A module the project depends on, declared as a package: the version is the one of the installation |
| `<StellarDependency Include="Id"/>` | the `Dependencies` of the descriptor | A module the project depends on, as a module descriptor declares it |
| `StellarCheckSolution` | `true` | `false`: no warning for a module built from sources and missing from the solution |
| `StellarPrecompiled` | engine side: `false` in Debug, `true` otherwise; games: `true`, `false` in Debug with `StellarEngine=Sources` | Sources (`ProjectReference`) or packages (`PackageReference`); `Link` of the manifest wins per module |
| `StellarEngine` | from `"Engine"` of the `.stellar.solution` | `Sources`: the games of the solution build the engine from its sources in Debug |
| `StellarImplicitKernelReference` | `true` | Reference `Stellar.Kernel` |
| `StellarImplicitCoreReference` | `true` | Reference `Stellar.Core` |
| `StellarImplicitRuntimeReference` | `true`, except for `EngineCore` and modules of the level `Runtime` | Reference `Stellar.Runtime`; the launcher of a game calls it |
| `StellarModuleAutoUsage` | `true` | Take `StellarSdkUsage` from the level |
| `StellarModuleAutoVersion` | `true` | Take `Version` from the descriptor |
| `StellarModuleAutoDependencies` | `true` | Take `StellarDependency` items from the descriptor |
| `StellarModuleLevel`, `StellarModuleVersion`, `StellarModuleDependencies`, `StellarModuleDescription` | the catalog | What the catalog says about the module; set one to replace it |

Read-only, set by the SDK: `StellarIsModule`, `StellarModuleKnown`, `StellarModuleDirectory`,
`StellarModuleDescriptorFile`, `StellarModuleManagedWrapper`, `StellarModuleCliWrapper`, `StellarIsCoreProject`,
`StellarSdkInRepo`.

## The native side

| Property / item | Default | Meaning |
|---|---|---|
| `StellarNativeWrapper` | `Cli` on Windows when the C++/CLI wrapper is built, `Managed` otherwise and with `PublishAot` | The wrapper of the native core |
| `StellarReferenceNativeWrapper` | `true` | Reference the wrapper (with sources) |
| `StellarNativeConfiguration` | `$(Configuration)` | Which native build to take from `artifacts/bin` |
| `<StellarNativeLibrary Include="path.dll"/>` | the DLLs of the native projects of a module | Copied next to the assembly, packed into `runtimes/win-x64/native` |
| `StellarModuleCopyNativeLibraries` | `true` | Add the DLLs of the native projects of the module |
| `StellarModuleWrapper` | the one `StellarNativeWrapper` names when the module has both, the one it has otherwise | The wrapper of the native part of the module: `Cli` or `Managed` |
| `StellarModuleReferenceWrapper` | `true` | Reference the wrapper of the native part of the module |

## The build steps

| Property | Default | Meaning |
|---|---|---|
| `StellarEnableAssets` | `true` | Copy and embed the assets of `.stellar.project` |
| `StellarEnableResourceCompilation` | `true` | Compile the resources |
| `StellarEnableRuntimeConfiguration` | `true` | Generate the runtime configuration |
| `StellarEnableAddons` | `true` | Call the `StellarBuildAddon` items: tools of the user, at a stage of the build ([Addons](../Architecture/Sdk.md#addons)) |
| `StellarCommand` | `stellar` | The command the addons are called through |
| `StellarEnableLauncher` | `true` | Generate the launcher of a game: the executable, `<name>.Launcher.dll` |
| `StellarRuntimeConfigType` | `Embedded` | `Embedded` (a resource of the assembly, of a game or of a module) or `External` (a file next to it: a module taken from a package has none). The assembly says which, the runtime needs nothing else |
| `StellarLocalizationIndexType` | `External` | The same for localization files |
| `StellarResourcesOutputDir` | `$(IntermediateOutputPath)stellar/resources/` | Where compiled resources go |
| `StellarResolveProjectDependsOn` | | Targets run before `StellarResolveProject` |
| `StellarCompileResourcesDependsOn` | | Targets run before `StellarCompileResources` |
| `StellarGenerateRuntimeConfigurationDependsOn` | | Targets run before `StellarGenerateRuntimeConfiguration` |
| `StellarGenerateLauncherDependsOn` | | Targets run before `StellarGenerateLauncher` |
| `StellarTasksAssembly` | the tasks of the SDK package | Another build of the tasks |

## Checks

| Property | Default | Meaning |
|---|---|---|
| `StellarAnalyzers` | `true` | The analyzers of the engine |
| `StellarAnalyzersAssembly` | the analyzers of the SDK package | Another build of the analyzers |
| `StellarAnalyzeConfiguration` | `true` | Give `.stellar.project` and `.stellar.module` to the analyzers |
| `StellarValidateProjectFile` | `true` | The STLRB checks of the project file |
| `StellarStampMetadata` | `true` | `[AssemblyMetadata]` with the kind, the wrapper, the module id, level and dependencies |
| `StellarTestFrameworks` | `true` | xUnit and FluentAssertions for `Tests` |

## Native projects

`Shared/Build/Stellar.Native.props` and `Stellar.Native.Module.props`, imported by `.vcxproj` files:

| Property | Default | Meaning |
|---|---|---|
| `StellarNativeBinDir` | `$(StellarRoot)artifacts\bin\` | Where binaries go: `<name>\<configuration>\`, as for managed projects |
| `StellarNativeObjDir` | `$(StellarRoot)artifacts\obj\` | Intermediate files |
| `PlatformToolset`, `WindowsTargetPlatformVersion`, `CharacterSet` | `v145`, `10.0.26100.0`, `Unicode` | Set before the import to change |
| `StellarNativeLinkCore` | `true` | Link `Stellar.Native.Core`; `false` for a module that only needs the Kernel headers |
| `StellarCustomNativeProps` | `$(StellarRoot)config\Stellar.Native.props` | The native settings of the installation |
