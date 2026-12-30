using Stellar.Kernel.Loops;

namespace Stellar.Runtime.Loops;

/// <summary>
/// The work a maintainer calls, and when each is due.
/// </summary>
internal sealed class MaintainedWorks
{
    /// <summary>
    /// One work. Its fields are guarded by the list.
    /// </summary>
    public sealed class Entry(IMaintained work)
    {
        /// <summary>The work.</summary>
        public readonly IMaintained Work = work;

        /// <summary>When it wants to be called.</summary>
        public long Due = Moment.Now;

        /// <summary>Whether a call of it has not ended yet.</summary>
        public bool IsRunning;
    }

    private readonly Lock _gate = new();
    private readonly List<Entry> _entries = [];
    private int _running;

    private int IndexOf(IMaintained work)
    {
        // Not FindIndex: it would make a closure on every Wake
        for (int index = 0; index < _entries.Count; index++)
        {
            if (ReferenceEquals(_entries[index].Work, work))
            {
                return index;
            }
        }

        return -1;
    }

    // The one due first; one that runs has to end before it is called again
    private Entry? First()
    {
        Entry? first = null;
        foreach (Entry entry in _entries)
        {
            if (!entry.IsRunning && entry.Due < (first?.Due ?? Moment.Never))
            {
                first = entry;
            }
        }

        return first;
    }

    /// <summary>Gets whether a call has not ended yet, of a removed work too.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _running > 0;
            }
        }
    }

    /// <summary>Gets when the next one is due.</summary>
    public long NextDue
    {
        get
        {
            lock (_gate)
            {
                return First()?.Due ?? Moment.Never;
            }
        }
    }

    /// <summary>Adds a work, due now.</summary>
    public void Add(IMaintained work)
    {
        lock (_gate)
        {
            if (IndexOf(work) >= 0)
            {
                throw new ArgumentException($"{work} is maintained already", nameof(work));
            }

            _entries.Add(new Entry(work));
        }
    }

    /// <summary>Removes a work.</summary>
    public bool Remove(IMaintained work)
    {
        lock (_gate)
        {
            int index = IndexOf(work);

            if (index < 0)
            {
                return false;
            }

            _entries.RemoveAt(index);
            return true;
        }
    }

    /// <summary>Makes a work due at a moment, unless it is due earlier.</summary>
    public void Wake(IMaintained work, long due)
    {
        lock (_gate)
        {
            if (IndexOf(work) is >= 0 and var index)
            {
                _entries[index].Due = Math.Min(_entries[index].Due, due);
            }
        }
    }

    /// <summary>
    /// Takes the next work due by a moment: it is called now, and has to ask again.
    /// </summary>
    public Entry? Take(long now)
    {
        lock (_gate)
        {
            if (First() is not { } entry || entry.Due > now)
            {
                return null;
            }

            entry.Due = Moment.Never;
            entry.IsRunning = true;
            _running++;
            return entry;
        }
    }

    /// <summary>Says that a call has ended.</summary>
    public void Done(Entry entry)
    {
        lock (_gate)
        {
            entry.IsRunning = false;
            _running--;
        }
    }
}
