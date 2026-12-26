namespace Stellar.Tools.Marks;

/// <summary>
/// What a <c>marks.json</c> does with the files read before it.
/// </summary>
public enum MarkFileMode
{
    /// <summary>Adds to them; what both name is taken from this file.</summary>
    Add,

    /// <summary>Drops everything they said.</summary>
    Replace
}
