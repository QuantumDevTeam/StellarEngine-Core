using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Stellar.Kernel.Configuration.Manifest;
using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;
using Stellar.Tools.Manifests;

namespace Stellar.Tools.Modules;

/// <summary>
/// What removing a module from an installation takes away.
/// </summary>
/// <param name="Id">The module.</param>
/// <param name="Directory">Its folder, if it has one here.</param>
/// <param name="DeletesFolder">Whether the files go too: the folder, the build output and the packages. Only when asked.</param>
/// <param name="BuildOutput">The folders of its projects in artifacts/bin and artifacts/obj; deleted with the files.</param>
/// <param name="Packages">Its packages in the local feed; deleted with the files.</param>
public sealed record ModuleRemoval(
    string Id,
    string? Directory,
    bool DeletesFolder,
    IReadOnlyList<string> BuildOutput,
    IReadOnlyList<string> Packages);

/// <summary>
/// Removes a module from an installation. By default it only forgets it: its entry of the manifest goes, and the
/// catalog is written without it; nothing on the disk is touched. With the files, its folder, its build output and its
/// packages go too. A module of modules/ is found again by its folder, so it can only be forgotten with its files:
/// <c>stellar modules disable</c> keeps it on the disk and out of the catalog. <c>stellar modules reset</c> only drops
/// what the manifest changes.
/// </summary>
public static class ModuleRemover
{
    /// <summary>
    /// Works out what removing a module takes away, without touching anything.
    /// </summary>
    /// <param name="installation">The installation.</param>
    /// <param name="id">The module.</param>
    /// <param name="deleteFiles">Also delete its folder, its build output and its packages.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ToolException">Thrown if the installation does not know the module, another depends on it, or
    /// it is in modules/ and its files are to stay (it would be found again).</exception>
    public static ModuleRemoval Plan(StellarInstallation installation, string id, bool deleteFiles = false)
    {
        EngineManifest manifest = EngineManifestStore.Load(installation.EngineManifest);
        ModuleOverride? entry = manifest.Modules.FirstOrDefault(module => module.Id == id);

        string? directory = entry?.Path is { Length: > 0 } path ? installation.Resolve(path) : null;
        if (directory is null || !Directory.Exists(directory))
        {
            directory = ModuleDiscovery
                .Discover(installation, manifest.Discovery)
                .Where(file => Path.GetFileName(file) == ModuleConventions.DescriptorFileName(id))
                .Select(Path.GetDirectoryName)
                .FirstOrDefault();
        }

        if (entry is null && directory is null)
        {
            throw new ToolException($"The installation has no module {id}");
        }

        ModuleResolution resolution = ModuleResolver.Resolve(installation, manifest);
        List<string> dependents =
        [
            .. resolution
                .Modules
                .Where(module => module.Id != id && module.Descriptor.Dependencies.Contains(id))
                .Select(module => module.Id)
        ];
        if (dependents.Count > 0)
        {
            throw new ToolException($"{id} cannot go: {string.Join(", ", dependents)} depend on it");
        }

        // Discovery finds a folder of modules/ again at the next sync: forgetting it alone means nothing
        bool discovered = directory is not null
                          && Directory.Exists(directory)
                          && IsUnder(directory, installation.Modules);
        if (discovered && !deleteFiles)
        {
            throw new ToolException(
                $"{id} is in {directory}, and the installation finds every module there: 'stellar modules disable {id}' keeps it "
                + $"on the disk and out of the catalog, 'stellar modules remove {id} --delete-files' deletes it");
        }

        bool deletesFolder = deleteFiles && directory is not null;

        List<string?> projects = directory is null || !Directory.Exists(directory)
            ? []
            :
            [
                .. Directory
                    .EnumerateFiles(directory, "*.*proj", SearchOption.AllDirectories)
                    .Where(file => file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                                   || file.EndsWith(".vcxproj", StringComparison.OrdinalIgnoreCase))
                    .Select(Path.GetFileNameWithoutExtension)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
            ];

        // A managed project builds into <name>-<wrapper> next to the engine, a native one into <name>
        List<string> output =
        [
            .. new[] { installation.ArtifactsBin, installation.ArtifactsObj }
                .Where(Directory.Exists)
                .SelectMany(root => Directory.EnumerateDirectories(root))
                .Where(folder => projects.Any(project =>
                    string.Equals(Path.GetFileName(folder), project, StringComparison.OrdinalIgnoreCase)
                    || Path.GetFileName(folder).StartsWith(project + "-", StringComparison.OrdinalIgnoreCase)))
                .OrderBy(folder => folder, StringComparer.Ordinal)
        ];

        List<string> packages = Directory.Exists(installation.Packages)
            ?
            [
                .. Directory
                    .EnumerateFiles(installation.Packages, id + ".*.nupkg")
                    .Where(file => char.IsDigit(Path.GetFileName(file)[id.Length + 1]))
                    .OrderBy(file => file, StringComparer.Ordinal)
            ]
            : [];

        return new ModuleRemoval(id, directory, deletesFolder, output, packages);
    }

    /// <summary>
    /// Carries out a removal, then writes the catalog again.
    /// </summary>
    /// <param name="installation">The installation.</param>
    /// <param name="removal">What to take away, from <see cref="Plan"/>.</param>
    /// <param name="logger">The output.</param>
    public static void Apply(StellarInstallation installation, ModuleRemoval removal, IToolLogger logger)
    {
        EngineManifest manifest = EngineManifestStore.Load(installation.EngineManifest);
        if (manifest.Modules.Any(module => module.Id == removal.Id))
        {
            manifest.Modules = [.. manifest.Modules.Where(module => module.Id != removal.Id)];
            EngineManifestStore.Save(installation.EngineManifest, manifest);
            logger.Info($"{removal.Id}: its entry of the manifest is gone");
        }

        if (removal.DeletesFolder)
        {
            foreach (string folder in removal.BuildOutput.Where(Directory.Exists))
            {
                Directory.Delete(folder, true);
            }

            foreach (string package in removal.Packages.Where(File.Exists))
            {
                File.Delete(package);
            }

            if (removal.Directory is { } directory && Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
                logger.Info($"{removal.Id}: {directory} deleted, with its build output and packages");
            }
        }
        else if (removal.Directory is { } kept)
        {
            logger.Info(
                $"{removal.Id}: {kept} stays where it is, the installation no longer knows it ('modules add' brings it back)");
        }

        ModuleSynchronizer.Synchronize(installation, logger);
    }

    private static bool IsUnder(string path, string directory)
    {
        string prefix = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
