namespace DSTVER.Core.Execution;

public readonly record struct KeyedBatchWorkId<TKey>(TKey Key, long Revision)
    where TKey : notnull;

public sealed record KeyedBatchProgressSnapshot(
    long Generation,
    int Total,
    int Completed,
    int Failures)
{
    public bool IsActive => Total > 0 && Completed < Total;
}

public sealed record KeyedBatchRegistration<TKey>(
    long Generation,
    bool StartedNewBatch,
    IReadOnlyList<KeyedBatchWorkId<TKey>> Added,
    KeyedBatchProgressSnapshot Snapshot)
    where TKey : notnull;

/// <summary>
/// Aggregates overlapping groups of keyed background-work tickets. A ticket is counted once
/// by key/revision, completions may arrive in any order, and an empty registration never
/// invalidates an active footer/progress generation.
/// </summary>
public sealed class KeyedBatchProgressLedger<TKey>
    where TKey : notnull
{
    private readonly object gate = new();
    private readonly Dictionary<KeyedBatchWorkId<TKey>, Entry> entries = new();
    private long generation;

    public KeyedBatchRegistration<TKey> Register(
        IEnumerable<KeyedBatchWorkId<TKey>> workItems)
    {
        ArgumentNullException.ThrowIfNull(workItems);
        KeyedBatchWorkId<TKey>[] requested = workItems.Distinct().ToArray();
        if (requested.Any(item => item.Revision <= 0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(workItems),
                "Batch work revisions must be positive.");
        }

        lock (gate)
        {
            if (requested.Length == 0)
            {
                return new KeyedBatchRegistration<TKey>(
                    generation,
                    StartedNewBatch: false,
                    Added: [],
                    CaptureUnsafe());
            }

            KeyedBatchWorkId<TKey>[] newWork = requested
                .Where(item => !entries.ContainsKey(item))
                .ToArray();
            if (newWork.Length == 0)
            {
                return new KeyedBatchRegistration<TKey>(
                    generation,
                    StartedNewBatch: false,
                    Added: [],
                    CaptureUnsafe());
            }

            bool batchActive = entries.Count > 0 &&
                               entries.Values.Any(entry => !entry.Completed);
            bool startedNewBatch = !batchActive;
            if (startedNewBatch)
            {
                entries.Clear();
                generation = checked(generation + 1);
            }

            foreach (KeyedBatchWorkId<TKey> item in newWork)
            {
                entries.Add(item, new Entry());
            }

            return new KeyedBatchRegistration<TKey>(
                generation,
                startedNewBatch,
                newWork,
                CaptureUnsafe());
        }
    }

    public bool TryComplete(
        KeyedBatchWorkId<TKey> workItem,
        long expectedGeneration,
        bool failed,
        out KeyedBatchProgressSnapshot snapshot)
    {
        lock (gate)
        {
            if (expectedGeneration != generation ||
                !entries.TryGetValue(workItem, out Entry? entry) ||
                entry.Completed)
            {
                snapshot = CaptureUnsafe();
                return false;
            }

            entry.Completed = true;
            entry.Failed = failed;
            snapshot = CaptureUnsafe();
            return true;
        }
    }

    /// <summary>
    /// Removes every retained revision for the supplied keys from the current batch.
    /// This is distinct from completing work: an item deliberately removed from the
    /// owning workspace must not increase either the completed or failure count when
    /// its cancelled ticket eventually settles.
    /// </summary>
    public int AbandonKeys(
        IEnumerable<TKey> keys,
        out KeyedBatchProgressSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(keys);
        TKey[] requested = keys.ToArray();
        if (requested.Any(key => key is null))
        {
            throw new ArgumentException(
                "Batch keys cannot contain null values.",
                nameof(keys));
        }

        var requestedKeys = requested.ToHashSet();
        lock (gate)
        {
            KeyedBatchWorkId<TKey>[] abandoned = entries.Keys
                .Where(workItem => requestedKeys.Contains(workItem.Key))
                .ToArray();
            foreach (KeyedBatchWorkId<TKey> workItem in abandoned)
            {
                entries.Remove(workItem);
            }

            snapshot = CaptureUnsafe();
            return abandoned.Length;
        }
    }

    public KeyedBatchProgressSnapshot Capture()
    {
        lock (gate)
        {
            return CaptureUnsafe();
        }
    }

    /// <summary>
    /// Invalidates all outstanding completion callbacks and clears the aggregate.
    /// </summary>
    public KeyedBatchProgressSnapshot Reset()
    {
        lock (gate)
        {
            entries.Clear();
            generation = checked(generation + 1);
            return CaptureUnsafe();
        }
    }

    private KeyedBatchProgressSnapshot CaptureUnsafe() =>
        new(
            generation,
            entries.Count,
            entries.Values.Count(entry => entry.Completed),
            entries.Values.Count(entry => entry.Completed && entry.Failed));

    private sealed class Entry
    {
        public bool Completed { get; set; }

        public bool Failed { get; set; }
    }
}
