using Stellar.Kernel.Configuration;
using Stellar.Kernel.Configuration.Modules;
using Stellar.Runtime.Configuration;
using Stellar.Runtime.Modules;

namespace Stellar.Runtime.Tests;

public class ModuleConfigurationTests
{
    private static LoadedModule Module(string id, bool application = false)
    {
        // An assembly without a runtime configuration of its own
        return new LoadedModule(new RuntimeModuleData { Id = id }, typeof(ModuleConfigurationTests).Assembly, null,
            application);
    }

    [Fact]
    public void AModule_GetsTheIdentityOfTheGame_AndOnlyItsOwnSettings()
    {
        var application = new RuntimeConfiguration
        {
            ProjectName = "Game",
            CompanyName = "Studio",
            Settings = new Dictionary<string, string>
            {
                ["MainLoop"] = "false",
                ["Stellar.JobSystem:Threads"] = "3",
                ["Stellar.LoggingSystem:Level"] = "Info"
            }
        };

        RuntimeConfiguration jobs =
            ModuleConfiguration.For(application, Module("Stellar.JobSystem"), new RuntimeConfigurationLocator());

        jobs.ProjectName.Should().Be("Game");
        jobs.CompanyName.Should().Be("Studio");
        jobs.Settings.Should().ContainSingle().Which.Should().Be(new KeyValuePair<string, string>("Threads", "3"));
        jobs.Settings.ContainsKey("threads").Should().BeTrue("names do not tell case apart");

        ModuleConfiguration
            .For(application, Module("Game", true), new RuntimeConfigurationLocator())
            .Should()
            .BeSameAs(application);
    }
}
