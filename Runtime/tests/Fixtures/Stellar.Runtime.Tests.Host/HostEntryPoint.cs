using System.Diagnostics.CodeAnalysis;

using Stellar.Core.Timing;
using Stellar.Kernel.Configuration;
using Stellar.Kernel.Data.Catalog;
using Stellar.Kernel.EntryPoint;
using Stellar.Kernel.FailureSystem;
using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Services;
using Stellar.Kernel.Timing;

namespace Stellar.Runtime.Tests.Host;

/// <summary>
/// Owns the services and gives the clocks, like Stellar.Core, and reports failures by writing them down.
/// <see cref="NoClocksKey"/> in the data of the process leaves the clocks out.
/// </summary>
[StellarEntryPoint]
public sealed class HostEntryPoint(RuntimeConfiguration configuration)
    : StellarEntryPoint("Tests/Host", configuration), IServiceHost
{
    public const string NoClocksKey = "Stellar.Runtime.Tests.NoClocks";

    public IServiceCatalog Services { get; } = new ServiceCatalog();

    public override int Run<TContext>(ref readonly TContext context)
    {
        Events.Add($"host:run control={Services.Find<IEngineControl>() is not null} "
                   + $"pipeline={Services.Find<IPipeline>() is not null}");
        Services.Set<IFailureSystem>(new Recorder());

        if (AppContext.GetData(NoClocksKey) is null)
        {
            Services.Set<ITimingSystem>(new TimingSystem());
        }

        return 0;
    }

    public override void RequestStop<TContext>(ref readonly TContext context)
    {
        Events.Add($"host:stop {context.Reason}");
    }

    public override void Dispose()
    {
        Services.Remove<ITimingSystem>();
        Services.Remove<IFailureSystem>();
        Events.Add("host:dispose");
    }

    // Writes failures down; only a critical one stops the engine, so a bad frame lets the loop go on
    private sealed class Recorder : IFailureSystem
    {
        public ICatalog<FailureLevel, FailureReaction> Reactions { get; } =
            new SimpleCatalog<FailureLevel, FailureReaction>();

        public ICatalog<(FailureKind Kind, FailureLevel Level), FailureReaction> KindReactions { get; } =
            new SimpleCatalog<(FailureKind Kind, FailureLevel Level), FailureReaction>();

        public FailureReaction ReactionTo(Failure failure)
        {
            return failure.Level == FailureLevel.CriticalError
                ? FailureReactions.Default(failure.Level)
                : FailureReaction.None;
        }

        public FailureReaction Report(Failure failure)
        {
            Events.Add($"report:{failure.Level}:{failure.Exception?.Message ?? failure.Message}");
            failure.MarkReported(ReactionTo(failure));
            return failure.Reaction!.Value;
        }

        public IDisposable AddHandler(IFailureHandler handler, FailureFilter filter = default)
        {
            throw new NotSupportedException();
        }
    }

    // The Kernel only: catalogs of its own, as Stellar.Core would have
    private sealed class ServiceCatalog : SimpleCatalog<Type, object>, IServiceCatalog;

    private class SimpleCatalog<TKey, TValue> : ICatalog<TKey, TValue>
        where TKey : notnull
    {
        private readonly Dictionary<TKey, TValue> _items = new();

        public int Count
        {
            get
            {
                lock (_items)
                {
                    return _items.Count;
                }
            }
        }

        public IReadOnlyCollection<TKey> Keys
        {
            get
            {
                lock (_items)
                {
                    return [.. _items.Keys];
                }
            }
        }

        public IReadOnlyCollection<TValue> Values
        {
            get
            {
                lock (_items)
                {
                    return [.. _items.Values];
                }
            }
        }

        public bool Contains(TKey key)
        {
            lock (_items)
            {
                return _items.ContainsKey(key);
            }
        }

        public bool TryGet(TKey key, [MaybeNullWhen(false)] out TValue value)
        {
            lock (_items)
            {
                return _items.TryGetValue(key, out value);
            }
        }

        public TValue Get(TKey key)
        {
            return TryGet(key, out TValue? value) ? value : throw new KeyNotFoundException(key.ToString());
        }

        public void Set(TKey key, TValue value)
        {
            lock (_items)
            {
                _items[key] = value;
            }
        }

        public bool TryAdd(TKey key, TValue value)
        {
            lock (_items)
            {
                return _items.TryAdd(key, value);
            }
        }

        public bool Remove(TKey key)
        {
            lock (_items)
            {
                return _items.Remove(key);
            }
        }

        public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator()
        {
            lock (_items)
            {
                return _items.ToList().GetEnumerator();
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}

/// <summary>
/// What the fixtures did, for the tests to read: a list the test puts in the data of the process.
/// </summary>
public static class Events
{
    public const string Key = "Stellar.Runtime.Tests.Events";

    public static void Add(string message)
    {
        if (AppContext.GetData(Key) is List<string> events)
        {
            lock (events)
            {
                events.Add(message);
            }
        }
    }
}
