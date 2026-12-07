using Stellar.Core.EntryPoints;
using Stellar.Core.Services;
using Stellar.Kernel.Configuration;
using Stellar.Kernel.EntryPoint;

namespace {{ModuleId}}.Tests;

public sealed class EntryPointTests
{
    private readonly ServiceCatalog _services = new();

    private static {{ModuleIdentifier}}EntryPoint Make(params (string Name, string Value)[] settings)
    {
        return new {{ModuleIdentifier}}EntryPoint(new RuntimeConfiguration
            { Settings = settings.ToDictionary(it => it.Name, it => it.Value) });
    }

    private static void Stop({{ModuleIdentifier}}EntryPoint entryPoint)
    {
        var context = new StopContext(null, StopReason.Regular);
        entryPoint.RequestStop(in context);
        entryPoint.Dispose();
    }

    [Fact]
    public void Run_InAnEngine_Starts_AndStop_TakesEverythingBack()
    {
        // #<{{Mark.WIP}}> check what the module publishes, then that it is taken back
        {{ModuleIdentifier}}EntryPoint entryPoint = Make();
        var context = new RunContext(null, services: _services, engine: Stub.Engine());
        entryPoint.Run(in context).Should().Be(0);

        Stop(entryPoint);
        _services.Count.Should().Be(0);
    }

    [Fact]
    public void Run_OutsideAnEngine_DoesNotStart_AndStillStops()
    {
        {{ModuleIdentifier}}EntryPoint entryPoint = Make();
        var nothing = new RunContext(null);

        entryPoint.Run(in nothing).Should().NotBe(0);

        // A stop without a start is still a stop: nothing may throw
        Stop(entryPoint);
    }
}
