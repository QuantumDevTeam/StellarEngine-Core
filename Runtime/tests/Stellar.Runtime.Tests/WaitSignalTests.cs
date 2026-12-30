using Stellar.Kernel;
using Stellar.Kernel.JobSystem;
using Stellar.Runtime.Pipelines;

namespace Stellar.Runtime.Tests;

/// <summary>
/// The signal a stage waits on: one object for every wait.
/// </summary>
public sealed class WaitSignalTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(20);

    private readonly WaitSignal _signal = new();

    [Fact]
    public async Task SetBeforeTheWait_IsNotLost_AndWakesOnce()
    {
        _signal.Set();

        _signal.Wait(Long).IsCompleted.Should().BeTrue();

        Task second = _signal.Wait(Long).AsTask();
        second.IsCompleted.Should().BeFalse();
        _signal.Set();
        await second.WaitAsync(Long);
    }

    [Fact]
    public async Task NobodySetsIt_ItWakesByTheTime()
    {
        await _signal.Wait(TimeSpan.FromMilliseconds(5)).AsTask().WaitAsync(Long);
    }

    [Fact]
    public async Task OnlyTheJobWatched_Wakes()
    {
        var job = Identifier.New();
        _signal.Watch(job);
        Task wait = _signal.Wait(Long).AsTask();

        _signal.JobEnded(StateOf(Identifier.New()));
        wait.IsCompleted.Should().BeFalse();
        _signal.HasEnded.Should().BeFalse();

        _signal.JobEnded(StateOf(job));
        await wait.WaitAsync(Long);
        _signal.HasEnded.Should().BeTrue();

        _signal.Watch(Identifier.New());
        _signal.HasEnded.Should().BeFalse();
    }

    [Fact]
    public async Task UsedAgainAndAgain_WhileAnotherThreadSets_NeverHangs()
    {
        using var stop = new CancellationTokenSource();
        Task setter = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                _signal.Set();
            }
        });

        async Task WaitMany()
        {
            for (int index = 0; index < 50_000; index++)
            {
                await _signal.Wait(Long);
            }
        }

        try
        {
            await Task.Run(WaitMany).WaitAsync(Long);
        }
        finally
        {
            await stop.CancelAsync();
            await setter;
        }
    }

    private static JobState StateOf(Identifier job)
    {
        return new JobState(job, JobStatus.Completed);
    }
}
