using System.IO;
using System.Linq;

using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;

namespace Stellar.Tools.Addons;

/// <summary>
/// What a tool says about itself, in a <c>&lt;Name&gt;.stellar.tool</c> file of its repository. The file is a
/// convenience: a tool without one is added by its project or its program.
/// </summary>
/// <remarks>
/// What <see cref="Entry"/> leads to is either a program or a library with an <see cref="ITool"/>. A program needs no
/// contract: it gets its arguments as they were typed, the current directory and the standard streams of
/// <c>stellar</c>, and its exit code becomes the one of <c>stellar</c>.
/// </remarks>
public sealed class ToolDescriptor
{
    /// <summary>The extension of the file.</summary>
    public const string FileExtension = ".stellar.tool";

    /// <summary>Gets or sets the name it is called by: <c>stellar tool &lt;Name&gt;</c>.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets what the tool is for, in one sentence.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets what is run, relative to the folder of the descriptor: a project (<c>.csproj</c>), an assembly
    /// (<c>.dll</c>) or a program.
    /// </summary>
    public string Entry { get; set; } = string.Empty;

    /// <summary>
    /// Reads a descriptor.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>The descriptor, with an absolute <see cref="Entry"/>.</returns>
    /// <exception cref="ToolException">Thrown if the file is missing, malformed or lacks a required field.</exception>
    public static ToolDescriptor Read(string path)
    {
        ToolDescriptor descriptor = StellarJson.Read<ToolDescriptor>(path);

        if (string.IsNullOrWhiteSpace(descriptor.Name))
        {
            throw new ToolException($"{path} has no Name");
        }

        if (string.IsNullOrWhiteSpace(descriptor.Entry))
        {
            throw new ToolException($"{path} has no Entry: the project or the program to run");
        }

        descriptor.Entry = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,
            descriptor.Entry));
        return descriptor;
    }

    /// <summary>
    /// Finds what a folder offers as a tool: its descriptor, otherwise its only project.
    /// </summary>
    /// <param name="directory">The folder.</param>
    /// <returns>The descriptor file or the project.</returns>
    /// <exception cref="ToolException">Thrown if there is nothing to take, or more than one.</exception>
    public static string Find(string directory)
    {
        foreach (string extension in new[] { FileExtension, ".csproj" })
        {
            string[] files = Directory.GetFiles(directory, "*" + extension, SearchOption.TopDirectoryOnly);

            if (files.Length == 1)
            {
                return files[0];
            }

            if (files.Length > 1)
            {
                throw new ToolException(
                    $"{directory} holds several tools, name one: {string.Join(", ", files.Select(Path.GetFileName))}");
            }
        }

        throw new ToolException($"{directory} is not a tool: it has no {FileExtension} file and no project");
    }
}
