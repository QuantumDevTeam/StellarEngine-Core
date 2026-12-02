namespace Stellar.Kernel.Settings;

/// <summary>
/// Values by name, and sections of values: what an <see cref="OptionSet"/> is read from.
/// </summary>
/// <remarks>
/// <para>Names do not tell case apart. A value is text: a number, a word, or the JSON of something bigger.</para>
/// <para>The sources of the engine are made by <c>Stellar.Core.Settings.SettingsSource</c>: from a dictionary, from
/// JSON, and layers of them.</para>
/// </remarks>
public interface ISettingsSource
{
    /// <summary>
    /// Finds the text of a value.
    /// </summary>
    /// <param name="name">Its name.</param>
    /// <param name="text">The text; for something that is not a string, its JSON.</param>
    /// <returns>Whether there is a value with this name.</returns>
    bool TryGetValue(string name, out string text);

    /// <summary>
    /// Gets the values of a section.
    /// </summary>
    /// <param name="name">The name of the section.</param>
    /// <returns>Its values; <c>null</c> when the source has no such section.</returns>
    ISettingsSource? GetSection(string name);
}
