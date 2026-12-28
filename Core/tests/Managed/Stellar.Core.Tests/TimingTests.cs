using Stellar.Core.Timing;
using Stellar.Kernel.Timing;

namespace Stellar.Core.Tests;

public class TimingTests
{
    private readonly Source _source = new();
    private readonly TimingSystem _timing;

    public TimingTests()
    {
        _timing = new TimingSystem(_source);
    }

    [Fact]
    public void AClock_RunsAtItsScale_TimesItsParents()
    {
        IClock game = _timing.CreateClock("Game", scale: 2);
        IClock slowMotion = _timing.CreateClock("SlowMotion", game, 0.25);

        _source.Now = 4;

        _timing.System.Time.Should().Be(4);
        _timing.Engine.Time.Should().Be(4);
        game.Time.Should().Be(8);
        slowMotion.Time.Should().Be(2);
        slowMotion.Rate.Should().Be(0.5);
    }

    [Fact]
    public void Pausing_StopsTheClockAndEveryClockBelow_WithoutAJump()
    {
        IClock game = _timing.CreateClock("Game");
        IClock world = _timing.CreateClock("World", game, 2);

        _source.Now = 1;
        game.Pause();
        _source.Now = 10;

        game.Time.Should().Be(1);
        world.Time.Should().Be(2);
        world.IsPaused.Should().BeFalse();
        world.IsRunning.Should().BeFalse();
        _timing.Engine.Time.Should().Be(10, "the clocks above go on");

        game.Resume();
        _source.Now = 11;

        game.Time.Should().Be(2);
        world.Time.Should().Be(4);
    }

    [Fact]
    public void ChangingTheScale_KeepsTheTimeReached()
    {
        IClock game = _timing.CreateClock("Game");

        _source.Now = 2;
        game.Scale = 3;
        _source.Now = 3;

        game.Time.Should().Be(5);
    }

    [Fact]
    public void AMomentBeforeAChange_ReadsNoLessThanTheClockReached()
    {
        IClock clock = _timing.CreateClock("Game");
        clock.TimeAt(1).Should().Be(1);

        _source.Now = 2;
        clock.Scale = 5;

        // The loop takes the moment of its frame first and reads the clocks a little later
        clock.TimeAt(1.5).Should().Be(2, "the new scale does not count for the time before it");
        clock.TimeAt(3).Should().Be(7);
    }

    [Fact]
    public async Task TheTime_NeverGoesBack_WhileAnotherThreadChangesTheScale()
    {
        var time = new TimingSystem();
        IClock parent = time.CreateClock("Parent");
        IClock clock = time.CreateClock("Child", parent);
        using var stop = new CancellationTokenSource();
        Task changes = Task.Run(() =>
        {
            for (int i = 0; !stop.IsCancellationRequested; i++)
            {
                parent.Scale = i % 2 == 0 ? 5 : 1;
            }
        });

        int back = 0;
        double last = 0;
        for (int i = 0; i < 200_000; i++)
        {
            double now = clock.Time;
            if (now < last)
            {
                back++;
            }

            last = now;
        }

        await stop.CancelAsync();
        await changes;

        back.Should().Be(0);
    }

    [Fact]
    public void TheSystemClock_IsRealTime()
    {
        ((Action)(() => _timing.System.Pause())).Should().Throw<InvalidOperationException>();
        ((Action)(() => _timing.System.Scale = 2)).Should().Throw<InvalidOperationException>();
        _timing.Engine.Parent.Should().BeSameAs(_timing.System);
    }

    [Fact]
    public void TheFixedStep_IsTheNearestAbove()
    {
        var time = new TimingSystem(_source, 0.02);
        IClock game = time.CreateClock("Game");
        IClock physics = time.CreateClock("Physics", game);

        physics.EffectiveFixedStep.Should().Be(0.02);

        game.FixedStep = 0.01;
        physics.EffectiveFixedStep.Should().Be(0.01);
    }

    [Fact]
    public void Clocks_AreNamed_AndRemovedWithWhatIsBelow()
    {
        IClock game = _timing.CreateClock("Game");
        _timing.CreateClock("World", game);

        ((Action)(() => _timing.CreateClock("Game"))).Should().Throw<ArgumentException>();
        ((Action)(() => _timing.CreateClock("Other", new TimingSystem().Engine))).Should().Throw<ArgumentException>();

        _timing.Remove(game).Should().BeTrue();
        _timing.Find("World").Should().BeNull();
        _timing.Remove(_timing.Engine).Should().BeFalse();
        _timing.Clocks.Select(clock => clock.Name).Should()
            .BeEquivalentTo(ITimingSystem.SystemClockName, ITimingSystem.EngineClockName);
    }

    [Fact]
    public void ARemovedClock_StopsWhereItWas_WithTheClocksBelow()
    {
        IClock parent = _timing.CreateClock("Parent");
        IClock game = _timing.CreateClock("Game", parent);
        IClock world = _timing.CreateClock("World", game, 2);

        _source.Now = 2;
        _timing.Remove(game);
        _source.Now = 3;
        parent.Scale = 5;
        _source.Now = 4;

        game.Time.Should().Be(2);
        world.Time.Should().Be(4);
        game.Rate.Should().Be(0);
        world.IsRunning.Should().BeFalse();
        world.IsRemoved.Should().BeTrue();
        parent.IsRemoved.Should().BeFalse();
        parent.Time.Should().Be(8, "the clocks above go on");

        game.Resume();
        game.Scale = 3;
        _source.Now = 5;
        game.Time.Should().Be(2, "a removed clock does not come back");
        ((Action)(() => _timing.CreateClock("Late", world))).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AChangeOfTheRate_IsTold_ToTheClockAndEveryClockBelow()
    {
        IClock parent = _timing.CreateClock("Parent");
        IClock game = _timing.CreateClock("Game", parent);
        IClock world = _timing.CreateClock("World", game);
        List<string> told = [];
        foreach (IClock clock in new[] { parent, game, world })
        {
            // Whoever listens may read the clocks
            clock.Changed += changed => told.Add($"{changed.Name} {changed.Rate}");
        }

        game.Scale = 2;
        told.Should().Equal("Game 2", "World 2");

        told.Clear();
        parent.Pause();
        parent.Pause();
        told.Should().Equal("Parent 0", "Game 0", "World 0");

        parent.Resume();
        told.Clear();
        _timing.Remove(game);
        told.Should().Equal("Game 0", "World 0");
    }

    [Fact]
    public void AClock_IsAQuant_AndItsMetaIsWhatItRemembers()
    {
        IClock game = _timing.CreateClock("Game", scale: 2);
        _source.Now = 3;
        game.Pause();

        ClockMeta meta = game.FindMeta<ClockMeta>()!;

        game.Meta.Should().BeSameAs(meta);
        game.UID.Should().Be(meta.UID);
        (meta.Name, meta.Scale, meta.IsPaused, meta.ChangedAt, meta.TimeAtChange).Should().Be(("Game", 2, true, 3, 6));
    }

    [Fact]
    public void TheEffects_AreThoseAModuleBrings()
    {
        _timing.Effects.Should().BeNull();

        IClockEffects effects = System.Reflection.DispatchProxy.Create<IClockEffects, Nothing>();
        _timing.Effects = effects;
        _timing.Effects.Should().BeSameAs(effects);
    }

    [Fact]
    public void TwoTimingSystems_AreApart()
    {
        var editor = new TimingSystem(_source);

        _timing.Engine.Pause();
        _source.Now = 5;

        editor.Engine.Time.Should().Be(5);
        _timing.Engine.Time.Should().Be(0);
    }

    public class Nothing
        : System.Reflection.DispatchProxy
    {
        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args)
        {
            return null;
        }
    }

    private sealed class Source : ITimeSource
    {
        public double Now { get; set; }
    }
}
