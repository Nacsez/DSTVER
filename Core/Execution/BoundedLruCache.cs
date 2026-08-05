using System.Runtime.ExceptionServices;

namespace DSTVER.Core.Execution;

public enum CacheSetResult
{
    Added,
    Updated,
    RejectedOversized
}

public enum CacheEvictionReason
{
    ItemCapacity,
    ByteWeight,
    Replaced,
    Removed,
    Cleared,
    CacheDisposed
}

/// <summary>
/// Thread-safe bounded LRU cache intended for immutable geometry/build results. Entries are
/// bounded independently by count and caller-supplied byte weight. Eviction callbacks run
/// outside the cache lock in deterministic order, oldest-capacity eviction first.
/// </summary>
public sealed class BoundedLruCache<TKey, TValue> : IDisposable
    where TKey : notnull
{
    private readonly object gate = new();
    private readonly Dictionary<TKey, LinkedListNode<Entry>> entries;
    private readonly LinkedList<Entry> recency = new();
    private readonly Action<TKey, TValue, CacheEvictionReason>? onEvicted;
    private long currentByteWeight;
    private bool disposed;

    public BoundedLruCache(
        int maximumItemCount,
        long maximumByteWeight,
        Action<TKey, TValue, CacheEvictionReason>? onEvicted = null,
        IEqualityComparer<TKey>? comparer = null)
    {
        if (maximumItemCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumItemCount));
        }

        if (maximumByteWeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumByteWeight));
        }

        MaximumItemCount = maximumItemCount;
        MaximumByteWeight = maximumByteWeight;
        this.onEvicted = onEvicted;
        entries = new Dictionary<TKey, LinkedListNode<Entry>>(comparer);
    }

    public int MaximumItemCount { get; }

    public long MaximumByteWeight { get; }

    public int Count
    {
        get
        {
            lock (gate)
            {
                return entries.Count;
            }
        }
    }

    public long CurrentByteWeight
    {
        get
        {
            lock (gate)
            {
                return currentByteWeight;
            }
        }
    }

    public CacheSetResult Set(TKey key, TValue value, long byteWeight)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (byteWeight < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(byteWeight));
        }

        var evicted = new List<EvictedEntry>();
        CacheSetResult result;
        lock (gate)
        {
            ThrowIfDisposed();
            if (byteWeight > MaximumByteWeight)
            {
                return CacheSetResult.RejectedOversized;
            }

            result = entries.TryGetValue(key, out LinkedListNode<Entry>? existing)
                ? CacheSetResult.Updated
                : CacheSetResult.Added;
            if (existing is not null)
            {
                entries.Remove(key);
                recency.Remove(existing);
                currentByteWeight -= existing.Value.ByteWeight;
                if (!ReferenceEquals(existing.Value.Value, value))
                {
                    evicted.Add(new EvictedEntry(existing.Value, CacheEvictionReason.Replaced));
                }
            }

            while (entries.Count >= MaximumItemCount ||
                   currentByteWeight > MaximumByteWeight - byteWeight)
            {
                CacheEvictionReason reason = entries.Count >= MaximumItemCount
                    ? CacheEvictionReason.ItemCapacity
                    : CacheEvictionReason.ByteWeight;
                EvictLeastRecent(reason, evicted);
            }

            var entry = new Entry(key, value, byteWeight);
            LinkedListNode<Entry> node = recency.AddFirst(entry);
            entries.Add(key, node);
            currentByteWeight += byteWeight;
        }

        InvokeCallbacks(evicted);
        return result;
    }

    public bool TryGet(TKey key, out TValue value)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (gate)
        {
            ThrowIfDisposed();
            if (!entries.TryGetValue(key, out LinkedListNode<Entry>? node))
            {
                value = default!;
                return false;
            }

            recency.Remove(node);
            recency.AddFirst(node);
            value = node.Value.Value;
            return true;
        }
    }

    public bool Contains(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (gate)
        {
            ThrowIfDisposed();
            return entries.ContainsKey(key);
        }
    }

    public bool Remove(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        EvictedEntry? removed = null;
        lock (gate)
        {
            ThrowIfDisposed();
            if (!entries.Remove(key, out LinkedListNode<Entry>? node))
            {
                return false;
            }

            recency.Remove(node);
            currentByteWeight -= node.Value.ByteWeight;
            removed = new EvictedEntry(node.Value, CacheEvictionReason.Removed);
        }

        InvokeCallbacks([removed.Value]);
        return true;
    }

    /// <summary>
    /// Removes an entry only when its value is the exact same reference supplied by the
    /// caller. This supports stale-worker rollback without deleting a newer replacement that
    /// happens to use the same key. Value equality is deliberately not used.
    /// </summary>
    public bool RemoveIfSameReference(TKey key, TValue expectedValue)
    {
        ArgumentNullException.ThrowIfNull(key);
        EvictedEntry? removed = null;
        lock (gate)
        {
            ThrowIfDisposed();
            if (!entries.TryGetValue(key, out LinkedListNode<Entry>? node) ||
                !ReferenceEquals(node.Value.Value, expectedValue))
            {
                return false;
            }

            entries.Remove(key);
            recency.Remove(node);
            currentByteWeight -= node.Value.ByteWeight;
            removed = new EvictedEntry(node.Value, CacheEvictionReason.Removed);
        }

        InvokeCallbacks([removed.Value]);
        return true;
    }

    public void Clear()
    {
        List<EvictedEntry> removed;
        lock (gate)
        {
            ThrowIfDisposed();
            removed = RemoveAllOldestFirst(CacheEvictionReason.Cleared);
        }

        InvokeCallbacks(removed);
    }

    public IReadOnlyList<TKey> GetKeysMostRecentFirst()
    {
        lock (gate)
        {
            ThrowIfDisposed();
            return recency.Select(entry => entry.Key).ToArray();
        }
    }

    public void Dispose()
    {
        List<EvictedEntry> removed;
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            removed = RemoveAllOldestFirst(CacheEvictionReason.CacheDisposed);
        }

        InvokeCallbacks(removed);
    }

    private void EvictLeastRecent(
        CacheEvictionReason reason,
        ICollection<EvictedEntry> evicted)
    {
        LinkedListNode<Entry> node = recency.Last ??
                                     throw new InvalidOperationException("LRU cache bounds cannot evict an empty cache.");
        recency.RemoveLast();
        entries.Remove(node.Value.Key);
        currentByteWeight -= node.Value.ByteWeight;
        evicted.Add(new EvictedEntry(node.Value, reason));
    }

    private List<EvictedEntry> RemoveAllOldestFirst(CacheEvictionReason reason)
    {
        var removed = new List<EvictedEntry>(entries.Count);
        while (recency.Last is LinkedListNode<Entry> node)
        {
            recency.RemoveLast();
            entries.Remove(node.Value.Key);
            currentByteWeight -= node.Value.ByteWeight;
            removed.Add(new EvictedEntry(node.Value, reason));
        }

        currentByteWeight = 0;
        return removed;
    }

    private void InvokeCallbacks(IEnumerable<EvictedEntry> evictedEntries)
    {
        if (onEvicted is null)
        {
            return;
        }

        List<Exception>? exceptions = null;
        foreach (EvictedEntry evicted in evictedEntries)
        {
            try
            {
                onEvicted(evicted.Entry.Key, evicted.Entry.Value, evicted.Reason);
            }
            catch (Exception exception)
            {
                (exceptions ??= new List<Exception>()).Add(exception);
            }
        }

        if (exceptions is null)
        {
            return;
        }

        if (exceptions.Count == 1)
        {
            ExceptionDispatchInfo.Capture(exceptions[0]).Throw();
        }

        throw new AggregateException("One or more LRU eviction callbacks failed.", exceptions);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
    }

    private sealed record Entry(TKey Key, TValue Value, long ByteWeight);

    private readonly record struct EvictedEntry(Entry Entry, CacheEvictionReason Reason);
}
