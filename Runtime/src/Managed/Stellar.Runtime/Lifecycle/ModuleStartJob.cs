using Stellar.Kernel;
using Stellar.Kernel.JobSystem;
using Stellar.Runtime.Modules;

namespace Stellar.Runtime.Lifecycle;

/// <summary>
/// The start of one module as a job: it runs once the modules it starts after are ready.
/// </summary>
/// <remarks>
/// The runtime knows the job system by its contracts only. Whoever schedules the job subscribes <see cref="OnEnded"/>
/// to <see cref="IJobSystem.Ended"/> before that, then awaits <see cref="Ready"/>.
/// </remarks>
/// <param name="context">The runtime.</param>
/// <param name="module">The module to start.</param>
/// <param name="earlier">The jobs of the modules it starts after.</param>
public sealed class ModuleStartJob(RuntimeContext context, LoadedModule module, IReadOnlyList<Identifier> earlier)
    : IJob
{
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Exception? _failure;

    /// <summary>
    /// Gets a task that completes once the module has started, and fails with what stopped it. Awaiting it leaves the
    /// main thread free for the work posted to it, which waiting in the scheduler would not.
    /// </summary>
    public Task Ready => _ready.Task;

    /// <inheritdoc />
    public Identifier UID { get; } = Identifier.New();

    /// <inheritdoc />
    public int Priority => 0;

    /// <inheritdoc />
    public IReadOnlyList<Identifier> Dependencies => earlier;

    /// <inheritdoc />
    public int Count => 1;

    /// <inheritdoc />
    public int Grain => 1;

    /// <inheritdoc />
    public void Execute(IJobContext jobContext, int begin, int end)
    {
        try
        {
            ModuleStarter.Start(context, module);
        }
        catch (Exception e)
        {
            _failure = e;
            throw;
        }
    }

    /// <summary>
    /// Takes the news of the job system that a job ended. It is told about every job and answers to its own only.
    /// </summary>
    /// <param name="state">Which job ended, and how. A job canceled because an earlier one failed never ran.</param>
    public void OnEnded(JobState state)
    {
        if (state.Job != UID)
        {
            return;
        }

        if (state.Status == JobStatus.Completed)
        {
            _ready.SetResult();
        }
        else
        {
            _ready.SetException(
                _failure ?? new ModuleLoadException($"The module {module.Id} did not start: {state.Describe()}")
            );
        }
    }
}
