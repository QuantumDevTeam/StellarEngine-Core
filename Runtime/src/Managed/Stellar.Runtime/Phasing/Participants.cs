using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Quantization;
using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Phasing;

/// <summary>
/// The list of everything the phases call, sorted, and the same list for each phase.
/// </summary>
/// <remarks>
/// <para>Objects are added and removed from any thread, also in the middle of a frame, but only noted down then. The
/// list itself changes at the start of the next frame, in <see cref="Apply"/>: a frame walks a list nobody changes
/// under it.
/// </para>
/// <para>The order: <see cref="Participant.Order"/> first, then the order of arrival.</para>
/// </remarks>
internal sealed class Participants
{
    /// <summary>
    /// How many phases a frame has.
    /// </summary>
    private static readonly int PhaseCount = Enum.GetValues<FramePhase>().Length;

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
    private readonly List<(IQuant Quant, Participant? Added)> _pending = [];

    /// <summary>
    /// For each <see cref="FramePhase"/>, those of <see cref="_items"/> that have code for it. Built anew after a
    /// change, so a phase does not look at objects it would not call.
    /// </summary>
    private Participant[][] _phases =
    [
        .. Enumerable
            .Range(0, PhaseCount)
            .Select(_ => Array.Empty<Participant>())
    ];

    /// <summary>
    /// Whether there are changes to apply: read every frame without the lock.
    /// </summary>
    private volatile bool _hasPending;

    /// <summary>
    /// The next <see cref="Participant.Sequence"/>.
    /// </summary>
    private long _sequence;

    /// <summary>
    /// Gets everyone who takes part in the current frame, sorted. For the caller of the phases only.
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
    /// Gets those who have code for a phase, sorted. For the caller of the phases only.
    /// </summary>
    /// <param name="phase">The phase.</param>
    public Participant[] In(FramePhase phase)
    {
        return _phases[(int)phase];
    }

    /// <summary>
    /// Notes an object to be added: it is called from the next frame on. From any thread.
    /// </summary>
    /// <param name="quant">The object.</param>
    /// <param name="clock">The clock it lives by.</param>
    /// <param name="order">Its place: lower is called earlier.</param>
    public void Add(IQuant quant, IClock clock, int order)
    {
        lock (_gate)
        {
            _pending.Add((quant, new Participant(quant, clock, order, _sequence++)));
            _hasPending = true;
        }
    }

    /// <summary>
    /// Notes an object to be removed: the current frame may still call it. From any thread.
    /// </summary>
    /// <param name="quant">The object.</param>
    /// <returns>Whether it was there, or was about to be.</returns>
    public bool Remove(IQuant quant)
    {
        lock (_gate)
        {
            bool present = _items.Exists(item => ReferenceEquals(item.Quant, quant));

            foreach ((IQuant pending, Participant? added) in _pending)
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

    /// <summary>
    /// Carries out the changes noted since the last frame, and sorts the lists again if there were any.
    /// <see cref="Phases.Begin"/> calls it.
    /// </summary>
    public void Apply()
    {
        if (!_hasPending)
        {
            return;
        }

        lock (_gate)
        {
            if (_pending.Count == 0)
            {
                return;
            }

            // The last change of each participant is the one that counts
            Dictionary<IQuant, Participant?> changes = new(ReferenceEqualityComparer.Instance);
            foreach ((IQuant quant, Participant? added) in _pending)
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

            var phases = new Participant[PhaseCount][];
            for (int phase = 0; phase < PhaseCount; phase++)
            {
                int p = phase;
                phases[phase] = [.. _items.Where(item => item.TakesPartIn((FramePhase)p))];
            }

            _phases = phases;
        }
    }
}
