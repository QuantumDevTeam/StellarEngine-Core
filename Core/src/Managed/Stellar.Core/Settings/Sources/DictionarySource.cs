using Stellar.Kernel.Settings;

namespace Stellar.Core.Settings.Sources;

/// <summary>
/// Values by name from a dictionary: the settings of a runtime configuration, the command line.
/// </summary>
/// <remarks>
/// A section <c>Name</c> is the JSON object kept under <c>Name</c>, with the keys <c>Name:Inner</c> over it: a project
/// file nests, the command line spells out (<c>--stellar:Pool:Size=4</c>).
/// </remarks>
public sealed class DictionarySource
    : ISettingsSource
{
    private readonly Dictionary<string, string> _values;

    /// <summary>
    /// Creates the source; the dictionary is copied.
    /// </summary>
    public DictionarySource(IReadOnlyDictionary<string, string> values)
    {
        if (values is null)
        {
            throw new ArgumentNullException(nameof(values));
        }

        // Names do not tell case apart, whatever made the dictionary
        _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> pair in values)
        {
            _values[pair.Key] = pair.Value;
        }
    }

    /// <inheritdoc />
    public bool TryGetValue(string name, out string text)
    {
        return _values.TryGetValue(name, out text!);
    }

    /// <inheritdoc />
    public ISettingsSource? GetSection(string name)
    {
        ISettingsSource? nested = _values.TryGetValue(name, out string? json) ? JsonSource.TryParse(json) : null;

        string prefix = name + ":";
        Dictionary<string, string>? spelled = null;
        foreach (KeyValuePair<string, string> pair in _values)
        {
            if (!pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            spelled ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            spelled[pair.Key.Substring(prefix.Length)] = pair.Value;
        }

        if (spelled is null)
        {
            return nested;
        }

        var keys = new DictionarySource(spelled);
        return nested is null ? keys : new LayeredSource([nested, keys]);
    }
}
