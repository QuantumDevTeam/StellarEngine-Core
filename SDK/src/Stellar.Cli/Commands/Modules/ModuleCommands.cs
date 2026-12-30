using System.ComponentModel;
using System.Globalization;

using Spectre.Console;
using Spectre.Console.Cli;

using Stellar.Kernel.Configuration.Manifest;
using Stellar.Kernel.Modules;
using Stellar.Tools.Building;
using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;
using Stellar.Tools.Manifests;
using Stellar.Tools.Modules;

namespace Stellar.Cli.Commands.Modules;

public sealed class ListModulesCommand
    : Command
{
    public override int Execute(CommandContext context)
    {
        ModuleSet set = ModuleSynchronizer.Load(StellarInstallation.Locate());

        Table table = new Table()
            .AddColumn("#")
            .AddColumn("Module")
            .AddColumn("Version")
            .AddColumn("Level")
            .AddColumn("Source")
            .AddColumn("Link")
            .AddColumn("Dependencies");

        for (int index = 0; index < set.LoadOrder.Count; index++)
        {
            ResolvedModule module = set.LoadOrder[index];
            table.AddRow(
                (index + 1).ToString(),
                module.Id.EscapeMarkup(),
                (module.Descriptor.Version ?? string.Empty).EscapeMarkup(),
                module.Descriptor.Level.ToString(),
                module.Source.ToString(),
                module.Link.ToString(),
                string.Join(", ", module.Descriptor.Dependencies).EscapeMarkup());
        }

        AnsiConsole.Write(table);

        foreach (string id in set.Resolution.Disabled)
        {
            AnsiConsole.MarkupLineInterpolated($"[grey]disabled: {id}[/]");
        }

        foreach (string warning in set.Resolution.Warnings)
        {
            AnsiConsole.MarkupLineInterpolated($"[yellow]{warning}[/]");
        }

        return 0;
    }
}

public sealed class SyncModulesCommand
    : Command
{
    public override int Execute(CommandContext context)
    {
        ModuleSynchronizer.Synchronize(StellarInstallation.Locate(), ConsoleToolLogger.Instance);
        return 0;
    }
}

/// <summary>
/// Reads <c>--level</c>: only the levels a module can have, so a wrong value is answered with those, not with the
/// levels of the core itself.
/// </summary>
public sealed class ModuleLevelConverter
    : TypeConverter
{
    private static readonly ModuleLevel[] ModuleLevels =
        [ModuleLevel.Runtime, ModuleLevel.CoreModule, ModuleLevel.HighLevel, ModuleLevel.EndPoint];

    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType)
    {
        return sourceType == typeof(string);
    }

    public override object ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
    {
        string text = value as string ?? string.Empty;

        foreach (ModuleLevel level in ModuleLevels)
        {
            if (string.Equals(level.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                return level;
            }
        }

        string core = Enum.TryParse(text, true, out ModuleLevel other) ? $": {other} is the core itself" : string.Empty;
        throw new ToolException($"'{text}' is not a level of a module{core}. Use {string.Join(", ", ModuleLevels)}");
    }
}

public sealed class NewModuleSettings
    : CommandSettings
{
    [CommandArgument(0, "<TEMPLATE>")]
    [Description("The template, see 'stellar modules templates'")]
    public string Template { get; set; } = string.Empty;

    [CommandArgument(1, "<ID>")]
    [Description("The module identifier, e.g. Stellar.Logging")]
    public string Id { get; set; } = string.Empty;

    [CommandOption("-l|--level <LEVEL>")]
    [Description("Runtime, CoreModule, HighLevel or EndPoint. HighLevel by default")]
    [DefaultValue(ModuleLevel.HighLevel)]
    [TypeConverter(typeof(ModuleLevelConverter))]
    public ModuleLevel Level { get; set; } = ModuleLevel.HighLevel;

    [CommandOption("-d|--description <TEXT>")]
    [Description("What the module is for, in one sentence")]
    public string? Description { get; set; }

    [CommandOption("-o|--output <DIRECTORY>")]
    [Description(
        "Where to create it. modules/<ID> of the installation by default; elsewhere, it is added to the manifest")]
    public string? Output { get; set; }
}

public sealed class NewModuleCommand
    : Command<NewModuleSettings>
{
    public override int Execute(CommandContext context, NewModuleSettings settings)
    {
        var installation = StellarInstallation.Locate();
        string directory = new ModuleScaffolder(installation, ConsoleToolLogger.Instance)
            .Create(new ModuleRequest(settings.Id, settings.Level, settings.Description, settings.Template,
                settings.Output));

        // Outside the searched folders the installation would not find it: point the manifest at it
        if (settings.Output is not null)
        {
            ManifestChanges.Apply(installation,
                manifest => EngineManifestEditor.Entry(manifest, settings.Id).Path = directory);
        }
        else
        {
            ModuleSynchronizer.Synchronize(installation, ConsoleToolLogger.Instance);
        }

        return 0;
    }
}

public sealed class ListModuleTemplatesCommand
    : Command
{
    public override int Execute(CommandContext context)
    {
        var scaffolder = new ModuleScaffolder(StellarInstallation.Locate(), ConsoleToolLogger.Instance);

        foreach (string template in scaffolder.ListTemplates())
        {
            AnsiConsole.MarkupLineInterpolated(
                $"- {template} [grey]{scaffolder.DescribeTemplate(template) ?? string.Empty}[/]");
        }

        return 0;
    }
}

public sealed class AddModuleSettings
    : CommandSettings
{
    [CommandArgument(0, "<DIRECTORY>")]
    [Description("The module folder: it holds <Id>.stellar.module")]
    public string Directory { get; set; } = string.Empty;

    [CommandOption("--link <LINK>")]
    [Description("Default, Sources or Package: how projects reference the module")]
    public ModuleLink? Link { get; set; }
}

public sealed class AddModuleCommand
    : Command<AddModuleSettings>
{
    private static bool SameDirectory(string left, string right)
    {
        return string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)),
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Stops <c>add</c> from moving a module the manifest already took from another folder: that has to be undone
    /// first, on purpose. A module found in <c>modules/</c> may be replaced, that is how one is worked on in place,
    /// but not silently.
    /// </summary>
    private static void CheckFreeId(StellarInstallation installation, string id, string directory)
    {
        EngineManifest manifest = EngineManifestStore.Load(installation.EngineManifest);

        ModuleOverride? entry =
            manifest.Modules.FirstOrDefault(module => string.Equals(module.Id, id, StringComparison.Ordinal));
        if (entry?.Path is { } path && !SameDirectory(installation.Resolve(path), directory))
        {
            throw new ToolException(
                $"{id} is already added from {installation.Resolve(path)}. "
                + $"'stellar modules reset {id}' forgets that folder, then add this one");
        }

        ResolvedModule? discovered = ModuleResolver
            .Resolve(installation, manifest)
            .Modules
            .FirstOrDefault(module => module.Id == id && module.Source == ModuleSource.Discovered);
        if (discovered?.Directory is { } other && !SameDirectory(other, directory))
        {
            ConsoleToolLogger.Instance.Log(ToolMessageLevel.Warning,
                $"{id} of {other} is replaced by {directory}: 'stellar modules reset {id}' takes it back");
        }
    }

    public override int Execute(CommandContext context, AddModuleSettings settings)
    {
        string directory = Path.GetFullPath(settings.Directory);
        string file = ModuleDescriptorFile.Find(directory)
                      ?? throw new ToolException($"{directory} is not a module: it has no .stellar.module file");
        ModuleDescriptor descriptor = ModuleDescriptorFile.Read(file);
        var installation = StellarInstallation.Locate();

        CheckFreeId(installation, descriptor.Id, directory);

        ModuleFeed.EnsureReachable(installation, directory, ConsoleToolLogger.Instance);
        ManifestChanges.Apply(installation, manifest =>
        {
            ModuleOverride entry = EngineManifestEditor.Entry(manifest, descriptor.Id);
            entry.Path = directory;
            entry.Link = settings.Link ?? entry.Link;
        });

        return 0;
    }
}

public sealed class ModuleIdSettings
    : CommandSettings
{
    [CommandArgument(0, "<ID>")] [Description("The module identifier")] public string Id { get; set; } = string.Empty;
}

public sealed class ResetModuleCommand
    : Command<ModuleIdSettings>
{
    public override int Execute(CommandContext context, ModuleIdSettings settings)
    {
        ManifestChanges.Apply(StellarInstallation.Locate(), manifest =>
        {
            if (!EngineManifestEditor.Reset(manifest, settings.Id))
            {
                throw new ToolException($"The manifest has no entry for {settings.Id}");
            }
        });

        return 0;
    }
}

public sealed class EnableModuleCommand
    : Command<ModuleIdSettings>
{
    public override int Execute(CommandContext context, ModuleIdSettings settings)
    {
        ManifestChanges.Apply(StellarInstallation.Locate(),
            manifest => EngineManifestEditor.Entry(manifest, settings.Id).Enabled = null);
        return 0;
    }
}

public sealed class DisableModuleCommand
    : Command<ModuleIdSettings>
{
    public override int Execute(CommandContext context, ModuleIdSettings settings)
    {
        ManifestChanges.Apply(StellarInstallation.Locate(),
            manifest => EngineManifestEditor.Entry(manifest, settings.Id).Enabled = false);
        return 0;
    }
}

public sealed class BuildModulesSettings
    : CommandSettings
{
    [CommandArgument(0, "[ID]")]
    [Description("The modules to build, with their dependencies. All of them when omitted")]
    public string[] Ids { get; set; } = [];

    [CommandOption("-c|--configuration <CONFIGURATION>")]
    [DefaultValue("Debug")]
    public string Configuration { get; set; } = "Debug";

    [CommandOption("--wrapper <WRAPPER>")]
    [Description("The wrapper of the native core: Cli or Managed. The default of the SDK when omitted")]
    public string? Wrapper { get; set; }

    [CommandOption("--no-native")] [Description("Skip the native projects")] public bool NoNative { get; set; }

    [CommandOption("--tests")] [Description("Also run the managed tests")] public bool Tests { get; set; }

    [CommandOption("--pack")]
    [Description("Also put the packages into the local feed")]
    public bool Pack { get; set; }

    [CommandOption("--plan")] [Description("Only show what would run")] public bool Plan { get; set; }
}

public sealed class BuildModulesCommand
    : Command<BuildModulesSettings>
{
    public override int Execute(CommandContext context, BuildModulesSettings settings)
    {
        var installation = StellarInstallation.Locate();
        ModuleSet set = ModuleSynchronizer.Synchronize(installation, ConsoleToolLogger.Instance);
        var options = new ModuleBuildOptions(settings.Configuration, !settings.NoNative, true, settings.Tests,
            settings.Pack, settings.Wrapper);
        IReadOnlyList<BuildStep> steps = ModuleBuildPlanner.Plan(installation, set, settings.Ids, options,
            settings.NoNative ? null : MSBuildLocator.Find());

        if (settings.Plan)
        {
            foreach (BuildStep step in steps)
            {
                AnsiConsole.MarkupLineInterpolated(
                    $"{step.Module}: [grey]{step.FileName} {string.Join(" ", step.Arguments)}[/]");
            }

            return 0;
        }

        new ModuleBuilder(new ProcessRunner(ConsoleToolLogger.Instance), ConsoleToolLogger.Instance,
                () => Tools.Installation.PackageCache.RefreshStale(installation.Packages, null,
                    ConsoleToolLogger.Instance))
            .Run(steps, installation.Root);
        return 0;
    }
}

/// <summary>
/// Changes the manifest and brings the generated files in line, or changes nothing if the result is inconsistent.
/// </summary>
internal static class ManifestChanges
{
    public static void Apply(
        StellarInstallation installation,
        Action<EngineManifest> change)
    {
        string original = File.ReadAllText(installation.EngineManifest);
        EngineManifest manifest = EngineManifestStore.Load(installation.EngineManifest);

        change(manifest);
        EngineManifestEditor.Compact(manifest);
        EngineManifestStore.Save(installation.EngineManifest, manifest);

        try
        {
            ModuleSynchronizer.Synchronize(installation, ConsoleToolLogger.Instance);
        }
        catch (ToolException)
        {
            File.WriteAllText(installation.EngineManifest, original);
            throw;
        }
    }
}

public sealed class RemoveModuleSettings
    : CommandSettings
{
    [CommandArgument(0, "<ID>")] [Description("The module identifier")] public string Id { get; set; } = string.Empty;

    [CommandOption("--delete-files")]
    [Description(
        "Also delete its folder, its build output and its packages. Without it only the installation forgets the module")]
    public bool DeleteFiles { get; set; }

    [CommandOption("-y|--yes")] [Description("Do not ask before deleting a folder")] public bool Yes { get; set; }
}

/// <summary>
/// <c>stellar modules remove</c>: forgets a module, and deletes what the installation made of it.
/// </summary>
public sealed class RemoveModuleCommand
    : Command<RemoveModuleSettings>
{
    public override int Execute(CommandContext context, RemoveModuleSettings settings)
    {
        var installation = StellarInstallation.Locate();
        ModuleRemoval removal = ModuleRemover.Plan(installation, settings.Id, settings.DeleteFiles);

        if (removal.DeletesFolder
            && !settings.Yes
            && !AnsiConsole.Confirm(
                $"Delete {removal.Directory!.EscapeMarkup()} with everything in it? It cannot be undone",
                false))
        {
            AnsiConsole.MarkupLine("[grey]Nothing removed[/]");
            return 1;
        }

        ModuleRemover.Apply(installation, removal, ConsoleToolLogger.Instance);
        return 0;
    }
}
