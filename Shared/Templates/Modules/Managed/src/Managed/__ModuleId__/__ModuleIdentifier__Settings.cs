using System.Globalization;

using Stellar.Kernel.Configuration;

namespace {{ModuleId}};

/// <summary>
/// What the module reads from the settings of the application: the <c>Runtime</c> section of <c>.stellar.project</c>,
/// or the command line (<c>--stellar:{{ModuleIdentifier}}Example=4</c>). Every setting may be missing.
/// </summary>
/// <remarks>A value that cannot be read is told in <see cref="Problems"/> and left at its default: a typing error in
/// the settings never stops an engine.</remarks>
public sealed class {{ModuleIdentifier}}Settings
{
    // #<{{Mark.WIP}}> an example to replace: the settings of the module
    /// <summary>The setting of <see cref="Example"/>.</summary>
    public const string ExampleName = "{{ModuleIdentifier}}Example";

    private readonly List<string> _problems = [];

    /// <summary>
    /// Gets what could not be read.
    /// </summary>
    public IReadOnlyList<string> Problems => _problems;

    /// <summary>
    /// Gets an example setting, a whole number; 1 by default.
    /// </summary>
    public int Example { get; }

    /// <summary>
    /// Reads the settings.
    /// </summary>
    /// <param name="configuration">The configuration of the application.</param>
    public {{ModuleIdentifier}}Settings(RuntimeConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        Example = Number(configuration, ExampleName, 1);
    }

    private static string? Find(RuntimeConfiguration configuration, string name)
    {
        // The settings of a configuration made by hand may tell case apart
        foreach ((string key, string value) in configuration.Settings)
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
                return string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        return null;
    }

    private int Number(RuntimeConfiguration configuration, string name, int fallback)
    {
        string? text = Find(configuration, name);
        if (text is null) return fallback;

        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)) return value;

        _problems.Add($"{name}: '{text}' is not a whole number");
        return fallback;
    }
}
