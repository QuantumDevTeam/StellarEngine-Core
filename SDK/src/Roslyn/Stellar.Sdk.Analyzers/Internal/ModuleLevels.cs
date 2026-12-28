using System;

using Stellar.Kernel.Modules;

namespace Stellar.Sdk.Analyzers.Internal;

/// <summary>
/// Reads the level of a project from what the SDK writes about it. The levels and their rules are those of the Kernel
/// (<see cref="ModuleLevel"/>, <see cref="ModuleRules"/>), compiled in from its sources.
/// </summary>
internal static class ModuleLevels
{
    /// <summary>
    /// The level of a name, or <c>null</c> if there is no such level.
    /// </summary>
    public static ModuleLevel? Parse(string? name)
    {
        return Enum.TryParse(name, out ModuleLevel level) && Enum.IsDefined(typeof(ModuleLevel), level)
            ? level
            : null;
    }

    /// <summary>
    /// The level of a project that is not a module of the catalog, from what it says it is.
    /// </summary>
    public static ModuleLevel? FromUsage(string? usage)
    {
        return usage switch
        {
            "EngineCore" => ModuleLevel.Core,
            "EngineCoreModule" => ModuleLevel.CoreModule,
            "EngineModule" => ModuleLevel.HighLevel,
            "Module" or "ExecutableModule" => ModuleLevel.EndPoint,
            _ => null
        };
    }
}
