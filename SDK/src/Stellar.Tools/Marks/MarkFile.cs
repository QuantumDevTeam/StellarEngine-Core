// ReSharper disable CollectionNeverUpdated.Global

using System.Collections.Generic;

namespace Stellar.Tools.Marks;

/// <summary>
/// The content of a <c>marks.json</c>.
/// </summary>
public sealed class MarkFile
{
    /// <summary>
    /// Gets or sets what the file does with those read before it.
    /// </summary>
    public MarkFileMode Mode { get; set; }

    /// <summary>
    /// Gets or sets the repositories <c>--all</c> takes besides the core, relative to the root the file belongs to.
    /// <c>modules/*</c> is every repository right in the folder.
    /// </summary>
    public List<string> Repositories { get; set; } = [];

    /// <summary>
    /// Gets or sets the kinds of marks, by name.
    /// </summary>
    public Dictionary<string, MarkKind> Marks { get; set; } = new();

    /// <summary>
    /// Gets or sets the files that may hold marks.
    /// </summary>
    public List<CommentStyle> Files { get; set; } = [];
}
