namespace Stellar.Kernel.Modules;

/// <summary>
/// Architectural level of a module. What a module of a level may depend on: <see cref="ModuleRules"/>.
/// </summary>
/// <remarks>
/// See Docs/Architecture/Core.md. The runtime loads and drives the modules above it, but does not depend on them: it
/// knows only the contracts of the Kernel.
/// </remarks>
public enum ModuleLevel
{
    /// <summary>Level 0: the contract layer.</summary>
    Kernel = 0,

    /// <summary>Level 1: Stellar.Core, the implementation of the basic concepts.</summary>
    Core = 1,

    /// <summary>Level 2: Stellar.Runtime, loading and lifecycle control.</summary>
    Runtime = 2,

    /// <summary>Level 3: independent core systems (logging, events, jobs, files, time).</summary>
    CoreModule = 3,

    /// <summary>Level 4: High-Level Modules (graphics, physics, UI, networking).</summary>
    HighLevel = 4,

    /// <summary>Level 5: the end user of the engine - a game, an editor, a custom module.</summary>
    EndPoint = 5
}
