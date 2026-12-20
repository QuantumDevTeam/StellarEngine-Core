using System.Collections.Generic;
using System.Linq;

using Stellar.Kernel.Settings;

namespace Stellar.Core.Settings.Sources;

/// <summary>
/// Sources laid over each other: a value comes from the last layer that has it.
/// </summary>
/// <remarks>A section is layered the same way, from the layers that have it.</remarks>
/// <param name="layers">The layers, the first one at the bottom.</param>
public sealed class LayeredSource(IReadOnlyList<ISettingsSource> layers)
    : ISettingsSource
{
    private readonly ISettingsSource[] _layers = [.. layers];

    /// <inheritdoc />
    public bool TryGetValue(string name, out string text)
    {
        for (int index = _layers.Length - 1; index >= 0; index--)
            if (_layers[index].TryGetValue(name, out text))
                return true;

        text = string.Empty;
        return false;
    }

    /// <inheritdoc />
    public ISettingsSource? GetSection(string name)
    {
        // OfType leaves the layers without the section out: it skips null
        ISettingsSource[] sections =
        [
            .. _layers
                .Select(layer => layer.GetSection(name))
                .OfType<ISettingsSource>()
        ];

        return sections.Length switch
        {
            0 => null,
            1 => sections[0],
            _ => new LayeredSource(sections)
        };
    }
}
