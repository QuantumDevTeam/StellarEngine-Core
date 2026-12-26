using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using GlobExpressions;

using Stellar.Tools.Configuration.Project;
using Stellar.Tools.Configuration.Project.Assets;
using Stellar.Tools.Configuration.Project.Localizations;
using Stellar.Tools.Configuration.Project.Resources;
using Stellar.Tools.Diagnostics;

namespace Stellar.Tools.Projects;

/// <summary>
/// A file of a project.
/// </summary>
/// <param name="FullPath">The absolute path.</param>
/// <param name="RelativePath">The path relative to the project directory, with forward slashes.</param>
public sealed record ProjectFile(string FullPath, string RelativePath);

/// <summary>
/// A localization index file.
/// </summary>
/// <param name="File">The file.</param>
/// <param name="Culture">The culture it belongs to.</param>
public sealed record LocalizationFile(ProjectFile File, string Culture);

/// <summary>
/// Everything a project configuration selects on disk.
/// </summary>
public sealed class ResolvedProjectFiles
{
    /// <summary>Gets the assets copied next to the output.</summary>
    public IReadOnlyList<ProjectFile> ExternalAssets { get; init; } = [];

    /// <summary>Gets the assets embedded into the assembly.</summary>
    public IReadOnlyList<ProjectFile> EmbeddedAssets { get; init; } = [];

    /// <summary>Gets the sources of compiled resources.</summary>
    public IReadOnlyList<ProjectFile> Resources { get; init; } = [];

    /// <summary>Gets the localization index files.</summary>
    public IReadOnlyList<LocalizationFile> LocalizationFiles { get; init; } = [];

    /// <summary>Gets the default culture, or <c>null</c> if the project has no localization.</summary>
    public string? DefaultCulture { get; init; }

    /// <summary>Gets the supported cultures.</summary>
    public IReadOnlyList<string> SupportedCultures { get; init; } = [];
}

/// <summary>
/// Applies the glob patterns of a project configuration to the project directory.
/// </summary>
public static class ProjectFileResolver
{
    /// <summary>
    /// The extension of a localization index file: <c>en.stellar.loc.index</c>.
    /// </summary>
    public const string LocalizationIndexExtension = ".stellar.loc.index";

    private static readonly string[] IgnoredDirectories = ["bin", "obj", ".git", ".vs", ".idea"];

    /// <summary>
    /// Resolves the files of a project.
    /// </summary>
    /// <param name="project">The project.</param>
    /// <returns>The selected files.</returns>
    /// <exception cref="ToolException">Thrown if the configuration is inconsistent.</exception>
    public static ResolvedProjectFiles Resolve(StellarProject project)
    {
        List<ProjectFile> allFiles = EnumerateFiles(project.Directory);
        ProjectConfigurationObject configuration = project.Configuration;

        AssetsConfigurationObject? assets = configuration.Assets;
        List<ProjectFile> embedded = Select(allFiles, assets?.Embedded, assets?.Exclude);
        HashSet<string> embeddedPaths = new(embedded.Select(file => file.RelativePath), StringComparer.Ordinal);
        List<ProjectFile> external =
        [
            .. Select(allFiles, assets?.Include, assets?.Exclude)
                .Where(file => !embeddedPaths.Contains(file.RelativePath))
        ];

        ResourcesConfigurationObject? resources = configuration.Resources;
        LocalizationsConfigurationObject? localizations = configuration.Localizations;
        string[] cultures = localizations?.Cultures ?? [];

        if (localizations?.DefaultCulture is { } defaultCulture && !cultures.Contains(defaultCulture))
        {
            throw new ToolException(
                $"Default culture '{defaultCulture}' is not in the list of supported cultures: "
                + string.Join(", ", cultures));
        }

        return new ResolvedProjectFiles
        {
            ExternalAssets = external,
            EmbeddedAssets = embedded,
            Resources = Select(allFiles, resources?.Include, resources?.Exclude),
            LocalizationFiles =
            [
                .. Select(allFiles, localizations?.IndexFiles, null)
                    .Select(file => new LocalizationFile(file, CultureOf(file)))
            ],
            DefaultCulture = localizations?.DefaultCulture,
            SupportedCultures = cultures
        };
    }

    private static string CultureOf(ProjectFile file)
    {
        string name = Path.GetFileName(file.RelativePath);

        return name.EndsWith(LocalizationIndexExtension, StringComparison.OrdinalIgnoreCase)
            ? name.Substring(0, name.Length - LocalizationIndexExtension.Length)
            : Path.GetFileNameWithoutExtension(name);
    }

    private static List<ProjectFile> Select(
        IReadOnlyList<ProjectFile> files, string[]? includePatterns, string[]? excludePatterns)
    {
        if (includePatterns is null || includePatterns.Length == 0)
        {
            return [];
        }

        List<Glob> include = CompilePatterns(includePatterns);
        List<Glob> exclude = CompilePatterns(excludePatterns);

        return
        [
            .. files
                .Where(file => include.Any(glob => glob.IsMatch(file.RelativePath))
                               && !exclude.Any(glob => glob.IsMatch(file.RelativePath)))
        ];
    }

    private static List<Glob> CompilePatterns(string[]? patterns)
    {
        return
        [
            .. (patterns ?? [])
            .Where(pattern => !string.IsNullOrWhiteSpace(pattern))
            .Select(pattern => new Glob(pattern.Replace('\\', '/')))
        ];
    }

    private static List<ProjectFile> EnumerateFiles(string root)
    {
        List<ProjectFile> result = [];
        Stack<string> pending = new();
        pending.Push(root);

        int prefixLength = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length + 1;

        while (pending.Count != 0)
        {
            string directory = pending.Pop();

            foreach (string file in Directory.GetFiles(directory))
            {
                result.Add(new ProjectFile(file, file.Substring(prefixLength).Replace('\\', '/')));
            }

            foreach (string subdirectory in Directory.GetDirectories(directory))
            {
                if (!IgnoredDirectories.Contains(Path.GetFileName(subdirectory), StringComparer.OrdinalIgnoreCase))
                {
                    pending.Push(subdirectory);
                }
            }
        }

        result.Sort((left, right) => string.CompareOrdinal(left.RelativePath, right.RelativePath));
        return result;
    }
}
