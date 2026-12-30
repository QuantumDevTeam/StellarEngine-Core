using Stellar.Core.Timing;
using Stellar.Kernel;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;
using Stellar.Runtime.Diagnostics;
using Stellar.Runtime.Failures;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Pipelines;

namespace Stellar.Runtime.Tests;

/// <summary>
/// The fixed steps of a frame: everyone makes a step before anyone makes the next, and each step has its jobs.
/// </summary>
public sealed class FixedStepTests
    : IDisposable
{
    private const double Step = 0.125;

    // Seconds of a simulated run: a loop that makes no steps must fail a test, not hang it
    private const double Limit = 60;

    private readonly List<string> _calls = [];
    private readonly EngineControl _control = new();
    private readonly ManualTimeSource _source = new();
    private readonly TimingSystem _timing;
    private readonly Pipeline _pipeline;

    public FixedStepTests()
    {
        _timing = new TimingSystem(_source, 0) { Engine = { FixedStep = Step } };
        _pipeline = new Pipeline("Main", _timing.Engine,
            new RuntimeCatchers(new RuntimeLog(fallback: new StringWriter()), () => null, () => false).MainLoop,
            _control) { MaxDeltaTime = 0 };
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

    private static double FrameLength(double fps, Random random)
    {
        return fps > 0 ? 1 / fps : 0.001 + random.NextDouble() * 0.1;
    }

    private void AddStepsThatNeedJobs()
    {
        (IJobSystem system, FakeJobs jobs) = FakeJobs.Make();
        jobs.OnHelp = _ =>
        {
            _calls.Add("jobs");
            return true;
        };
        _pipeline.JobSystem = () => system;
        _pipeline.FixedUpdate.WaitFor(FakeJobs.Job());
        _pipeline.Add(new Body((in FixedContext context) =>
        {
            _calls.Add("step");
            context.Pipeline.FixedUpdate.WaitFor(FakeJobs.Job());
        }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public void ATimeSet_NeitherMakesNorMissesSteps(double time)
    {
        ulong last = 0;
        _pipeline.Add(new StepCounter(step => last = step));
        Frames(0, 1);
        last.Should().Be(8);

        _timing.Engine.Time = time;
        Frames(1.25);

        last.Should().Be(10);
    }

    [Fact]
    public void TheMostStepsInAFrame_ChangesWhileTheLoopRuns()
    {
        ulong last = 0;
        _pipeline.Add(new StepCounter(step => last = step));
        Frames(0);

        _pipeline.MaxFixedSteps = 2;
        Frames(1);

        last.Should().Be(2);
    }

    [Fact]
    public void EveryoneMakesAStep_BeforeAnyoneMakesTheNext()
    {
        _pipeline.Add(new Body((in FixedContext _) => _calls.Add("a")));
        _pipeline.Add(new Body((in FixedContext _) => _calls.Add("b")));

        Frames(0, 2 * Step);

        _calls.Should().Equal("a", "b", "a", "b");
    }

    [Fact]
    public void EachClock_MakesItsOwnNumberOfSteps()
    {
        IClock slow = _timing.CreateClock("slow", scale: 0.5);
        _pipeline.Add(new Body((in FixedContext _) => _calls.Add("slow")), slow);
        _pipeline.Add(new Body((in FixedContext _) => _calls.Add("full")));

        Frames(0, 4 * Step);

        _calls.Count(call => call == "slow").Should().Be(2);
        _calls.Count(call => call == "full").Should().Be(4);
    }

    [Fact]
    public void AFrameWithoutSteps_DoesNotWaitForTheirJobs()
    {
        AddStepsThatNeedJobs();

        Frames(0, Step / 4, Step / 2);

        _calls.Should().BeEmpty("nobody needs these jobs in a frame without steps");
    }

    [Fact]
    public void EachStep_WaitsForItsJobs()
    {
        AddStepsThatNeedJobs();

        Frames(0, 3 * Step);

        _calls.Should().Equal("jobs", "step", "jobs", "step", "jobs", "step");
    }

    [Fact]
    public void AStopAskedForInAStep_LeavesTheNextOnesOut()
    {
        _pipeline.Add(new Body((in FixedContext _) =>
        {
            _calls.Add("step");
            _control.RequestStop(StopReason.Regular);
        }));

        Frames(0, 3 * Step);

        _calls.Should().Equal("step");
    }

    [Fact]
    public void AStep_HasItsOwnNumberAndTime_WhateverTheFrame()
    {
        List<(ulong Step, double Time, double Delta)> steps = [];
        _pipeline.Add(new Body((in FixedContext context) =>
            steps.Add((context.Step, context.Time, context.DeltaTime))));

        // One step in the second frame, two in the third, none of them at the moment of its frame
        Frames(10, 10 + 1.5 * Step, 10 + 3.75 * Step);

        steps.Should().Equal((1, Step, Step), (2, 2 * Step, Step), (3, 3 * Step, Step));
    }

    [Fact]
    public void StepsOfDifferentClocks_GoInTheOrderOfTheirMoments()
    {
        IClock slow = _timing.CreateClock("slow", scale: 0.4);
        _pipeline.Add(new Body((in FixedContext context) => _calls.Add($"slow {context.Step}")), slow);
        _pipeline.Add(new Body((in FixedContext context) => _calls.Add($"full {context.Step}")));

        // A step of the slow clock takes 2.5 steps of the other; at the fifth they meet
        Frames(0, 5 * Step);

        _calls.Should().Equal("full 1", "full 2", "slow 1", "full 3", "full 4", "slow 2", "full 5");
    }

    [Theory]
    [InlineData(30)]
    [InlineData(144)]
    [InlineData(0)]
    public void TheOrderOfDifferentClocks_DoesNotDependOnTheFrameRate(double fps)
    {
        const int count = 700;
        IClock third = _timing.CreateClock("third", scale: 0.4);
        IClock twin = _timing.CreateClock("twin");
        _timing.Engine.FixedStep = 0.02;
        _pipeline.Add(new Body((in FixedContext context) => _calls.Add($"full {context.Step}")));
        _pipeline.Add(new Body((in FixedContext context) => _calls.Add($"twin {context.Step}")), twin);
        _pipeline.Add(new Body((in FixedContext context) => _calls.Add($"third {context.Step}")), third);

        // What it must be, by moments of half a step: the third clock needs five of them
        List<string> expected = [];
        for (int moment = 1; expected.Count < count; moment++)
        {
            if (moment % 2 == 0)
            {
                expected.Add($"full {moment / 2}");
                expected.Add($"twin {moment / 2}");
            }

            if (moment % 5 == 0)
            {
                expected.Add($"third {moment / 5}");
            }
        }

        var random = new Random(1);
        for (double now = 0; _calls.Count < count && now < Limit; now += FrameLength(fps, random))
        {
            Frames(now);
        }

        _calls.Take(count).Should().Equal(expected.Take(count));
    }

    [Fact]
    public void WhatIsTooMuchForAFrame_IsDropped_AndNoNumberIsSkipped()
    {
        List<ulong> steps = [];
        _pipeline.Add(new Body((in FixedContext context) => steps.Add(context.Step)));

        Frames(0, 20 * Step);
        steps.Should().Equal(1, 2, 3, 4, 5, 6, 7, 8);

        // Nothing is left over from the long frame
        Frames(20.5 * Step);
        steps.Should().HaveCount(8);
        Frames(21 * Step);
        steps.Should().HaveCount(9).And.EndWith(9);
    }

    [Fact]
    public void AClockPausedInAStep_DoesNotMakeTheNextOne()
    {
        IClock world = _timing.CreateClock("world");
        List<ulong> steps = [];
        _pipeline.Add(new Body((in FixedContext context) =>
        {
            steps.Add(context.Step);
            if (context.Step == 2)
            {
                world.Pause();
            }
        }), world);

        Frames(0, 4 * Step, 8 * Step);
        steps.Should().Equal(1, 2);

        world.Resume();
        Frames(8 * Step);
        steps.Should().Equal([1, 2, 3, 4], "the clock had already run them when it was paused");
    }

    [Fact]
    public void APausedPipeline_DoesNotSaveStepsForLater()
    {
        _pipeline.Add(new Body((in FixedContext _) => _calls.Add("step")));

        Frames(0);
        _pipeline.IsPaused = true;
        Frames(Step, 6 * Step);
        _pipeline.IsPaused = false;
        Frames(6.5 * Step);
        _calls.Should().BeEmpty();

        Frames(7 * Step);
        _calls.Should().Equal("step");
    }

    [Fact]
    public void AClockWithoutAFixedStep_MakesNone_AndHasNothingToCatchUpWithLater()
    {
        _timing.Engine.FixedStep = 0;
        _pipeline.Add(new Body((in FixedContext _) => _calls.Add("step")));

        Frames(0, 1, 2);
        _calls.Should().BeEmpty();

        _timing.Engine.FixedStep = Step;
        Frames(3, 3 + Step);
        _calls.Should().Equal("step");
    }

    [Fact]
    public void AnotherLengthOfAStep_CountsFromTheLastOne()
    {
        List<(ulong Step, double Time)> steps = [];
        _pipeline.Add(new Body((in FixedContext context) => steps.Add((context.Step, context.Time))));

        Frames(0, 2 * Step);
        _timing.Engine.FixedStep = 2 * Step;
        Frames(3 * Step, 4 * Step);

        steps.Should().Equal((1, Step), (2, 2 * Step), (3, 4 * Step));
    }

    [Fact]
    public void AFailedStep_StopsNeitherTheOthers_NorTheNextStep()
    {
        _pipeline.Add(new Body((in FixedContext _) =>
        {
            _calls.Add("bad");
            throw new InvalidOperationException("boom");
        }));
        _pipeline.Add(new Body((in FixedContext _) => _calls.Add("good")));

        Frames(0, 2 * Step);

        _calls.Should().Equal("bad", "good", "bad", "good");
        _control.IsStopRequested.Should().BeFalse();
    }

    [Fact]
    public void TheFrame_KnowsHowFarTheNextStepIs()
    {
        List<double> alphas = [];
        _pipeline.Add(new Body((in FixedContext _) => { }));
        _pipeline.Add(new Picture(alphas));

        Frames(0, 0.25 * Step, 0.5 * Step, Step, 1.75 * Step);

        alphas.Should().Equal(0, 0.25, 0.5, 0, 0.75);
    }

    /// <summary>
    /// Two bodies pull each other: whoever sees the other a step ahead answers differently, and the two part for good.
    /// </summary>
    /// <param name="fps">Frames a second; 0 for frames of random length.</param>
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(0)]
    public void TheResult_DoesNotDependOnTheFrameRate(double fps)
    {
        const int steps = 500;
        const double step = 0.02;

        // What it must be: the same steps without any loop
        var expected = new Springs();
        for (int index = 0; index < steps; index++)
        {
            expected.MoveFirst(step);
            expected.MoveSecond(step);
        }

        _timing.Engine.FixedStep = step;
        var springs = new Springs();
        int first = 0;
        int second = 0;
        _pipeline.Add(new Body((in FixedContext context) =>
        {
            if (first++ < steps)
            {
                springs.MoveFirst(context.DeltaTime);
            }
        }));
        _pipeline.Add(new Body((in FixedContext context) =>
        {
            if (second++ < steps)
            {
                springs.MoveSecond(context.DeltaTime);
            }
        }));

        var random = new Random(1);
        for (double now = 0; second < steps && now < Limit; now += FrameLength(fps, random))
        {
            Frames(now);
        }

        springs.Should().Be(expected, "to the last bit");
    }

    private sealed class StepCounter(Action<ulong> made)
        : Core.Quantization.Quant<Core.Quantization.MetaQuant>(new Core.Quantization.MetaQuant()), IFixedUpdatable
    {
        public void FixedUpdate(in FixedContext context)
        {
            made(context.Step);
        }
    }

    private sealed class ManualTimeSource
        : ITimeSource
    {
        public double Now { get; set; }
    }

    private sealed record Springs
    {
        private double _firstPlace = 1;
        private double _firstSpeed;
        private double _secondPlace = -0.5;
        private double _secondSpeed;

        public void MoveFirst(double step)
        {
            _firstSpeed += (-40 * _firstPlace + 25 * (_secondPlace - _firstPlace)) * step;
            _firstPlace += _firstSpeed * step;
        }

        public void MoveSecond(double step)
        {
            _secondSpeed += (-30 * _secondPlace + 25 * (_firstPlace - _secondPlace)) * step;
            _secondPlace += _secondSpeed * step;
        }
    }

    private delegate void OnStep(in FixedContext context);

    private sealed class Picture(List<double> alphas)
        : IRenderable
    {
        public Identifier UID => throw new NotSupportedException();

        public IMetaQuant Meta => throw new NotSupportedException();

        public IReadOnlyList<IMetaQuant> Metas => [];

        public TMeta? FindMeta<TMeta>()
            where TMeta : class, IMetaQuant
        {
            return null;
        }

        public void Render(in StageContext context)
        {
            alphas.Add(context.FixedAlpha);
        }
    }

    private sealed class Body(OnStep onStep)
        : IFixedUpdatable
    {
        public Identifier UID => throw new NotSupportedException();

        public IMetaQuant Meta => throw new NotSupportedException();

        public IReadOnlyList<IMetaQuant> Metas => [];

        public TMeta? FindMeta<TMeta>()
            where TMeta : class, IMetaQuant
        {
            return null;
        }

        public void FixedUpdate(in FixedContext context)
        {
            onStep(in context);
        }
    }
}
