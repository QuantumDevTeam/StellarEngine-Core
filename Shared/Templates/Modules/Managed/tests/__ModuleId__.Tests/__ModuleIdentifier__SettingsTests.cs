using Stellar.Kernel.Configuration;

namespace {{ModuleId}}.Tests;

public sealed class {{ModuleIdentifier}}SettingsTests
{
    private static {{ModuleIdentifier}}Settings Read(params (string Name, string Value)[] settings)
    {
        return new {{ModuleIdentifier}}Settings(new RuntimeConfiguration
            { Settings = settings.ToDictionary(it => it.Name, it => it.Value) });
    }

    // #<{{Mark.WIP}}> examples to replace, with the settings they test
    [Fact]
    public void AMissingSetting_HasItsDefault()
    {
        {{ModuleIdentifier}}Settings settings = Read();

        settings.Example.Should().Be(1);
        settings.Problems.Should().BeEmpty();
    }

    [Fact]
    public void ASetting_IsRead_WhateverTheCaseOfItsName()
    {
        Read((({{ModuleIdentifier}}Settings.ExampleName).ToLowerInvariant(), " 4 ")).Example.Should().Be(4);
    }

    [Fact]
    public void ABadSetting_IsTold_AndKeepsItsDefault()
    {
        {{ModuleIdentifier}}Settings settings = Read(({{ModuleIdentifier}}Settings.ExampleName, "four"));

        settings.Example.Should().Be(1);
        settings.Problems.Should().ContainSingle();
    }
}
