using Stellar.Kernel.Configuration;
using Stellar.Runtime.Modules;

namespace Stellar.Runtime.Configuration;

/// <summary>
/// Makes the runtime configuration an entry point gets: the one of the application for the application itself, and
/// for a module its own one, baked into its assembly from its <c>.stellar.project</c>.
/// </summary>
/// <remarks>
/// <para>The settings of a module live with the module: the game does not hold them. What the game is (its name, its
/// company, its versions, its components) is the application's in every configuration, since a module works for the
/// game it is loaded in.</para>
/// <para>Keys <c>&lt;module id&gt;:Name</c> of the application settings, and so the command line
/// (<c>--stellar:Stellar.JobSystem:Threads=4</c>), change the setting <c>Name</c> of that module: they win over its
/// own.</para>
/// </remarks>
public static class ModuleConfiguration
{
    /// <summary>
    /// Makes the runtime configuration of a module.
    /// </summary>
    /// <param name="application">The configuration of the application, with the command line applied.</param>
    /// <param name="module">The module.</param>
    /// <param name="locator">Reads the configuration the assembly of the module carries.</param>
    /// <exception cref="RuntimeConfigurationException">The module carries a configuration that cannot be read.</exception>
    public static RuntimeConfiguration For(
        RuntimeConfiguration application, LoadedModule module,
        RuntimeConfigurationLocator locator)
    {
        if (module.IsApplication)
        {
            return application;
        }

        string location = module.Assembly.Location;
        RuntimeConfiguration? own = string.IsNullOrEmpty(location) ? null : locator.TryRead(location);

        Dictionary<string, string> settings = new(StringComparer.OrdinalIgnoreCase);
        if (own is not null)
        {
            foreach ((string key, string value) in own.Settings)
            {
                settings[key] = value;
            }
        }

        string prefix = module.Id + ":";
        foreach ((string key, string value) in application.Settings)
        {
            if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                settings[key[prefix.Length..]] = value;
            }
        }

        return new RuntimeConfiguration
        {
            SchemaVersion = application.SchemaVersion,
            ProjectName = application.ProjectName,
            CompanyName = application.CompanyName,
            Version = application.Version,
            StellarOrchesterVersion = application.StellarOrchesterVersion,
            StellarEngineVersion = application.StellarEngineVersion,
            EntryPoint = application.EntryPoint,
            BuildDate = application.BuildDate,
            Settings = settings,
            Components = application.Components
        };
    }
}
