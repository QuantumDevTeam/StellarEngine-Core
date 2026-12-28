using System.ComponentModel;

using Spectre.Console;
using Spectre.Console.Cli;

using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;
using Stellar.Tools.Projects;
using Stellar.Tools.Solutions;

namespace Stellar.Cli.Commands.Project;

public sealed class NewProjectSettings
    : CommandSettings
{
    [CommandArgument(0, "<TEMPLATE>")]
    [Description(
        "The template, see 'stellar project templates'. Library::<module template> picks the module a library is made of, e.g. Library::Native.Cli")]
    public string Template { get; set; } = string.Empty;

    [CommandArgument(1, "<NAME>")]
    [Description("The name of the project")]
    public string Name { get; set; } = string.Empty;

    [CommandOption("-o|--output <DIRECTORY>")]
    [Description("The directory to create. <NAME> in the current directory when omitted")]
    public string? Output { get; set; }

    [CommandOption("--installation")]
    [Description("Create it in projects/ of the installation: $STELLAR_ROOT/projects/<NAME>")]
    public bool Installation { get; set; }

    [CommandOption("--flat")]
    [Description("The project in the directory itself, without a solution")]
    public bool Flat { get; set; }
}

public sealed class NewProjectCommand
    : Command<NewProjectSettings>
{
    /// <summary>
    /// Inside the installation a project belongs to projects/: anywhere else there it would be taken for a part of
    /// the engine and built as one.
    /// </summary>
    private static void CheckPlace(StellarInstallation home, string output)
    {
        string full = Path.GetFullPath(output) + Path.DirectorySeparatorChar;
        string root = Path.GetFullPath(home.Root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string projects = Path.GetFullPath(home.Projects).TrimEnd(Path.DirectorySeparatorChar)
                          + Path.DirectorySeparatorChar;

        if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            && !full.StartsWith(projects, StringComparison.OrdinalIgnoreCase))
        {
            throw new ToolException(
                $"{Path.GetFullPath(output)} is inside the installation but not in its projects/: "
                + "add --installation, or create it outside the installation");
        }
    }

    public override int Execute(CommandContext context, NewProjectSettings settings)
    {
        var home = StellarInstallation.Locate();

        if (settings.Installation && settings.Output is not null)
        {
            throw new ToolException("--installation and --output both say where: give one of them");
        }

        string output = settings.Output
                        ?? Path.Combine(settings.Installation ? home.Projects : Environment.CurrentDirectory,
                            settings.Name);
        CheckPlace(home, output);

        new ProjectScaffolder(Path.Combine(home.Templates, "Projects"), ConsoleToolLogger.Instance)
            .Create(settings.Template, settings.Name, output, home, settings.Flat);

        return 0;
    }
}

public sealed class ListTemplatesCommand
    : Command
{
    public override int Execute(CommandContext context)
    {
        var home = StellarInstallation.Locate();
        IReadOnlyList<ProjectTemplateInfo> templates =
            new ProjectScaffolder(Path.Combine(home.Templates, "Projects"), ConsoleToolLogger.Instance)
                .DescribeTemplates();

        if (templates.Count == 0)
        {
            AnsiConsole.MarkupLine("[grey]No templates available[/]");
        }

        foreach (ProjectTemplateInfo template in templates)
        {
            if (template.AliasOf is { } target)
            {
                AnsiConsole.MarkupLine(
                    $"- {template.Name.EscapeMarkup()} [grey](alias of[/] {target.EscapeMarkup()}[grey])[/]");
                continue;
            }

            string description = template.Description is { } text ? $" [grey]{text.EscapeMarkup()}[/]" : string.Empty;
            AnsiConsole.MarkupLine($"- {template.Name.EscapeMarkup()}{description}");

            if (template.ModuleTemplates.Count == 0)
            {
                continue;
            }

            string fallback = template.ModuleTemplates[0];
            AnsiConsole.MarkupLine(
                $"    [grey]alone it is[/] {template.Name.EscapeMarkup()}{ProjectScaffolder.ModuleSeparator}{fallback.EscapeMarkup()}"
                + "[grey]; made of a module template:[/] "
                + string.Join(", ", template.ModuleTemplates.Select(module =>
                    $"{template.Name}{ProjectScaffolder.ModuleSeparator}{module}".EscapeMarkup())));
        }

        return 0;
    }
}

public sealed class ProjectInfoSettings
    : CommandSettings
{
    [CommandArgument(0, "[DIRECTORY]")]
    [Description("The project directory. The current directory when omitted; in a solution, what 'stellar run' starts")]
    public string? Directory { get; set; }
}

public sealed class ProjectInfoCommand
    : Command<ProjectInfoSettings>
{
    /// <summary>
    /// The folders of the projects to show: the folder itself when it is a project, otherwise what <c>stellar run</c>
    /// would start from there, the default of the solution. With the MSBuild properties its profile builds them with.
    /// </summary>
    private static IReadOnlyList<(string Directory, IReadOnlyDictionary<string, string> Properties)> ProjectDirectories(
        string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new ToolException($"No folder {Path.GetFullPath(directory)}");
        }

        if (Directory.GetFiles(directory, "*" + StellarProject.ConfigurationExtension).Length != 0)
        {
            return [(directory, new Dictionary<string, string>())];
        }

        RunPlan plan = RunPlanner.Plan(directory, noBuild: true);
        RunProfile? profile = null;
        StellarSolution.Find(directory)?.File.Run?.Profiles.TryGetValue(plan.Name, out profile);
        IReadOnlyDictionary<string, string> properties = profile?.Properties ?? new Dictionary<string, string>();

        return
        [
            .. plan.Projects
                .Select(path => (Path.GetDirectoryName(Path.GetFullPath(path))!, properties))
        ];
    }

    /// <summary>
    /// What MSBuild decides for the project, asked and not guessed: how it takes the engine, which wrapper of the
    /// native core it references, and for a module with a native part, which wrapper of its own.
    /// </summary>
    private static void AddBuildRows(Table table, StellarProject project, IReadOnlyDictionary<string, string> profile)
    {
        string[] projectFiles = Directory.GetFiles(project.Directory, "*.csproj");
        if (projectFiles.Length != 1)
        {
            return;
        }

        IReadOnlyDictionary<string, string> properties = ProjectProperties.Read(projectFiles[0], profile,
            "StellarEngine", "StellarNativeWrapper", "StellarModuleWrapper");
        string engine = properties["StellarEngine"] is { Length: > 0 } value ? value : "Packages";

        table.AddRow("Engine", engine.EscapeMarkup());
        table.AddRow("Core wrapper", properties["StellarNativeWrapper"].EscapeMarkup());
        if (properties["StellarModuleWrapper"] is { Length: > 0 } wrapper)
        {
            table.AddRow("Module wrapper", wrapper.EscapeMarkup());
        }
    }

    public override int Execute(CommandContext context, ProjectInfoSettings settings)
    {
        foreach ((string directory, IReadOnlyDictionary<string, string> profile) in
                 ProjectDirectories(settings.Directory ?? Environment.CurrentDirectory))
        {
            var project = StellarProject.Find(directory);
            ResolvedProjectFiles files = ProjectFileResolver.Resolve(project);

            Table table = new Table().AddColumn("Key").AddColumn("Value");
            table.AddRow("Name", project.Name.EscapeMarkup());
            table.AddRow("Entry point", project.ResolveEntryPoint(project.Name).EscapeMarkup());
            table.AddRow("External assets", files.ExternalAssets.Count.ToString());
            table.AddRow("Embedded assets", files.EmbeddedAssets.Count.ToString());
            table.AddRow("Resources", files.Resources.Count.ToString());
            table.AddRow("Localization files", files.LocalizationFiles.Count.ToString());
            AddBuildRows(table, project, profile);

            AnsiConsole.Write(table);
        }

        return 0;
    }
}
