# `.stellar.tool`

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Core#readme)

What a tool says about itself to `stellar tool add`: the file `<Name>.stellar.tool`, usually at the root of its
repository. The schema is `Shared/Schemas/stellar.tool.schema.json`, published on the site of the core.

```json
{
  "$schema": "https://quantumdevteam.github.io/StellarEngine-Core/schemas/stellar.tool.schema.json",
  "Name": "demo",
  "Description": "Builds demo scenes",
  "Entry": "src/Demo.Stellar/Demo.Stellar.csproj"
}
```

| Field | Required | Meaning |
|---|---|---|
| `Name` | yes | The name it is called by: `stellar tool demo`. Not `add`, `list` or `remove` |
| `Description` | | One sentence, shown by `stellar tool list` and `stellar tool --help` |
| `Entry` | yes | What is run, relative to the folder of the file: a `.csproj`, a `.dll` or a program |

The file is optional: a project, an assembly or a program can be added by itself. It is read at every run, so a change
of `Entry` needs no second `add`; `Name` is taken once, when the tool is added.

What `Entry` may be and how it runs: [Adding a tool](../Architecture/Tools.md#adding-a-tool).
