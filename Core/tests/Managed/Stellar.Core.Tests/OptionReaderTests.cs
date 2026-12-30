using Stellar.Core.Settings;
using Stellar.Kernel.Settings;

namespace Stellar.Core.Tests;

public class OptionReaderTests
{
    public enum Mode
    {
        Fast,
        Safe
    }

    public sealed class Pool
        : OptionSet
    {
        [Option] public uint Size { get; } = 2;
    }

    public sealed class Sample
        : OptionSet
    {
        [Option] public uint Threads { get; } = 1;

        [Option(OptionKind.Positive)] public int Batch { get; } = 8;

        [Option] public bool Verbose { get; }

        [Option] public double Scale { get; } = 1.5;

        [Option(OptionKind.Positive)] public float Speed { get; } = 2.5f;

        [Option] public string Title { get; } = "none";

        [Option] public Mode Mode { get; } = Mode.Safe;

        [Option(Name = "Folder")] public string Directory { get; } = "logs";

        [Option] public Pool Pool { get; } = new();

        public int NotAnOption { get; } = 7;
    }

    private static Sample Read(params (string Key, string Value)[] values)
    {
        return OptionReader.Read<Sample>(values.ToDictionary(it => it.Key, it => it.Value));
    }

    [Fact]
    public void MissingSettings_KeepTheirFallbacks()
    {
        Sample settings = Read();

        settings.Threads.Should().Be(1);
        settings.Batch.Should().Be(8);
        settings.Scale.Should().Be(1.5);
        settings.Mode.Should().Be(Mode.Safe);
        settings.Pool.Size.Should().Be(2);
        settings.Problems.Should().BeEmpty();
    }

    [Fact]
    public void Settings_AreRead_ByTheTypeOfTheProperty_InAnyCase()
    {
        Sample settings = Read(("threads", "4"), ("VERBOSE", "true"), ("Scale", "0.25"), ("Title", " Game "),
            ("Mode", "fast"), ("Folder", "out"));

        settings.Threads.Should().Be(4);
        settings.Verbose.Should().BeTrue();
        settings.Scale.Should().Be(0.25);
        settings.Title.Should().Be("Game");
        settings.Mode.Should().Be(Mode.Fast);
        settings.Directory.Should().Be("out", "the attribute renames it");
        settings.Problems.Should().BeEmpty();
    }

    [Fact]
    public void BadValues_KeepTheFallback_AndAreTold()
    {
        Sample settings = Read(("Threads", "-1"), ("Batch", "0"), ("Verbose", "yes"), ("Mode", "Slow"));

        settings.Threads.Should().Be(1, "a uint has no sign");
        settings.Batch.Should().Be(8, "Positive refuses 0");
        settings.Verbose.Should().BeFalse();
        settings.Mode.Should().Be(Mode.Safe);
        settings.Problems.Should().HaveCount(4);
        settings.Problems.Should().Contain(problem => problem.StartsWith("Mode") && problem.Contains("Fast, Safe"));
    }

    [Fact]
    public void ASection_IsReadFromJson_AndFromKeysWithItsName()
    {
        Read(("Pool", """{ "Size": 5 }""")).Pool.Size.Should().Be(5);
        Read(("Pool", """{ "Size": 5 }"""), ("Pool:Size", "6")).Pool.Size.Should().Be(6, "the command line wins");

        Sample bad = Read(("Pool:Size", "x"));
        bad.Problems.Should().ContainSingle().Which.Should().StartWith("Pool:Size");
    }

    [Fact]
    public void Positive_TakesNumbersWithDecimals_AboveZero()
    {
        Read(("Speed", "0.75")).Speed.Should().Be(0.75f);

        Sample bad = Read(("Speed", "0"), ("Batch", "1.5"));
        bad.Speed.Should().Be(2.5f);
        bad.Batch.Should().Be(8, "an int takes whole numbers only");
        bad.Problems.Should().HaveCount(2);
    }

    [Fact]
    public void TheSameSet_IsReadFromJson_AndFromLayers()
    {
        ISettingsSource file = SettingsSource.FromJson("""{ "Threads": 3, "Title": "File", "Pool": { "Size": 7 } }""");
        ISettingsSource line = SettingsSource.From(new Dictionary<string, string> { ["Title"] = "Line" });

        Sample fromFile = OptionReader.Read<Sample>(file);
        fromFile.Threads.Should().Be(3);
        fromFile.Pool.Size.Should().Be(7);

        Sample layered = OptionReader.Read<Sample>(SettingsSource.Layered(file, line));
        layered.Title.Should().Be("Line", "the last layer wins");
        layered.Threads.Should().Be(3, "what it does not have comes from below");
        layered.Pool.Size.Should().Be(7);
    }

    public sealed class Wrong
        : OptionSet
    {
        [Option(OptionKind.Positive)] public string Name { get; } = "";
    }

    [Fact]
    public void AKindThatCannotFit_IsAFaultOfTheCode()
    {
        FluentActions
            .Invoking(() => OptionReader.Read<Wrong>(new Dictionary<string, string>()))
            .Should()
            .Throw<InvalidOperationException>();
    }

    [Fact]
    public void ASet_TellsWhatItDeclares()
    {
        IReadOnlyList<OptionInfo> options = OptionReader.Describe<Sample>();

        options
            .Should()
            .Contain(option => option.Name == "Folder"
                               && option.Kind == OptionKind.Text
                               && Equals(option.Fallback, "logs"));
        options
            .Single(option => option.Name == "Pool")
            .Options.Should()
            .ContainSingle()
            .Which.Fallback.Should()
            .Be(2u);
        options.Should().NotContain(option => option.Name == "NotAnOption");
    }
}
