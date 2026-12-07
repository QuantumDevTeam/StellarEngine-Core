namespace Stellar.Kernel.Settings;

/// <summary>
/// What an option holds, and so how its text is read and checked.
/// </summary>
public enum OptionKind
{
    /// <summary>Taken from the type of the property: <c>bool</c>, a whole number, a number, a string, an enum or an
    /// <see cref="OptionSet"/> of its own.</summary>
    Auto = 0,

    /// <summary><c>true</c> or <c>false</c>.</summary>
    Boolean,

    /// <summary>A whole number that fits the type of the property.</summary>
    Integer,

    /// <summary>A number above zero: whole for a whole type, with decimals for <c>float</c>, <c>double</c> or
    /// <c>decimal</c>.</summary>
    Positive,

    /// <summary>A finite number, with a dot for the decimals.</summary>
    Number,

    /// <summary>Any text; an empty one counts as missing.</summary>
    Text,

    /// <summary>One of the names of an enum, in any case.</summary>
    Choice,

    /// <summary>Options of their own: the property is an <see cref="OptionSet"/>, read from the section of the source
    /// with its name (a JSON object, or keys <c>Name:Inner</c>).</summary>
    Section
}
