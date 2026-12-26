using System.ComponentModel;

using Spectre.Console;
using Spectre.Console.Cli;

using Stellar.Tools.Addons;
using Stellar.Tools.Diagnostics;

namespace Stellar.Cli.Commands;

public sealed class AddToolSettings
    : CommandSettings
{
    [CommandArgument(0, "<PATH>")]
    [Description("A .stellar.tool file, a .csproj, a .dll, a program, or a folder with one of the first two")]
    public string Path { get; set; } = string.Empty;

    [CommandOption("-n|--name <NAME>")]
    [Description("The name to call it by. The one the tool gives itself when omitted")]
    public string? Name { get; set; }
}

public sealed class AddToolCommand
    : Command<AddToolSettings>
{
    public override int Execute(CommandContext context, AddToolSettings settings)
    {
        RegisteredTool tool = ToolRegistry.ForCurrentUser().Add(settings.Path, settings.Name);
        AnsiConsole.MarkupLineInterpolated($"Added {tool.Name} [grey]{tool.Source}[/]");
        AnsiConsole.MarkupLineInterpolated($"[grey]Run it:[/] stellar tool {tool.Name} -- <arguments>");
        return 0;
    }
}

public sealed class ListToolsCommand
    : Command
{
    public override int Execute(CommandContext context)
    {
        IReadOnlyList<RegisteredTool> tools = ToolRegistry.ForCurrentUser().List();
        if (tools.Count == 0)
        {
            AnsiConsole.MarkupLine("[grey]No tools. 'stellar tool add <path>' adds one[/]");
            return 0;
        }

        foreach (RegisteredTool tool in tools)
        {
            AnsiConsole.MarkupLineInterpolated($"- {tool.Name} [grey]{tool.Describe() ?? string.Empty}[/]");
            AnsiConsole.MarkupLineInterpolated($"  [grey]{tool.Source}[/]");

            try
            {
                tool.ResolveEntry();
            }
            catch (ToolException exception)
            {
                AnsiConsole.MarkupLineInterpolated($"  [yellow]{exception.Message}[/]");
            }
        }

        return 0;
    }
}

public sealed class RemoveToolSettings
    : CommandSettings
{
    [CommandArgument(0, "<NAME>")]
    [Description("The name of the tool")]
    public string Name { get; set; } = string.Empty;
}

public sealed class RemoveToolCommand
    : Command<RemoveToolSettings>
{
    public override int Execute(CommandContext context, RemoveToolSettings settings)
    {
        ToolRegistry.ForCurrentUser().Remove(settings.Name);
        AnsiConsole.MarkupLineInterpolated($"Removed {settings.Name}[grey]: its files stay[/]");
        return 0;
    }
}

/// <summary>
/// The call of a tool, the data of its command.
/// </summary>
/// <param name="Tool">The tool.</param>
/// <param name="Arguments">What was typed after <c>--</c>.</param>
internal sealed record ToolCall(RegisteredTool Tool, IReadOnlyList<string> Arguments);

public sealed class RunToolSettings
    : CommandSettings
{
    [CommandArgument(0, "[ARGUMENTS]")]
    [Description("Arguments of the tool go after --")]
    public string[] Misplaced { get; set; } = [];

    [CommandOption("-c|--configuration <CONFIGURATION>")]
    [Description("Debug or Release, for a tool added as a project")]
    [DefaultValue("Debug")]
    public string Configuration { get; set; } = "Debug";

    [CommandOption("--no-build")]
    [Description("Run what was built before, for a tool added as a project")]
    public bool NoBuild { get; set; }
}

/// <summary>
/// <c>stellar tool &lt;name&gt; -- ...</c>: runs an added tool where the user stands. Each tool is a command of its own,
/// so the help lists them.
/// </summary>
public sealed class RunToolCommand
    : Command<RunToolSettings>
{
    public override int Execute(CommandContext context, RunToolSettings settings)
    {
        var call = (ToolCall)context.Data!;

        if (settings.Misplaced.Length != 0)
        {
            throw new ToolException(
                $"Arguments of the tool go after --: stellar tool {call.Tool.Name} -- {string.Join(" ", settings.Misplaced)}");
        }

        return ToolLauncher.Run(call.Tool, call.Arguments, Environment.CurrentDirectory,
            new ToolRunOptions(settings.Configuration, settings.NoBuild), ConsoleToolLogger.Instance);
    }
}
