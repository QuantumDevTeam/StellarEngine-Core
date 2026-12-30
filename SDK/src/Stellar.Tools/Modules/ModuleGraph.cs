using System;
using System.Collections.Generic;
using System.Linq;

using Stellar.Kernel.Modules;

namespace Stellar.Tools.Modules;

/// <summary>
/// The result of analyzing a set of modules.
/// </summary>
/// <param name="LoadOrder">The modules in dependency order. Empty when <paramref name="Errors"/> is not.</param>
/// <param name="Errors">What is wrong with the set.</param>
public sealed record ModuleGraphResult(IReadOnlyList<ModuleDescriptor> LoadOrder, IReadOnlyList<string> Errors)
{
    /// <summary>
    /// Gets a value indicating whether the set of modules is consistent.
    /// </summary>
    public bool IsValid => Errors.Count == 0;
}

/// <summary>
/// Checks the architecture rules of a set of modules and computes their load order.
/// </summary>
public static class ModuleGraph
{
    /// <summary>
    /// Names the modules that start before a module: its dependencies and the ones of <c>After</c> that are there.
    /// Each once, since the sort counts them.
    /// </summary>
    private static IEnumerable<string> StartsAfter(ModuleDescriptor module, Dictionary<string, ModuleDescriptor> byId)
    {
        return module
            .Dependencies
            .Concat(module.After)
            .Distinct()
            .Where(byId.ContainsKey);
    }

    /// <summary>
    /// Analyzes a set of modules. Checks for duplicates, unknown dependencies, cycles and for the level rules:
    /// <see cref="ModuleRules"/> says what a module may depend on, and it starts after no higher one.
    /// </summary>
    /// <param name="modules">The modules.</param>
    /// <returns>The load order, or the list of problems.</returns>
    public static ModuleGraphResult Analyze(IEnumerable<ModuleDescriptor> modules)
    {
        List<string> errors = [];
        Dictionary<string, ModuleDescriptor> byId = new(StringComparer.Ordinal);

        foreach (ModuleDescriptor module in modules)
        {
            if (string.IsNullOrWhiteSpace(module.Id))
            {
                errors.Add("A module has no Id");
            }
            else if (byId.ContainsKey(module.Id))
            {
                errors.Add($"Module {module.Id} is declared twice");
            }
            else
            {
                byId.Add(module.Id, module);
            }
        }

        foreach (ModuleDescriptor module in byId.Values)
        foreach (string dependencyId in module.Dependencies)
        {
            if (!byId.TryGetValue(dependencyId, out ModuleDescriptor? dependency))
            {
                errors.Add($"{module.Id} depends on unknown module {dependencyId}");
            }
            else if (!ModuleRules.MayDependOn(module.Level, dependency.Level))
            {
                errors.Add($"{module.Id} ({module.Level}) must not depend on {dependencyId} ({dependency.Level})");
            }
        }

        foreach (ModuleDescriptor module in byId.Values)
        foreach (string earlierId in module.After)
        {
            if (byId.TryGetValue(earlierId, out ModuleDescriptor? earlier) && earlier.Level > module.Level)
            {
                errors.Add($"{module.Id} ({module.Level}) cannot start after {earlierId} ({earlier.Level})");
            }
        }

        if (errors.Count != 0)
        {
            return new ModuleGraphResult([], errors);
        }

        return Sort(byId);
    }

    /// <summary>
    /// Orders modules: each after the ones it depends on and the ones of <c>After</c>, then by level, then by name.
    /// The only place that decides it, for the installation and for an application. Names that are not in the set are
    /// left out, the rules are not checked.
    /// </summary>
    internal static ModuleGraphResult Sort(Dictionary<string, ModuleDescriptor> byId)
    {
        var pendingDependencies =
            byId.Values.ToDictionary(module => module.Id, module => StartsAfter(module, byId).Count());
        var dependents = byId.Keys.ToDictionary(id => id, _ => new List<string>());

        foreach (ModuleDescriptor module in byId.Values)
        foreach (string dependencyId in StartsAfter(module, byId))
        {
            dependents[dependencyId].Add(module.Id);
        }

        // Ties are broken by level and then by name, so the order never depends on the manifest layout.
        SortedSet<ModuleDescriptor> ready = new(
            byId.Values.Where(module => pendingDependencies[module.Id] == 0),
            Comparer<ModuleDescriptor>.Create(CompareForLoading));

        List<ModuleDescriptor> order = new(byId.Count);

        while (ready.Count != 0)
        {
            ModuleDescriptor next = ready.Min!;
            ready.Remove(next);
            order.Add(next);

            foreach (string dependentId in dependents[next.Id])
            {
                if (--pendingDependencies[dependentId] == 0)
                {
                    ready.Add(byId[dependentId]);
                }
            }
        }

        if (order.Count == byId.Count)
        {
            return new ModuleGraphResult(order, []);
        }

        IOrderedEnumerable<string> cycle = pendingDependencies
            .Where(pair => pair.Value > 0)
            .Select(pair => pair.Key)
            .OrderBy(id => id, StringComparer.Ordinal);
        return new ModuleGraphResult(
            [],
            [$"Dependency cycle between: {string.Join(", ", cycle)}"]);
    }

    private static int CompareForLoading(ModuleDescriptor left, ModuleDescriptor right)
    {
        int byLevel = left.Level.CompareTo(right.Level);
        return byLevel != 0 ? byLevel : string.CompareOrdinal(left.Id, right.Id);
    }
}
