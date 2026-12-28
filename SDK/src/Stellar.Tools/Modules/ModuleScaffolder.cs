using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

using Stellar.Kernel.Modules;
using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;
using Stellar.Tools.Marks;
using Stellar.Tools.Templates;

namespace Stellar.Tools.Modules;

/// <summary>
/// What a new module is made of.
/// </summary>
/// <param name="Id">The identifier, e.g. <c>Stellar.Logging</c>.</param>
/// <param name="Level">The architectural level.</param>
/// <param name="Description">What it is for, in one sentence.</param>
/// <param name="Template">The template: a folder of <c>Shared/Templates/Modules</c>.</param>
/// <param name="Directory">Where to create it. <c>modules/&lt;Id&gt;</c> of the installation when omitted.</param>
/// <param name="Library">A library of a game (<c>stellar project new Library::...</c>): a module of its solution, whose
/// identifier may be one name (<c>MyLib</c>).</param>
public sealed record ModuleRequest(
    string Id,
    ModuleLevel Level,
    string? Description,
    string Template,
    string? Directory = null,
    bool Library = false);

/// <summary>
/// Creates modules from <c>Shared/Templates/Modules</c>, and registers them with the installation.
/// </summary>
public sealed class ModuleScaffolder
{
    private static readonly Regex IdPattern = new("^[A-Z][A-Za-z0-9]*(\\.[A-Z][A-Za-z0-9]*)+$", RegexOptions.Compiled);

    private static readonly Regex LibraryIdPattern =
        new("^[A-Z][A-Za-z0-9]*(\\.[A-Z][A-Za-z0-9]*)*$", RegexOptions.Compiled);

    private readonly StellarInstallation _installation;
    private readonly TemplateRenderer _renderer;
    private readonly IToolLogger _logger;

    /// <summary>
    /// Creates a scaffolder.
    /// </summary>
    public ModuleScaffolder(StellarInstallation installation, IToolLogger logger)
    {
        _installation = installation;
        _renderer = new TemplateRenderer(logger);
        _logger = logger;
    }

    /// <summary>Gets the folder of module templates.</summary>
    public string TemplatesDirectory => Path.Combine(_installation.Templates, "Modules");

    /// <summary>
    /// Lists the available templates.
    /// </summary>
    public IReadOnlyList<string> ListTemplates()
    {
        return TemplateRenderer.List(TemplatesDirectory);
    }

    /// <summary>
    /// Gets what a template is for.
    /// </summary>
    public string? DescribeTemplate(string template)
    {
        return TemplateRenderer.ReadManifest(Path.Combine(TemplatesDirectory, template)).Description;
    }

    /// <summary>
    /// Creates a module, or adds a template to one that exists. A module outside the searched folders is added to
    /// the manifest, so the installation finds it either way.
    /// </summary>
    /// <remarks>
    /// A folder that already holds the descriptor of the module is that module: the template only adds the files it
    /// is missing, and keeps every file there as it is. This is how a module made with one template takes another,
    /// e.g. Native.PInvoke, then Native.Cli for the second wrapper. Projects that exist keep their GUIDs, so the new
    /// ones reference them.
    /// </remarks>
    /// <param name="request">What to create.</param>
    /// <returns>The module folder.</returns>
    /// <exception cref="ToolException">Thrown if the identifier is invalid, the template unknown or the folder taken by something else.</exception>
    public string Create(ModuleRequest request)
    {
        if (!(request.Library ? LibraryIdPattern : IdPattern).IsMatch(request.Id))
        {
            throw new ToolException(
                $"'{request.Id}' is not a valid module identifier: use dotted PascalCase, e.g. Stellar.Logging");
        }

        if (Array.IndexOf(ModuleResolver.CoreModules, request.Id) >= 0)
        {
            throw new ToolException($"{request.Id} is part of the core");
        }

        string template = Path.Combine(TemplatesDirectory, request.Template);
        if (!Directory.Exists(template))
        {
            throw new ToolException(
                $"Unknown module template '{request.Template}'. Available: {string.Join(", ", ListTemplates())}");
        }

        string directory = Path.GetFullPath(request.Directory ?? Path.Combine(_installation.Modules, request.Id));

        bool exists = File.Exists(Path.Combine(directory, ModuleConventions.DescriptorFileName(request.Id)));
        IReadOnlyList<string> written = _renderer.Render(template, directory,
            Values(request, exists ? directory : null),
            exists ? TemplateConflict.KeepExisting : TemplateConflict.RequireEmpty,
            !request.Library);

        if (!request.Library)
        {
            ModuleFeed.EnsureReachable(_installation, directory, _logger);
        }

        if (!exists)
        {
            _logger.Info($"Module {request.Id} ({request.Level}) created in {directory}");
        }
        else if (written.Count == 0)
        {
            _logger.Info($"Module {request.Id} already has every file of {request.Template}: nothing added");
        }
        else
        {
            _logger.Info($"Module {request.Id}: {written.Count} files of {request.Template} added, the others kept");
            foreach (string file in written)
            {
                _logger.Info($"  + {file.Substring(directory.Length).TrimStart(Path.DirectorySeparatorChar)}");
            }
        }

        return directory;
    }

    /// <summary>
    /// Gets the placeholder values of a module.
    /// </summary>
    /// <param name="request">The module.</param>
    /// <param name="existing">The folder of the module when it exists: its projects keep their GUIDs.</param>
    public Dictionary<string, string> Values(ModuleRequest request, string? existing = null)
    {
        string shortName = request.Id.StartsWith("Stellar.", StringComparison.Ordinal)
            ? request.Id.Substring("Stellar.".Length)
            : request.Id;
        string description = request.Description ?? $"The {shortName} module of StellarEngine";
        string nativeId = "Stellar.Native." + shortName;

        Dictionary<string, string> values = new()
        {
            ["ModuleId"] = request.Id,
            ["ModuleName"] = shortName,
            ["ModuleIdentifier"] = shortName.Replace(".", string.Empty),
            ["ModuleNativeId"] = nativeId,
            // C++ names of the native part: STELLAR_<MACRO>_API, the exports stellar_<symbol>_*
            ["ModuleMacro"] = shortName.Replace(".", string.Empty).ToUpperInvariant(),
            ["ModuleSymbol"] = shortName.Replace(".", string.Empty).ToLowerInvariant(),
            ["ModuleLevel"] = request.Level.ToString(),
            ["ModuleVersion"] = StellarVersions.Engine,
            // The description lands in JSON: it is escaped for it
            ["ModuleDescription"] = description.Replace("\\", "\\\\").Replace("\"", "\\\""),
            ["ModuleNamespace"] = request.Id.Replace(".", "::"),
            ["ModuleNativeGuid"] =
                ProjectGuid(existing, Path.Combine("src", "Native", nativeId, nativeId + ".vcxproj")),
            ["ModuleWrapperPInvokeGuid"] = ProjectGuid(existing,
                Path.Combine("src", "NativeInterop", nativeId + ".Wrapper.PInvoke",
                    nativeId + ".Wrapper.PInvoke.vcxproj")),
            ["ModuleWrapperCliGuid"] = ProjectGuid(existing,
                Path.Combine("src", "NativeInterop", nativeId + ".Wrapper.Cli", nativeId + ".Wrapper.Cli.vcxproj")),
            ["ModuleTestsNativeGuid"] = Guid.NewGuid().ToString("B").ToUpperInvariant(),
            ["SdkVersion"] = StellarVersions.Sdk,
            // Every component has a site of its own next to the one of the core: same host, its id as the path
            ["CoreSiteUri"] = StellarVersions.SiteUri,
            ["EngineSiteUri"] = StellarVersions.EngineSiteUri,
            ["ModuleSiteUri"] = new Uri(new Uri(StellarVersions.SiteUri), "/" + request.Id + "/").AbsoluteUri,
            // The project of the module on the docs site (prometheus.json): a guess the author changes when the card
            // of the module on the site is named otherwise
            ["ModuleDocsProject"] = "stellar-" + shortName.ToLowerInvariant().Replace(".", "-"),
            ["EngineDocsProject"] = StellarVersions.EngineDocsProject,
            ["OrchesterVersion"] = StellarVersions.Orchester,
            ["StellarRoot"] = _installation.Root,
            ["StellarSchemasUri"] = StellarVersions.SchemasUri
        };

        // #<{{Mark.WIP}}> in a template: no mark there, a mark in the module
        foreach (KeyValuePair<string, string> mark in MarkCatalog.TemplateValues(_installation.Root))
        {
            if (!values.ContainsKey(mark.Key))
            {
                values[mark.Key] = mark.Value;
            }
        }

        return values;
    }

    private static readonly Regex ProjectGuidPattern =
        new(@"<ProjectGuid>\s*(\{[0-9A-Fa-f-]+\})\s*</ProjectGuid>", RegexOptions.Compiled);

    /// <summary>
    /// Gets the GUID of a project of a module that exists, or a new one.
    /// </summary>
    private static string ProjectGuid(string? module, string project)
    {
        string? path = module is null ? null : Path.Combine(module, project);
        if (path is not null
            && File.Exists(path)
            && ProjectGuidPattern.Match(File.ReadAllText(path)) is { Success: true } match)
        {
            return match.Groups[1].Value.ToUpperInvariant();
        }

        return Guid.NewGuid().ToString("B").ToUpperInvariant();
    }
}
