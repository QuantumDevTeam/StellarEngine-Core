using System.Collections.Concurrent;
using System.Reflection;

using Stellar.Kernel;
using Stellar.Kernel.Configuration;
using Stellar.Kernel.Configuration.Modules;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Modules;
using Stellar.Kernel.Services;
using Stellar.Runtime.Diagnostics;
using Stellar.Runtime.Hosting;
using Stellar.Runtime.Lifecycle;
using Stellar.Runtime.Lifecycle.Stages;
using Stellar.Runtime.Modules;
using Stellar.Runtime.Threading;

namespace Stellar.Runtime.Tests;

/// <summary>
/// The order modules of one level start in when several start at once.
/// </summary>
public sealed class EngineStartTests
{
    // Entry points are made by the runtime, so what they did is kept here. Tests of one class never run side by side
    private static readonly ConcurrentQueue<string> Events = new();
    private static Barrier _meeting = new(2);

    public EngineStartTests()
    {
        Events.Clear();
        _meeting = new Barrier(2);
    }

    private static LoadedModule Module(Type entryPoint, params string[] after)
    {
        var data = new RuntimeModuleData { Id = entryPoint.Name, Level = ModuleLevel.CoreModule, After = after };
        return new LoadedModule(data, entryPoint.Assembly, entryPoint);
    }

    private static LoadedModule EndPoint(Type entryPoint, params string[] dependencies)
    {
        var data = new RuntimeModuleData
        {
            Id = entryPoint.Name, Level = ModuleLevel.EndPoint, Dependencies = dependencies
        };
        return new LoadedModule(data, entryPoint.Assembly, entryPoint);
    }

    private static async Task Start(IServiceCatalog? services, params LoadedModule[] modules)
    {
        using var dispatcher = new MainThreadDispatcher();
        using var control = new EngineControl();
        var launch = new RuntimeLaunch("Tests", ["--stellar:ModuleInitializationParallelism=4"]);
        var context = new RuntimeContext(launch, new RuntimeLog(fallback: new StringWriter()), dispatcher, control)
        {
            Services = services
        };
        foreach (LoadedModule module in modules)
        {
            context.Modules.Add(module);
        }

        await new EngineStartStage().StartAsync(context);
    }

    private static Task Start(params LoadedModule[] modules)
    {
        return Start(null, modules);
    }

    private static IServiceCatalog With(IJobSystem system)
    {
        IServiceCatalog services = DispatchProxy.Create<IServiceCatalog, ModuleStarterTests.Services>();
        services.Set(system);
        return services;
    }

    [Fact]
    public async Task WithAJobSystem_EveryModuleIsAJob_AndKeepsTheOrder()
    {
        (IJobSystem system, FakeJobSystem fake) = FakeJobSystem.Create();

        await Start(With(system), Module(typeof(Slow)), Module(typeof(Quick), nameof(Slow), "Nobody"));

        fake.Scheduled.Should().Be(2);
        Events.Should().Equal("Slow started", "Quick started");
    }

    [Fact]
    public async Task WithAJobSystem_ModulesThatNameNobody_StartSideBySide()
    {
        (IJobSystem system, FakeJobSystem fake) = FakeJobSystem.Create();

        await Start(With(system), Module(typeof(Left)), Module(typeof(Right)));

        fake.Scheduled.Should().Be(2);
        Events.Should().BeEquivalentTo("Left met", "Right met");
    }

    [Fact]
    public async Task WithAJobSystem_AFailureIsTold_AndWhoWaitsForItDoesNotStart()
    {
        (IJobSystem system, FakeJobSystem fake) = FakeJobSystem.Create();
        Func<Task> start = () =>
            Start(With(system), Module(typeof(Broken)), Module(typeof(Quick), nameof(Broken)));

        await start.Should().ThrowAsync<ModuleLoadException>().WithMessage("*Broken*returned 1*");
        fake.Scheduled.Should().Be(2);
        Events.Should().BeEmpty();
    }

    [Fact]
    public async Task AStartCancelledByTheJobSystem_NamesTheModule()
    {
        var job = new ModuleStartJob(null!, Module(typeof(Quick)), []);

        job.OnEnded(new JobState(Identifier.New(), JobStatus.Completed));
        job.Ready.IsCompleted.Should().BeFalse("another job ended");

        job.OnEnded(new JobState(job.UID, JobStatus.Cancelled, JobCancelReasons.Reset));
        Func<Task> ready = () => job.Ready;
        await ready.Should().ThrowAsync<ModuleLoadException>().WithMessage("The module Quick did not start*Reset*");
    }

    [Fact]
    public async Task AModule_WaitsForTheOnesItStartsAfter()
    {
        await Start(Module(typeof(Slow)), Module(typeof(Quick), nameof(Slow)));

        Events.Should().Equal("Slow started", "Quick started");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnEndPoint_WaitsForTheEndPointItDependsOn(bool asJobs)
    {
        IServiceCatalog? services = asJobs ? With(FakeJobSystem.Create().Item1) : null;

        await Start(services, EndPoint(typeof(Slow)), EndPoint(typeof(Quick), nameof(Slow)));

        Events.Should().Equal("Slow started", "Quick started");
    }

    [Fact]
    public async Task ModulesThatNameNobody_StartSideBySide()
    {
        // Each waits for the other inside Run: one after the other they would never meet
        await Start(Module(typeof(Left)), Module(typeof(Right)));

        Events.Should().BeEquivalentTo("Left met", "Right met");
    }

    [Fact]
    public async Task AMissingModule_IsNotWaitedFor()
    {
        await Start(Module(typeof(Quick), "Nobody"), Module(typeof(Slow)));

        Events.Should().Contain("Quick started");
    }

    [Fact]
    public async Task AModuleAfterOneThatFailed_DoesNotStart()
    {
        Func<Task> start = () => Start(Module(typeof(Broken)), Module(typeof(Quick), nameof(Broken)));

        await start.Should().ThrowAsync<ModuleLoadException>().WithMessage("*Broken*");
        Events.Should().BeEmpty();
    }

    /// <summary>An entry point that only does something when it starts.</summary>
    public abstract class Step(string name, RuntimeConfiguration configuration, Func<int> run)
        : StellarEntryPoint(name, configuration)
    {
        public override int Run<TContext>(ref readonly TContext context)
        {
            return run();
        }

        public override void RequestStop<TContext>(ref readonly TContext context)
        {
        }

        public override void Dispose()
        {
        }
    }

    private static int Tell(string what, int delay = 0)
    {
        Thread.Sleep(delay);
        Events.Enqueue(what);
        return 0;
    }

    private static int Meet(string name)
    {
        return _meeting.SignalAndWait(TimeSpan.FromSeconds(20)) ? Tell($"{name} met") : 1;
    }

    public sealed class Slow(RuntimeConfiguration configuration)
        : Step("Tests/Slow", configuration, () => Tell("Slow started", 200));

    public sealed class Quick(RuntimeConfiguration configuration)
        : Step("Tests/Quick", configuration, () => Tell("Quick started"));

    public sealed class Left(RuntimeConfiguration configuration)
        : Step("Tests/Left", configuration, () => Meet("Left"));

    public sealed class Right(RuntimeConfiguration configuration)
        : Step("Tests/Right", configuration, () => Meet("Right"));

    public sealed class Broken(RuntimeConfiguration configuration)
        : Step("Tests/Broken", configuration, () => 1);
}
