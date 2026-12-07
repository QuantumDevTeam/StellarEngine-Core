using Stellar.Kernel.Configuration;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.LoggingSystem;

namespace {{ModuleId}};

/// <summary>
/// Starts {{ModuleId}} in an engine: the runtime calls <see cref="Run{TContext}"/> once the module is loaded,
/// <see cref="RequestStop{TContext}"/> when the engine stops, and <see cref="Dispose"/> last.
/// </summary>
/// <param name="configuration">The configuration of the application (<see cref="{{ModuleIdentifier}}Settings"/>).</param>
[StellarEntryPoint]
public sealed class {{ModuleIdentifier}}EntryPoint(RuntimeConfiguration configuration)
    : StellarEntryPoint({{ModuleIdentifier}}Module.Id, configuration)
{
    /// <inheritdoc />
    public override int Run<TContext>(ref readonly TContext context)
    {
        if (context.Services is null || context.Engine is null) return 1;

        var settings = new {{ModuleIdentifier}}Settings(RuntimeConfiguration);
        // #<{{Mark.WIP}}> what the module starts and publishes in context.Services, for this engine only

        foreach (string problem in settings.Problems) context.Logger?.Warning(problem);
        return 0;
    }

    /// <inheritdoc />
    public override void RequestStop<TContext>(ref readonly TContext context)
    {
        // #<{{Mark.WIP}}> take back what Run published (only if it is still ours), stop what it started
    }

    /// <inheritdoc />
    public override void Dispose()
    {
    }
}
