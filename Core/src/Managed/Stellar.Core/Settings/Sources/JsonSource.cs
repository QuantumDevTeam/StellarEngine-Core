using System.Text.Json;

using Stellar.Kernel.Settings;

namespace Stellar.Core.Settings.Sources;

/// <summary>
/// Values by name from a JSON object: a file of settings, a section of a project file.
/// </summary>
/// <remarks>Names do not tell case apart; a <c>null</c> member counts as missing.</remarks>
public sealed class JsonSource
    : ISettingsSource
{
    private readonly JsonElement _object;

    /// <summary>
    /// Creates the source.
    /// </summary>
    /// <param name="value">A JSON object; it is cloned, so its document may be disposed.</param>
    /// <exception cref="ArgumentException">The value is not an object.</exception>
    public JsonSource(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException($"Settings are read from a JSON object, not from {value.ValueKind}",
                nameof(value));
        }

        _object = value.Clone();
    }

    /// <summary>
    /// Reads a JSON object from text.
    /// </summary>
    /// <returns>The source; <c>null</c> when the text is not a JSON object.</returns>
    public static JsonSource? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object ? new JsonSource(document.RootElement) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public bool TryGetValue(string name, out string text)
    {
        if (!TryFind(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
        {
            text = string.Empty;
            return false;
        }

        text = value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
        return true;
    }

    /// <inheritdoc />
    public ISettingsSource? GetSection(string name)
    {
        return TryFind(name, out JsonElement value) && value.ValueKind == JsonValueKind.Object
            ? new JsonSource(value)
            : null;
    }

    private bool TryFind(string name, out JsonElement value)
    {
        foreach (JsonProperty member in _object.EnumerateObject())
        {
            if (!string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            value = member.Value;
            return true;
        }

        value = default;
        return false;
    }
}
