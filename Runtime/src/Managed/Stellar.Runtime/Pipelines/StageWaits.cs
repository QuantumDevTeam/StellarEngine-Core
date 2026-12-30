using Stellar.Kernel.JobSystem;
using Stellar.Kernel.Lifecycle;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// What a stage waits for before its next run. Filled from any thread; <see cref="StageWaiter"/> takes it.
/// </summary>
internal sealed class StageWaits
    : IStageGate
{
    private readonly Lock _gate = new();
    private readonly List<StageWait> _items = [];

    // Read without the lock: most stages wait for nothing
    private volatile int _count;

    /// <summary>
    /// Gets whether there is nothing to wait for.
    /// </summary>
    public bool IsEmpty => _count == 0;

    private void Add(StageWait wait)
    {
        lock (_gate)
        {
            _items.Add(wait);
            _count = _items.Count;
        }
    }

    /// <summary>
    /// Moves everything into a list.
    /// </summary>
    /// <param name="taken">The list.</param>
    public void TakeInto(List<StageWait> taken)
    {
        if (IsEmpty)
        {
            return;
        }

        lock (_gate)
        {
            taken.AddRange(_items);
            _items.Clear();
            _count = 0;
        }
    }

    /// <summary>
    /// Takes back what was not waited for to the end: the run was stopped.
    /// </summary>
    /// <param name="left">What is left.</param>
    public void Return(List<StageWait> left)
    {
        if (left.Count == 0)
        {
            return;
        }

        lock (_gate)
        {
            _items.InsertRange(0, left);
            _count = _items.Count;
        }
    }

    /// <inheritdoc/>
    public void WaitFor(IJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        Add(new StageWait(job, null));
    }

    /// <inheritdoc/>
    public void WaitFor(Task task)
    {
        ArgumentNullException.ThrowIfNull(task);
        Add(new StageWait(null, task));
    }
}
