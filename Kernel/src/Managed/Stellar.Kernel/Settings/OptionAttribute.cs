using System;

namespace Stellar.Kernel.Settings;

/// <summary>
/// Makes a property of an <see cref="OptionSet"/> an option: a reader of options (<c>Stellar.Core.Settings.OptionReader</c>)
/// fills it from a source of settings.
/// </summary>
/// <remarks>
/// <para>The property says the rest: its type is the type of the option, its name is the name, its initial value is
/// the fallback. The fallback stays when the option is missing or cannot be read (then <see cref="OptionSet.Problems"/>
/// tells why), so it may be computed, as the number of cores.</para>
/// <para>A get-only auto-property is enough: <c>{ get; } = fallback</c>.</para>
/// </remarks>
/// <example>
/// <code>
/// public sealed class JobSystemSettings : OptionSet
/// {
///     [Option(OptionKind.Positive)] public uint Threads { get; } = 4;
/// }
///
/// var settings = OptionReader.Read&lt;JobSystemSettings&gt;(RuntimeConfiguration);
/// </code>
/// </example>
/// <param name="kind">What the option holds; taken from the type of the property by default.</param>
[AttributeUsage(AttributeTargets.Property, Inherited = true)]
public sealed class OptionAttribute(OptionKind kind = OptionKind.Auto)
    : Attribute
{
    /// <summary>
    /// Gets what the option holds.
    /// </summary>
    public OptionKind Kind { get; } = kind;

    /// <summary>
    /// Gets or sets the name of the option in the source; the name of the property when <c>null</c>. Names do not tell
    /// case apart.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets or sets what the option does, for whoever sets it.
    /// </summary>
    public string? Description { get; init; }
}
