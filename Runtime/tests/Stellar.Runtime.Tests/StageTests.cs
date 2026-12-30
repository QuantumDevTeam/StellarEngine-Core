using Stellar.Core.Quantization;
using Stellar.Core.Timing;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Loops;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Diagnostics;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Loops;
using Stellar.Runtime.Pipelines;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Tests;

/// <summary>
/// The stages of a pipeline: those of one's own, and what a stage waits for.
/// </summary>
public sealed class StageTests
    : IDisposable
{
    // Long enough for a slow machine, short enough that a hang fails the test instead of the run
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly List<string> _calls = [];
    private readonly StringWriter _output = new();
    private readonly EngineControl _control = new();
    private readonly Catcher _catcher;
    private readonly TimingSystem _timing;
    private readonly Pipeline _pipeline;
    private readonly FakeJobs _jobs;

    public StageTests()
    {
        _catcher = new RuntimeCatchers(new RuntimeLog(fallback: _output), () => null, () => false).MainLoop;
        _timing = new TimingSystem(new StandingTime(), 0);
        (IJobSystem system, _jobs) = FakeJobs.Make();
        _pipeline = Make("Main");
        _pipeline.JobSystem = () => system;
    }

    public void Dispose()
    {
        _control.Dispose();
    }

    private Pipeline Make(string name)
    {
        return new Pipeline(name, _timing.Engine, _catcher, _control);
    }

    [Fact]
    public void AStageOfOnesOwn_CallsWhoeverImplementsItsContract_AddedBeforeItOrAfter()
    {
        _pipeline.Add(new Body("before", _calls));
        IStage physics = _pipeline.Create<IPhysics>("Physics");
        _pipeline.Add(new Body("after", _calls));
        _pipeline.Add(new Body("first", _calls), order: -1);

        _pipeline.RunFrame();

        _calls
            .Where(call => call.EndsWith("Physics"))
            .Should()
            .Equal("first Physics", "before Physics", "after Physics");
        _calls.Should().Contain("before Update");
        _pipeline.Stages.Should().EndWith(physics).And.HaveCount(8);
        physics.Pipeline.Should().BeSameAs(_pipeline);
    }

    [Fact]
    public void ARemovedParticipant_LeavesEveryStage()
    {
        _pipeline.Create<IPhysics>("Physics");
        var body = new Body("body", _calls);
        _pipeline.Add(body);
        _pipeline.RunFrame();
        _calls.Clear();

        _pipeline.Remove(body).Should().BeTrue();
        _pipeline.RunFrame();

        _calls.Should().BeEmpty();
    }

    [Fact]
    public void AMethodLeftEmpty_IsNotCalled_AndTheOneOfADerivedContractIs()
    {
        IStage early = _pipeline.Create<ITwoSteps>("Early", nameof(ITwoSteps.Early));
        _pipeline.Create<ITwoSteps>("Late", nameof(ITwoSteps.Late));
        _pipeline.Add(new OnlyLate(_calls));
        _pipeline.Add(new Derived(_calls));

        _pipeline.RunFrame();

        _calls.Should().Equal("derived early", "only late", "derived late");
        ((Stage)early).Entries.Should().HaveCount(1);
    }

    [Fact]
    public void AContractThatIsNotClear_IsRefused()
    {
        _pipeline
            .Invoking(it => it.Create<ITwoSteps>("Steps"))
            .Should()
            .Throw<ArgumentException>()
            .WithMessage("*Early, Late*");
        _pipeline
            .Invoking(it => it.Create<ITwoSteps>("Steps", "Never"))
            .Should()
            .Throw<ArgumentException>()
            .WithMessage("*Never*");
        _pipeline.Invoking(it => it.Create<IEmpty>("Empty")).Should().Throw<ArgumentException>();
        _pipeline
            .Invoking(it => it.Create<Body>("Body"))
            .Should()
            .Throw<ArgumentException>()
            .WithMessage("*not an interface*");
        _pipeline
            .Invoking(it => it.Create<IPhysics>("Update"))
            .Should()
            .Throw<ArgumentException>()
            .WithMessage("*Update already*");
    }

    [Fact]
    public void AStageOfAnotherPipeline_IsRefused()
    {
        Pipeline other = Make("Other");
        _pipeline.Begin();

        _pipeline
            .Invoking(it => it.RunStage(other.Update))
            .Should()
            .Throw<ArgumentException>()
            .WithMessage("*Main*");
        _pipeline
            .Invoking(it => it.Between(it.Update, other.Render, FakeJobs.Job()))
            .Should()
            .Throw<ArgumentException>();
        _pipeline
            .Invoking(it => it.Between(it.Update, other.Next, FakeJobs.Job()))
            .Should()
            .Throw<ArgumentException>();
    }

    [Fact]
    public async Task AStage_StartsWhenItsJobHasEnded_AndTheCallerIsFreeMeanwhile()
    {
        _pipeline.Add(new Body("body", _calls));
        IJob job = FakeJobs.Job();
        _pipeline.Update.WaitFor(job);
        _pipeline.Begin();

        Task update = _pipeline.Run(_pipeline.Update).AsTask();
        update.IsCompleted.Should().BeFalse();
        _calls.Should().BeEmpty();

        // Nothing else may be run meanwhile
        _pipeline
            .Invoking(it => it.RunStage(it.Render))
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*await*");
        _pipeline.Invoking(it => it.End()).Should().Throw<InvalidOperationException>();

        _jobs.End(job);
        await update.WaitAsync(Timeout);
        _calls.Should().Equal("body Update");
        _pipeline.End();

        // For one time only
        _pipeline.Begin();
        _pipeline.Run(_pipeline.Update).IsCompleted.Should().BeTrue();
        _pipeline.End();
    }

    [Fact]
    public void AJobTheCallerEndsByHelping_NeedsNoWait()
    {
        List<string> helped = [];
        _jobs.OnHelp = _ =>
        {
            helped.Add("help");
            return true;
        };
        _pipeline.Update.WaitFor(FakeJobs.Job());
        _pipeline.Update.WaitFor(FakeJobs.Job());
        _pipeline.Begin();

        _pipeline.Run(_pipeline.PreUpdate).IsCompleted.Should().BeTrue();
        helped.Should().BeEmpty("the stage before does not need them");

        _pipeline.Run(_pipeline.Update).IsCompleted.Should().BeTrue();
        helped.Should().HaveCount(2);
    }

    [Fact]
    public async Task AJobThatIsGoneWithoutAWord_IsNotedAnyway()
    {
        IJob job = FakeJobs.Job();
        _pipeline.Update.WaitFor(job);
        _pipeline.Begin();
        Task update = _pipeline.Run(_pipeline.Update).AsTask();

        _jobs.End(job, false);

        await update.WaitAsync(Timeout);
    }

    [Fact]
    public void AJobWhoseEndIsBeingTold_IsNotWaitedFor()
    {
        IJob job = FakeJobs.Job();
        _jobs.Telling = job.UID;
        _pipeline.Update.WaitFor(job);
        _pipeline.Begin();

        _pipeline.Run(_pipeline.Update).IsCompleted.Should().BeTrue();
    }

    [Fact]
    public async Task Next_IsWhateverStageComes_AndNextTimeAnother()
    {
        foreach (IStage stage in new[] { _pipeline.Render, _pipeline.PreUpdate })
        {
            IJob job = FakeJobs.Job();
            _pipeline.Next.WaitFor(job);
            _pipeline.Begin();

            Task run = _pipeline.Run(stage).AsTask();
            run.IsCompleted.Should().BeFalse();
            _jobs.End(job);
            await run.WaitAsync(Timeout);

            _pipeline.Run(_pipeline.PostRender).IsCompleted.Should().BeTrue();
            _pipeline.End();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AJobBetweenTwoStages_StartsAfterTheFirst_AndTheSecondWaits(bool isNext)
    {
        IJob job = FakeJobs.Job();
        _jobs.OnSchedule = given => _calls.Add(ReferenceEquals(given, job) ? "job" : "another");
        _pipeline.Add(new Body("a", _calls));
        _pipeline.Add(new Body("b", _calls));
        _pipeline.Between(_pipeline.Update, isNext ? _pipeline.Next : _pipeline.Render, job);
        _pipeline.Begin();

        _pipeline.Run(_pipeline.Update).IsCompleted.Should().BeTrue();
        _calls.Should().Equal("a Update", "b Update", "job");

        Task render = _pipeline.Run(_pipeline.Render).AsTask();
        render.IsCompleted.Should().BeFalse();
        _jobs.End(job);
        await render.WaitAsync(Timeout);
        _pipeline.End();

        _pipeline.RunFrame();
        _calls.Count(call => call == "job").Should().Be(1);
    }

    [Fact]
    public void WithoutAJobSystem_JobsAreNotWaitedFor_AndNoneCanRunBetweenStages()
    {
        _pipeline.JobSystem = null;
        _pipeline.Add(new Body("body", _calls));
        _pipeline.Update.WaitFor(FakeJobs.Job());

        _pipeline
            .Invoking(it => it.Between(it.Update, it.Render, FakeJobs.Job()))
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*no job system*");
        _pipeline.RunFrame();

        _calls.Should().Equal("body Update");
    }

    [Fact]
    public async Task ATask_IsWaitedFor_AndAFailedOneIsReported_ButTheStageRuns()
    {
        _pipeline.Add(new Body("body", _calls));
        var source = new TaskCompletionSource();
        _pipeline.Update.WaitFor(source.Task);
        _pipeline.Begin();

        Task update = _pipeline.Run(_pipeline.Update).AsTask();
        update.IsCompleted.Should().BeFalse();
        source.SetException(new InvalidOperationException("broken file"));
        await update.WaitAsync(Timeout);

        _calls.Should().Equal("body Update");
        _output.ToString().Should().Contain("broken file").And.Contain("Update waits for");
    }

    [Fact]
    public void AFailedWait_IsReported_AndTheStageRuns()
    {
        _pipeline.Add(new Body("body", _calls));
        _jobs.OnHelp = _ => throw new InvalidOperationException("broken wait");
        _pipeline.Update.WaitFor(FakeJobs.Job());

        _pipeline.RunFrame();

        _calls.Should().Equal("body Update");
        _output.ToString().Should().Contain("broken wait");
    }

    [Fact]
    public async Task AStop_EndsTheWait_AndTheStageDoesNotRunWithoutItsJob()
    {
        _pipeline.Add(new Body("body", _calls));
        IJob job = FakeJobs.Job();
        _pipeline.Update.WaitFor(job);
        using var stop = new CancellationTokenSource();
        _pipeline.Begin(stop.Token);
        Task update = _pipeline.Run(_pipeline.Update).AsTask();

        await stop.CancelAsync();
        await update.WaitAsync(Timeout);
        _pipeline.End();
        _calls.Should().BeEmpty();

        // The next run still needs it
        _pipeline.Begin();
        update = _pipeline.Run(_pipeline.Update).AsTask();
        update.IsCompleted.Should().BeFalse();
        _jobs.End(job);
        await update.WaitAsync(Timeout);
        _calls.Should().Equal("body Update");
    }

    [Fact]
    public void TheThreadOfALoop_WorksWhileAStageWaits_AndTheStageComesBackToIt()
    {
        using var dispatcher = new MainThreadDispatcher();
        var maintainer = new LoopMaintainer(dispatcher, _catcher, _control);
        IJob job = FakeJobs.Job();
        _pipeline.Update.WaitFor(job);
        int thread = 0;
        _pipeline.Add(new Body("body", _calls) { OnUpdate = () => thread = Environment.CurrentManagedThreadId });

        // Posted to the thread that waits: it would never run if the wait held the thread
        var loop = new OneFrame(_pipeline, () => dispatcher.Post(() => _jobs.End(job)));
        maintainer.Main = loop;
        maintainer.Start(loop);
        using var guard = new Timer(_ => _control.RequestStop(StopReason.Regular), null, Timeout,
            System.Threading.Timeout.InfiniteTimeSpan);
        maintainer.Run();

        _calls.Should().Equal("body Update");
        thread.Should().Be(Environment.CurrentManagedThreadId);
    }

    private sealed class OneFrame(IPipeline pipeline, Action before)
        : FrameLoop<FrameLoopMeta>(new FrameLoopMeta("Main", LoopPlacement.MainThread) { MaxFrames = 1 })
    {
        protected override async ValueTask Frame(ILoopContext context)
        {
            before();
            pipeline.Begin(context.StopToken);
            await pipeline.Run(pipeline.Update);
            pipeline.End();
        }
    }

    private interface IPhysics
        : IParticipant
    {
        void Step(in StageContext context);
    }

    private interface ITwoSteps
        : IParticipant
    {
        void Early(in StageContext context)
        {
        }

        void Late(in StageContext context);
    }

    private interface IWithEarly
        : ITwoSteps
    {
        List<string> Calls { get; }

        void ITwoSteps.Early(in StageContext context)
        {
            Calls.Add("derived early");
        }
    }

    private interface IEmpty
        : IParticipant;

    private sealed class Body(string name, List<string> calls)
        : Quant<MetaQuant>(new MetaQuant()), IPhysics, IUpdatable
    {
        public Action? OnUpdate { get; init; }

        public void Step(in StageContext context)
        {
            calls.Add($"{name} {context.Stage.Label.Name}");
        }

        public void Update(in StageContext context)
        {
            calls.Add($"{name} {context.Stage.Label.Name}");
            OnUpdate?.Invoke();
        }
    }

    private sealed class OnlyLate(List<string> calls)
        : Quant<MetaQuant>(new MetaQuant()), ITwoSteps
    {
        public void Late(in StageContext context)
        {
            calls.Add("only late");
        }
    }

    private sealed class Derived(List<string> calls)
        : Quant<MetaQuant>(new MetaQuant()), IWithEarly
    {
        public List<string> Calls => calls;

        public void Late(in StageContext context)
        {
            calls.Add("derived late");
        }
    }

    private sealed class StandingTime
        : ITimeSource
    {
        public double Now => 100;
    }
}
