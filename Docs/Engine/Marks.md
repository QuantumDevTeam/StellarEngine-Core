# Marks

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Mono#readme)

A mark is metadata in a comment of the code: `#` and a name in angle brackets, capital letters, digits, `-` and `_`.
`MVP` as a mark in C# is a comment `// #` followed by `<MVP>`. One place may have several marks. Which files are
searched, and what a comment is in them, says `Files` in `marks.json`: it needs no build of the tools. In Markdown the
whole text is searched, code blocks too. A `.json` file has no comments and no marks, a `.jsonc` file has.

## marks.json

| Read | File | Whose | Committed |
|---|---|---|---|
| 1 | `Shared/Marks/marks.json` of the engine | the same for everyone | yes |
| 2 | `Shared/Marks/marks.json` of the repository, if it has one | of that repository | yes |
| 3 | `config/marks.json` of the engine | of one machine | never, git ignores `config/` |
| 4 | `config/marks.json` of the repository, if it has the file of line 2 | of one machine | keep `config/` in its `.gitignore` |

The files add up. What two of them name, a kind or an extension, is taken from the later one. A repository outside the
installation gets the files of the registered one.

```json
{
  "Mode": "Add",
  "Repositories": ["modules/*", "tools/*"],
  "Marks": { "WIP": { "Level": "Release", "Description": "Not finished: it cannot be released" } },
  "Files": [
    { "Line": "//", "Open": "/*", "Close": "*/", "Extensions": [".cs", ".cpp"] },
    { "Extensions": [".md"] }
  ]
}
```

| Property | What it says |
|---|---|
| `Mode` | `Add`, the default, or `Replace`: everything the files read before it said is dropped |
| `Repositories` | what `--all` takes besides the core, relative to the folder `Shared` or `config` lies in. `*` at the end: every repository right in that folder. One named without `*` has to be there. Only the files of the engine count here |
| `Marks` | the kinds |
| `Files` | the files to search by extension: `Line` starts a comment up to the end of the line, `Open` and `Close` enclose one. With none of them the whole text is searched |

If no file has `Files`, the check fails: it would find nothing.

## Levels

| Level | How far code with the mark goes |
|---|---|
| `Info` | anywhere |
| `Release` | into commits and `develop`, not into `master`, a release or the mirror |
| `Commit` | nowhere: not even into a commit |

A mark of a kind that is in neither file is stopped everywhere: a typing error, or a kind of another machine.

## Checking

```powershell
stellar marks install --all     # git checks every commit, merge and push of the core and of Repositories
stellar marks install <folder>  # the same for one repository
stellar marks list --all        # where the marks are
stellar marks check             # the files of this repository
stellar marks check --staged    # what the next commit changes
stellar marks check --all --stage release
stellar marks uninstall --all
```

| Where | What it checks |
|---|---|
| the hooks of git | what is committed, merged and pushed |
| `.github/workflows/marks.yml` | every push to `develop` and `master` and every pull request; `master` as a release. A module calls the workflow of the core, `stellar modules new` writes it. Required by the rulesets |
| `.github/workflows/release.yml` | before a release is tagged |
| `.github/workflows/mirror.yml` | the core and every component, before a snapshot |

The hooks stop the commit when the `stellar` command is missing or older than the marks. They can be skipped with
`--no-verify`; the workflows cannot. A hook somebody else wrote is never replaced.
