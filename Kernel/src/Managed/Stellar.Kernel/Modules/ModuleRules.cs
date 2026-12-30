using System;
using System.Collections.Generic;

namespace Stellar.Kernel.Modules;

/// <summary>
/// The rules of the architecture: what a module may depend on, and which modules are the core itself.
/// </summary>
/// <remarks>
/// The only place they are written in. The analyzers run inside the compiler and cannot reference the Kernel: they
/// compile this file and <see cref="ModuleLevel"/> from here.
/// </remarks>
public static class ModuleRules
{
    /// <summary>
    /// Gets the modules of the core. Projects get them implicitly, and no installation or solution may declare them.
    /// </summary>
    public static IReadOnlyList<string> CoreModules { get; } = ["Stellar.Kernel", "Stellar.Core", "Stellar.Runtime"];

    /// <summary>
    /// Gets whether a module is a part of the core.
    /// </summary>
    /// <param name="id">The identifier of the module.</param>
    public static bool IsCore(string id)
    {
        foreach (string module in CoreModules)
        {
            if (string.Equals(module, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether a module of one level may depend on a module of another: only on a strictly lower one, except that
    /// an end point may build on another, as a game does on its own modules.
    /// </summary>
    /// <param name="level">The level of the module.</param>
    /// <param name="dependency">The level of the module it depends on.</param>
    public static bool MayDependOn(ModuleLevel level, ModuleLevel dependency)
    {
        return dependency < level
               || (level == ModuleLevel.EndPoint && dependency == ModuleLevel.EndPoint);
    }
}
