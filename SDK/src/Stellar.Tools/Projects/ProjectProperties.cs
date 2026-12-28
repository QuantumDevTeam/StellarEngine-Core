using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

using Newtonsoft.Json.Linq;

using Stellar.Tools.Diagnostics;

namespace Stellar.Tools.Projects;

/// <summary>
/// Reads properties of a project as MSBuild sees them, through <c>dotnet msbuild -getProperty</c>: what the SDK decides
/// by itself, such as the wrapper of the native core, is asked for and never guessed.
/// </summary>
public static class ProjectProperties
{
    private static string Quote(string argument)
    {
        return "\"" + argument.Replace("\"", "\\\"") + "\"";
    }

    /// <summary>
    /// Reads properties of a project.
    /// </summary>
    /// <param name="projectPath">The <c>.csproj</c>.</param>
    /// <param name="globalProperties">Properties given to the build, as a profile of a solution gives them.</param>
    /// <param name="names">The properties, at least two: MSBuild writes them as JSON then.</param>
    /// <returns>The values by name; an empty value for a property that is not set.</returns>
    /// <exception cref="ToolException">MSBuild could not evaluate the project.</exception>
    public static IReadOnlyDictionary<string, string> Read(
        string projectPath, IReadOnlyDictionary<string, string> globalProperties, params string[] names)
    {
        IEnumerable<string> arguments = new[] { "msbuild", Quote(projectPath), "-nologo" }
            .Concat(globalProperties.Select(pair => Quote($"-p:{pair.Key}={pair.Value}")))
            .Concat(names.Select(name => "-getProperty:" + name));

        var start = new ProcessStartInfo("dotnet", string.Join(" ", arguments))
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new ToolException($"MSBuild could not read {projectPath}:\n{output}{error}".TrimEnd());
        }

        var properties = JObject.Parse(output)["Properties"] as JObject;
        return names.ToDictionary(name => name, name => properties?[name]?.ToString() ?? string.Empty);
    }
}
