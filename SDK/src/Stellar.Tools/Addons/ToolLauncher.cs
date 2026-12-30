using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;

namespace Stellar.Tools.Addons;

/// <summary>
/// How a tool is run.
/// </summary>
/// <param name="Configuration">Debug or Release, for a tool added as a project.</param>
/// <param name="NoBuild">Run what was built before, for a tool added as a project.</param>
public sealed record ToolRunOptions(string Configuration = "Debug", bool NoBuild = false);

/// <summary>
/// Runs a tool: a program as a process of its own, a library through its <see cref="ITool"/>.
/// </summary>
/// <remarks>
/// A program gets the standard streams themselves: it may be a server that speaks a protocol over them. So nothing
/// is written to the standard output here, and what the build of a project says goes to the standard error.
/// </remarks>
public static class ToolLauncher
{
    /// <summary>
    /// Runs a tool to its end. A project is built first.
    /// </summary>
    /// <param name="tool">The tool.</param>
    /// <param name="arguments">Its arguments, passed as they are.</param>
    /// <param name="workingDirectory">The directory it runs in.</param>
    /// <param name="options">How it is run.</param>
    /// <param name="logger">The output a library gets.</param>
    /// <returns>Its exit code.</returns>
    /// <exception cref="ToolException">Thrown if the tool is not there, or its project does not build.</exception>
    public static int Run(
        RegisteredTool tool, IReadOnlyList<string> arguments, string workingDirectory,
        ToolRunOptions options, IToolLogger logger)
    {
        string entry = tool.ResolveEntry();
        if (ToolRegistry.IsProject(entry))
        {
            entry = Build(tool, entry, options);
        }

        if (ToolLibrary.IsLibrary(entry))
        {
            return ToolLibrary
                .Load(entry)
                .Run(new ToolContext(arguments, workingDirectory,
                    StellarInstallation.TryLocate(workingDirectory), logger));
        }

        bool assembly = entry.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
        using Process process = Start(assembly ? "dotnet" : entry,
            assembly ? new[] { entry }.Concat(arguments) : arguments, workingDirectory, false);

        // Ctrl+C reaches the program as well: it decides what to do with it, and its exit code is still told
        ConsoleCancelEventHandler wait = (_, press) => press.Cancel = true;
        Console.CancelKeyPress += wait;
        try
        {
            process.WaitForExit();
            return process.ExitCode;
        }
        finally
        {
            Console.CancelKeyPress -= wait;
        }
    }

    /// <summary>
    /// Builds a project and tells what came out. It is built in its own folder: the <c>global.json</c> of where the
    /// user stands is not the one of the tool.
    /// </summary>
    private static string Build(RegisteredTool tool, string project, ToolRunOptions options)
    {
        List<string> arguments = ["msbuild", project, "-nologo", "-verbosity:quiet"];
        if (!options.NoBuild)
        {
            arguments.AddRange(["-restore", "-target:Build"]);
        }

        arguments.AddRange([$"-property:Configuration={options.Configuration}", "-getProperty:TargetPath"]);

        // With -getProperty MSBuild keeps the standard output for the value, and errors go to the standard error
        using Process process = Start("dotnet", arguments, Path.GetDirectoryName(project)!, true);
        string output = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new ToolException(
                $"The tool '{tool.Name}' did not build: {project}"
                + (options.NoBuild ? string.Empty : ". --no-build runs what was built before"));
        }

        if (output.Length == 0)
        {
            throw new ToolException(
                $"{project} has no single output, as one with several frameworks: add the built program instead");
        }

        if (!File.Exists(output))
        {
            throw new ToolException($"The tool '{tool.Name}' is not built: there is no {output}");
        }

        return output;
    }

    private static Process Start(
        string program, IEnumerable<string> arguments, string workingDirectory,
        bool readOutput)
    {
        var start = new ProcessStartInfo(program, string.Join(" ", arguments.Select(Quote)))
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = readOutput
        };

        try
        {
            return Process.Start(start) ?? throw new ToolException($"Cannot start {program}");
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new ToolException($"Cannot start {program}: {exception.Message}", exception);
        }
    }

    /// <summary>
    /// Quotes an argument by the rules programs read their command line with: a backslash is special only before a
    /// quote, so <c>C:\my folder\</c> needs its last one doubled. netstandard2.0 has no
    /// <c>ProcessStartInfo.ArgumentList</c> that would do it.
    /// </summary>
    public static string Quote(string argument)
    {
        if (argument.Length != 0 && !argument.Any(symbol => char.IsWhiteSpace(symbol) || symbol == '"'))
        {
            return argument;
        }

        var result = new StringBuilder("\"");
        int backslashes = 0;

        foreach (char symbol in argument)
        {
            if (symbol == '\\')
            {
                backslashes++;
                continue;
            }

            result.Append('\\', symbol == '"' ? backslashes * 2 + 1 : backslashes).Append(symbol);
            backslashes = 0;
        }

        return result.Append('\\', backslashes * 2).Append('"').ToString();
    }
}
