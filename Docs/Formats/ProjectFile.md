# `.stellar.project`

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Core#readme)

The configuration of a project, named `{Project}.stellar.project`. The JSON schema is
`Shared/Schemas/stellar.project.schema.json`.

```json
{
  "Project": {
    "StellarEntryPoint": "default",
    "Dependencies": ["Stellar.FileSystem", "Stellar.LoggingSystem"],
    "Assets": {
      "Include": ["Assets/**"],
      "Exclude": ["**/*.tmp"],
      "Embedded": ["Assets/Icons/**"]
    },
    "Resources": {
      "Include": ["Resources/**"],
      "Exclude": [],
      "Compilers": ["Tools/MyCompiler.dll"]
    },
    "Localizations": {
      "DefaultCulture": "en",
      "Cultures": ["en", "ru"],
      "IndexFiles": ["Localization/*.stellar.loc.index"]
    }
  },
  "Runtime": {
    "Title": "My Game"
  }
}
```

All sections and lists are optional. Patterns are globs relative to the project directory. `bin`, `obj`, `.git`, `.vs`
and `.idea` are never searched.

| Field | Meaning |
|---|---|
| `StellarEntryPoint` | A full type name, or `default` for `{AssemblyName}.EntryPoint` |
| `Dependencies` | The modules a game depends on, see [below](#dependencies) |
| `Assets.Include` | Files copied to the output as they are |
| `Assets.Embedded` | Files embedded into the assembly. They win over `Include` |
| `Assets.Exclude` | Files removed from both lists |
| `Resources.Include` | Files compiled into `.sres` containers, in `Resources/` of the output |
| `Resources.Compilers` | Assemblies with additional resource compilers |
| `Localizations.IndexFiles` | Index files. The culture is the file name before `.stellar.loc.index` |
| `Runtime` | The settings of the runtime ([Runtime](../Architecture/Runtime.md#settings)), and free-form values for modules. They reach `RuntimeConfiguration.Settings`: strings as they are, other values as JSON text |

## Dependencies

A project names the modules it depends on in the array `Dependencies` of its Stellar file: a game here, a module in its
[`.stellar.module`](ModuleDescriptor.md). `Stellar.Kernel`, `Stellar.Core` and `Stellar.Runtime` are implicit. No command
is needed after a change; an IDE that does not notice it has to reload the project.

The SDK finds the array in the text when the project is evaluated, so restore and the IDE see the references, and checks
it against the parsed file when the project is built (STLRB007). The dependencies of a module in this file are an error
(STLRB008).

The ways to name a module in the project file still work, and add to this list: see
[the properties of the SDK](../Reference/Sdk.Properties.md#modules-and-references).

## The runtime configuration

The build turns this file into `{Project}.stellar.runtime.config.json`, read at runtime by
`Stellar.Runtime.Configuration.RuntimeConfigurationReader`. It has a `SchemaVersion`, and every entry of `Components`
has a `Kind` that selects its type: `Assets`, `Localization`, and `Modules`, the modules the application loads, in
load order. Modules register their own kinds with `RuntimeConfigurationReader.RegisterComponent`, and unknown kinds
are skipped.

`StellarRuntimeConfigType` decides where it goes: `Embedded` (the default), a resource of the assembly, or `External`, a
file next to it. A module may have a `.stellar.project` of its own: its `Runtime` section is then the settings of the
module, read by its `OptionSet`. Either way the assembly carries `[assembly: StellarRuntimeConfiguration(name, source)]`, and the
runtime finds the configuration from the assembly alone.
