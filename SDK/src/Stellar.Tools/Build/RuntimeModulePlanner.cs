using System;
using System.Collections.Generic;
using System.Linq;

using Stellar.Kernel.Configuration.Modules;
using Stellar.Kernel.Modules;
using Stellar.Tools.Modules;

namespace Stellar.Tools.Build;

/// <summary>
/// A module of the catalog, as the build sees it.
/// </summary>
/// <param name="Id">The identifier.</param>
/// <param name="Level">The level.</param>
/// <param name="Version">The version.</param>
/// <param name="Dependencies">The modules it depends on directly.</param>
public sealed record CatalogModule(string Id, ModuleLevel Level, string? Version, IReadOnlyList<string> Dependencies)
{
    /// <summary>
    /// Gets the modules it starts after, when the application has them. They are not brought in by it.
    /// </summary>
    public IReadOnlyList<string> After { get; init; } = [];
}

/// <summary>
/// Decides which modules an application loads, and in which order: everything it depends on, directly or not, every
/// module after the ones it depends on or starts after, lower levels first (<see cref="ModuleGraph"/>).
/// </summary>
public static class RuntimeModulePlanner
{
    private static IReadOnlyList<RuntimeModuleData> Order(Dictionary<string, CatalogModule> modules)
    {
        var descriptors = modules.Values.ToDictionary(
            module => module.Id,
            module => new ModuleDescriptor
            {
                Id = module.Id,
                Version = module.Version,
                Level = module.Level,
                Dependencies = [.. module.Dependencies.Where(modules.ContainsKey)],
                After = [.. module.After]
            },
            StringComparer.Ordinal);

        ModuleGraphResult result = ModuleGraph.Sort(descriptors);
        if (!result.IsValid)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors));
        }

        return
        [
            .. result.LoadOrder
                .Select(module => new RuntimeModuleData
                {
                    Id = module.Id,
                    Version = module.Version,
                    Level = module.Level,
                    Dependencies = module.Dependencies,
                    After = module.After
                })
        ];
    }

    /// <summary>
    /// Plans the modules of an application.
    /// </summary>
    /// <param name="catalog">The modules of the installation.</param>
    /// <param name="roots">The modules the application depends on directly.</param>
    /// <param name="unknown">The modules named somewhere that the catalog does not have.</param>
    /// <returns>The modules in load order.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the modules depend on each other in a cycle.</exception>
    public static IReadOnlyList<RuntimeModuleData> Plan(
        IEnumerable<CatalogModule> catalog, IEnumerable<string> roots,
        out IReadOnlyList<string> unknown)
    {
        Dictionary<string, CatalogModule> known = new(StringComparer.Ordinal);
        foreach (CatalogModule module in catalog)
        {
            known[module.Id] = module;
        }

        SortedSet<string> missing = new(StringComparer.Ordinal);
        Dictionary<string, CatalogModule> needed = new(StringComparer.Ordinal);
        Stack<string> pending = new(roots.Distinct(StringComparer.Ordinal));

        while (pending.Count > 0)
        {
            string id = pending.Pop();
            if (needed.ContainsKey(id))
            {
                continue;
            }

            if (!known.TryGetValue(id, out CatalogModule? module))
            {
                missing.Add(id);
                continue;
            }

            needed[id] = module;
            foreach (string dependency in module.Dependencies)
            {
                pending.Push(dependency);
            }
        }

        unknown = [.. missing];
        return Order(needed);
    }
}
