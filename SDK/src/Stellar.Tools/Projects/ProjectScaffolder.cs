using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

using Stellar.Kernel.Modules;
using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;
using Stellar.Tools.Marks;
using Stellar.Tools.Modules;
using Stellar.Tools.Solutions;
using Stellar.Tools.Templates;

namespace Stellar.Tools.Projects;

/// <summary>
/// A project template as <c>stellar project templates</c> shows it.
/// </summary>
/// <param name="Name">What is typed: <c>Library</c>, <c>Library::Native.Cli</c>, or an alias.</param>
/// <param name="Description">What it is for.</param>
/// <param name="AliasOf">What an alias stands for; <c>null</c> for a template of its own.</param>
/// <param name="ModuleTemplates">The module templates it takes after <c>::</c>, the default first; empty if none.</param>
public sealed record ProjectTemplateInfo(
    string Name,
    string? Description,
    string? AliasOf,
    IReadOnlyList<string> ModuleTemplates);

/// <summary>
/// Creates projects (games, libraries) from <c>Shared/Templates/Projects</c>.
/// </summary>
/// <remarks>
/// A template with a <see cref="TemplateManifest.ModuleTemplate"/> (Library) makes a module of the solution: its own
/// files are the solution around it, and the module is rendered from <c>Shared/Templates/Modules</c>, the default one
/// or the one named after <c>::</c> (<c>Library::Native.Cli</c>). Running it again on the same library adds the files
/// another module template has, as <c>stellar modules new</c> does.
/// </remarks>
public sealed class ProjectScaffolder
{
    /// <summary>Separates a project template from the module template it is made of: <c>Library::Native.Cli</c>.</summary>
    public const string ModuleSeparator = "::";

    private static readonly Regex ProjectNamePattern = new("^[A-Za-z_][A-Za-z0-9_.]*$", RegexOptions.Compiled);

    private readonly string _templatesDirectory;
    private readonly TemplateRenderer _renderer;
    private readonly IToolLogger _logger;

    /// <summary>
    /// Creates a scaffolder.
    /// </summary>
    /// <param name="templatesDirectory">The directory with one subdirectory per template.</param>
    /// <param name="logger">The output.</param>
    public ProjectScaffolder(string templatesDirectory, IToolLogger logger)
    {
        _templatesDirectory = templatesDirectory;
        _renderer = new TemplateRenderer(logger);
        _logger = logger;
    }

    /// <summary>Gets the module templates, beside the project templates: <c>Shared/Templates/Modules</c>.</summary>
    public string ModuleTemplatesDirectory =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_templatesDirectory).TrimEnd(Path.DirectorySeparatorChar))!,
            "Modules");

    /// <summary>
    /// Lists the available templates.
    /// </summary>
    public IReadOnlyList<string> ListTemplates()
    {
        return TemplateRenderer.List(_templatesDirectory);
    }

    /// <summary>
    /// Describes the templates: each with what it is for and the module templates it takes, then the aliases.
    /// </summary>
    public IReadOnlyList<ProjectTemplateInfo> DescribeTemplates()
    {
        List<ProjectTemplateInfo> templates = [];
        List<ProjectTemplateInfo> aliases = [];

        foreach (string name in ListTemplates())
        {
            TemplateManifest manifest = TemplateRenderer.ReadManifest(Path.Combine(_templatesDirectory, name));
            templates.Add(new ProjectTemplateInfo(name, manifest.Description, null, ModuleTemplatesOf(manifest)));

            foreach (KeyValuePair<string, string> alias in manifest.Aliases ?? new Dictionary<string, string>())
            {
                aliases.Add(new ProjectTemplateInfo(alias.Key, null, alias.Value, []));
            }
        }

        return [.. templates, .. aliases.OrderBy(alias => alias.Name, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Works out what a name stands for: an alias, <c>Template::ModuleTemplate</c>, or a template, with its default
    /// module template.
    /// </summary>
    /// <param name="name">What was typed.</param>
    /// <returns>The project template, and the module template or <c>null</c> for a template that takes none.</returns>
    /// <exception cref="ToolException">Thrown if a template is unknown, or takes no module template.</exception>
    public (string Template, string? ModuleTemplate) Resolve(string name)
    {
        string spec = AliasTarget(name) ?? name;

        int separator = spec.IndexOf(ModuleSeparator, StringComparison.Ordinal);
        string template = separator < 0 ? spec : spec.Substring(0, separator);
        string? module = separator < 0 ? null : spec.Substring(separator + ModuleSeparator.Length);

        string templateDirectory = Path.Combine(_templatesDirectory, template);
        if (template.Length == 0 || !Directory.Exists(templateDirectory))
        {
            throw new ToolException($"Unknown template '{template}'. Available: {string.Join(", ", ListTemplates())}");
        }

        TemplateManifest manifest = TemplateRenderer.ReadManifest(templateDirectory);
        if (module is not null && manifest.ModuleTemplate is null)
        {
            throw new ToolException($"{template} is made of no module template: '{spec}' means nothing");
        }

        module ??= manifest.ModuleTemplate;
        if (module is not null
            && (module.Length == 0 || !Directory.Exists(Path.Combine(ModuleTemplatesDirectory, module))))
        {
            throw new ToolException(
                $"Unknown module template '{module}'. Available: {string.Join(", ", TemplateRenderer.List(ModuleTemplatesDirectory))}");
        }

        return (template, module);
    }

    /// <summary>
    /// Creates a project.
    /// </summary>
    /// <param name="template">The template: a name, <c>Template::ModuleTemplate</c>, or an alias.</param>
    /// <param name="projectName">The name of the new project.</param>
    /// <param name="outputDirectory">The directory to create.</param>
    /// <param name="installation">The installation the project is bound to.</param>
    /// <exception cref="ToolException">Thrown if the name is invalid, the template is unknown or the target exists.</exception>
    /// <param name="flat">Puts the project in the output directory itself, without a solution, as before 0.9.</param>
    /// <param name="references">Reads the references of the project for its solution; MSBuild if <c>null</c>.</param>
    public void Create(
        string template, string projectName, string outputDirectory, StellarInstallation installation,
        bool flat = false, IProjectReferenceReader? references = null)
    {
        if (!ProjectNamePattern.IsMatch(projectName))
        {
            throw new ToolException($"'{projectName}' is not a valid project name");
        }

        (string name, string? module) = Resolve(template);
        string templateDirectory = Path.Combine(_templatesDirectory, name);

        Dictionary<string, string> values = new()
        {
            ["ProjectName"] = projectName,
            ["SdkVersion"] = StellarVersions.Sdk,
            ["PackagesDirectory"] = installation.Packages,
            ["StellarRoot"] = installation.Root,
            ["StellarSchemasUri"] = StellarVersions.SchemasUri
        };
        // #<{{Mark.WIP}}> in a template: no mark there, a mark in the project
        foreach (KeyValuePair<string, string> mark in MarkCatalog.TemplateValues(installation.Root))
        {
            if (!values.ContainsKey(mark.Key))
            {
                values[mark.Key] = mark.Value;
            }
        }

        outputDirectory = Path.GetFullPath(outputDirectory);
        if (SolutionAt(outputDirectory) is { } solution)
        {
            if (flat)
            {
                throw new ToolException(
                    $"{outputDirectory} is in the solution {solution.Name}: a project there joins it. Leave out --flat");
            }

            AddToSolution(solution, templateDirectory, module, projectName, outputDirectory, installation, values,
                references);
            return;
        }

        if (module is not null)
        {
            CreateLibrary(templateDirectory, module, projectName, outputDirectory, installation, values, flat,
                references);
            return;
        }

        _renderer.Render(templateDirectory, outputDirectory, values);

        // A template keeps its project in a folder named after it, and its solution files around that folder
        string projectDirectory = Path.Combine(outputDirectory, projectName);
        if (!Directory.Exists(projectDirectory))
        {
            _logger.Info($"Project {projectName} created in {outputDirectory}");
            return;
        }

        if (flat)
        {
            Flatten(outputDirectory, projectDirectory, projectName);
            _logger.Info($"Project {projectName} created in {outputDirectory}");
            return;
        }

        List<SolutionProject> projects =
        [
            .. Directory
                .GetFiles(projectDirectory, "*.csproj")
                .Select(path => new SolutionProject(path))
        ];
        new SolutionGenerator(installation.Root, references ?? new MSBuildProjectReferenceReader(), _logger)
            .Generate(Path.Combine(outputDirectory, projectName + SolutionFile.Extension), projects);

        _logger.Info($"Solution {projectName} created in {outputDirectory}, its project in {projectDirectory}");
    }

    // The solution from the project template, the library in it from the module template: a module of the solution
    private void CreateLibrary(
        string templateDirectory, string module, string projectName, string outputDirectory,
        StellarInstallation installation, Dictionary<string, string> values, bool flat,
        IProjectReferenceReader? references)
    {
        if (flat)
        {
            throw new ToolException("A library is a module of its solution: it cannot be made flat");
        }

        string libraryDirectory = Path.Combine(outputDirectory, projectName);
        bool exists = File.Exists(Path.Combine(libraryDirectory, ModuleConventions.DescriptorFileName(projectName)));

        _renderer.Render(templateDirectory, outputDirectory, values,
            exists ? TemplateConflict.KeepExisting : TemplateConflict.RequireEmpty);
        new ModuleScaffolder(installation, _logger).Create(
            new ModuleRequest(projectName, ModuleLevel.EndPoint, null, module, libraryDirectory, true));

        var solution =
            StellarSolution.Load(Path.Combine(outputDirectory, projectName + StellarSolution.Extension));
        SolutionModules.Sync(solution, installation, _logger);
        solution.Sync(new SolutionGenerator(installation.Root, references ?? new MSBuildProjectReferenceReader(),
            _logger));

        _logger.Info($"Solution {projectName} {(exists ? "updated" : "created")} in {outputDirectory}, "
                     + $"its library ({module}) in {libraryDirectory}");
    }

    // A project in a solution that exists: its folder is the one given, or <solution>/<name> when the solution itself is
    // given. A library is rendered from its module template; another project is the folder named after it in the
    // template, rendered beside the solution and moved in. Then the catalog of the solution and its .sln follow.
    private void AddToSolution(
        StellarSolution solution, string templateDirectory, string? module, string projectName, string outputDirectory,
        StellarInstallation installation, Dictionary<string, string> values, IProjectReferenceReader? references)
    {
        string target = SamePath(outputDirectory, solution.Directory)
            ? Path.Combine(solution.Directory, projectName)
            : outputDirectory;

        if (module is not null)
        {
            new ModuleScaffolder(installation, _logger).Create(
                new ModuleRequest(projectName, ModuleLevel.EndPoint, null, module, target, true));
        }
        else
        {
            if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
            {
                throw new ToolException($"{target} already exists and is not empty");
            }

            // On the same drive as the solution, so the folder moves instead of being copied
            string scratch = Path.Combine(solution.Directory, SolutionModules.CatalogFolder,
                "new-" + Guid.NewGuid().ToString("N"));
            try
            {
                _renderer.Render(templateDirectory, scratch, values);
                string project = Path.Combine(scratch, projectName);
                if (!Directory.Exists(project))
                {
                    throw new ToolException(
                        $"The template has no folder {projectName}: it makes a solution, not a project of one");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (Directory.Exists(target))
                {
                    Directory.Delete(target);
                }

                Directory.Move(project, target);
            }
            finally
            {
                if (Directory.Exists(scratch))
                {
                    Directory.Delete(scratch, true);
                }
            }
        }

        SolutionModules.Sync(solution, installation, _logger);
        solution.Sync(new SolutionGenerator(installation.Root, references ?? new MSBuildProjectReferenceReader(),
            _logger));
        _logger.Info($"{projectName} added to the solution {solution.Name}, in {target}");
    }

    private static StellarSolution? SolutionAt(string directory)
    {
        string? existing = directory;
        while (existing is not null && !Directory.Exists(existing))
        {
            existing = Path.GetDirectoryName(existing);
        }

        return existing is null ? null : StellarSolution.Find(existing);
    }

    private static bool SamePath(string left, string right)
    {
        return string.Equals(Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    }

    private string? AliasTarget(string name)
    {
        foreach (string template in ListTemplates())
        {
            TemplateManifest manifest = TemplateRenderer.ReadManifest(Path.Combine(_templatesDirectory, template));
            if (manifest.Aliases is { } aliases && aliases.TryGetValue(name, out string? target))
            {
                return target;
            }
        }

        return null;
    }

    private IReadOnlyList<string> ModuleTemplatesOf(TemplateManifest manifest)
    {
        if (manifest.ModuleTemplate is not { } fallback)
        {
            return [];
        }

        return
        [
            fallback,
            .. TemplateRenderer.List(ModuleTemplatesDirectory).Where(module => module != fallback)
        ];
    }

    // The files of the project go up into the output directory; the files of a solution go away
    private static void Flatten(string outputDirectory, string projectDirectory, string projectName)
    {
        File.Delete(Path.Combine(outputDirectory, projectName + StellarSolution.Extension));
        File.Delete(Path.Combine(outputDirectory, "Directory.Build.props"));

        foreach (string entry in Directory.GetFileSystemEntries(projectDirectory))
        {
            string target = Path.Combine(outputDirectory, Path.GetFileName(entry));
            if (File.Exists(target) || Directory.Exists(target))
            {
                throw new ToolException($"The template has {Path.GetFileName(entry)} twice: it cannot be made flat");
            }

            if (Directory.Exists(entry))
            {
                Directory.Move(entry, target);
            }
            else
            {
                File.Move(entry, target);
            }
        }

        Directory.Delete(projectDirectory);
    }
}
