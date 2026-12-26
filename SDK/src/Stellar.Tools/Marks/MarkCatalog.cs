using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;

namespace Stellar.Tools.Marks;

/// <summary>
/// How far code with a mark may go.
/// </summary>
public enum MarkLevel
{
    /// <summary>Anywhere: the mark only tells something.</summary>
    Info,

    /// <summary>Into commits, but not into a release.</summary>
    Release,

    /// <summary>Nowhere: not even into a commit.</summary>
    Commit
}

/// <summary>
/// What is about to happen to the code.
/// </summary>
public enum MarkStage
{
    /// <summary>A commit or a push.</summary>
    Commit,

    /// <summary>A release, or a snapshot of the mirror.</summary>
    Release
}

/// <summary>
/// A kind of marks.
/// </summary>
public sealed class MarkKind
{
    /// <summary>
    /// Gets or sets how far code with such a mark may go.
    /// </summary>
    public MarkLevel Level { get; set; }

    /// <summary>
    /// Gets or sets what the mark means.
    /// </summary>
    public string Description { get; set; } = string.Empty;
}

/// <summary>
/// What every <c>marks.json</c> says together: the kinds of marks, the files to search and the repositories of
/// <c>--all</c>.
/// </summary>
/// <remarks>
/// The files add up, the last one wins: <c>Shared/Marks/marks.json</c> of the engine, then of the repository, then
/// <c>config/marks.json</c> of the engine and of the repository, which belong to the machine and are never committed.
/// A mark of a kind nobody knows is stopped at every stage: a typing error, or a kind of another machine.
/// </remarks>
public sealed class MarkCatalog
{
    /// <summary>
    /// The file of the kinds, in <c>Shared/Marks</c> and in <c>config</c>.
    /// </summary>
    public const string FileName = "marks.json";

    private static readonly Regex Name = new("^[A-Z][A-Z0-9_-]*$", RegexOptions.CultureInvariant);

    private readonly Dictionary<string, MarkKind> _kinds = new(StringComparer.Ordinal);

    private readonly List<CommentStyle> _styles = [];

    private readonly List<string> _repositories = [];

    /// <summary>
    /// Gets the kinds, by name.
    /// </summary>
    public IReadOnlyDictionary<string, MarkKind> Kinds => _kinds;

    /// <summary>
    /// Gets the repositories <c>--all</c> takes besides the core: full paths, <c>*</c> at the end is every repository
    /// of the folder.
    /// </summary>
    public IReadOnlyList<string> Repositories => _repositories;

    /// <summary>
    /// Creates the scanner of the files the catalog names.
    /// </summary>
    /// <returns>The scanner.</returns>
    public MarkScanner CreateScanner()
    {
        return new MarkScanner(_styles);
    }

    private static string SharedFile(string root)
    {
        return Path.Combine(root, "Shared", "Marks", FileName);
    }

    private void Add(string root, string path)
    {
        MarkFile file = StellarJson.Read<MarkFile>(path);

        if (file.Mode == MarkFileMode.Replace)
        {
            _kinds.Clear();
            _styles.Clear();
            _repositories.Clear();
        }

        foreach (KeyValuePair<string, MarkKind> pair in file.Marks)
        {
            if (!Name.IsMatch(pair.Key))
            {
                throw new ToolException(
                    $"'{pair.Key}' in {path} is not the name of a mark: capital letters, digits, '-' and '_'");
            }

            _kinds[pair.Key] = pair.Value;
        }

        foreach (CommentStyle style in file.Files)
        {
            // An empty text would be found everywhere
            if (style.Line == "" || style.Open == "" || style.Close == "" || style.Open is null != style.Close is null)
            {
                throw new ToolException($"A comment in {path} needs both 'Open' and 'Close', and no empty text");
            }

            if (style.Extensions.Length == 0 || style.Extensions.Any(extension => !extension.StartsWith(".")))
            {
                throw new ToolException($"'Files' in {path} needs 'Extensions', each with its dot: \".cs\"");
            }

            _styles.Add(style);
        }

        _repositories.AddRange(file.Repositories.Select(repository => Path.Combine(root, repository)));
    }

    /// <summary>
    /// Reads what the files of some roots say together.
    /// </summary>
    /// <param name="roots">The roots, the engine first: <see cref="FindRoots"/>.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="ToolException">Thrown if a root has no shared file, a file is malformed, or none names the
    /// files to search.</exception>
    public static MarkCatalog Load(IReadOnlyList<string> roots)
    {
        var catalog = new MarkCatalog();
        foreach (string root in roots)
        {
            catalog.Add(root, SharedFile(root));
        }

        // Those of the machine last: a repository cannot take the kinds of the machine away
        foreach (string root in roots)
        {
            string own = Path.Combine(root, "config", FileName);
            if (File.Exists(own))
            {
                catalog.Add(root, own);
            }
        }

        return catalog._styles.Count > 0
            ? catalog
            : throw new ToolException($"No {FileName} names the files to search ('Files'): no mark would be found");
    }

    /// <summary>
    /// Gives templates the marks of the engine: <c>{{Mark.WIP}}</c> becomes <c>WIP</c>, so a template writes
    /// <c>#&lt;{{Mark.WIP}}&gt;</c>. That is no mark in the template itself, and a mark in what it creates.
    /// </summary>
    /// <remarks>
    /// Only the kinds of <c>Shared/Marks</c>: what a template creates may go to another machine, which does not know
    /// the kinds of this one.
    /// </remarks>
    /// <param name="root">The root of the installation.</param>
    /// <returns>The values, by placeholder name; none if the installation has no marks.</returns>
    public static IReadOnlyDictionary<string, string> TemplateValues(string root)
    {
        string path = SharedFile(root);
        if (!File.Exists(path))
        {
            return new Dictionary<string, string>();
        }

        var catalog = new MarkCatalog();
        catalog.Add(root, path);
        return catalog._kinds.Keys.ToDictionary(name => "Mark." + name, name => name, StringComparer.Ordinal);
    }

    /// <summary>
    /// Finds the roots whose files count for a directory: every folder above it with a <c>Shared/Marks/marks.json</c>,
    /// and the installation.
    /// </summary>
    /// <param name="directory">The directory.</param>
    /// <param name="installation">The root of the installation, for a repository that does not lie in it.</param>
    /// <returns>The roots, the engine first; none if there are none.</returns>
    public static IReadOnlyList<string> FindRoots(string directory, string? installation = null)
    {
        List<string> roots = [];
        for (var current = new DirectoryInfo(directory); current is not null; current = current.Parent)
        {
            if (File.Exists(SharedFile(current.FullName)))
            {
                roots.Insert(0, current.FullName);
            }
        }

        if (installation is not null
            && File.Exists(SharedFile(installation))
            && !roots.Contains(installation, StringComparer.OrdinalIgnoreCase))
        {
            roots.Insert(0, installation);
        }

        return roots;
    }

    /// <summary>
    /// Whether a mark stops the code.
    /// </summary>
    /// <param name="name">The name of the mark.</param>
    /// <param name="stage">What is about to happen.</param>
    /// <returns><c>true</c> if the code must not go on.</returns>
    public bool Stops(string name, MarkStage stage)
    {
        if (!_kinds.TryGetValue(name, out MarkKind? kind))
        {
            return true;
        }

        return kind.Level == MarkLevel.Commit || (kind.Level == MarkLevel.Release && stage == MarkStage.Release);
    }
}
