using Spectre.Console;
using Spectre.Console.Cli;

using Stellar.Tools.Addons;
using Stellar.Tools.Diagnostics;
using Stellar.Cli.Commands;
using Stellar.Cli.Commands.Modules;
using Stellar.Cli.Commands.Project;
using Stellar.Cli.Commands.Resources;

// What follows -- belongs to the tool. It is cut off here: the parser checks even that part, and fails on '--x=1'
bool callsTool = args is ["tool" or "tools", ..];
int separator = callsTool ? Array.IndexOf(args, "--") : -1;
string[] toolArguments = separator < 0 ? [] : args[(separator + 1)..];
string[] arguments = separator < 0 ? args : args[..separator];

// Read only when asked for: a broken registry of tools must not stop the other commands
IReadOnlyList<RegisteredTool> addedTools;
try
{
    addedTools = callsTool ? ToolRegistry.ForCurrentUser().List() : [];
}
catch (ToolException exception)
{
    AnsiConsole.MarkupLineInterpolated($"[red]{exception.Message}[/]");
    return 1;
}

var app = new CommandApp();

app.Configure(config =>
{
    config.SetApplicationName("stellar");
    config.PropagateExceptions();

    config
        .AddCommand<InfoCommand>("info")
        .WithDescription("Show the installation");

    config
        .AddCommand<VersionCommand>("version")
        .WithDescription("Show component versions");

    config
        .AddCommand<DoctorCommand>("doctor")
        .WithDescription("Check that the installation is healthy");

    config
        .AddCommand<InstallCommand>("install")
        .WithDescription("Create or update an installation");

    config
        .AddCommand<UninstallCommand>("uninstall")
        .WithDescription("Remove an installation: back to a plain checkout of the core, unknown to the machine");

    config
        .AddCommand<RunCommand>("run")
        .WithDescription("Build and run a game or a tool of the solution; arguments after -- go to it");

    config
        .AddBranch("solution", solution =>
        {
            solution.SetDescription("The solution of a game");

            solution
                .AddCommand<SyncSolutionCommand>("sync")
                .WithDescription("Write the .sln again: its projects, and the engine when it works on its sources");
        })
        .WithAlias("sln");

    config
        .AddBranch("modules", modules =>
        {
            modules.SetDescription("Engine modules");

            modules
                .AddCommand<ListModulesCommand>("list")
                .WithDescription("List the modules of the installation in load order");

            modules
                .AddCommand<SyncModulesCommand>("sync")
                .WithDescription("Find the modules, apply the manifest, check the rules and regenerate the catalog");

            modules
                .AddCommand<NewModuleCommand>("new")
                .WithDescription(
                    "Create a module from a template, or add a template to a module: only its missing files");

            modules
                .AddCommand<ListModuleTemplatesCommand>("templates")
                .WithDescription("List the module templates");

            modules
                .AddCommand<AddModuleCommand>("add")
                .WithDescription("Make a module folder outside modules/ part of the installation");

            modules
                .AddCommand<ResetModuleCommand>("reset")
                .WithDescription(
                    "Drop what the manifest changes in a module: its path, version, link, switch. The module stays");

            modules
                .AddCommand<RemoveModuleCommand>("remove")
                .WithDescription(
                    "Forget a module; with --delete-files also delete its folder, build output and packages");

            modules
                .AddCommand<EnableModuleCommand>("enable")
                .WithDescription("Turn a module back on");

            modules
                .AddCommand<DisableModuleCommand>("disable")
                .WithDescription("Turn a module off without removing it");

            modules
                .AddCommand<BuildModulesCommand>("build")
                .WithDescription("Build modules with their dependencies: native, managed, tests, packages");
        })
        .WithAlias("module");

    config
        .AddBranch("marks", marks =>
        {
            marks.SetDescription("The marks in the comments of the code");

            marks
                .AddCommand<CheckMarksCommand>("check")
                .WithDescription("Fail if a mark stops a commit or a release");

            marks
                .AddCommand<ListMarksCommand>("list")
                .WithDescription("Show the marks and what they mean");

            marks
                .AddCommand<InstallMarksCommand>("install")
                .WithDescription("Make git check the marks of every commit, merge and push");

            marks
                .AddCommand<UninstallMarksCommand>("uninstall")
                .WithDescription("Take the checks out of git");
        })
        .WithAlias("mark");

    config
        .AddBranch("project", project =>
        {
            project.SetDescription("Project related commands");

            project
                .AddCommand<NewProjectCommand>("new")
                .WithDescription("Create a project from a template");

            project
                .AddCommand<ProjectInfoCommand>("info")
                .WithDescription("Show what a project selects");

            project
                .AddCommand<GenerateProjectDocsCommand>("generate-docs")
                .WithDescription("Generate Markdown documentation for an assembly");

            project
                .AddCommand<ListTemplatesCommand>("templates")
                .WithDescription("List the project templates, their module templates (Library::...) and aliases");

            // Kept for scripts written before 'project templates': the same command, not shown in the help
            project.AddBranch("template", template =>
            {
                template.HideBranch();
                template.AddCommand<ListTemplatesCommand>("list");
            });
        })
        .WithAlias("proj");

    config
        .AddBranch("tool", tool =>
        {
            tool.SetDescription("Tools added to stellar; arguments after -- go to the tool");

            tool
                .AddCommand<AddToolCommand>("add")
                .WithDescription("Add a tool for the current user: no repository changes");

            tool
                .AddCommand<ListToolsCommand>("list")
                .WithDescription("List the added tools");

            tool
                .AddCommand<RemoveToolCommand>("remove")
                .WithDescription("Forget a tool. Its files stay");

            foreach (RegisteredTool added in addedTools)
            {
                tool
                    .AddCommand<RunToolCommand>(added.Name)
                    .WithDescription((added.Describe() ?? added.Source).EscapeMarkup())
                    .WithData(new ToolCall(added, toolArguments));
            }
        })
        .WithAlias("tools");

    config.AddBranch("resources", resources =>
    {
        resources.SetDescription("Resource pipeline");

        resources
            .AddCommand<CompileResourcesCommand>("compile")
            .WithDescription("Compile the resources of a project");
    });
});

try
{
    return app.Run(arguments);
}
catch (ToolException exception)
{
    AnsiConsole.MarkupLineInterpolated($"[red]{exception.Message}[/]");
    return 1;
}
catch (CommandRuntimeException exception) when (exception.InnerException is ToolException inner)
{
    AnsiConsole.MarkupLineInterpolated($"[red]{inner.Message}[/]");
    return 2;
}
catch (CommandParseException exception)
{
    AnsiConsole.MarkupLineInterpolated($"[red]{exception.Message}[/]");
    return 2;
}
catch (CommandRuntimeException exception)
{
    AnsiConsole.MarkupLineInterpolated($"[red]{exception.Message}[/]");
    return 2;
}
