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
using Stellar.Runtime.Loop;
using Stellar.Runtime.Threading;

using ITimer = Stellar.Kernel.Timing.ITimer;

namespace Stellar.Runtime.Tests;

public sealed class MainLoopTests : IDisposable
{
    private readonly List<string> _calls = [];
    private readonly StringWriter _output = new();
    private readonly MainThreadDispatcher _dispatcher = new();
    private readonly EngineControl _control = new();
    private readonly ManualTimeSource _source = new();
    private readonly Catcher _catcher;
    private readonly TimingSystem _timing;
    private readonly MainLoops _loops;

    public MainLoopTests()
    {
        _catcher = new RuntimeCatchers(new RuntimeLog(fallback: _output), () => null, () => false).MainLoop;
        _timing = new TimingSystem(_source, 0);
        _loops = new MainLoops(new MainLoopOptions { Name = "Main", MaxDeltaTime = 0 }, _timing, _dispatcher, _catcher,
            _control);
    }

    private MainLoop Loop => _loops.PrimaryLoop;

    public void Dispose()
    {
        _loops.Stop();
        _dispatcher.Dispose();
        _control.Dispose();
    }

    private void Frames(params double[] times)
    {
        foreach (double time in times)
        {
            _source.Now = time;
            Loop.RunFrame(time);
        }
    }

    [Fact]
    public void TheJobsDueBeforeAPhase_AreWaitedForRightBeforeIt()
    {
        Loop.Add(new Participant("game", _calls, Phases.Update));
        Loop.JobSystem = () => RecordingScheduler.System(phase =>
        {
            _calls.Add($"jobs of {phase}");
            return true;
        });

        Frames(0);

        _calls.Should().Equal("jobs of PreUpdate", "jobs of Update", "game Update 0 0", "jobs of PostUpdate",
            "jobs of PreRender", "jobs of Render", "jobs of PostRender");
    }

    [Fact]
    public void AJobThatDoesNotEnd_DoesNotKeepTheEngineFromStopping()
    {
        Loop.Add(new Participant("game", _calls, Phases.Update));
        int asked = 0;
        Loop.JobSystem = () => RecordingScheduler.System(_ =>
        {
            if (++asked == 3)
            {
                _control.RequestStop(StopReason.Regular);
            }

            return false;
        });

        Frames(0);

        asked.Should().Be(3);
        _calls.Should().BeEmpty("the phase needs the job, so it does not run without it");
    }

    [Fact]
    public void ATimerAddedWhileAFrameRuns_OnAClockItDoesNotKnow_WaitsForTheNextFrame()
    {
        // Another thread may add it between the reading of the clocks and the run of the timers
        IClock clock = _timing.CreateClock("late");
        var timers = new LoopTimers(new LoopFailures(Loop, _catcher, _control));
        var clocks = new LoopClocks();
        clocks.Begin(0, 1);
        clocks.End();
        int ran = 0;
        timers.Add(new Stellar.Runtime.Loop.Timer(clock, 0, 0, () => ran++));

        timers.Run(clocks);
        ran.Should().Be(0);

        clocks.Begin(1, 1);
        timers.Follow(clocks);
        clocks.End();
        timers.Run(clocks);
        ran.Should().Be(1);
    }

    [Fact]
    public void AFailedWait_IsReported_AndTheFrameGoesOn()
    {
        Loop.Add(new Participant("game", _calls, Phases.Update));
        Loop.JobSystem = () => RecordingScheduler.System(phase =>
            phase == FramePhase.Update ? throw new InvalidOperationException("broken wait") : true);

        Frames(0);

        _calls.Should().Equal("game Update 0 0");
        _output.ToString().Should().Contain("broken wait");
    }

    [Fact]
    public void ARecordedLoop_MarksFramesAndPhases_AndParticipantsOnDemand()
    {
        var engine = new RecordedEngine();
        var session = new RecordingSession(ProfilerDetail.Participants);
        Loop.Add(new Participant("a", _calls));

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
    public void AFrame_RunsEveryPhase_InOrder()
    {
        _timing.Engine.FixedStep = 0.5;
        Loop.Add(new Participant("a", _calls));

        Frames(0, 0.5);

        _calls.Should().Equal(
            "a PreUpdate 0 0", "a Update 0 0", "a PostUpdate 0 0", "a PreRender 0 0",
            "a Render 0 0", "a PostRender 0 0",
            "a PreUpdate 1 0.5", "a FixedUpdate 1 0.5", "a Update 1 0.5", "a PostUpdate 1 0.5", "a PreRender 1 0.5",
            "a Render 1 0.5", "a PostRender 1 0.5");
        Loop.FrameIndex.Should().Be(2);
    }

    [Fact]
    public void Order_LowerFirst_ThenArrival()
    {
        Loop.Add(new Participant("game", _calls, Phases.Update));
        Loop.Add(new Participant("engine", _calls, Phases.Update), order: -10);
        Loop.Add(new Participant("late", _calls, Phases.Update));

        Frames(0);

        _calls.Should().Equal("engine Update 0 0", "game Update 0 0", "late Update 0 0");
    }

    [Fact]
    public void AParticipantOfNoPhase_IsRejected()
    {
        Action action = () => Loop.Add(new NotAParticipant());

        action.Should().Throw<ArgumentException>().WithMessage("*no phase*");
    }

    [Fact]
    public void Changes_TakeEffectNextFrame()
    {
        var second = new Participant("b", _calls, Phases.Update);
        Participant? first = null;
        first = new Participant("a", _calls, Phases.Update)
        {
            OnUpdate = frame =>
            {
                if (frame != 0)
                {
                    return;
                }

                Loop.Remove(first!).Should().BeTrue();
                Loop.Add(second);
            }
        };
        Loop.Add(first);

        Frames(0, 1);

        _calls.Should().Equal("a Update 0 0", "b Update 1 1");
    }

    [Fact]
    public void AFailingParticipant_DoesNotStopTheOthers_NorTheLoop()
    {
        Loop.Add(new Participant("bad", _calls, Phases.Update)
            { OnUpdate = _ => throw new InvalidOperationException("boom") });
        Loop.Add(new Participant("good", _calls, Phases.Update));

        Frames(0, 1);

        _calls.Should().Contain(["good Update 0 0", "good Update 1 1"]);
        _output.ToString().Should().Contain("boom").And.Contain("Update of");
        _control.IsStopRequested.Should().BeFalse();
    }

    [Fact]
    public void APausedLoop_SkipsThePhases_ButRunsPostedWork()
    {
        int ran = 0;
        Loop.Add(new Participant("a", _calls));
        Loop.Pause();
        _dispatcher.Post(() => ran++);

        Frames(0, 1, 2);

        _calls.Should().BeEmpty();
        ran.Should().Be(1);
        Loop.State.Should().Be(EngineState.Paused);
    }

    [Fact]
    public void APausedClock_StopsItsParticipants_AndNobodyElse()
    {
        IClock simulation = _timing.CreateClock("Simulation", scale: 0.5);
        Loop.Add(new Participant("world", _calls, Phases.Update), simulation);
        Loop.Add(new Participant("hud", _calls, Phases.Update));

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
        Loop.Add(new Participant("physics", _calls, Phases.Fixed) { OnFixed = delta => steps.Add(delta) });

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
        Loop.Schedule(1, () => once++);
        ITimer timer = Loop.Schedule(1, () => repeated++, simulation, 1);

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
        Loop.Schedule(1, () => runs.Add(_source.Now), period: 1);

        Frames(0, 1, 3.5, 4, 4.5, 5, 7, 7.5, 8);

        runs.Should().Equal(1, 3.5, 4, 5, 7, 8);
    }

    [Fact]
    public void ATimerWithAPeriodNearZero_RunsEveryFrame()
    {
        int runs = 0;
        Loop.Schedule(0, () => runs++, period: double.Epsilon);

        Frames(1, 1.25, 1.5, 100);

        runs.Should().Be(4);
    }

    [Fact]
    public void AScaleChangedByPostedWork_DoesNotTakeTheFrameBack()
    {
        IClock simulation = _timing.CreateClock("Simulation");
        Loop.Add(new Participant("game", _calls, Phases.Update), simulation);
        Frames(0, 1);
        _calls.Clear();

        // Runs in the frame of 2, before the clocks are read, and takes half a second itself
        _dispatcher.Post(() =>
        {
            _source.Now = 2.5;
            simulation.Scale = 5;
        });
        Frames(2, 3);

        // From 1 to the 2.5 of the change, then half a second at the new scale: 4 in all
        _calls.Should().Equal("game Update 2 1.5", "game Update 3 2.5");
    }

    [Fact]
    public void ARemovedClock_StopsWhoFollowsIt()
    {
        IClock simulation = _timing.CreateClock("Simulation");
        int ran = 0;
        Loop.Add(new Participant("game", _calls, Phases.Update), simulation);
        ITimer timer = Loop.Schedule(2, () => ran++, simulation);
        Frames(0, 1);
        _calls.Clear();

        _timing.Remove(simulation);
        Frames(2, 5);

        _calls.Should().BeEmpty();
        ran.Should().Be(0);
        timer.IsActive.Should().BeFalse("it has nothing to wait for");
    }

    [Fact]
    public void AnAttachedLoop_RunsAFrameAtTheEndOfEachFrameOfItsHost()
    {
        IMainLoop tools = _loops.Create(new MainLoopOptions { Name = "Tools", MaxDeltaTime = 0 });
        tools.Add(new Participant("tool", _calls, Phases.Update));
        Loop.Add(new Participant("main", _calls, Phases.Update));

        Frames(0, 1);

        _calls.Should().Equal("main Update 0 0", "tool Update 0 0", "main Update 1 1", "tool Update 1 1");
        tools.Clock.Parent.Should().BeSameAs(_timing.Engine);

        _loops.Remove(tools).Should().BeTrue();
        _timing.Find("Tools").Should().BeNull();
        Frames(2);
        _calls.Should().EndWith("main Update 2 1");
    }

    [Fact]
    public void ADedicatedLoop_RunsOnItsOwnThread_UntilTheLoopsStop()
    {
        HashSet<int> threads = [];
        var loops = new MainLoops(new MainLoopOptions { Name = "Main" }, new TimingSystem(), _dispatcher, _catcher,
            _control);
        IMainLoop worker = loops.Create(new MainLoopOptions
            { Name = "Streaming", Threading = MainLoopThreading.Dedicated, TargetFrameRate = 200 });
        worker.Add(new Participant("stream", [], Phases.Update)
        {
            OnUpdate = _ =>
            {
                lock (threads)
                {
                    threads.Add(Environment.CurrentManagedThreadId);
                }
            }
        });

        loops.Start();
        SpinWait.SpinUntil(() => worker.FrameIndex > 3, TimeSpan.FromSeconds(5)).Should().BeTrue();
        loops.Stop();

        threads.Should().ContainSingle().Which.Should().NotBe(Environment.CurrentManagedThreadId);
        worker.State.Should().Be(EngineState.Stopped);
    }

    [Fact]
    public void Run_StopsWhenAnotherThreadStopsTheEngine()
    {
        var loops = new MainLoops(new MainLoopOptions { Name = "Main" }, new TimingSystem(), _dispatcher, _catcher,
            _control);
        loops.PrimaryLoop.Add(new Participant("a", _calls, Phases.Update)
        {
            OnUpdate = frame =>
            {
                if (frame == 5)
                {
                    Task.Run(() => _control.RequestStop(StopReason.Regular)).Wait();
                }
            }
        });

        loops.PrimaryLoop.Run();

        loops.PrimaryLoop.FrameIndex.Should().BeInRange(6, 7);
        loops.PrimaryLoop.State.Should().Be(EngineState.Stopped);
    }

    [Fact]
    public void TargetFrameRate_WaitsBetweenFrames_AndRunsPostedWorkMeanwhile()
    {
        var loops = new MainLoops(new MainLoopOptions { Name = "Main", TargetFrameRate = 50 }, new TimingSystem(),
            _dispatcher, _catcher, _control);
        loops.PrimaryLoop.MaxFrames = 5;
        int posted = 0;
        loops.PrimaryLoop.Add(new Participant("a", _calls, Phases.Update)
        {
            OnUpdate = frame =>
            {
                if (frame == 1)
                {
                    Task.Run(() => _dispatcher.Post(() => posted++));
                }
            }
        });

        var watch = System.Diagnostics.Stopwatch.StartNew();
        loops.PrimaryLoop.Run();

        // Four waits of 20 ms between five frames
        watch.Elapsed.TotalMilliseconds.Should().BeGreaterThan(70);
        posted.Should().Be(1);
        _control.StopReason.Should().Be(StopReason.Regular);
    }

    [Fact]
    public async Task Dispatcher_InvokeAsync_FromAnotherThread_RunsOnTheMainThread()
    {
        int mainThread = Environment.CurrentManagedThreadId;
        int ranOn = 0;

        var invoked = Task.Run(() => _dispatcher.InvokeAsync(() => ranOn = Environment.CurrentManagedThreadId));

        while (!invoked.IsCompleted)
        {
            _dispatcher.Drain(_catcher, CatchLevel.MainLoop);
            Thread.Sleep(1);
        }

        await invoked;
        ranOn.Should().Be(mainThread);
    }

    [Fact]
    public void Pump_BringsAwaitBackToTheMainThread()
    {
        int mainThread = Environment.CurrentManagedThreadId;

        int after = MainThreadPump.Run(_dispatcher, _catcher, CatchLevel.MainLoop, async () =>
        {
            await Task.Delay(10);
            await Task.Run(() => { });
            return Environment.CurrentManagedThreadId;
        });

        after.Should().Be(mainThread);
    }

    [Fact]
    public void Control_FirstStopWins()
    {
        _control.RequestStop(StopReason.ModuleUnloading);
        _control.RequestStop(StopReason.CriticalError);

        _control.StopReason.Should().Be(StopReason.ModuleUnloading);
        _control.StopToken.IsCancellationRequested.Should().BeTrue();
    }

    [Flags]
    private enum Phases
    {
        Update = 1,
        Fixed = 2,
        Render = 4,
        All = Update | Fixed | Render
    }

    private sealed class ManualTimeSource : ITimeSource
    {
        public double Now { get; set; }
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

    private sealed class Participant(string name, List<string> calls, Phases phases = Phases.All)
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

        public void PreUpdate(in FrameContext context)
        {
            Record(Phases.Update, in context);
        }

        public void FixedUpdate(in FixedContext context)
        {
            if ((phases & Phases.Fixed) != 0)
            {
                calls.Add($"{name} FixedUpdate {context.Step} {context.DeltaTime:0.###}");
            }

            OnFixed?.Invoke(context.DeltaTime);
        }

        public void Update(in FrameContext context)
        {
            Record(Phases.Update, in context);
            OnUpdate?.Invoke(context.FrameIndex);
        }

        public void PostUpdate(in FrameContext context)
        {
            Record(Phases.Update, in context);
        }

        public void PreRender(in FrameContext context)
        {
            Record(Phases.Render, in context);
        }

        public void Render(in FrameContext context)
        {
            Record(Phases.Render, in context);
        }

        public void PostRender(in FrameContext context)
        {
            Record(Phases.Render, in context);
        }

        // Participants of the update group only record Update itself, to keep the expectations short
        private void Record(Phases group, in FrameContext context)
        {
            if ((phases & group) == 0)
            {
                return;
            }

            if (group == Phases.Update && context.Phase != FramePhase.Update && phases != Phases.All)
            {
                return;
            }

            calls.Add($"{name} {context.Phase} {context.FrameIndex} {context.DeltaTime:0.###}");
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

        public IMainLoops Loops => throw new NotSupportedException();

        public Stellar.Kernel.Threading.IMainThreadDispatcher Dispatcher => throw new NotSupportedException();

        public Kernel.Services.IServiceCatalog? Services => null;
    }
}
