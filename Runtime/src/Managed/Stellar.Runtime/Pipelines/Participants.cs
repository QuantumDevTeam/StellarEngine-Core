using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// The list of everything the pipeline calls, sorted, and the same list for each stage.
/// </summary>
/// <remarks>
/// <para>Objects are added and removed from any thread, also in the middle of a run, but only noted down then. The
/// list itself changes at the start of the next run, in <see cref="Apply"/>: a run walks a list nobody changes
/// under it.
/// </para>
/// <para>The order: <see cref="Participant.Order"/> first, then the order of arrival.</para>
/// </remarks>
/// <param name="stages">The stages: each gets the list of those it calls (<see cref="Stage.Entries"/>).</param>
internal sealed class Participants(StageList stages)
{
    /// <summary>
    /// Guards <see cref="_pending"/> and every change of the lists. The walk over them needs no lock.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    /// Everyone, sorted. Changed in <see cref="Apply"/> only.
    /// </summary>
    private readonly List<Participant> _items = [];

    /// <summary>
    /// The changes noted since the last <see cref="Apply"/>, in order: an object with its new participant when added,
    /// with <c>null</c> when removed.
    /// </summary>
    private readonly List<(IParticipant Quant, Participant? Added)> _pending = [];

    /// <summary>
    /// The stages that have their lists. There is another array once a stage was made.
    /// </summary>
    private Stage[] _known = [];

    /// <summary>
    /// Whether there are changes to apply: read every run without the lock.
    /// </summary>
    private volatile bool _hasPending;

    /// <summary>
    /// The last <see cref="Participant.Sequence"/>.
    /// </summary>
    private long _sequence;

    /// <summary>
    /// Gets everyone who takes part in the current run, sorted. For the caller of the pipeline only.
    /// </summary>
    public List<Participant> Items => _items;

    /// <summary>
    /// Gets whether there is anybody, those not in the lists yet included. From any thread.
    /// </summary>
    public bool Any
    {
        get
        {
            lock (_gate)
            {
                return _items.Count > 0 || _pending.Exists(change => change.Added is not null);
            }
        }
    }

    /// <summary>
    /// Notes an object to be added: it is called from the next run on. From any thread.
    /// </summary>
    /// <param name="quant">The object.</param>
    /// <param name="clock">The clock it lives by.</param>
    /// <param name="order">Its place: lower is called earlier.</param>
    public void Add(IParticipant quant, IClock clock, int order)
    {
        var added = new Participant(quant, clock, order, Interlocked.Increment(ref _sequence));
        added.Prepare(stages.All);

        lock (_gate)
        {
            _pending.Add((quant, added));
            _hasPending = true;
        }
    }

    /// <summary>
    /// Notes an object to be removed: the current run may still call it. From any thread.
    /// </summary>
    /// <param name="quant">The object.</param>
    /// <returns>Whether it was there, or was about to be.</returns>
    public bool Remove(IParticipant quant)
    {
        lock (_gate)
        {
            bool present = _items.Exists(item => ReferenceEquals(item.Quant, quant));

            foreach ((IParticipant pending, Participant? added) in _pending)
            {
                if (ReferenceEquals(pending, quant))
                {
                    present = added is not null;
                }
            }

            if (present)
            {
                _pending.Add((quant, null));
                _hasPending = true;
            }

            return present;
        }
    }

    // The changes noted, then the order. Under the lock
    private void ApplyPending()
    {
        // The last change of each participant is the one that counts
        Dictionary<IParticipant, Participant?> changes = new(ReferenceEqualityComparer.Instance);
        foreach ((IParticipant quant, Participant? added) in _pending)
        {
            changes[quant] = added;
        }

        _items.RemoveAll(item => changes.ContainsKey(item.Quant));
        foreach (Participant? added in changes.Values)
        {
            if (added is not null)
            {
                _items.Add(added);
            }
        }

        _pending.Clear();
        _hasPending = false;
        _items.Sort(static (left, right) => left.Order != right.Order
            ? left.Order.CompareTo(right.Order)
            : left.Sequence.CompareTo(right.Sequence));
    }

    /// <summary>
    /// Carries out the changes noted since the last run, and makes the lists of the stages again if there were any, or a
    /// stage was made. <see cref="PipelineRun.Begin"/> calls it.
    /// </summary>
    /// <returns>Whether anything changed.</returns>
    public bool Apply()
    {
        Stage[] all = stages.All;
        if (!_hasPending && ReferenceEquals(all, _known))
        {
            return false;
        }

        lock (_gate)
        {
            if (_pending.Count > 0)
            {
                ApplyPending();
            }

            foreach (Stage stage in all)
            {
                stage.Entries =
                [
                    .. _items
                        .Where(item => stage.Contract.HasCode(item.Quant))
                        .Select(item => new StageEntry(item, stage.IsFixed ? null : item.CallIn(stage)))
                ];
            }

            _known = all;
            return true;
        }
    }
}
