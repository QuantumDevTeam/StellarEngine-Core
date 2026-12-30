using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;

namespace Stellar.Tools.Templates;

/// <summary>
/// What to do with a file a template would write over.
/// </summary>
public enum TemplateConflict
{
    /// <summary>The target folder must be empty or missing.</summary>
    RequireEmpty,

    /// <summary>Existing files are kept as they are: the template only adds what is missing.</summary>
    KeepExisting,

    /// <summary>Existing files are replaced: a template layered over its base.</summary>
    Overwrite
}

/// <summary>
/// The optional <c>.template.json</c> of a template folder.
/// </summary>
public sealed class TemplateManifest
{
    /// <summary>
    /// The file name. The file itself is never copied.
    /// </summary>
    public const string FileName = ".template.json";

    /// <summary>Gets or sets what the template is for, as the listing shows it.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets the template, of the same folder, rendered first: this one only adds and replaces files.
    /// </summary>
    public string? Base { get; set; }

    /// <summary>
    /// Gets or sets, for a project template, the module template it is made of by default: the project is then a
    /// module of its solution, rendered from <c>Shared/Templates/Modules</c>, and <c>&lt;template&gt;::&lt;module template&gt;</c>
    /// picks another one (<c>Library::Native.Cli</c>). <c>null</c> for a template that takes none.
    /// </summary>
    public string? ModuleTemplate { get; set; }

    /// <summary>
    /// Gets or sets other names of this template, each with what it stands for: <c>"CliLibrary": "Library::Native.Cli"</c>.
    /// </summary>
    public Dictionary<string, string>? Aliases { get; set; }

    /// <summary>
    /// Gets or sets, for a module template, the files and folders (paths in the template) only a module of the engine
    /// needs: its own repository, documentation site and license. A library of a game is rendered without them.
    /// </summary>
    public string[]? EngineOnly { get; set; }
}

/// <summary>
/// Copies a template folder: <c>{{Name}}</c> placeholders are replaced in the content, <c>__Name__</c> ones in the
/// paths. Every template of <c>Shared/Templates</c> goes through here: projects, modules and the installation.
/// </summary>
public sealed class TemplateRenderer
{
    private readonly IToolLogger _logger;

    /// <summary>
    /// Creates a renderer.
    /// </summary>
    /// <param name="logger">The output.</param>
    public TemplateRenderer(IToolLogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Lists the templates of a folder: one subfolder each.
    /// </summary>
    public static IReadOnlyList<string> List(string directory)
    {
        return Directory.Exists(directory)
            ? Directory
                .GetDirectories(directory)
                .Select(Path.GetFileName)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList()!
            : Array.Empty<string>();
    }

    /// <summary>
    /// Renders a template.
    /// </summary>
    /// <param name="templateDirectory">The template.</param>
    /// <param name="outputDirectory">Where to write.</param>
    /// <param name="values">The placeholder values.</param>
    /// <param name="conflict">What to do with existing files.</param>
    /// <param name="engineFiles">Whether to write what <see cref="TemplateManifest.EngineOnly"/> lists: not for a
    /// library of a game.</param>
    /// <returns>The files written.</returns>
    /// <exception cref="ToolException">Thrown if the template is missing, or the target is not empty when it must be.</exception>
    public IReadOnlyList<string> Render(
        string templateDirectory,
        string outputDirectory,
        IReadOnlyDictionary<string, string> values,
        TemplateConflict conflict = TemplateConflict.RequireEmpty,
        bool engineFiles = true)
    {
        if (!Directory.Exists(templateDirectory))
        {
            throw new ToolException($"Template not found: {templateDirectory}");
        }

        TemplateManifest manifest = ReadManifest(templateDirectory);
        if (manifest.Base is { Length: > 0 } baseName)
        {
            List<string> written =
            [
                .. Render(
                    BaseDirectory(templateDirectory, baseName), outputDirectory, values, conflict, engineFiles),

                .. RenderFiles(templateDirectory, outputDirectory, values,
                    conflict == TemplateConflict.KeepExisting
                        ? TemplateConflict.KeepExisting
                        : TemplateConflict.Overwrite,
                    engineFiles ? null : manifest.EngineOnly)
            ];

            return [.. written.Distinct()];
        }

        return RenderFiles(templateDirectory, outputDirectory, values, conflict,
            engineFiles ? null : manifest.EngineOnly);
    }

    /// <summary>
    /// Tells what a template would write, without writing anything: the files of its base first, then its own,
    /// a later file replacing an earlier one with the same path.
    /// </summary>
    /// <param name="templateDirectory">The template.</param>
    /// <param name="outputDirectory">Where it would write.</param>
    /// <param name="values">The placeholder values.</param>
    /// <returns>The target paths and their content.</returns>
    /// <exception cref="ToolException">Thrown if the template is missing.</exception>
    public static IReadOnlyDictionary<string, string> Preview(
        string templateDirectory,
        string outputDirectory,
        IReadOnlyDictionary<string, string> values)
    {
        if (!Directory.Exists(templateDirectory))
        {
            throw new ToolException($"Template not found: {templateDirectory}");
        }

        Dictionary<string, string> files = new(StringComparer.Ordinal);
        TemplateManifest manifest = ReadManifest(templateDirectory);
        if (manifest.Base is { Length: > 0 } baseName)
        {
            foreach (KeyValuePair<string, string> pair in Preview(BaseDirectory(templateDirectory, baseName),
                         outputDirectory, values))
            {
                files[pair.Key] = pair.Value;
            }
        }

        foreach ((string target, string content) in Plan(templateDirectory, outputDirectory, values))
        {
            files[target] = content;
        }

        return files;
    }

    /// <summary>
    /// Reads the <c>.template.json</c> of a template, or an empty one.
    /// </summary>
    public static TemplateManifest ReadManifest(string templateDirectory)
    {
        string path = Path.Combine(templateDirectory, TemplateManifest.FileName);
        return File.Exists(path) ? StellarJson.Read<TemplateManifest>(path) : new TemplateManifest();
    }

    private IReadOnlyList<string> RenderFiles(
        string templateDirectory,
        string outputDirectory,
        IReadOnlyDictionary<string, string> values,
        TemplateConflict conflict,
        string[]? skipped)
    {
        if (conflict == TemplateConflict.RequireEmpty
            && Directory.Exists(outputDirectory)
            && Directory.EnumerateFileSystemEntries(outputDirectory).Any())
        {
            throw new ToolException($"{outputDirectory} already exists and is not empty");
        }

        List<string> written = [];

        foreach ((string target, string content) in Plan(templateDirectory, outputDirectory, values, skipped))
        {
            if (conflict == TemplateConflict.KeepExisting && File.Exists(target))
            {
                _logger.Verbose($"Kept {target}");
                continue;
            }

            FileWriter.WriteAllText(target, content);
            _logger.Verbose($"Created {target}");
            written.Add(target);
        }

        return written;
    }

    private static IEnumerable<(string Target, string Content)> Plan(
        string templateDirectory,
        string outputDirectory,
        IReadOnlyDictionary<string, string> values,
        string[]? skipped = null)
    {
        string prefix = Path.GetFullPath(templateDirectory).TrimEnd(Path.DirectorySeparatorChar)
                        + Path.DirectorySeparatorChar;

        foreach (string source in Directory
                     .GetFiles(templateDirectory, "*", SearchOption.AllDirectories)
                     .OrderBy(path => path, StringComparer.Ordinal))
        {
            string relative = Path.GetFullPath(source).Substring(prefix.Length);
            if (string.Equals(relative, TemplateManifest.FileName, StringComparison.Ordinal))
            {
                continue;
            }

            if (skipped is not null
                && skipped.Any(entry =>
                    string.Equals(relative.Replace('\\', '/'), entry, StringComparison.Ordinal)
                    || relative.Replace('\\', '/').StartsWith(entry.TrimEnd('/') + "/", StringComparison.Ordinal)))
            {
                continue;
            }

            yield return (Path.Combine(outputDirectory, Substitute(relative, values, "__", "__")),
                Substitute(File.ReadAllText(source), values, "{{", "}}"));
        }
    }

    private static string BaseDirectory(string templateDirectory, string baseName)
    {
        return Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(templateDirectory).TrimEnd(Path.DirectorySeparatorChar))!,
            baseName);
    }

    private static string Substitute(
        string text, IReadOnlyDictionary<string, string> values, string opening,
        string closing)
    {
        return values.Aggregate(text, (current, pair) => current.Replace(opening + pair.Key + closing, pair.Value));
    }
}
