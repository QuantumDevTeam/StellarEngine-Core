using Stellar.Tools.Addons;
using Stellar.Tools.Diagnostics;

namespace Stellar.Tools.Tests;

/// <summary>
/// The tool this test assembly offers as a library: it returns the number of its arguments.
/// </summary>
public sealed class CountingTool : ITool
{
    public int Run(ToolContext context)
    {
        context.Logger.Info(string.Join("|", context.Arguments));
        return context.Arguments.Count;
    }
}

public class ToolRegistryTests
{
    private const string Project =
        "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><ToolCommandName>demo</ToolCommandName></PropertyGroup></Project>";

    private static ToolRegistry Registry(TempDirectory directory)
    {
        return new ToolRegistry(Path.Combine(directory.Path, "home"));
    }

    [Fact]
    public void Add_TakesAProjectByTheCommandItNames_AndWritesOnlyTheRegistry()
    {
        using var directory = new TempDirectory();
        string project = Path.GetFullPath(directory.Write("repository/Demo.Cli.csproj", Project));
        ToolRegistry registry = Registry(directory);

        registry.List().Should().BeEmpty();
        registry.Add(Path.GetDirectoryName(project)!);

        RegisteredTool tool = registry.List().Should().ContainSingle().Subject;
        tool.Name.Should().Be("demo");
        tool.ResolveEntry().Should().Be(project);
        Directory
            .GetFiles(directory.Path, "*", SearchOption.AllDirectories)
            .Should()
            .BeEquivalentTo(project, registry.File);
    }

    [Fact]
    public void Add_PrefersTheDescriptor_AndFollowsItsChanges()
    {
        using var directory = new TempDirectory();
        directory.Write("Other.csproj", Project);
        string first = Path.GetFullPath(directory.Write("bin/first.exe"));
        string second = Path.GetFullPath(directory.Write("bin/second.exe"));
        directory.Write("demo.stellar.tool",
            """{ "$schema": "x", "Name": "demo", "Description": "A demo", "Entry": "bin/first.exe" }""");
        ToolRegistry registry = Registry(directory);

        RegisteredTool tool = registry.Add(directory.Path);

        tool.Describe().Should().Be("A demo");
        tool.ResolveEntry().Should().Be(first);

        directory.Write("demo.stellar.tool", """{ "Name": "demo", "Entry": "bin/second.exe" }""");
        registry.List().Single().ResolveEntry().Should().Be(second);
    }

    [Fact]
    public void Add_RefusesATakenName_AndTheSameToolAgainIsFine()
    {
        using var directory = new TempDirectory();
        string first = directory.Write("a/demo.exe");
        string second = directory.Write("b/demo.exe");
        ToolRegistry registry = Registry(directory);

        registry.Add(first);
        registry.Add(first);
        registry.Invoking(r => r.Add(second)).Should().Throw<ToolException>().WithMessage("*already*");
        registry.Add(second, "other");

        registry.List().Select(tool => tool.Name).Should().Equal("demo", "other");
    }

    [Theory]
    [InlineData("add")]
    [InlineData("List")]
    [InlineData("--x")]
    [InlineData("two words")]
    [InlineData("")]
    public void Add_RefusesANameThatCannotBeACommand(string name)
    {
        using var directory = new TempDirectory();
        string program = directory.Write("demo.exe");

        Registry(directory).Invoking(registry => registry.Add(program, name)).Should().Throw<ToolException>();
    }

    [Fact]
    public void Add_RefusesWhatCannotBeRun()
    {
        using var directory = new TempDirectory();
        string descriptor = directory.Write("demo.stellar.tool", """{ "Name": "demo", "Entry": "gone.dll" }""");
        ToolRegistry registry = Registry(directory);

        registry.Invoking(r => r.Add(descriptor)).Should().Throw<ToolException>().WithMessage("*gone.dll*");
        registry.Invoking(r => r.Add(Path.Combine(directory.Path, "nothing"))).Should().Throw<ToolException>();
        registry.List().Should().BeEmpty();
    }

    [Fact]
    public void Remove_ForgetsTheTool_AndKeepsItsFiles()
    {
        using var directory = new TempDirectory();
        string program = directory.Write("demo.exe");
        ToolRegistry registry = Registry(directory);
        registry.Add(program);

        registry.Remove("DEMO");

        registry.List().Should().BeEmpty();
        File.Exists(program).Should().BeTrue();
        registry.Invoking(r => r.Remove("demo")).Should().Throw<ToolException>();
    }
}

public class ToolLauncherTests
{
    [Theory]
    [InlineData("plain", "plain")]
    [InlineData(@"C:\folder\", @"C:\folder\")]
    [InlineData("", "\"\"")]
    [InlineData(@"C:\my folder\", @"""C:\my folder\\""")]
    [InlineData(@"say ""hi""", @"""say \""hi\""""")]
    [InlineData(@"a\""b", @"""a\\\""b""")]
    public void Quote_FollowsTheRulesOfTheCommandLine(string argument, string expected)
    {
        ToolLauncher.Quote(argument).Should().Be(expected);
    }

    [Fact]
    public void Library_IsLoadedByItsContract_IntoAContextOfItsOwn()
    {
        string library = typeof(CountingTool).Assembly.Location;

        ITool tool = ToolLibrary.Load(library);

        tool
            .GetType()
            .Should()
            .NotBe(typeof(CountingTool))
            .And.Subject.FullName.Should()
            .Be(typeof(CountingTool).FullName);
        tool.Run(new ToolContext(["build", "--x=1"], ".", null, NullToolLogger.Instance)).Should().Be(2);
    }

    [Fact]
    public void Library_IsAnAssemblyWithoutAnEntryPoint()
    {
        using var directory = new TempDirectory();
        string text = directory.Write("text.dll", "not an assembly");

        ToolLibrary.IsLibrary(typeof(ITool).Assembly.Location).Should().BeTrue();
        ToolLibrary
            .IsLibrary(typeof(CountingTool).Assembly.Location)
            .Should()
            .BeFalse("the test SDK makes a program of it");
        FluentActions.Invoking(() => ToolLibrary.IsLibrary(text)).Should().Throw<ToolException>();
    }

    [Fact]
    public void Library_WithoutATool_IsRefused()
    {
        FluentActions
            .Invoking(() => ToolLibrary.Load(typeof(ITool).Assembly.Location))
            .Should()
            .Throw<ToolException>()
            .WithMessage("*it has 0*");
    }
}
