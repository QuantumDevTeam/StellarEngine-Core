using Stellar.Kernel.Configuration.Manifest;
using Stellar.Kernel.Modules;
using Stellar.Tools.Building;
using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;
using Stellar.Tools.Manifests;
using Stellar.Tools.Modules;

namespace Stellar.Tools.Tests;

/// <summary>
/// A throwaway checkout of the core, installed: just enough of it for the tools to accept it.
/// </summary>
internal static class FakeCore
{
    public static StellarInstallation Create(TempDirectory directory)
    {
        directory.Write("Shared/Build/Stellar.Versions.props", "<Project/>");
        directory.Write("Shared/Templates/Installation/modules/Directory.Build.props", "isolation");
        return new StellarInstallation(directory.Path);
    }

    public static StellarInstallation Installed(TempDirectory directory, EngineManifest? manifest = null)
    {
        StellarInstallation installation = Create(directory);
        EngineManifestStore.Save(installation.EngineManifest,
            manifest ?? new EngineManifest { OrchesterVersion = "0.7.0" });
        return installation;
    }

    public static string Module(
        TempDirectory directory, string folder, string id, string json = "",
        bool withProject = true)
    {
        string body = json.Length == 0 ? string.Empty : ", " + json;
        directory.Write($"{folder}/{id}.stellar.module", $$"""{ "Id": "{{id}}"{{body}} }""");

        if (withProject)
        {
            directory.Write($"{folder}/src/Managed/{id}/{id}.csproj", "<Project/>");
        }

        return Path.Combine(directory.Path, folder);
    }
}

public class ModuleDiscoveryTests
{
    [Fact]
    public void Discover_FindsModulesUpToTheDepth_AndNotInsideModules()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);

        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A");
        FakeCore.Module(directory, "modules/Group/Stellar.B", "Stellar.B");
        FakeCore.Module(directory, "modules/Stellar.A/inner/Stellar.C", "Stellar.C");
        FakeCore.Module(directory, "modules/One/Two/Stellar.D", "Stellar.D");
        FakeCore.Module(directory, "modules/.hidden/Stellar.E", "Stellar.E");

        IEnumerable<string?> found = ModuleDiscovery
            .Discover(installation, new ModuleDiscoverySettings())
            .Select(Path.GetFileName);

        found.Should().BeEquivalentTo(["Stellar.A.stellar.module", "Stellar.B.stellar.module"]);
    }

    [Fact]
    public void Discover_CanBeSwitchedOff()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A");

        ModuleDiscovery.Discover(installation, new ModuleDiscoverySettings { Enabled = false }).Should().BeEmpty();
    }

    [Fact]
    public void Descriptor_MustBeNamedAfterItsModule()
    {
        using var directory = new TempDirectory();
        string path = directory.Write("Stellar.A.stellar.module", """{ "Id": "Stellar.B" }""");

        Func<ModuleDescriptor> action = () => ModuleDescriptorFile.Read(path);

        action.Should().Throw<ToolException>().WithMessage("*Stellar.B.stellar.module*");
    }

    [Fact]
    public void Conventions_FindTheProjectsOfAModule()
    {
        using var directory = new TempDirectory();
        directory.Write("src/Managed/Stellar.A/Stellar.A.csproj", "<Project/>");
        directory.Write("src/Native/Stellar.Native.A/Stellar.Native.A.vcxproj", "<Project/>");
        directory.Write("src/NativeInterop/Stellar.A.Wrapper/Stellar.A.Wrapper.vcxproj", "<Project/>");
        directory.Write("src/Native/Stellar.Native.A/obj/Ignored.vcxproj", "<Project/>");
        directory.Write("tests/Stellar.A.Tests/Stellar.A.Tests.csproj", "<Project/>");

        ModuleConventions
            .FindManagedProject(directory.Path, "Stellar.A")
            .Should()
            .Be(Path.Combine("src", "Managed", "Stellar.A", "Stellar.A.csproj"));
        ModuleConventions
            .FindNativeProjects(directory.Path)
            .Select(Path.GetFileName)
            .Should()
            .Equal("Stellar.Native.A.vcxproj", "Stellar.A.Wrapper.vcxproj");
        ModuleConventions.FindTestProjects(directory.Path).Should().ContainSingle();
    }
}

public class ModuleResolverTests
{
    [Fact]
    public void Resolve_FillsTheDefaults()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A");

        ResolvedModule module = ModuleResolver
            .Resolve(installation, new EngineManifest())
            .Modules.Should()
            .ContainSingle()
            .Subject;

        module.Source.Should().Be(ModuleSource.Discovered);
        module.Descriptor.Version.Should().Be(StellarVersions.Engine);
        module.Descriptor.Level.Should().Be(ModuleLevel.HighLevel);
        module.ProjectPath.Should().EndWith(Path.Combine("src", "Managed", "Stellar.A", "Stellar.A.csproj"));
    }

    [Fact]
    public void TheCatalog_NamesAfter_AndTheManifestMayReplaceIt()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A", """ "After": ["Stellar.B"] """);

        ModuleCatalogGenerator
            .Render(ModuleResolver.Resolve(installation, new EngineManifest()).Modules)
            .Should()
            .Contain("After=\"Stellar.B\"");

        var manifest = new EngineManifest { Modules = [new ModuleOverride { Id = "Stellar.A", After = [] }] };
        ModuleCatalogGenerator
            .Render(ModuleResolver.Resolve(installation, manifest).Modules)
            .Should()
            .NotContain("After=");
    }

    [Fact]
    public void Resolve_KeepsAfter()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A", """ "After": ["Stellar.B", "Stellar.C"] """);

        ModuleResolution resolution = ModuleResolver.Resolve(installation, new EngineManifest());

        resolution.Errors.Should().BeEmpty("a module it starts after may be missing");
        resolution.Modules.Single().Descriptor.After.Should().Equal("Stellar.B", "Stellar.C");
    }

    [Fact]
    public void Resolve_TheManifestWinsOverTheDescriptor()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A", """ "Version": "1.0.0", "Level": "CoreModule" """);

        var manifest = new EngineManifest
        {
            Modules = [new ModuleOverride { Id = "Stellar.A", Version = "2.0.0", Link = ModuleLink.Package }]
        };

        ResolvedModule module = ModuleResolver.Resolve(installation, manifest).Modules.Single();

        module.Descriptor.Version.Should().Be("2.0.0");
        module.Descriptor.Level.Should().Be(ModuleLevel.CoreModule);
        module.Link.Should().Be(ModuleLink.Package);
    }

    [Fact]
    public void Resolve_AModuleWhoseFolderIsGone_IsLeftOut_AndTheOthersStillResolve()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A");

        var manifest = new EngineManifest
        {
            Modules =
            [
                new ModuleOverride { Id = "QDev.Gone", Path = Path.Combine(directory.Path, "elsewhere", "QDev.Gone") }
            ]
        };

        ModuleResolution resolution = ModuleResolver.Resolve(installation, manifest);

        resolution.IsValid.Should().BeTrue();
        resolution.Modules.Select(module => module.Id).Should().Equal("Stellar.A");
        resolution.Warnings.Should().ContainSingle().Which.Should().Contain("stellar modules reset QDev.Gone");
    }

    [Fact]
    public void Resolve_AFolderOfTheManifestWithoutTheDescriptor_IsStillAnError()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        directory.Write("elsewhere/QDev.Broken/readme.txt", "no descriptor");

        var manifest = new EngineManifest
        {
            Modules =
            [
                new ModuleOverride
                    { Id = "QDev.Broken", Path = Path.Combine(directory.Path, "elsewhere", "QDev.Broken") }
            ]
        };

        ModuleResolver.Resolve(installation, manifest).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Resolve_AFolderOfTheManifestWinsOverADiscoveredOne()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A");
        string external = FakeCore.Module(directory, "work/Stellar.A", "Stellar.A");

        var manifest = new EngineManifest { Modules = [new ModuleOverride { Id = "Stellar.A", Path = external }] };

        ResolvedModule module = ModuleResolver.Resolve(installation, manifest).Modules.Single();

        module.Source.Should().Be(ModuleSource.External);
        module.Directory.Should().Be(Path.GetFullPath(external));
    }

    [Fact]
    public void Resolve_DisabledModules_AndWhoDependsOnThem()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A", """ "Level": "CoreModule" """);
        FakeCore.Module(directory, "modules/Stellar.B", "Stellar.B", """ "Dependencies": ["Stellar.A"] """);

        var manifest = new EngineManifest { Modules = [new ModuleOverride { Id = "Stellar.A", Enabled = false }] };

        ModuleResolution resolution = ModuleResolver.Resolve(installation, manifest);

        resolution.Disabled.Should().Equal("Stellar.A");
        resolution.Errors.Should().ContainSingle().Which.Should().Contain("turned off");
    }

    [Fact]
    public void Resolve_APackageOnlyModuleNeedsAVersion()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);

        ModuleResolution withoutVersion = ModuleResolver.Resolve(installation,
            new EngineManifest { Modules = [new ModuleOverride { Id = "Stellar.P" }] });
        ModuleResolution withVersion = ModuleResolver.Resolve(installation,
            new EngineManifest { Modules = [new ModuleOverride { Id = "Stellar.P", Version = "1.0.0" }] });

        withoutVersion.Errors.Should().ContainSingle().Which.Should().Contain("Version");
        withVersion
            .Modules.Single()
            .Should()
            .Match<ResolvedModule>(module =>
                module.Source == ModuleSource.Package && module.Link == ModuleLink.Package);
    }

    [Fact]
    public void Resolve_RejectsDuplicatesAndTheCore()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        FakeCore.Module(directory, "modules/One/Stellar.A", "Stellar.A");
        FakeCore.Module(directory, "modules/Two/Stellar.A", "Stellar.A");
        FakeCore.Module(directory, "modules/Stellar.Core", "Stellar.Core");

        IReadOnlyList<string> errors = ModuleResolver.Resolve(installation, new EngineManifest()).Errors;

        errors
            .Should()
            .Contain(error => error.Contains("found twice"))
            .And
            .Contain(error => error.Contains("part of the core"));
    }

    [Fact]
    public void Resolve_ImplicitDependenciesAreDropped()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Create(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A", """ "Dependencies": ["Stellar.Core"] """);

        ModuleResolution resolution = ModuleResolver.Resolve(installation, new EngineManifest());

        resolution.Modules.Single().Descriptor.Dependencies.Should().BeEmpty();
        resolution.Warnings.Should().ContainSingle().Which.Should().Contain("implicit");
    }
}

public class ModuleSynchronizerTests
{
    [Fact]
    public void Synchronize_WritesTheCatalog_ThatTellsAModuleWhoItIs()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A", """ "Level": "CoreModule", "Version": "1.2.3" """);
        FakeCore.Module(directory, "modules/Stellar.B", "Stellar.B",
            """ "Dependencies": ["Stellar.A"], "Description": "B & co" """);

        ModuleSet set = ModuleSynchronizer.Synchronize(installation, NullToolLogger.Instance);
        string catalog = File.ReadAllText(installation.ModuleCatalog);

        set.LoadOrder.Select(module => module.Id).Should().Equal("Stellar.A", "Stellar.B");
        catalog
            .Should()
            .Contain(
                """<StellarModuleInfo Include="Stellar.A" Version="[1.2.3]" Level="CoreModule" LinkMode="Default" Source="Discovered" """
                    .TrimEnd());
        catalog.Should().Contain("""Condition="'$(StellarModuleId)' == 'Stellar.B'" """.TrimEnd());
        catalog
            .Should()
            .Contain(
                """<StellarModuleDependencies Condition="'$(StellarModuleDependencies)' == ''">Stellar.A</StellarModuleDependencies>""");
        catalog.Should().Contain("B &amp; co");
        File.ReadAllText(installation.ModuleLock).Should().Contain("\"Stellar.B\"");
    }

    [Fact]
    public void Synchronize_RefusesALevelViolation_AndWritesNothing()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A",
            """ "Level": "CoreModule", "Dependencies": ["Stellar.B"] """);
        FakeCore.Module(directory, "modules/Stellar.B", "Stellar.B");

        Func<ModuleSet> action = () => ModuleSynchronizer.Synchronize(installation, NullToolLogger.Instance);

        action.Should().Throw<ToolException>().WithMessage("*must not depend on*");
        File.Exists(installation.ModuleCatalog).Should().BeFalse();
    }
}

public class ModuleScaffolderTests
{
    [Fact]
    public void Create_RendersTheTemplateIntoModules()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        directory.Write("Shared/Templates/Modules/Managed/__ModuleId__.stellar.module",
            """{ "Id": "{{ModuleId}}", "Level": "{{ModuleLevel}}" }""");
        directory.Write("Shared/Templates/Modules/Managed/src/Native/__ModuleNativeId__/__ModuleNativeId__.vcxproj",
            "{{ModuleNativeGuid}}");

        string created = new ModuleScaffolder(installation, NullToolLogger.Instance)
            .Create(new ModuleRequest("Stellar.Sample", ModuleLevel.CoreModule, null, "Managed"));

        created.Should().Be(Path.Combine(installation.Modules, "Stellar.Sample"));
        ModuleDescriptorFile
            .Read(Path.Combine(created, "Stellar.Sample.stellar.module"))
            .Level.Should()
            .Be(ModuleLevel.CoreModule);
        File
            .ReadAllText(Path.Combine(created, "src", "Native", "Stellar.Native.Sample",
                "Stellar.Native.Sample.vcxproj"))
            .Should()
            .StartWith("{");
    }

    [Fact]
    public void ATemplate_GivesTheMarksOfTheEngine_AndOnlyThem()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        directory.Write("Shared/Marks/marks.json",
            """{ "Marks": { "WIP": { "Level": "Release" }, "MVP": { "Level": "Info" } } }""");
        directory.Write("config/marks.json", """{ "Marks": { "MINE": { "Level": "Commit" } } }""");
        directory.Write("Shared/Templates/Modules/Managed/Example.cs",
            "// #<{{Mark.WIP}}> // #<{{Mark.MVP}}> // #<{{Mark.MINE}}>");

        string created = new ModuleScaffolder(installation, NullToolLogger.Instance)
            .Create(new ModuleRequest("Stellar.Sample", ModuleLevel.CoreModule, null, "Managed"));

        // A machine of its own keeps its kinds: they are not handed to a module that may go elsewhere.
        // Written in pieces: a whole mark in this file would hold up the release of the core
        string Mark(string name)
        {
            return "#" + "<" + name + ">";
        }

        File
            .ReadAllText(Path.Combine(created, "Example.cs"))
            .Should()
            .Be($"// {Mark("WIP")} // {Mark("MVP")} // #<{{{{Mark.MINE}}}}>");
    }

    [Fact]
    public void Create_OnAModuleThatExists_AddsOnlyWhatIsMissing_AndKeepsItsProjects()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        directory.Write("Shared/Templates/Modules/Native/__ModuleId__.stellar.module", """{ "Id": "{{ModuleId}}" }""");
        directory.Write("Shared/Templates/Modules/Native/src/Native/__ModuleNativeId__/__ModuleNativeId__.vcxproj",
            "<ProjectGuid>{{ModuleNativeGuid}}</ProjectGuid>");
        directory.Write("Shared/Templates/Modules/Native.Cli/.template.json", """{ "Base": "Native" }""");
        directory.Write("Shared/Templates/Modules/Native.Cli/src/NativeInterop/Wrapper.vcxproj",
            "<Native>{{ModuleNativeGuid}}</Native>");
        var scaffolder = new ModuleScaffolder(installation, NullToolLogger.Instance);

        string created = scaffolder.Create(new ModuleRequest("Stellar.Sample", ModuleLevel.CoreModule, null, "Native"));
        string native = Path.Combine(created, "src", "Native", "Stellar.Native.Sample",
            "Stellar.Native.Sample.vcxproj");
        string descriptor = Path.Combine(created, "Stellar.Sample.stellar.module");
        File.WriteAllText(descriptor, """{ "Id": "Stellar.Sample", "Description": "changed by hand" }""");

        scaffolder.Create(new ModuleRequest("Stellar.Sample", ModuleLevel.CoreModule, null, "Native.Cli"));

        string guid = File
            .ReadAllText(native)
            .Replace("<ProjectGuid>", string.Empty)
            .Replace("</ProjectGuid>", string.Empty);
        File
            .ReadAllText(Path.Combine(created, "src", "NativeInterop", "Wrapper.vcxproj"))
            .Should()
            .Be($"<Native>{guid}</Native>");
        File.ReadAllText(descriptor).Should().Contain("changed by hand");
    }

    [Fact]
    public void ALibraryOfAGame_HasOneName_AndNoneOfTheFilesOnlyTheEngineNeeds()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        directory.Write("Shared/Templates/Modules/Managed/.template.json",
            """{ "EngineOnly": [".github", "README.md"] }""");
        directory.Write("Shared/Templates/Modules/Managed/__ModuleId__.stellar.module", """{ "Id": "{{ModuleId}}" }""");
        directory.Write("Shared/Templates/Modules/Managed/README.md", "engine");
        directory.Write("Shared/Templates/Modules/Managed/.github/workflows/docs.yml", "engine");
        directory.Write("Shared/Templates/Modules/Native/.template.json",
            """{ "Base": "Managed", "EngineOnly": ["Docs"] }""");
        directory.Write("Shared/Templates/Modules/Native/Docs/index.md", "engine");
        directory.Write("Shared/Templates/Modules/Native/src/native.txt", "kept");
        string library = Path.Combine(directory.Path, "elsewhere", "Game", "Physics");

        new ModuleScaffolder(installation, NullToolLogger.Instance)
            .Create(new ModuleRequest("Physics", ModuleLevel.EndPoint, null, "Native", library, true));

        File.Exists(Path.Combine(library, "Physics.stellar.module")).Should().BeTrue();
        File.Exists(Path.Combine(library, "src", "native.txt")).Should().BeTrue();
        File.Exists(Path.Combine(library, "README.md")).Should().BeFalse();
        Directory.Exists(Path.Combine(library, ".github")).Should().BeFalse();
        Directory.Exists(Path.Combine(library, "Docs")).Should().BeFalse();
        File.Exists(Path.Combine(library, "NuGet.config")).Should().BeFalse("a library takes the feed of its solution");
    }

    [Fact]
    public void AModuleOutsideTheInstallation_GetsItsFeed_AndBuildsFromTheSourcesInDebug()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        string module = Path.Combine(directory.Path, "..", Path.GetFileName(directory.Path) + "-outside", "QDev.A");
        try
        {
            ModuleFeed.EnsureReachable(installation, module, NullToolLogger.Instance).Should().BeTrue();

            File.Exists(Path.Combine(module, "NuGet.config")).Should().BeTrue();
            File.ReadAllText(Path.Combine(module, "Directory.Build.props")).Should().Contain("<StellarPrecompiled");
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(module)!, true);
        }
    }

    [Fact]
    public void Remove_ForgetsAModuleElsewhere_AndLeavesTheDiskAsItIs()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        string outside = FakeCore.Module(directory, "elsewhere/QDev.B", "QDev.B");
        EngineManifestStore.Save(installation.EngineManifest, new EngineManifest
        {
            OrchesterVersion = "0.7.0",
            Modules = [new ModuleOverride { Id = "QDev.B", Path = outside }]
        });
        directory.Write("packages/QDev.B.1.0.0.nupkg");
        directory.Write("artifacts/bin/QDev.B-Cli/x.dll");

        ModuleRemover.Apply(installation, ModuleRemover.Plan(installation, "QDev.B"), NullToolLogger.Instance);

        EngineManifestStore.Load(installation.EngineManifest).Modules.Should().BeEmpty();
        Directory.Exists(outside).Should().BeTrue();
        File.Exists(Path.Combine(directory.Path, "packages", "QDev.B.1.0.0.nupkg")).Should().BeTrue();
        Directory.Exists(Path.Combine(directory.Path, "artifacts", "bin", "QDev.B-Cli")).Should().BeTrue();
    }

    [Fact]
    public void Remove_WithTheFiles_DeletesTheFolder_ItsOutput_AndItsPackagesOnly()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A");
        directory.Write("packages/Stellar.A.1.0.0.nupkg");
        directory.Write("packages/Stellar.AB.1.0.0.nupkg");
        directory.Write("artifacts/bin/Stellar.A-Cli/x.dll");

        ModuleRemover.Apply(installation, ModuleRemover.Plan(installation, "Stellar.A", true),
            NullToolLogger.Instance);

        Directory.Exists(Path.Combine(directory.Path, "modules", "Stellar.A")).Should().BeFalse();
        File.Exists(Path.Combine(directory.Path, "packages", "Stellar.A.1.0.0.nupkg")).Should().BeFalse();
        File
            .Exists(Path.Combine(directory.Path, "packages", "Stellar.AB.1.0.0.nupkg"))
            .Should()
            .BeTrue("another module");
        Directory.Exists(Path.Combine(directory.Path, "artifacts", "bin", "Stellar.A-Cli")).Should().BeFalse();
    }

    [Fact]
    public void Remove_AModuleOfModules_WithoutItsFiles_SaysWhatToDoInstead()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A");

        Func<ModuleRemoval> action = () => ModuleRemover.Plan(installation, "Stellar.A");

        action.Should().Throw<ToolException>().WithMessage("*modules disable Stellar.A*--delete-files*");
        Directory.Exists(Path.Combine(directory.Path, "modules", "Stellar.A")).Should().BeTrue();
    }

    [Fact]
    public void Remove_RefusesAModuleOthersDependOn()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A", """ "Level": "Runtime" """);
        FakeCore.Module(directory, "modules/Stellar.B", "Stellar.B", """ "Dependencies": ["Stellar.A"] """);

        Func<ModuleRemoval> action = () => ModuleRemover.Plan(installation, "Stellar.A");

        action.Should().Throw<ToolException>().WithMessage("*Stellar.B*");
    }

    [Fact]
    public void Create_InAFolderOfSomethingElse_IsRefused()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        directory.Write("Shared/Templates/Modules/Managed/x.txt", "x");
        directory.Write("modules/Stellar.Sample/readme.txt", "not a module");

        Func<string> action = () => new ModuleScaffolder(installation, NullToolLogger.Instance)
            .Create(new ModuleRequest("Stellar.Sample", ModuleLevel.HighLevel, null, "Managed"));

        action.Should().Throw<ToolException>();
    }

    [Theory]
    [InlineData("sample")]
    [InlineData("Stellar")]
    [InlineData("Stellar.Core")]
    [InlineData("Stellar..A")]
    public void Create_RejectsBadIdentifiers(string id)
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        directory.Write("Shared/Templates/Modules/Managed/x.txt", "x");

        Func<string> action = () => new ModuleScaffolder(installation, NullToolLogger.Instance)
            .Create(new ModuleRequest(id, ModuleLevel.HighLevel, null, "Managed"));

        action.Should().Throw<ToolException>();
    }
}

public class ModuleBuildPlannerTests
{
    private static (StellarInstallation Installation, ModuleSet Set) Installation(TempDirectory directory)
    {
        StellarInstallation installation = FakeCore.Installed(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A", """ "Level": "CoreModule" """);
        directory.Write("modules/Stellar.A/src/Native/Stellar.Native.A/Stellar.Native.A.vcxproj", "<Project/>");
        FakeCore.Module(directory, "modules/Stellar.B", "Stellar.B", """ "Dependencies": ["Stellar.A"] """);
        FakeCore.Module(directory, "modules/Stellar.C", "Stellar.C");

        return (installation, ModuleSynchronizer.Synchronize(installation, NullToolLogger.Instance));
    }

    [Fact]
    public void Plan_BuildsTheDependenciesFirst_NativeBeforeManaged()
    {
        using var directory = new TempDirectory();
        (StellarInstallation installation, ModuleSet set) = Installation(directory);

        IReadOnlyList<BuildStep> steps = ModuleBuildPlanner.Plan(installation, set, ["Stellar.B"],
            new ModuleBuildOptions(Pack: true),
            "msbuild.exe");

        steps
            .Select(step => $"{step.Module}: {step.Description}")
            .Should()
            .Equal(
                "Stellar.A: native Stellar.Native.A",
                "Stellar.A: build Stellar.A",
                "Stellar.A: pack Stellar.A",
                "Stellar.B: build Stellar.B",
                "Stellar.B: pack Stellar.B");
        steps
            .Should()
            .OnlyContain(step =>
                step.Arguments.Any(argument => argument.StartsWith("-p:StellarRoot=") && argument.EndsWith("/")));
    }

    [Fact]
    public void Plan_PacksBeforeTheTests_WhichTakeThePackageOutsideDebug()
    {
        using var directory = new TempDirectory();
        StellarInstallation installation = FakeCore.Installed(directory);
        FakeCore.Module(directory, "modules/Stellar.A", "Stellar.A");
        directory.Write("modules/Stellar.A/tests/Stellar.A.Tests/Stellar.A.Tests.csproj", "<Project/>");
        ModuleSet set = ModuleSynchronizer.Synchronize(installation, NullToolLogger.Instance);

        IReadOnlyList<BuildStep> steps = ModuleBuildPlanner.Plan(installation, set, [],
            new ModuleBuildOptions(Tests: true, Pack: true), null);

        steps
            .Select(step => step.Description)
            .Should()
            .Equal("build Stellar.A", "pack Stellar.A", "test Stellar.A.Tests");
        steps.Select(step => step.IsPack).Should().Equal(false, true, false);
    }

    [Fact]
    public void Builder_TellsAboutAPackageBeforeTheNextStep()
    {
        var runner = new RecordingRunner(-1);
        int callsWhenPacked = 0;
        BuildStep[] steps =
        [
            new("A", "pack", "dotnet", ["pack"], true),
            new("A", "test", "dotnet", ["test"])
        ];

        new ModuleBuilder(runner, NullToolLogger.Instance, () => callsWhenPacked = runner.Calls).Run(steps, ".");

        callsWhenPacked.Should().Be(1);
        runner.Calls.Should().Be(2);
    }

    [Fact]
    public void Plan_NeedsMSBuildForNativeProjects_UnlessTheyAreSkipped()
    {
        using var directory = new TempDirectory();
        (StellarInstallation installation, ModuleSet set) = Installation(directory);

        Func<IReadOnlyList<BuildStep>> withNative = () =>
            ModuleBuildPlanner.Plan(installation, set, [], new ModuleBuildOptions(), null);
        IReadOnlyList<BuildStep> withoutNative =
            ModuleBuildPlanner.Plan(installation, set, [], new ModuleBuildOptions(Native: false), null);

        withNative.Should().Throw<ToolException>().WithMessage("*--no-native*");
        withoutNative.Should().HaveCount(3);
    }

    [Fact]
    public void Builder_StopsAtTheFirstFailure()
    {
        var runner = new RecordingRunner(1);
        BuildStep[] steps =
        [
            new("A", "one", "dotnet", ["build"]),
            new("A", "two", "dotnet", ["build"]),
            new("B", "three", "dotnet", ["build"])
        ];

        Action action = () => new ModuleBuilder(runner, NullToolLogger.Instance).Run(steps, ".");

        action.Should().Throw<ToolException>().WithMessage("*two*");
        runner.Calls.Should().Be(2);
    }

    private sealed class RecordingRunner(int failAt) : IProcessRunner
    {
        public int Calls { get; private set; }

        public int Run(string fileName, IReadOnlyList<string> arguments, string workingDirectory)
        {
            return Calls++ == failAt ? 1 : 0;
        }
    }
}

public class ManifestEditorTests
{
    [Fact]
    public void Entry_IsCreatedOnce_AndCompactDropsEmptyOnes()
    {
        var manifest = new EngineManifest();

        EngineManifestEditor.Entry(manifest, "Stellar.B").Enabled = false;
        EngineManifestEditor.Entry(manifest, "Stellar.A");
        EngineManifestEditor.Entry(manifest, "Stellar.B").Path = "elsewhere";

        manifest.Modules.Select(entry => entry.Id).Should().Equal("Stellar.A", "Stellar.B");

        EngineManifestEditor.Compact(manifest);
        manifest.Modules.Should().ContainSingle().Which.Path.Should().Be("elsewhere");

        EngineManifestEditor.Reset(manifest, "Stellar.B").Should().BeTrue();
        manifest.Modules.Should().BeEmpty();
    }
}
