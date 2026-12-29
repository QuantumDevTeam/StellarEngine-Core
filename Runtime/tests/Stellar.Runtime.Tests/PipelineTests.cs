using Stellar.Core.Timing;
using Stellar.Kernel;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Profiling;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Diagnostics;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Pipelines;
using Stellar.Runtime.Timing;

using ITimer = Stellar.Kernel.Timing.ITimer;

namespace Stellar.Runtime.Tests;

/// <summary>
/// The pipeline: who is called, in which order, on which time.
/// </summary>
public sealed class PipelineTests
    : IDisposable
{
    private readonly List<string> _calls = [];
    private readonly StringWriter _output = new();
    private readonly EngineControl _control = new();
    private readonly ManualTimeSource _source = new();
    private readonly Catcher _catcher;
    private readonly TimingSystem _timing;
    private readonly Pipeline _pipeline;

    public PipelineTests()
    {
        _catcher = new RuntimeCatchers(new RuntimeLog(fallback: _output), () => null, () => false).MainLoop;
        _timing = new TimingSystem(_source, 0);
        _pipeline = new Pipeline("Main", _timing.Engine, _catcher, _control) { MaxDeltaTime = 0 };
    }

    public void Dispose()
    {
        _control.Dispose();
    }

    private void Frames(params double[] times)
    {
        foreach (double time in times)
        {
            _source.Now = time;
            _pipeline.RunFrame();
        }
    }

    [Fact]
    public void TheJobsDueBeforeAStage_AreWaitedForRightBeforeIt()
    {
        _pipeline.Add(new Participant("game", _calls, Groups.Update));
        _pipeline.JobSystem = () => RecordingScheduler.System(stage =>
        {
            _calls.Add($"jobs of {stage}");
            return true;
        });

        Frames(0);

        _calls.Should().Equal("jobs of PreUpdate", "jobs of Update", "game Update 0 0", "jobs of PostUpdate",
            "jobs of PreRender", "jobs of Render", "jobs of PostRender");
    }

    [Fact]
    public void AJobThatDoesNotEnd_DoesNotKeepTheEngineFromStopping()
    {
        _pipeline.Add(new Participant("game", _calls, Groups.Update));
        int asked = 0;
        _pipeline.JobSystem = () => RecordingScheduler.System(_ =>
        {
            if (++asked == 3)
            {
                _control.RequestStop(StopReason.Regular);
            }

            return false;
        });

        Frames(0);

        asked.Should().Be(3);
        _calls.Should().BeEmpty("the stage needs the job, so it does not run without it");
    }

    [Fact]
    public void ATimerAddedWhileAFrameRuns_OnAClockItDoesNotKnow_WaitsForTheNextFrame()
    {
        // Another thread may add it between the reading of the clocks and the run of the timers
        IClock clock = _timing.CreateClock("late");
        var timers = new PipelineTimers(new PipelineFailures(_pipeline, _catcher, _control));
        var clocks = new ClockReadings();
        var moments = new SourceReadings();
        moments.Begin();
        clocks.Begin(moments, 0);
        clocks.End();
        int ran = 0;
        timers.Add(new ClockTimer(clock, 0, 0, () => ran++));

        timers.Run(clocks, null);
        ran.Should().Be(0);

        moments.Begin();
        clocks.Begin(moments, 0);
        timers.Follow(clocks);
        clocks.End();
        timers.Run(clocks, null);
        ran.Should().Be(1);
    }

    [Fact]
    public void AFailedWait_IsReported_AndTheFrameGoesOn()
    {
        _pipeline.Add(new Participant("game", _calls, Groups.Update));
        _pipeline.JobSystem = () => RecordingScheduler.System(stage =>
            stage == PipelineStage.Update ? throw new InvalidOperationException("broken wait") : true);

        Frames(0);

        _calls.Should().Equal("game Update 0 0");
        _output.ToString().Should().Contain("broken wait");
    }

    [Fact]
    public void ARecording_MarksFramesAndStages_AndParticipantsOnDemand()
    {
        var engine = new RecordedEngine();
        var session = new RecordingSession(ProfilerDetail.Participants);
        _pipeline.Add(new Participant("a", _calls));

        using (Profiler.Attach(engine, session))
        using (EngineScope.Enter(engine))
        {
            Frames(0, 0.5);
        }

        IReadOnlyList<ProfilerEvent> events = session.Events;
        int loop = ProfilerMarkers.Register("Loop.Main");
        int update = ProfilerMarkers.Register("Loop.Update");
        int participant = ProfilerMarkers.Register(typeof(Participant).FullName!);

        events.Where(e => e.Kind == ProfilerEventKind.Frame).Select(e => (e.Marker, e.Value)).Should()
            .Equal((loop, 0L), (loop, 1L));
        events.Count(e => e.Kind == ProfilerEventKind.Begin).Should()
            .Be(events.Count(e => e.Kind == ProfilerEventKind.End));
        events.Should().Contain(e => e.Marker == update && e.Kind == ProfilerEventKind.Begin);
        events.Should().Contain(e => e.Marker == participant && e.Kind == ProfilerEventKind.Begin);
        events.Should().Contain(e => ProfilerMarkers.NameOf(e.Marker) == "Memory.AllocatedInFrame");

        // Not recorded any more: nothing is written
        int count = events.Count;
        using (EngineScope.Enter(engine))
        {
            Frames(1);
        }

        session.Events.Should().HaveCount(count);
    }

    [Fact]
    public void AFrame_RunsEveryStage_InOrder()
    {
        _timing.Engine.FixedStep = 0.5;
        _pipeline.Add(new Participant("a", _calls));

        Frames(0, 0.5);

        _calls.Should().Equal(
            "a PreUpdate 0 0", "a Update 0 0", "a PostUpdate 0 0", "a PreRender 0 0",
            "a Render 0 0", "a PostRender 0 0",
            "a PreUpdate 1 0.5", "a FixedUpdate 1 0.5", "a Update 1 0.5", "a PostUpdate 1 0.5", "a PreRender 1 0.5",
            "a Render 1 0.5", "a PostRender 1 0.5");
        _pipeline.Index.Should().Be(2);
    }

    [Fact]
    public void Order_LowerFirst_ThenArrival()
    {
        _pipeline.Add(new Participant("game", _calls, Groups.Update));
        _pipeline.Add(new Participant("engine", _calls, Groups.Update), order: -10);
        _pipeline.Add(new Participant("late", _calls, Groups.Update));

        Frames(0);

        _calls.Should().Equal("engine Update 0 0", "game Update 0 0", "late Update 0 0");
    }

    [Fact]
    public void AParticipantOfNoStage_IsRejected()
    {
        Action action = () => _pipeline.Add(new NotAParticipant());

        action.Should().Throw<ArgumentException>().WithMessage("*no stage*");
    }

    [Fact]
    public void Changes_TakeEffectNextFrame()
    {
        var second = new Participant("b", _calls, Groups.Update);
        Participant? first = null;
        first = new Participant("a", _calls, Groups.Update)
        {
            OnUpdate = frame =>
            {
                if (frame != 0)
                {
                    return;
                }

                _pipeline.Remove(first!).Should().BeTrue();
                _pipeline.Add(second);
            }
        };
        _pipeline.Add(first);

        Frames(0, 1);

        _calls.Should().Equal("a Update 0 0", "b Update 1 1");
    }

    [Fact]
    public void AFailingParticipant_DoesNotStopTheOthers_NorTheLoop()
    {
        _pipeline.Add(new Participant("bad", _calls, Groups.Update)
            { OnUpdate = _ => throw new InvalidOperationException("boom") });
        _pipeline.Add(new Participant("good", _calls, Groups.Update));

        Frames(0, 1);

        _calls.Should().Contain(["good Update 0 0", "good Update 1 1"]);
        _output.ToString().Should().Contain("boom").And.Contain("Update of");
        _control.IsStopRequested.Should().BeFalse();
    }

    [Fact]
    public void APausedPipeline_IsSkipped_ButTheTimersRun()
    {
        int ran = 0;
        int ended = 0;
        _pipeline.Add(new Participant("a", _calls));
        _pipeline.Ended += () => ended++;
        _pipeline.Schedule(1, () => ran++);
        _pipeline.IsPaused = true;

        Frames(0, 1, 2);

        _calls.Should().BeEmpty();
        ran.Should().Be(1);
        ended.Should().Be(0);

        _pipeline.IsPaused = false;
        Frames(3);
        _calls.Should().NotBeEmpty();
        ended.Should().Be(1);
    }

    [Fact]
    public void APausedClock_StopsItsParticipants_AndNobodyElse()
    {
        IClock simulation = _timing.CreateClock("Simulation", scale: 0.5);
        _pipeline.Add(new Participant("world", _calls, Groups.Update), simulation);
        _pipeline.Add(new Participant("hud", _calls, Groups.Update));

        Frames(0, 1);
        simulation.Pause();
        Frames(2);
        simulation.Resume();
        Frames(3);

        _calls.Should().Equal(
            "world Update 0 0", "hud Update 0 0",
            "world Update 1 0.5", "hud Update 1 1",
            "hud Update 2 1",
            "world Update 3 0.5", "hud Update 3 1");
        simulation.Time.Should().Be(1);
    }

    [Fact]
    public void FixedSteps_FollowTheClock_AndAreCapped()
    {
        _timing.Engine.FixedStep = 0.125;
        List<double> steps = [];
        _pipeline.Add(new Participant("physics", _calls, Groups.Fixed) { OnFixed = delta => steps.Add(delta) });

        Frames(0);
        steps.Should().BeEmpty();

        Frames(0.25);
        steps.Should().Equal(0.125, 0.125);

        steps.Clear();
        Frames(10.25);
        steps.Should().HaveCount(8, "a frame runs no more than MaxFixedSteps");
    }

    [Fact]
    public void Timers_RunWhenTheirClockIsDue_AndAPausedClockHoldsThem()
    {
        IClock simulation = _timing.CreateClock("Simulation");
        int once = 0;
        int repeated = 0;
        _pipeline.Schedule(1, () => once++);
        ITimer timer = _pipeline.Schedule(1, () => repeated++, simulation, 1);

        Frames(0, 0.5);
        once.Should().Be(0);

        Frames(1);
        once.Should().Be(1);
        repeated.Should().Be(1);

        simulation.Pause();
        Frames(5);
        repeated.Should().Be(1);

        simulation.Resume();
        Frames(6);
        repeated.Should().Be(2);
        timer.Runs.Should().Be(2);

        timer.Cancel();
        Frames(10);
        repeated.Should().Be(2);
        once.Should().Be(1);
    }

    [Fact]
    public void ATimerThatMissedRuns_RunsOnce_AndStaysOnItsGrid()
    {
        List<double> runs = [];
        _pipeline.Schedule(1, () => runs.Add(_source.Now), period: 1);

        Frames(0, 1, 3.5, 4, 4.5, 5, 7, 7.5, 8);

        runs.Should().Equal(1, 3.5, 4, 5, 7, 8);
    }

    [Fact]
    public void ATimerWithAPeriodNearZero_RunsEveryFrame()
    {
        int runs = 0;
        _pipeline.Schedule(0, () => runs++, period: double.Epsilon);

        Frames(1, 1.25, 1.5, 100);

        runs.Should().Be(4);
    }

    [Fact]
    public void AScaleChangedWhileTheFrameBegins_DoesNotTakeItBack()
    {
        IClock simulation = _timing.CreateClock("Simulation");
        _pipeline.Add(new Participant("game", _calls, Groups.Update), simulation);
        Frames(0, 1);
        _calls.Clear();

        // Another thread: after the frame of 2 has asked for its moment, and before it reads the clocks
        _source.AfterNext = () =>
        {
            _source.Now = 2.5;
            simulation.Scale = 5;
        };
        Frames(2, 3);

        // From 1 to the 2.5 of the change, then half a second at the new scale: 4 in all
        _calls.Should().Equal("game Update 2 1.5", "game Update 3 2.5");
    }

    [Fact]
    public void ARemovedClock_StopsWhoFollowsIt()
    {
        IClock simulation = _timing.CreateClock("Simulation");
        int ran = 0;
        _pipeline.Add(new Participant("game", _calls, Groups.Update), simulation);
        ITimer timer = _pipeline.Schedule(2, () => ran++, simulation);
        Frames(0, 1);
        _calls.Clear();

        _timing.Remove(simulation);
        Frames(2, 5);

        _calls.Should().BeEmpty();
        ran.Should().Be(0);
        timer.IsActive.Should().BeFalse("it has nothing to wait for");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    public void ATimeSet_IsNoStep_AndTimersWaitAsLongAsTheyWereAsked(double time)
    {
        IClock game = _timing.CreateClock("Game");
        List<(double Time, double Delta)> frames = [];
        _pipeline.Add(new Recorder(frames), game);
        int ran = 0;
        ITimer timer = _pipeline.Schedule(5, () => ran++, game);
        Frames(0, 3);

        game.Time = time;
        timer.DueTime.Should().Be(time + 2);
        Frames(4);
        ran.Should().Be(0);
        Frames(5);

        ran.Should().Be(1);
        frames.Should().Equal((0, 0), (3, 3), (time + 1, 1), (time + 2, 1));
    }

    [Fact]
    public void AnotherTimeSource_IsNoStep()
    {
        var other = new ManualTimeSource { Now = 100 };
        List<(double Time, double Delta)> frames = [];
        _pipeline.Add(new Recorder(frames));
        Frames(0, 1);

        _timing.Engine.Source = other;
        _pipeline.RunFrame();
        other.Now = 101;
        _pipeline.RunFrame();

        frames.Should().Equal((0, 0), (1, 1), (100, 0), (101, 1));
    }

    [Fact]
    public void ClocksOfDifferentSources_StepEachByItsOwn()
    {
        var server = new ManualTimeSource { Now = 50 };
        List<(double Time, double Delta)> game = [];
        List<(double Time, double Delta)> net = [];
        _pipeline.Add(new Recorder(game));
        _pipeline.Add(new Recorder(net), _timing.CreateClock("Net", source: server));
        Frames(0);

        server.Now = 53;
        Frames(1);
        Frames(2);

        game.Should().Equal((0, 0), (1, 1), (2, 1));
        net.Should().Equal((50, 0), (53, 3), (53, 0));
    }

    [Fact]
    public void TheLongestStep_IsCountedOnEachSource()
    {
        var server = new ManualTimeSource();
        List<(double Time, double Delta)> game = [];
        List<(double Time, double Delta)> net = [];
        _pipeline.Add(new Recorder(game));
        _pipeline.Add(new Recorder(net), _timing.CreateClock("Net", scale: 0.5, source: server));
        _pipeline.MaxDeltaTime = 2;
        Frames(0);

        server.Now = 8;
        Frames(1);

        game[1].Should().Be((1, 1));
        net[1].Should().Be((4, 1), "2 seconds of the source are 1 of the clock");
    }

    [Fact]
    public void TheLongestStep_HoldsInTheFrameThatChangesTheSource()
    {
        List<(double Time, double Delta)> frames = [];
        _pipeline.Add(new Recorder(frames));
        _pipeline.MaxDeltaTime = 0.5;
        Frames(0);

        // A level was loaded for 10 seconds, then the clock got another source
        _source.Now = 10;
        _timing.Engine.Source = new ManualTimeSource { Now = 3 };
        _pipeline.RunFrame();

        frames[1].Should().Be((3, 0.5));
    }

    [Fact]
    public void TheLongestStep_ChangesWhileTheLoopRuns()
    {
        List<(double Time, double Delta)> frames = [];
        _pipeline.Add(new Recorder(frames));
        Frames(0, 2);

        _pipeline.MaxDeltaTime = 0.5;
        Frames(4);

        frames.Should().Equal((0, 0), (2, 2), (4, 0.5));
    }

    [Fact]
    public void TheLimits_RefuseWhatMakesNoSense()
    {
        ((Action)(() => _pipeline.MaxDeltaTime = double.NaN)).Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => _pipeline.MaxFixedSteps = -1)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void OnlyTheStagesThatAreRun_AreCalled_InTheOrderOfTheCaller()
    {
        _pipeline.Add(new Participant("a", _calls));

        _pipeline.Begin();
        _pipeline.Run(PipelineStage.Render);
        _pipeline.Run(PipelineStage.Update);
        _pipeline.End();

        _calls.Should().Equal("a Render 0 0", "a Update 0 0");
    }

    [Fact]
    public void TheEnd_IsToldAfterEveryone_AndAFailureInItIsReported()
    {
        _pipeline.Add(new Participant("a", _calls, Groups.Update));
        _pipeline.Ended += () => _calls.Add($"ended {_pipeline.Index}");
        _pipeline.Ended += () => throw new InvalidOperationException("a broken end");

        Frames(0, 1);

        _calls.Should().Equal("a Update 0 0", "ended 0", "a Update 1 1", "ended 1");
        _output.ToString().Should().Contain("a broken end");
    }

    [Fact]
    public void AStopOfTheCaller_SkipsTheStagesLeft_AndOnlyInThisRun()
    {
        using var stop = new CancellationTokenSource();
        // ReSharper disable once AccessToDisposedClosure
        _pipeline.Add(new Participant("a", _calls, Groups.Update) { OnUpdate = _ => stop.Cancel() });
        _pipeline.Add(new Participant("b", _calls, Groups.Render));

        _pipeline.Begin(stop.Token);
        _pipeline.Run(PipelineStage.Update);
        _pipeline.Run(PipelineStage.Render);
        _pipeline.End();
        _calls.Should().Equal("a Update 0 0");

        Frames(0);
        _calls.Should().Contain("b Render 1 0");
    }

    [Fact]
    public void ARun_HasOneCaller_AndABeginning()
    {
        _pipeline.Invoking(pipeline => pipeline.Run(PipelineStage.Update)).Should().Throw<InvalidOperationException>();
        _pipeline.Invoking(pipeline => pipeline.End()).Should().Throw<InvalidOperationException>();

        _pipeline.Begin();
        _pipeline.Invoking(pipeline => pipeline.Begin()).Should().Throw<InvalidOperationException>().WithMessage("*Main*");
        _pipeline.End();
        _pipeline.Index.Should().Be(1);
    }

    [Flags]
    private enum Groups
    {
        Update = 1,
        Fixed = 2,
        Render = 4,
        All = Update | Fixed | Render
    }

    private sealed class ManualTimeSource : ITimeSource
    {
        private double _now;

        // Called once, after the time was asked for the next time
        public Action? AfterNext { get; set; }

        public double Now
        {
            get
            {
                double now = _now;
                Action? after = AfterNext;
                AfterNext = null;
                after?.Invoke();
                return now;
            }
            set => _now = value;
        }
    }

    // Writes down the time and the step of every update
    private sealed class Recorder(List<(double Time, double Delta)> frames)
        : Core.Quantization.Quant<Core.Quantization.MetaQuant>(new Core.Quantization.MetaQuant()), IUpdatable
    {
        public void Update(in StageContext context)
        {
            frames.Add((context.Time, context.DeltaTime));
        }
    }

    private sealed class NotAParticipant : IQuant
    {
        public Identifier UID => throw new NotSupportedException();

        public IMetaQuant Meta => throw new NotSupportedException();

        public IReadOnlyList<IMetaQuant> Metas => [];

        public TMeta? FindMeta<TMeta>()
            where TMeta : class, IMetaQuant
        {
            return null;
        }
    }

    private sealed class Participant(string name, List<string> calls, Groups groups = Groups.All)
        : IUpdatable, IFixedUpdatable, IRenderable
    {
        public Action<ulong>? OnUpdate { get; set; }

        public Action<double>? OnFixed { get; set; }

        public Identifier UID => throw new NotSupportedException();

        public IMetaQuant Meta => throw new NotSupportedException();

        public IReadOnlyList<IMetaQuant> Metas => [];

        public TMeta? FindMeta<TMeta>()
            where TMeta : class, IMetaQuant
        {
            return null;
        }

        public void PreUpdate(in StageContext context)
        {
            Record(Groups.Update, in context);
        }

        public void FixedUpdate(in FixedContext context)
        {
            if ((groups & Groups.Fixed) != 0)
            {
                calls.Add($"{name} FixedUpdate {context.Step} {context.DeltaTime:0.###}");
            }

            OnFixed?.Invoke(context.DeltaTime);
        }

        public void Update(in StageContext context)
        {
            Record(Groups.Update, in context);
            OnUpdate?.Invoke(context.RunIndex);
        }

        public void PostUpdate(in StageContext context)
        {
            Record(Groups.Update, in context);
        }

        public void PreRender(in StageContext context)
        {
            Record(Groups.Render, in context);
        }

        public void Render(in StageContext context)
        {
            Record(Groups.Render, in context);
        }

        public void PostRender(in StageContext context)
        {
            Record(Groups.Render, in context);
        }

        // Participants of the update group only record Update itself, to keep the expectations short
        private void Record(Groups group, in StageContext context)
        {
            if ((groups & group) == 0)
            {
                return;
            }

            if (group == Groups.Update && context.Stage != PipelineStage.Update && groups != Groups.All)
            {
                return;
            }

            calls.Add($"{name} {context.Stage} {context.RunIndex} {context.DeltaTime:0.###}");
        }
    }

    private sealed class RecordingSession(ProfilerDetail detail)
        : IProfilerSession
    {
        private readonly List<ProfilerEvent> _events = [];

        public ProfilerDetail Detail { get; } = detail;

        public IReadOnlyList<ProfilerEvent> Events
        {
            get
            {
                lock (_events)
                {
                    return [.. _events];
                }
            }
        }

        public void Write(in ProfilerEvent profilerEvent)
        {
            lock (_events)
            {
                _events.Add(profilerEvent);
            }
        }
    }

    private sealed class RecordedEngine
        : IEngineInstance
    {
        public string Name => "Recorded";

        public IEngineControl Control => throw new NotSupportedException();

        public ITimingSystem Timing => throw new NotSupportedException();

        public Kernel.Loops.IMaintainer Maintainer => throw new NotSupportedException();

        public IPipeline MainPipeline => throw new NotSupportedException();

        public ITimers Timers => throw new NotSupportedException();

        public Stellar.Kernel.Threading.IMainThreadDispatcher Dispatcher => throw new NotSupportedException();

        public Kernel.Services.IServiceCatalog? Services => null;

        public IPipeline CreatePipeline(string name, IClock? clock = null)
        {
            throw new NotSupportedException();
        }
    }
}
