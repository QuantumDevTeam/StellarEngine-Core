using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stellar.Tools.Solutions;

/// <summary>
/// A project of a solution, with the solution folder it sits in.
/// </summary>
/// <param name="Path">The full path of the project file.</param>
/// <param name="Folder">The solution folder; <c>null</c> at the root of the solution.</param>
/// <param name="BuildsInRelease">Whether the solution builds it in Release; engine sources are referenced only by Debug.</param>
/// <param name="DependsOn">Projects the IDE builds before it, full paths: the native projects of a library, which its
/// managed project takes as files, not as references.</param>
public sealed record SolutionProject(
    string Path,
    string? Folder = null,
    bool BuildsInRelease = true,
    IReadOnlyList<string>? DependsOn = null)
{
    /// <summary>Gets whether it is a C++ project: built as x64 by the MSBuild of Visual Studio.</summary>
    public bool IsNative => Path.EndsWith(".vcxproj", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Writes a classic Visual Studio solution (.sln): projects at the root or in solution folders, Debug and Release.
/// </summary>
/// <remarks>
/// The identifiers of projects and folders are made from their paths and names, so writing the same solution again
/// gives the same file: a solution under version control does not change for nothing.
/// </remarks>
public static class SolutionFile
{
    /// <summary>The extension of a solution.</summary>
    public const string Extension = ".sln";

    private const string CSharpProjectType = "{9A19103F-16F7-4668-BE54-9A1E7A4F7556}";
    private const string CppProjectType = "{8BC9CEB8-8B4A-11D0-8D11-00A0C91BC942}";

    private static readonly Regex ProjectGuid =
        new(@"<ProjectGuid>\s*(\{[0-9A-Fa-f-]{36}\})\s*</ProjectGuid>", RegexOptions.Compiled);

    private const string FolderType = "{2150E333-8FDC-42A3-9474-1A3956D46DE8}";
    private static readonly string[] Configurations = ["Debug", "Release"];

    /// <summary>
    /// Writes a solution.
    /// </summary>
    /// <param name="path">The path of the .sln file.</param>
    /// <param name="projects">The projects, in the order they appear.</param>
    public static void Write(string path, IReadOnlyList<SolutionProject> projects)
    {
        File.WriteAllText(path, Render(Path.GetDirectoryName(Path.GetFullPath(path))!, projects),
            new UTF8Encoding(true));
    }

    /// <summary>
    /// Renders a solution as text.
    /// </summary>
    /// <param name="directory">The directory of the solution: project paths are written relative to it.</param>
    /// <param name="projects">The projects, in the order they appear.</param>
    /// <returns>The text of the .sln file.</returns>
    public static string Render(string directory, IReadOnlyList<SolutionProject> projects)
    {
        var text = new StringBuilder();
        text.Append("\r\nMicrosoft Visual Studio Solution File, Format Version 12.00\r\n");
        text.Append("# Visual Studio Version 17\r\n");
        text.Append("VisualStudioVersion = 17.0.31903.59\r\n");
        text.Append("MinimumVisualStudioVersion = 10.0.40219.1\r\n");

        List<string> folders =
        [
            .. projects
                .Select(project => project.Folder)
                .OfType<string>()
                .Distinct(StringComparer.Ordinal)
        ];
        var ids =
            projects.ToDictionary(project => project, project => IdOf(directory, project));
        var byPath = projects.ToDictionary(project => Path.GetFullPath(project.Path),
            project => ids[project],
            StringComparer.OrdinalIgnoreCase);

        foreach (SolutionProject project in projects)
        {
            string name = Path.GetFileNameWithoutExtension(project.Path);
            string type = project.IsNative ? CppProjectType : CSharpProjectType;
            text.Append(
                $"Project(\"{type}\") = \"{name}\", \"{Relative(directory, project.Path)}\", \"{ids[project]}\"\r\n");

            List<string> dependencies =
            [
                .. (project.DependsOn ?? [])
                // ReSharper disable once CanSimplifyDictionaryTryGetValueWithGetValueOrDefault
                .Select(path => byPath.TryGetValue(Path.GetFullPath(path), out string? id) ? id : null)
                .OfType<string>()
            ];
            if (dependencies.Count > 0)
            {
                text.Append("\tProjectSection(ProjectDependencies) = postProject\r\n");
                foreach (string id in dependencies)
                {
                    text.Append($"\t\t{id} = {id}\r\n");
                }

                text.Append("\tEndProjectSection\r\n");
            }

            text.Append("EndProject\r\n");
        }

        foreach (string folder in folders)
        {
            text.Append(
                $"Project(\"{FolderType}\") = \"{folder}\", \"{folder}\", \"{IdOf("folder:" + folder)}\"\r\nEndProject\r\n");
        }

        text.Append("Global\r\n");
        text.Append("\tGlobalSection(SolutionConfigurationPlatforms) = preSolution\r\n");
        foreach (string configuration in Configurations)
        {
            text.Append($"\t\t{configuration}|Any CPU = {configuration}|Any CPU\r\n");
        }

        text.Append("\tEndGlobalSection\r\n");

        text.Append("\tGlobalSection(ProjectConfigurationPlatforms) = postSolution\r\n");
        foreach (SolutionProject project in projects)
        foreach (string configuration in Configurations)
        {
            string target = project.IsNative ? $"{configuration}|x64" : $"{configuration}|Any CPU";
            text.Append($"\t\t{ids[project]}.{configuration}|Any CPU.ActiveCfg = {target}\r\n");
            if (configuration != "Release" || project.BuildsInRelease)
            {
                text.Append($"\t\t{ids[project]}.{configuration}|Any CPU.Build.0 = {target}\r\n");
            }
        }

        text.Append("\tEndGlobalSection\r\n");
        text.Append("\tGlobalSection(SolutionProperties) = preSolution\r\n");
        text.Append("\t\tHideSolutionNode = FALSE\r\n");
        text.Append("\tEndGlobalSection\r\n");

        if (folders.Count > 0)
        {
            text.Append("\tGlobalSection(NestedProjects) = preSolution\r\n");
            foreach (SolutionProject project in projects.Where(project => project.Folder is not null))
            {
                text.Append($"\t\t{ids[project]} = {IdOf("folder:" + project.Folder)}\r\n");
            }

            text.Append("\tEndGlobalSection\r\n");
        }

        text.Append("EndGlobal\r\n");
        return text.ToString();
    }

    /// <summary>
    /// Gets a path as the solution writes it: relative to its directory when they share a root, with backslashes.
    /// </summary>
    public static string Relative(string directory, string path)
    {
        string from = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                      + Path.DirectorySeparatorChar;
        string to = Path.GetFullPath(path);

        if (!string.Equals(Path.GetPathRoot(from), Path.GetPathRoot(to), StringComparison.OrdinalIgnoreCase))
        {
            return to.Replace('/', '\\');
        }

        string relative = Uri.UnescapeDataString(new Uri(from).MakeRelativeUri(new Uri(to)).ToString());
        return relative.Replace('/', '\\');
    }

    private static string IdOf(string directory, SolutionProject project)
    {
        if (project.IsNative
            && File.Exists(project.Path)
            && ProjectGuid.Match(File.ReadAllText(project.Path)) is { Success: true } match)
        {
            return match.Groups[1].Value.ToUpperInvariant();
        }

        return IdOf("project:" + Relative(directory, project.Path));
    }

    // The same name always gives the same identifier
    private static string IdOf(string key)
    {
        using var md5 = MD5.Create();
        byte[] bytes = md5.ComputeHash(Encoding.UTF8.GetBytes(key.ToUpperInvariant()));
        return new Guid(bytes).ToString("B").ToUpperInvariant();
    }
}
