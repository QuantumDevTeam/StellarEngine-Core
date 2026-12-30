using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Stellar.Tools.Diagnostics;

namespace Stellar.Tools.Environment;

/// <summary>
/// The versions of the components this build of Tools belongs to, baked in at build time from Data/version.props.
/// </summary>
public static class StellarVersions
{
    private static readonly Dictionary<string, string> Metadata =
        typeof(StellarVersions)
            .Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Where(attribute => attribute.Value is not null)
            .GroupBy(attribute => attribute.Key)
            .ToDictionary(group => group.Key, group => group.First().Value!);

    /// <summary>Gets the version of the Stellar Software Kit release.</summary>
    public static string Orchester => Get("StellarOrchesterVersion");

    /// <summary>Gets the version of the Kernel.</summary>
    public static string Kernel => Get("StellarKernelVersion");

    /// <summary>Gets the version of Stellar.Core.</summary>
    public static string Core => Get("StellarCoreVersion");

    /// <summary>Gets the version of Tools.</summary>
    public static string Tools => Get("StellarToolsVersion");

    /// <summary>Gets the version of the SDK.</summary>
    public static string Sdk => Get("StellarSdkVersion");

    /// <summary>Gets the version of the CLI.</summary>
    public static string Cli => Get("StellarCliVersion");

    /// <summary>Gets the default version of the engine modules.</summary>
    public static string Engine => Get("StellarEngineVersion");

    /// <summary>Gets the version of the native C ABI.</summary>
    public static string NativeAbi => Get("StellarNativeAbiVersion");

    /// <summary>
    /// Gets the address the core is published at: the docs site, with the installer at its root.
    /// </summary>
    public static string SiteUri => Get("StellarSiteUri");

    /// <summary>
    /// Gets the address of the site of the whole engine: the orchestra, with every module, built from the mirror.
    /// </summary>
    public static string EngineSiteUri => Get("StellarEngineSiteUri");

    /// <summary>
    /// Gets the address of the JSON schemas, ending with a slash: what the <c>$schema</c> of a descriptor or a
    /// project file points at, the same on every machine.
    /// </summary>
    public static string SchemasUri => Get("StellarSchemasUri");

    /// <summary>
    /// Gets the address of the docs site, ending with a slash: a page of a project is
    /// <c>{DocsUri}{project}/{page}</c>.
    /// </summary>
    public static string DocsUri => Get("StellarDocsUri");

    /// <summary>Gets the project of the core on the docs site.</summary>
    public static string DocsProject => Get("StellarDocsProject");

    /// <summary>Gets the project of the whole engine on the docs site: the guide, the core and every module.</summary>
    public static string EngineDocsProject => Get("StellarEngineDocsProject");

    /// <summary>
    /// Gets the address of a page of a project on the docs site.
    /// </summary>
    /// <param name="project">The project, for example <see cref="EngineDocsProject"/>.</param>
    /// <param name="page">The page: its path in <c>Docs/</c> without <c>.md</c>; empty for the home of the project.</param>
    public static string DocsPage(string project, string page = "")
    {
        return DocsUri + project + (string.IsNullOrEmpty(page) ? string.Empty : "/" + page.TrimStart('/'));
    }

    private static string Get(string key)
    {
        return Metadata.TryGetValue(key, out string? value)
            ? value
            : throw new ToolException($"{key} is missing from the assembly metadata of Stellar.Tools");
    }
}
