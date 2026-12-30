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
    public void TheState_IsWhatTheClockShowsOneByOne()
    {
        IClock game = _timing.CreateClock("Game");
        IClock scene = _timing.CreateClock("Scene", game, 2);
        _source.Now = 1;
        scene.Time = 10;

        scene.StateAt(3).Should().Be(new ClockState(_source, scene.TimeAt(3), scene.ElapsedAt(3), true));
        scene.StateAt(3).Should().Be(new ClockState(_source, 14, 6, true));

        game.Pause();
        scene.StateAt(3).Should().Be(new ClockState(_source, 10, 2, false), "a clock above it is paused");

        game.Resume();
        scene.Scale = 0;
        scene.StateAt(3).IsRunning.Should().BeTrue("a frozen clock is not a paused one");
    }

    [Fact]
    public async Task TheState_IsWhole_WhileAnotherThreadChangesTheClock()
    {
        IClock clock = _timing.CreateClock("Game");
        var early = new Source { Now = 5 };
        var late = new Source { Now = 1000 };
        clock.Source = early;
        using var stop = new CancellationTokenSource();
        var changes = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                clock.Source = late;
                clock.Source = early;
            }
        });

        try
        {
            for (int index = 0; index < 20_000; index++)
            {
                ClockState state = clock.StateAt(0);
                state.Time.Should().Be(state.Source.Now);
            }
        }
        finally
        {
            await stop.CancelAsync();
            await changes;
        }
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
        var changes = Task.Run(() =>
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
        _timing
            .Clocks.Select(clock => clock.Name)
            .Should()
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
    public void SettingTheTime_MovesTheClocksBelow_AtTheirScale_AndNotThePausedOnes()
    {
        IClock game = _timing.CreateClock("Game");
        IClock slow = _timing.CreateClock("Slow", game, 0.5);
        IClock menu = _timing.CreateClock("Menu", game);
        _source.Now = 10;
        menu.Pause();

        game.Time = 4;

        game.Time.Should().Be(4);
        slow.Time.Should().Be(2);
        menu.Time.Should().Be(10);
        _timing.Engine.Time.Should().Be(10, "the clocks above do not move");

        _source.Now = 11;
        game.Time.Should().Be(5);
    }

    [Fact]
    public void APausedClock_TakesATime_AndSoDoTheClocksBelow()
    {
        // The timeline of an editor: the game stands, the time is dragged
        IClock game = _timing.CreateClock("Game");
        IClock world = _timing.CreateClock("World", game, 2);
        _source.Now = 1;
        game.Pause();

        game.Time = 5;

        game.Time.Should().Be(5);
        world.Time.Should().Be(10);
        game.IsPaused.Should().BeTrue();
    }

    [Fact]
    public void ATimeSet_DoesNotChangeHowLongTheClockHasRun()
    {
        IClock game = _timing.CreateClock("Game");
        IClock late = _timing.CreateClock("Late", game);
        _source.Now = 10;
        game.Time = 100;
        _source.Now = 12;

        game.Time.Should().Be(102);
        game.Elapsed.Should().Be(12);
        game.ElapsedAt(11).Should().Be(11);

        game.Time = 1;
        late.Time.Should().Be(1);
        late.Time = 0;
        game.Time = 0;
        late.Time.Should().Be(0, "no clock goes below 0");
        late.Elapsed.Should().Be(12);
    }

    [Fact]
    public void SettingTheTime_IsTold_HereAndBelow()
    {
        IClock game = _timing.CreateClock("Game");
        IClock world = _timing.CreateClock("World", game);
        List<string> told = [];
        game.Changed += clock => told.Add(clock.Name);
        world.Changed += clock => told.Add(clock.Name);

        game.Time = 3;

        told.Should().Equal("Game", "World");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ATimeThatIsNone_IsRefused(double time)
    {
        ((Action)(() => _timing.Engine.Time = time)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ARemovedClock_TakesNoTime_AndNoSource()
    {
        IClock game = _timing.CreateClock("Game");
        _timing.Remove(game);

        ((Action)(() => game.Time = 1)).Should().Throw<InvalidOperationException>();
        ((Action)(() => game.Source = new Source())).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ANewClock_GoesByTheSourceOfItsParent_OrByItsOwn()
    {
        var server = new Source { Now = 40 };
        IClock net = _timing.CreateClock("Net", source: server);
        IClock players = _timing.CreateClock("Players", net);
        IClock game = _timing.CreateClock("Game");

        _source.Now = 3;
        server.Now = 41;

        net.Time.Should().Be(41, "it shows the time of the source it was given");
        net.Elapsed.Should().Be(1);
        players.Source.Should().BeSameAs(server);
        players.Time.Should().Be(1);
        game.Source.Should().BeSameAs(_source);
        game.Time.Should().Be(3);
    }

    [Fact]
    public void ASourceSet_ChangesThatClockAlone()
    {
        IClock net = _timing.CreateClock("Net");
        IClock below = _timing.CreateClock("Below", net);
        _source.Now = 15;
        var server = new Source { Now = 4 };
        List<string> told = [];
        net.Changed += clock => told.Add(clock.Name);
        below.Changed += clock => told.Add(clock.Name);

        net.Source = server;

        net.Time.Should().Be(4, "it takes the time of the source");
        net.Elapsed.Should().Be(15);
        below.Source.Should().BeSameAs(_source);
        below.Time.Should().Be(15);
        told.Should().Equal("Net");

        server.Now = 6;
        _source.Now = 100;
        net.Time.Should().Be(6);
        net.Elapsed.Should().Be(17);
        below.Time.Should().Be(100);
        _timing.Engine.Time.Should().Be(100);
    }

    [Fact]
    public void AClockWithItsOwnSource_StillHasTheRateOfItsParent()
    {
        var server = new Source();
        IClock world = _timing.CreateClock("World", scale: 0.5);
        IClock net = _timing.CreateClock("Net", world, source: server);

        server.Now = 10;
        net.Time.Should().Be(5);

        world.Pause();
        server.Now = 20;
        _source.Now = 7;
        net.Time.Should().Be(5, "a pause holds everything below");

        world.Resume();
        server.Now = 22;
        net.Time.Should().Be(6);
        world.Time.Should().Be(0);
    }

    [Fact]
    public void ATimeSetAfterASource_GoesOnFromIt()
    {
        var server = new Source { Now = 4 };
        _source.Now = 15;
        IClock engine = _timing.Engine;

        double time = engine.Time;
        engine.Source = server;
        engine.Time = time;

        server.Now = 6;
        engine.Time.Should().Be(17);
    }

    [Fact]
    public void SettingTheTime_LeavesTheClocksOfAnotherSource_AndAllBelowThem()
    {
        IClock game = _timing.CreateClock("Game");
        IClock world = _timing.CreateClock("World", game);
        IClock net = _timing.CreateClock("Net", game, source: new Source { Now = 4 });
        IClock machine = _timing.CreateClock("Machine", net, source: _source);

        game.Time = 100;

        world.Time.Should().Be(100);
        net.Time.Should().Be(4);
        machine.Time.Should().Be(0);
    }

    [Fact]
    public void AClock_KeepsItsSource_WhateverHappensToTheCatalog()
    {
        var other = new Source { Now = 4 };
        _timing.Sources.Set("Other", other);
        _timing.Engine.Source = _timing.Sources.Get("other");

        _timing.Sources.Remove("Other").Should().BeTrue();
        other.Now = 5;

        _timing.Engine.Time.Should().Be(5);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void ASourceWithoutATime_IsRefused_AndLeavesNothingBehind(double now)
    {
        var broken = new Source { Now = now };

        ((Action)(() => _timing.Engine.Source = broken)).Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => _timing.CreateClock("Broken", source: broken))).Should().Throw<ArgumentOutOfRangeException>();

        _timing.Engine.Source.Should().BeSameAs(_source);
        _timing.Find("Broken").Should().BeNull();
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
