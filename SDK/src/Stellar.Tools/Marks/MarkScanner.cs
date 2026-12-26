using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stellar.Tools.Marks;

/// <summary>
/// A mark found in a file.
/// </summary>
/// <param name="File">The file.</param>
/// <param name="Line">The line, from 1.</param>
/// <param name="Name">The name of the mark.</param>
/// <param name="Text">The line it stands in.</param>
public sealed record Mark(string File, int Line, string Name, string Text);

/// <summary>
/// Finds marks in the comments of sources: <c>#&lt;NAME&gt;</c>, capital letters, digits, '-' and '_'.
/// </summary>
/// <remarks>
/// It knows comments, not languages: what looks like the start of a comment inside a string counts as one, so a mark
/// may be found where there is none, but is never missed. Files of other extensions are not searched.
/// </remarks>
public sealed class MarkScanner
{
    private static readonly Regex Pattern = new("#<([A-Z][A-Z0-9_-]*)>", RegexOptions.CultureInvariant);

    private readonly Dictionary<string, CommentStyle> _byExtension = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Creates a scanner.
    /// </summary>
    /// <param name="styles">The files to search. A later one wins if two name the same extension.</param>
    public MarkScanner(IEnumerable<CommentStyle> styles)
    {
        foreach (CommentStyle style in styles)
        foreach (string extension in style.Extensions)
        {
            _byExtension[extension] = style;
        }
    }

    /// <summary>
    /// Whether a file may hold marks.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <returns><c>true</c> if its extension is known.</returns>
    public bool Knows(string file)
    {
        return _byExtension.ContainsKey(Path.GetExtension(file));
    }

    /// <summary>
    /// Finds the marks of a text.
    /// </summary>
    /// <param name="file">The file the text is of: its extension tells the comments.</param>
    /// <param name="text">The text.</param>
    /// <returns>The marks, in order.</returns>
    public IReadOnlyList<Mark> Scan(string file, string text)
    {
        List<Mark> marks = [];
        if (!_byExtension.TryGetValue(Path.GetExtension(file), out CommentStyle? style))
        {
            return marks;
        }

        bool inBlock = false;
        int number = 0;
        foreach (string line in text.Split('\n'))
        {
            number++;
            // The comments of the line, as ranges: a mark counts if it starts in one
            List<(int Start, int End)> ranges = Comments(line, style, ref inBlock);
            foreach (Match match in Pattern.Matches(line))
            {
                if (ranges.Any(range => match.Index >= range.Start && match.Index < range.End))
                {
                    marks.Add(new Mark(file, number, match.Groups[1].Value, line.Trim()));
                }
            }
        }

        return marks;
    }

    private static List<(int Start, int End)> Comments(string line, CommentStyle style, ref bool inBlock)
    {
        if (style.Line is null && style.Open is null)
        {
            return [(0, line.Length)];
        }

        List<(int Start, int End)> ranges = [];
        int position = 0;

        while (position < line.Length)
        {
            if (inBlock)
            {
                int close = line.IndexOf(style.Close!, position, StringComparison.Ordinal);
                ranges.Add((position, close < 0 ? line.Length : close));
                if (close < 0)
                {
                    return ranges;
                }

                inBlock = false;
                position = close + style.Close!.Length;
                continue;
            }

            int open = style.Open is null ? -1 : line.IndexOf(style.Open, position, StringComparison.Ordinal);
            int single = style.Line is null ? -1 : line.IndexOf(style.Line, position, StringComparison.Ordinal);

            if (single >= 0 && (open < 0 || single < open))
            {
                ranges.Add((single, line.Length));
                return ranges;
            }

            if (open < 0)
            {
                return ranges;
            }

            inBlock = true;
            position = open + style.Open!.Length;
        }

        return ranges;
    }
}
