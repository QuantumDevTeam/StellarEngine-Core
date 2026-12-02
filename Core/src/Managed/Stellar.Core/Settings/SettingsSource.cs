using System;
using System.Collections.Generic;
using System.Text.Json;

using Stellar.Kernel.Configuration;
using Stellar.Core.Settings.Sources;
using Stellar.Kernel.Settings;

namespace Stellar.Core.Settings;

/// <summary>
/// Makes the sources of settings: from a runtime configuration, a dictionary, JSON, and layers of them.
/// </summary>
public static class SettingsSource
{
    /// <summary>
    /// The settings of a runtime configuration (its <see cref="RuntimeConfiguration.Settings"/>).
    /// </summary>
    public static ISettingsSource From(RuntimeConfiguration configuration)
    {
        if (configuration is null) throw new ArgumentNullException(nameof(configuration));
        return new DictionarySource(configuration.Settings);
    }

    /// <summary>
    /// Values by name; a section is a JSON object under its name, or keys <c>Name:Inner</c>.
    /// </summary>
    public static ISettingsSource From(IReadOnlyDictionary<string, string> values)
    {
        return new DictionarySource(values);
    }

    /// <summary>
    /// A JSON object.
    /// </summary>
    /// <exception cref="ArgumentException">The value is not an object.</exception>
    public static ISettingsSource From(JsonElement value)
    {
        return new JsonSource(value);
    }

    /// <summary>
    /// A JSON object as text: the content of a file of settings.
    /// </summary>
    /// <exception cref="ArgumentException">The text is not a JSON object.</exception>
    public static ISettingsSource FromJson(string json)
    {
        return JsonSource.TryParse(json) ?? throw new ArgumentException("The text is not a JSON object", nameof(json));
    }

    /// <summary>
    /// Sources over each other: a value comes from the last one that has it.
    /// </summary>
    /// <param name="layers">The layers, the first one at the bottom.</param>
    public static ISettingsSource Layered(params ISettingsSource[] layers)
    {
        return new LayeredSource(layers);
    }
}
