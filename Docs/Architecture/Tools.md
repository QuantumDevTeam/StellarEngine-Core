# Tools

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Core#readme)

`Stellar.Tools` is the logic of everything that runs outside of a game. Its clients are thin hosts:

```mermaid
flowchart LR
    SDK[SDK tasks: automation the build needs] --> Tools[Stellar.Tools]
    CLI[stellar command] --> Tools
    Editor[Editor, in the future] --> Tools
```

The rule: if two hosts could ever need it, it belongs in Tools. A host only adapts input and output, through
`IToolLogger`: the MSBuild log for tasks, the console for the CLI, a panel for the Editor.

A failure the user can fix is a `ToolException`, and hosts show its message with no stack trace.

Tools targets `netstandard2.0` so that it can be loaded by MSBuild tasks, including the .NET Framework MSBuild of Visual
Studio, and `net9.0` for everything else.

## What is inside

| Namespace | Responsibility |
|---|---|
| `Environment` | The layout of an installation, component versions, JSON |
| `Manifests` | Reading and editing the engine manifest |
| `Modules` | Descriptors, discovery, resolution, the module graph, the MSBuild catalog, module templates |
| `Building` | Building modules: the plan, the MSBuild of Visual Studio, running programs |
| `Templates` | Rendering the templates of `Shared/Templates` |
| `Projects` | `.stellar.project`, file selection, project templates |
| `Solutions` | `.sln` files with the engine in solution folders, `.stellar.solution`, the plans of `stellar run` |
| `Installation` | `stellar install`: the installation in place |
| `Build` | The runtime configuration, the launcher |
| `Resources` | The resource pipeline |
| `Addons` | The tools a user adds to `stellar`: their registry, the contract `ITool`, running them |

## The resource pipeline

Resources are source files compiled into the engine format: a loaded `.fbx` becomes what the engine reads directly.
This can happen during a build (`CompileStellarResources`), from the command line (`stellar resources compile`) or
from the Editor, and it is the same code each time.

The pipeline is incremental. A file is recompiled when its content, its compiler or the version of the compiler changes,
and outputs of deleted sources are removed. The state lives in a cache file next to the outputs, so deleting the output
directory is always a safe full rebuild.

### Adding a compiler

The pipeline knows no format: the format of a model or a texture belongs to the module that owns it.

```csharp
public sealed class ModelCompiler : IResourceCompiler
{
    public string Id => "Stellar.Graphic.Model";

    // Increase it when the output changes: everything compiled before gets rebuilt
    public int Version => 1;

    public bool CanCompile(string extension) => extension is ".fbx" or ".obj";

    public CompiledResource Compile(ResourceCompileContext context)
    {
        // Read context.SourcePath, return chunks
    }
}
```

A compiler is a public class with a default constructor. It is found in:

- `$STELLAR_ROOT/tools/compilers/*.dll`, for the whole installation;
- `Project.Resources.Compilers` of `.stellar.project`, for one project.

Later additions win, and anything no compiler claims is packed as is by `RawResourceCompiler`.

## Adding a tool

A tool with a repository of its own becomes a command of `stellar`, without installing it globally:

```powershell
stellar tool add C:\Work\Demo
stellar tool demo -- build scene.txt
```

Everything after `--` goes to the tool as it was typed. Options of `stellar` itself go before it: `--no-build`, and
`-c Release` for a tool added as a project.

A tool is made in one of two ways:

| | A program | A library |
|---|---|---|
| What it is | Any executable, or a .NET project of one | A .NET library with one public `ITool` |
| What it knows of the engine | Nothing | The package `Stellar.Tools` |
| How it runs | A process of its own, with the standard streams, the current directory and the exit code of `stellar` | Loaded into `stellar`, in a load context of its own |
| For | A product that is complete without the engine | What joins such a product to the engine: it gets the installation and the output of the host |

`stellar tool add` takes a program, a `.dll`, a `.csproj`, or a [`.stellar.tool`](../Formats/ToolDescriptor.md) file, or a
folder with one of the last two. A project is built before each run, in its own folder. A `.dll` is a program when it
has an entry point (`OutputType` `Exe`), and a library otherwise.

```csharp
public sealed class DemoTool : ITool
{
    public int Run(ToolContext context)
    {
        // context.Arguments, context.WorkingDirectory, context.Installation, context.Logger
        return 0;
    }
}
```

The project of a library sets `EnableDynamicLoading`, so its dependencies lie next to it, and leaves out of its output
what the host has:

```xml
<PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <EnableDynamicLoading>true</EnableDynamicLoading>
</PropertyGroup>
<ItemGroup>
    <PackageReference Include="Stellar.Tools" Version="0.3.5" ExcludeAssets="runtime"/>
</ItemGroup>
```

Added tools are written to `~/.stellar/tools.json` (or `$STELLAR_HOME`), as paths only. No repository changes, neither of
the engine nor of the tool, so git never shows which tools you have.

## The command line

| Command | Purpose |
|---|---|
| `stellar info` | Show the installation |
| `stellar version [component]` | Show component versions |
| `stellar doctor` | Check that the installation is healthy |
| `stellar install [path]` | Create or update an installation, and register it for the user |
| `stellar uninstall [path]` | Remove an installation: unregister it, drop its packages from the NuGet cache, remove what the installer made; `--all`, `--artifacts`, `--dry-run` |
| `stellar modules list` | Show the manifest in load order |
| `stellar modules sync` | Find the modules, apply the manifest, check the rules, regenerate the catalog |
| `stellar modules new`, `templates`, `add`, `enable`, `disable`, `reset`, `build` | See [Modules](../Engine/Modules.md) |
| `stellar solution sync [directory]` | Write the `.sln` again: the projects of the solution, the engine when `"Engine"` is `Sources` |
| `stellar run [target]` | Build and run a game or a tool of the solution, or several at once; see [`.stellar.solution`](../Formats/SolutionFile.md) |
| `stellar project new <template> <name>` | Create a solution and its project in a folder of its own, `<name>` in the current directory; `--installation` puts it in `projects/` of the installation, `-o` anywhere; `--flat` for the project alone. `Library::<module template>` makes the library from a module template (`Library::Native.Cli`), see [`.stellar.solution`](../Formats/SolutionFile.md#a-library) |
| `stellar project info [directory]` | Show what a project selects |
| `stellar project templates` | List the templates, what `Library::` takes, and the aliases (`project template list` still works) |
| `stellar project generate-docs <input> <output>` | Generate Markdown documentation |
| `stellar resources compile [directory]` | Compile the resources of a project |
| `stellar tool add <path>`, `list`, `remove <name>` | The tools of the user, see [Adding a tool](#adding-a-tool); `--name` gives another name |
| `stellar tool <name> [--no-build] [-c <configuration>] -- [arguments]` | Run an added tool |
