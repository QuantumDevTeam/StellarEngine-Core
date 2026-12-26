using Spectre.Console;
using Spectre.Console.Cli;

using Stellar.Tools.Addons;
using Stellar.Tools.Building;
using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;
using Stellar.Tools.Modules;

namespace Stellar.Cli.Commands;

public sealed class DoctorCommand
    : Command
{
    public override int Execute(CommandContext context)
    {
        var installation = StellarInstallation.TryLocate();
        bool healthy = Report("Installation found", installation is not null, installation?.Root);

        if (installation is null)
        {
            return 1;
        }

        healthy &= Report("Sources of the core present", installation.HasCoreSources, installation.Root);
        healthy &= Report("Installed ('stellar install' ran)", installation.IsInstalled, installation.EngineManifest);
        healthy &= Report("Local feed present", Directory.Exists(installation.Packages), installation.Packages);
        healthy &= Report("Module catalog generated", File.Exists(installation.ModuleCatalog),
            installation.ModuleCatalog);
        Report("Native core built", File.Exists(Path.Combine(installation.ArtifactsBin, "Stellar.Native.Core", "Debug",
                                        "Stellar.Native.Core.dll"))
                                    || File.Exists(Path.Combine(installation.ArtifactsBin, "Stellar.Native.Core",
                                        "Release", "Stellar.Native.Core.dll")),
            "scripts/build.ps1", true);
        Report("MSBuild of Visual Studio (native modules)", MSBuildLocator.Find() is not null,
            MSBuildLocator.Find() ?? MSBuildLocator.EnvironmentVariable, true);

        if (installation.IsInstalled)
        {
            try
            {
                ModuleSet set = ModuleSynchronizer.Load(installation);
                healthy &= Report("Modules are consistent", true,
                    $"{set.LoadOrder.Count} module(s), {set.Resolution.Disabled.Count} disabled");

                foreach (string warning in set.Resolution.Warnings)
                {
                    Report(warning, false, null, true);
                }
            }
            catch (ToolException exception)
            {
                healthy &= Report("Modules are consistent", false, exception.Message);
            }
        }

        healthy &= ReportTools();

        return healthy ? 0 : 1;
    }

    /// <summary>
    /// The tools of the user are not a part of the installation: one that is gone is told, and does not fail it.
    /// </summary>
    private static bool ReportTools()
    {
        try
        {
            foreach (RegisteredTool tool in ToolRegistry.ForCurrentUser().List())
            {
                try
                {
                    Report($"Tool {tool.Name}", true, tool.ResolveEntry(), true);
                }
                catch (ToolException exception)
                {
                    Report($"Tool {tool.Name}", false, exception.Message, true);
                }
            }

            return true;
        }
        catch (ToolException exception)
        {
            return Report("Tools of the user", false, exception.Message);
        }
    }

    private static bool Report(string check, bool passed, string? details, bool optional = false)
    {
        string mark = passed ? "[green]ok[/]  " : optional ? "[yellow]warn[/]" : "[red]FAIL[/]";

        AnsiConsole.MarkupLine($"{mark} {check.EscapeMarkup()} [grey]{(details ?? string.Empty).EscapeMarkup()}[/]");
        return passed;
    }
}
