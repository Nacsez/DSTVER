namespace DSTVER.Core.Execution;

/// <summary>
/// Guards one asynchronous request per key with a monotonically increasing generation.
/// Removing a key (or invalidating all keys) makes every previously issued completion stale.
/// </summary>
public sealed class KeyedRequestGeneration<TKey>
    where TKey : notnull
{
    private readonly object gate = new();
    private readonly Dictionary<TKey, long> activeRequests;
    private long nextGeneration;

    public KeyedRequestGeneration(IEqualityComparer<TKey>? comparer = null)
    {
        activeRequests = new Dictionary<TKey, long>(comparer);
    }

    /// <summary>
    /// Starts a request when the key is idle. A second request for the same key is
    /// deliberately deduplicated until the first one completes or is invalidated.
    /// </summary>
    public bool TryBegin(TKey key, out long generation)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (gate)
        {
            if (activeRequests.TryGetValue(key, out generation))
            {
                return false;
            }

            generation = checked(++nextGeneration);
            activeRequests.Add(key, generation);
            return true;
        }
    }

    public bool IsActive(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (gate)
        {
            return activeRequests.ContainsKey(key);
        }
    }

    public bool IsCurrent(TKey key, long generation)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (gate)
        {
            return activeRequests.TryGetValue(key, out long current) &&
                   current == generation;
        }
    }

    /// <summary>
    /// Completes only the matching request. A stale completion cannot clear a newer request.
    /// </summary>
    public bool Complete(TKey key, long generation)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (gate)
        {
            if (!activeRequests.TryGetValue(key, out long current) ||
                current != generation)
            {
                return false;
            }

            return activeRequests.Remove(key);
        }
    }

    public bool Invalidate(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (gate)
        {
            checked
            {
                nextGeneration++;
            }
            return activeRequests.Remove(key);
        }
    }

    public long InvalidateAll()
    {
        lock (gate)
        {
            activeRequests.Clear();
            return checked(++nextGeneration);
        }
    }
}
