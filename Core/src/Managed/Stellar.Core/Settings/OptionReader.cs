using Stellar.Kernel.Configuration;
using Stellar.Kernel.Settings;

namespace Stellar.Core.Settings;

/// <summary>
/// Reads an <see cref="OptionSet"/> from a source of settings, and tells what a set declares.
/// </summary>
/// <remarks>
/// <para>An option missing or bad keeps its fallback (the initial value of the property); a bad one is told in
/// <see cref="OptionSet.Problems"/>. Reading never throws for a value.</para>
/// <para>A property that cannot be an option (nothing to set it with, a kind that does not fit its type) is a fault of
/// the code: <see cref="InvalidOperationException"/> at the first read.</para>
/// </remarks>
/// <example>
/// <code>
/// var settings = OptionReader.Read&lt;JobSystemSettings&gt;(RuntimeConfiguration);
/// foreach (string problem in settings.Problems) logger.Warning(problem);
/// </code>
/// </example>
public static class OptionReader
{
    /// <summary>
    /// Reads a set from a source of settings.
    /// </summary>
    /// <typeparam name="T">The set.</typeparam>
    /// <param name="source">Where the values are (<see cref="SettingsSource"/>).</param>
    /// <returns>The set, with the fallbacks where a value is missing or bad.</returns>
    /// <exception cref="InvalidOperationException">A property of <typeparamref name="T"/> cannot be an option.</exception>
    public static T Read<T>(ISettingsSource source)
        where T : OptionSet, new()
    {
        ArgumentNullException.ThrowIfNull(source);

        var set = new T();
        IOptionTarget target = set;
        OptionFiller.Fill(set, source, target, string.Empty);
        target.OnFilled();
        return set;
    }

    /// <summary>
    /// Reads a set from the settings of a runtime configuration: for a module, its own.
    /// </summary>
    /// <inheritdoc cref="Read{T}(ISettingsSource)"/>
    public static T Read<T>(RuntimeConfiguration configuration)
        where T : OptionSet, new()
    {
        return Read<T>(SettingsSource.From(configuration));
    }

    /// <summary>
    /// Reads a set from values by name.
    /// </summary>
    /// <inheritdoc cref="Read{T}(ISettingsSource)"/>
    public static T Read<T>(IReadOnlyDictionary<string, string> values)
        where T : OptionSet, new()
    {
        return Read<T>(SettingsSource.From(values));
    }

    /// <summary>
    /// Tells what a set declares: its options, their kinds, fallbacks and descriptions.
    /// </summary>
    /// <typeparam name="T">The set.</typeparam>
    public static IReadOnlyList<OptionInfo> Describe<T>()
        where T : OptionSet, new()
    {
        return OptionFiller.Describe(new T());
    }
}
