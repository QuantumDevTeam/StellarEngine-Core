namespace Stellar.Tools.Marks;

/// <summary>
/// How files of some extensions write comments: an entry of <c>Files</c> in <c>marks.json</c>.
/// </summary>
/// <remarks>Without <see cref="Line"/> and <see cref="Open"/> the whole text is searched, not only its comments.</remarks>
public sealed class CommentStyle
{
    /// <summary>
    /// Gets or sets what starts a comment that lasts to the end of the line, such as <c>//</c>.
    /// </summary>
    public string? Line { get; set; }

    /// <summary>
    /// Gets or sets what opens a comment of several lines, such as <c>/*</c>.
    /// </summary>
    public string? Open { get; set; }

    /// <summary>
    /// Gets or sets what closes the comment <see cref="Open"/> opened.
    /// </summary>
    public string? Close { get; set; }

    /// <summary>
    /// Gets or sets the extensions of the files, with the dot.
    /// </summary>
    public string[] Extensions { get; set; } = [];
}
