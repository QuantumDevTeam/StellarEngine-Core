using System.ComponentModel;

using Spectre.Console;
using Spectre.Console.Cli;

using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;
using Stellar.Tools.Marks;

namespace Stellar.Cli.Commands;

/// <summary>
/// What every <c>stellar marks</c> command takes.
/// </summary>
public class MarksSettings
    : CommandSettings
{
    [CommandArgument(0, "[PATH]")]
    [Description("A folder of the repository. The current one when omitted")]
    public string? Path { get; set; }

    [CommandOption("-a|--all")]
    [Description("The core and every repository named in marks.json, not one repository")]
    public bool All { get; set; }

    internal string Directory => System.IO.Path.GetFullPath(Path ?? Environment.CurrentDirectory);

    private static IReadOnlyList<string> Roots(string directory)
    {
        IReadOnlyList<string> roots = MarkCatalog.FindRoots(directory,
            StellarInstallation.TryLocate(directory, InstallationRegistry.ForCurrentUser())?.Root);
        return roots.Count > 0
            ? roots
            : throw new ToolException($"No installation for {directory}: the kinds of marks are not known");
    }

    internal static MarkCatalog Catalog(string directory)
    {
        return MarkCatalog.Load(Roots(directory));
    }

    internal IReadOnlyList<MarkRepository> Repositories
    {
        get
        {
            if (!All)
            {
                return [MarkRepository.Open(Directory)];
            }

            // The core the directory lies in, even when another one is registered
            string core = MarkCatalog
                              .FindRoots(Directory)
                              .FirstOrDefault(root => new StellarInstallation(root).HasCoreSources)
                          ?? Roots(Directory)[0];
            return MarkRepository.OpenAll(core, MarkCatalog.Load([core]).Repositories);
        }
    }
}

/// <summary>
/// The settings of <c>stellar marks check</c>.
/// </summary>
public sealed class CheckMarksSettings
    : MarksSettings
{
    [CommandOption("--staged")]
    [Description("What the next commit changes, as it will be committed")]
    public bool Staged { get; set; }

    [CommandOption("--revision <REVISION>")]
    [Description("A commit, not the files of the folder")]
    public string? Revision { get; set; }

    [CommandOption("--stage <STAGE>")]
    [Description("What is about to happen: commit (the default) or release")]
    [DefaultValue(MarkStage.Commit)]
    public MarkStage Stage { get; set; }

    public override ValidationResult Validate()
    {
        return Staged && Revision is not null
            ? ValidationResult.Error("--staged and --revision exclude one another")
            : ValidationResult.Success();
    }
}

/// <summary>
/// <c>stellar marks check</c>: fails if a mark stops the code at the stage.
/// </summary>
public sealed class CheckMarksCommand
    : Command<CheckMarksSettings>
{
    public override int Execute(CommandContext context, CheckMarksSettings settings)
    {
        int stopped = 0;
        int total = 0;

        foreach (MarkRepository repository in settings.Repositories)
        {
            MarkCatalog catalog = MarksSettings.Catalog(repository.Root);
            MarkScanner scanner = catalog.CreateScanner();
            IReadOnlyList<Mark> marks = settings.Staged ? repository.ScanStaged(scanner)
                : settings.Revision is { } revision ? repository.ScanRevision(scanner, revision)
                : repository.ScanFiles(scanner);
            total += marks.Count;

            foreach (Mark mark in marks.Where(mark => catalog.Stops(mark.Name, settings.Stage)))
            {
                stopped++;
                string why = catalog.Kinds.TryGetValue(mark.Name, out MarkKind? kind)
                    ? kind.Description
                    : "unknown mark";
                Console.Error.WriteLine($"{Path.Combine(repository.Root, mark.File)}:{mark.Line}: {mark.Name}: {why}");
            }
        }

        if (stopped > 0)
        {
            Console.Error.WriteLine($"{stopped} mark(s) stop the {settings.Stage.ToString().ToLowerInvariant()}");
            return 1;
        }

        Console.WriteLine($"Marks: {total}, none stops the {settings.Stage.ToString().ToLowerInvariant()}");
        return 0;
    }
}

/// <summary>
/// <c>stellar marks list</c>: the marks and what they mean.
/// </summary>
public sealed class ListMarksCommand
    : Command<MarksSettings>
{
    public override int Execute(CommandContext context, MarksSettings settings)
    {
        Dictionary<string, MarkKind> kinds = new(StringComparer.Ordinal);
        List<(string Name, string Place)> found = [];
        foreach (MarkRepository repository in settings.Repositories)
        {
            MarkCatalog catalog = MarksSettings.Catalog(repository.Root);
            foreach (KeyValuePair<string, MarkKind> pair in catalog.Kinds)
            {
                kinds.TryAdd(pair.Key, pair.Value);
            }

            found.AddRange(repository
                .ScanFiles(catalog.CreateScanner())
                .Select(mark => (mark.Name, $"{Path.Combine(repository.Root, mark.File)}:{mark.Line}")));
        }

        ILookup<string, string> marks = found.ToLookup(mark => mark.Name, mark => mark.Place);

        foreach (string name in kinds
                     .Keys.Union(marks.Select(group => group.Key))
                     .OrderBy(name => name, StringComparer.Ordinal))
        {
            string about = kinds.TryGetValue(name, out MarkKind? kind)
                ? $"{kind.Level}: {kind.Description}"
                : "unknown";
            Console.WriteLine($"{name} ({marks[name].Count()}) {about}");
            foreach (string place in marks[name])
            {
                Console.WriteLine($"  {place}");
            }
        }

        return 0;
    }
}

/// <summary>
/// <c>stellar marks install</c>: git checks the marks of every commit, merge and push.
/// </summary>
public sealed class InstallMarksCommand
    : Command<MarksSettings>
{
    public override int Execute(CommandContext context, MarksSettings settings)
    {
        foreach (MarkRepository repository in settings.Repositories)
        {
            MarksSettings.Catalog(repository.Root);
            repository.InstallHooks();
            Console.WriteLine($"Checks the marks: {repository.Root}");
        }

        return 0;
    }
}

/// <summary>
/// <c>stellar marks uninstall</c>: takes the checks out of git.
/// </summary>
public sealed class UninstallMarksCommand
    : Command<MarksSettings>
{
    public override int Execute(CommandContext context, MarksSettings settings)
    {
        foreach (MarkRepository repository in settings.Repositories)
        {
            Console.WriteLine($"Removed {repository.RemoveHooks().Count} hook(s): {repository.Root}");
        }

        return 0;
    }
}
