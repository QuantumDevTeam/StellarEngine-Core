using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Stellar.Kernel.Modules;

namespace Stellar.Tools.Modules;

/// <summary>
/// The defaults a module gets for what its descriptor leaves out. A module folder mirrors the core:
/// <code>
/// &lt;Id&gt;/
/// ├── &lt;Id&gt;.stellar.module
/// ├── src/Managed/&lt;Id&gt;/&lt;Id&gt;.csproj
/// ├── src/Native/...            native projects
/// ├── src/NativeInterop/...     wrappers of the native part
/// └── tests/...
/// </code>
/// </summary>
public static class ModuleConventions
{
    /// <summary>
    /// The folders native projects are taken from, in build order.
    /// </summary>
    public static readonly string[] NativeDirectories =
        [Path.Combine("src", "Native"), Path.Combine("src", "NativeInterop")];

    /// <summary>
    /// The folder test projects are taken from.
    /// </summary>
    public const string TestsDirectory = "tests";

    /// <summary>
    /// Gets the file name of the descriptor of a module.
    /// </summary>
    public static string DescriptorFileName(string id)
    {
        return id + ModuleDescriptor.FileExtension;
    }

    /// <summary>
    /// Finds the managed project of a module by the convention.
    /// </summary>
    /// <param name="directory">The module folder.</param>
    /// <param name="id">The module identifier.</param>
    /// <returns>The path relative to the folder, or <c>null</c> if the module has no managed project.</returns>
    public static string? FindManagedProject(string directory, string id)
    {
        string[] candidates =
        [
            Path.Combine("src", "Managed", id, id + ".csproj"),
            Path.Combine("src", id, id + ".csproj"),
            id + ".csproj"
        ];

        return candidates.FirstOrDefault(candidate => File.Exists(Path.Combine(directory, candidate)));
    }

    /// <summary>
    /// Finds the native projects of a module by the convention.
    /// </summary>
    /// <param name="directory">The module folder.</param>
    /// <returns>The paths relative to the folder, in build order.</returns>
    public static string[] FindNativeProjects(string directory)
    {
        return
        [
            .. NativeDirectories
                .SelectMany(folder => FindProjects(directory, folder, "*.vcxproj"))
        ];
    }

    /// <summary>
    /// The end of the name of the C++/CLI wrapper of a native part, as in <c>Stellar.Native.Core.Wrapper.Cli</c>.
    /// </summary>
    public const string CliWrapperSuffix = ".Wrapper.Cli";

    /// <summary>
    /// Finds the managed wrapper of the native part of a module: the C# project in <c>src/NativeInterop</c>, the
    /// classes over the P/Invoke exports, like <c>Stellar.Native.Core.Wrapper.Managed</c> of the core.
    /// </summary>
    /// <param name="directory">The module folder.</param>
    /// <returns>The path relative to the folder, or <c>null</c> if the module has none.</returns>
    public static string? FindManagedWrapper(string directory)
    {
        return FindProjects(directory, Path.Combine("src", "NativeInterop"), "*.csproj").FirstOrDefault();
    }

    /// <summary>
    /// Finds the C++/CLI wrapper among the native projects of a module.
    /// </summary>
    /// <param name="nativeProjects">The native projects.</param>
    /// <returns>Its project name, or <c>null</c> if the module has none.</returns>
    public static string? FindCliWrapper(IEnumerable<string> nativeProjects)
    {
        return nativeProjects
            .Select(Path.GetFileNameWithoutExtension)
            .FirstOrDefault(name => name!.EndsWith(CliWrapperSuffix, StringComparison.Ordinal));
    }

    /// <summary>
    /// Finds the test projects of a module by the convention.
    /// </summary>
    /// <param name="directory">The module folder.</param>
    /// <returns>The paths relative to the folder.</returns>
    public static string[] FindTestProjects(string directory)
    {
        return
        [
            .. FindProjects(directory, TestsDirectory, "*.csproj"),
            .. FindProjects(directory, TestsDirectory, "*.vcxproj")
        ];
    }

    private static string[] FindProjects(string directory, string folder, string pattern)
    {
        string root = Path.Combine(directory, folder);
        if (!Directory.Exists(root))
        {
            return [];
        }

        return
        [
            .. Directory
                .EnumerateFiles(root, pattern, SearchOption.AllDirectories)
                .Where(path => !IsBuildOutput(path))
                .Select(path =>
                    path
                        .Substring(directory.Length)
                        .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                .OrderBy(path => path, StringComparer.Ordinal)
        ];
    }

    private static bool IsBuildOutput(string path)
    {
        string[] parts = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts.Any(part =>
            part.Equals("bin", StringComparison.OrdinalIgnoreCase)
            || part.Equals("obj", StringComparison.OrdinalIgnoreCase));
    }
}
