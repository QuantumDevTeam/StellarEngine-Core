// ReSharper disable PropertyCanBeMadeInitOnly.Global

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;

namespace Stellar.Tools.Addons;

/// <summary>
/// One tool known to the user.
/// </summary>
public sealed class RegisteredTool
{
    /// <summary>Gets or sets the name it is called by.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets what was added, absolute: a <see cref="ToolDescriptor"/> file, a project, an assembly or a program.
    /// </summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>
    /// Finds what is run. A descriptor is read each time, so a change of it needs no second <c>add</c>.
    /// </summary>
    /// <returns>The project, the assembly or the program, absolute.</returns>
    /// <exception cref="ToolException">Thrown if it is not there.</exception>
    public string ResolveEntry()
    {
        string entry = IsDescriptor(Source) ? ToolDescriptor.Read(Source).Entry : Source;

        if (!File.Exists(entry))
        {
            throw new ToolException($"The tool '{Name}' has nothing to run: {entry} does not exist");
        }

        return entry;
    }

    /// <summary>
    /// Gets what the tool is for, if its descriptor can be read and says it.
    /// </summary>
    public string? Describe()
    {
        try
        {
            return IsDescriptor(Source) ? ToolDescriptor.Read(Source).Description : null;
        }
        catch (ToolException)
        {
            return null;
        }
    }

    internal static bool IsDescriptor(string path)
    {
        return path.EndsWith(ToolDescriptor.FileExtension, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// The content of <see cref="ToolRegistry.FileName"/>.
/// </summary>
public sealed class ToolRegistryFile
{
    /// <summary>The current schema.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Gets or sets the schema of the file.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Gets or sets the tools.</summary>
    public List<RegisteredTool> Tools { get; set; } = [];
}

/// <summary>
/// The tools a user added to <c>stellar</c>. They are kept in the folder of the user, next to the registry of
/// installations, and never in an installation: its root is a repository, and which tools somebody has is not a part
/// of it.
/// </summary>
/// <remarks>Only the path of a tool is kept. Nothing is copied, and nothing of the tool is changed.</remarks>
public sealed class ToolRegistry
{
    /// <summary>The registry file.</summary>
    public const string FileName = "tools.json";

    private static readonly Regex NamePattern = new("^[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Creates a registry kept in a folder. Nothing is read or created on disk.
    /// </summary>
    /// <param name="directory">The folder of the registry.</param>
    public ToolRegistry(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("The registry directory must not be empty", nameof(directory));
        }

        Directory = Path.GetFullPath(directory);
    }

    /// <summary>Gets the names a tool cannot have: the commands of <c>stellar tool</c> itself.</summary>
    public static IReadOnlyList<string> ReservedNames { get; } = ["add", "list", "remove"];

    /// <summary>Gets the folder of the registry.</summary>
    public string Directory { get; }

    /// <summary>Gets the registry file.</summary>
    public string File => Path.Combine(Directory, FileName);

    /// <summary>
    /// Gets the registry of the current user, in <see cref="InstallationRegistry.UserDirectory"/>.
    /// </summary>
    public static ToolRegistry ForCurrentUser()
    {
        return new ToolRegistry(InstallationRegistry.UserDirectory);
    }

    /// <summary>
    /// Reads the tools, by name. A missing registry is an empty one.
    /// </summary>
    public IReadOnlyList<RegisteredTool> List()
    {
        return Read().Tools;
    }

    /// <summary>
    /// Adds a tool. Adding the same one again changes nothing.
    /// </summary>
    /// <param name="path">
    /// A <see cref="ToolDescriptor"/> file, a project, an assembly, a program, or a folder with one of the first two.
    /// </param>
    /// <param name="name">The name to call it by. When omitted, the one the tool gives itself.</param>
    /// <returns>The tool.</returns>
    /// <exception cref="ToolException">Thrown if there is nothing to run, or the name is not free.</exception>
    public RegisteredTool Add(string path, string? name = null)
    {
        string source = Path.GetFullPath(path);
        if (System.IO.Directory.Exists(source))
        {
            source = ToolDescriptor.Find(source);
        }

        if (!System.IO.File.Exists(source))
        {
            throw new ToolException($"There is no tool at {source}");
        }

        var tool = new RegisteredTool { Name = name ?? NameOf(source), Source = source };
        CheckName(tool.Name);
        tool.ResolveEntry();

        ToolRegistryFile file = Read();
        RegisteredTool? existing = Find(file, tool.Name);
        if (existing is not null && !SamePath(existing.Source, source))
        {
            throw new ToolException(
                $"'{existing.Name}' is already {existing.Source}. "
                + $"'stellar tool remove {existing.Name}' frees the name, or give another one with --name");
        }

        if (existing is not null)
        {
            file.Tools.Remove(existing);
        }

        file.Tools.Add(tool);
        Write(file);
        return tool;
    }

    /// <summary>
    /// Forgets a tool. Its files stay.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <exception cref="ToolException">Thrown if there is no such tool.</exception>
    public void Remove(string name)
    {
        ToolRegistryFile file = Read();
        RegisteredTool tool = Find(file, name)
                              ?? throw new ToolException($"There is no tool '{name}', see 'stellar tool list'");

        file.Tools.Remove(tool);
        Write(file);
    }

    private static void CheckName(string name)
    {
        if (!NamePattern.IsMatch(name))
        {
            throw new ToolException(
                $"'{name}' cannot be the name of a tool: use letters, digits, '.', '_' and '-'. Give one with --name");
        }

        if (ReservedNames.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            throw new ToolException($"'{name}' is a command of 'stellar tool'. Give another name with --name");
        }
    }

    private static string NameOf(string source)
    {
        if (RegisteredTool.IsDescriptor(source))
        {
            return ToolDescriptor.Read(source).Name;
        }

        return (IsProject(source) ? CommandOf(source) : null) ?? Path.GetFileNameWithoutExtension(source);
    }

    /// <summary>
    /// The command a project calls itself, as written in it. A value made of other properties is not computed.
    /// </summary>
    private static string? CommandOf(string project)
    {
        try
        {
            var document = XDocument.Load(project);
            return new[] { "ToolCommandName", "AssemblyName" }
                .Select(property => document
                    .Descendants()
                    .FirstOrDefault(element => element.Name.LocalName == property)
                    ?.Value.Trim())
                .FirstOrDefault(value => !string.IsNullOrEmpty(value) && !value!.Contains("$("));
        }
        catch (XmlException exception)
        {
            throw new ToolException($"{project} is not a project: {exception.Message}", exception);
        }
    }

    internal static bool IsProject(string path)
    {
        return path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
    }

    private static RegisteredTool? Find(ToolRegistryFile file, string name)
    {
        return file.Tools.FirstOrDefault(tool => string.Equals(tool.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private static bool SamePath(string left, string right)
    {
        return string.Equals(left, right,
            Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private ToolRegistryFile Read()
    {
        return System.IO.File.Exists(File) ? StellarJson.Read<ToolRegistryFile>(File) : new ToolRegistryFile();
    }

    private void Write(ToolRegistryFile file)
    {
        file.SchemaVersion = ToolRegistryFile.CurrentSchemaVersion;
        file.Tools.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name));
        StellarJson.Write(File, file);
    }
}
