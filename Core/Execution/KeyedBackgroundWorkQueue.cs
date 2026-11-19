namespace DSTVER.Core.Execution;

/// <summary>
/// Stable lifecycle states for keyed background work. A completed or failed identity remains
/// stable until its identity changes, it is explicitly forced, or the key is removed.
/// </summary>
public enum KeyedBackgroundWorkState
{
    Queued,
    Running,
    Succeeded,
    Failed,
    Cancelled
}

public sealed record KeyedBackgroundWorkSnapshot<TKey>(
    TKey Key,
    string Identity,
    long Revision,
    KeyedBackgroundWorkState State,
    Exception? Exception)
    where TKey : notnull;

public sealed record KeyedBackgroundWorkOutcome<TValue>(
    KeyedBackgroundWorkState State,
    TValue? Value,
    Exception? Exception)
{
    public bool Succeeded => State == KeyedBackgroundWorkState.Succeeded && Value is not null;
}

public sealed record KeyedBackgroundWorkTicket<TKey, TValue>(
    TKey Key,
    string Identity,
    long Revision,
    Task<KeyedBackgroundWorkOutcome<TValue>> Completion)
    where TKey : notnull;

public sealed record KeyedBackgroundWorkContext<TKey>(
    TKey Key,
    string Identity,
    long Revision,
    CancellationToken CancellationToken)
    where TKey : notnull;

/// <summary>
/// Runs CPU work away from the caller's synchronization context, deduplicates work by key and
/// identity, and limits concurrency. Unlike a "latest wins" coordinator, changing the selected
/// UI item does not cancel useful work for other keys.
/// </summary>
public sealed class KeyedBackgroundWorkQueue<TKey, TValue> : IDisposable
    where TKey : notnull
{
    private readonly object gate = new();
    private readonly Dictionary<TKey, Entry> entries;
    private readonly SemaphoreSlim concurrency;
    private long nextRevision;
    private bool disposed;

    public KeyedBackgroundWorkQueue(
        int maximumConcurrency,
        IEqualityComparer<TKey>? comparer = null)
    {
        if (maximumConcurrency <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumConcurrency));
        }

        MaximumConcurrency = maximumConcurrency;
        concurrency = new SemaphoreSlim(maximumConcurrency, maximumConcurrency);
        entries = new Dictionary<TKey, Entry>(comparer);
    }

    public int MaximumConcurrency { get; }

    /// <summary>
    /// Raised on the worker thread that caused the transition. UI consumers must marshal it.
    /// </summary>
    public event Action<KeyedBackgroundWorkSnapshot<TKey>>? StateChanged;

    public KeyedBackgroundWorkTicket<TKey, TValue> Enqueue(
        TKey key,
        string identity,
        Func<KeyedBackgroundWorkContext<TKey>, TValue> work,
        bool force = false)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(work);
        if (string.IsNullOrWhiteSpace(identity))
        {
            throw new ArgumentException("A stable work identity is required.", nameof(identity));
        }

        string normalizedIdentity = identity.Trim();
        Entry? superseded = null;
        Entry entry;
        KeyedBackgroundWorkSnapshot<TKey> queuedSnapshot;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!force &&
                entries.TryGetValue(key, out Entry? existing) &&
                string.Equals(existing.Identity, normalizedIdentity, StringComparison.Ordinal))
            {
                return existing.CreateTicket(key);
            }

            if (entries.TryGetValue(key, out existing))
            {
                superseded = existing;
            }

            long revision = checked(++nextRevision);
            var cancellation = new CancellationTokenSource();
            entry = new Entry(normalizedIdentity, revision, cancellation);
            entries[key] = entry;
            queuedSnapshot = CreateSnapshot(key, entry);
            entry.Completion = Task.Run(
                async () =>
                {
                    await entry.StartSignal.Task.ConfigureAwait(false);
                    return await ExecuteAsync(key, entry, work).ConfigureAwait(false);
                });
        }

        superseded?.RequestCancellation();
        NotifyStateChanged(queuedSnapshot);
        entry.StartSignal.TrySetResult();
        return entry.CreateTicket(key);
    }

    public bool TryGetSucceeded(TKey key, string identity, out TValue value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (string.IsNullOrWhiteSpace(identity))
        {
            value = default!;
            return false;
        }

        lock (gate)
        {
            if (!disposed &&
                entries.TryGetValue(key, out Entry? entry) &&
                entry.State == KeyedBackgroundWorkState.Succeeded &&
                string.Equals(entry.Identity, identity.Trim(), StringComparison.Ordinal) &&
                entry.Value is not null)
            {
                value = entry.Value;
                return true;
            }
        }

        value = default!;
        return false;
    }

    /// <summary>
    /// Retrieves the successful value currently retained for a key without requiring the
    /// caller to reconstruct its identity. This is intended for removal/cleanup paths, where
    /// current application options may already differ from the retained entry's options.
    /// </summary>
    public bool TryGetCurrentSucceeded(TKey key, out TValue value)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (gate)
        {
            if (!disposed &&
                entries.TryGetValue(key, out Entry? entry) &&
                entry.State == KeyedBackgroundWorkState.Succeeded &&
                entry.Value is not null)
            {
                value = entry.Value;
                return true;
            }
        }

        value = default!;
        return false;
    }

    public bool TryGetSnapshot(TKey key, out KeyedBackgroundWorkSnapshot<TKey> snapshot)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (gate)
        {
            if (!disposed && entries.TryGetValue(key, out Entry? entry))
            {
                snapshot = CreateSnapshot(key, entry);
                return true;
            }
        }

        snapshot = default!;
        return false;
    }

    public bool IsCurrent(TKey key, string identity, long revision)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (gate)
        {
            return !disposed &&
                   entries.TryGetValue(key, out Entry? entry) &&
                   entry.Revision == revision &&
                   string.Equals(entry.Identity, identity, StringComparison.Ordinal);
        }
    }

    public bool CancelAndRemove(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        Entry? removed;
        lock (gate)
        {
            if (disposed || !entries.Remove(key, out removed))
            {
                return false;
            }
        }

        removed.RequestCancellation();
        return true;
    }

    public void Clear()
    {
        Entry[] removed;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            removed = entries.Values.ToArray();
            entries.Clear();
        }

        foreach (Entry entry in removed)
        {
            entry.RequestCancellation();
        }
    }

    public void Dispose()
    {
        Entry[] removed;
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            removed = entries.Values.ToArray();
            entries.Clear();
        }

        foreach (Entry entry in removed)
        {
            entry.RequestCancellation();
        }

        Task allWorkers = Task.WhenAll(removed.Select(entry => entry.Completion));
        _ = allWorkers.ContinueWith(
            _ =>
            {
                concurrency.Dispose();
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private async Task<KeyedBackgroundWorkOutcome<TValue>> ExecuteAsync(
        TKey key,
        Entry entry,
        Func<KeyedBackgroundWorkContext<TKey>, TValue> work)
    {
        bool laneAcquired = false;
        try
        {
            await concurrency.WaitAsync(entry.Cancellation.Token).ConfigureAwait(false);
            laneAcquired = true;
            ThrowIfEntryCannotRun(key, entry);
            if (!TransitionIfCurrent(
                    key,
                    entry,
                    KeyedBackgroundWorkState.Running,
                    null,
                    default))
            {
                throw new OperationCanceledException(
                    "The keyed work entry was superseded before it could start.",
                    entry.Cancellation.Token);
            }
            entry.Cancellation.Token.ThrowIfCancellationRequested();
            TValue value = work(new KeyedBackgroundWorkContext<TKey>(
                key,
                entry.Identity,
                entry.Revision,
                entry.Cancellation.Token));
            entry.Cancellation.Token.ThrowIfCancellationRequested();
            if (!TransitionIfCurrent(
                    key,
                    entry,
                    KeyedBackgroundWorkState.Succeeded,
                    null,
                    value))
            {
                throw new OperationCanceledException(
                    "The keyed work entry was superseded before its result could be retained.",
                    entry.Cancellation.Token);
            }
            return new KeyedBackgroundWorkOutcome<TValue>(
                KeyedBackgroundWorkState.Succeeded,
                value,
                null);
        }
        catch (OperationCanceledException exception)
        {
            TransitionIfCurrent(key, entry, KeyedBackgroundWorkState.Cancelled, exception, default);
            return new KeyedBackgroundWorkOutcome<TValue>(
                KeyedBackgroundWorkState.Cancelled,
                default,
                exception);
        }
        catch (Exception exception)
        {
            TransitionIfCurrent(key, entry, KeyedBackgroundWorkState.Failed, exception, default);
            return new KeyedBackgroundWorkOutcome<TValue>(
                KeyedBackgroundWorkState.Failed,
                default,
                exception);
        }
        finally
        {
            if (laneAcquired)
            {
                try
                {
                    concurrency.Release();
                }
                catch (ObjectDisposedException)
                {
                    // Synchronous disposal may race a worker that is already unwinding.
                }
            }

            // A detached active entry cannot publish a terminal state. Its remover owns
            // cancellation and disposal so rollback callbacks survive worker completion.
            if (!entry.IsActive)
            {
                entry.Cancellation.Dispose();
            }
        }
    }

    private bool TransitionIfCurrent(
        TKey key,
        Entry entry,
        KeyedBackgroundWorkState state,
        Exception? exception,
        TValue? value)
    {
        KeyedBackgroundWorkSnapshot<TKey>? snapshot = null;
        lock (gate)
        {
            if (!disposed &&
                entries.TryGetValue(key, out Entry? current) &&
                ReferenceEquals(current, entry))
            {
                entry.State = state;
                entry.Exception = exception;
                entry.Value = value;
                snapshot = CreateSnapshot(key, entry);
            }
        }

        if (snapshot is not null)
        {
            NotifyStateChanged(snapshot);
            return true;
        }

        return false;
    }

    private void ThrowIfEntryCannotRun(TKey key, Entry entry)
    {
        bool canRun;
        lock (gate)
        {
            canRun = !disposed &&
                     entries.TryGetValue(key, out Entry? current) &&
                     ReferenceEquals(current, entry);
        }

        if (!canRun)
        {
            throw new OperationCanceledException(
                "The keyed work entry was removed, superseded, or its queue was disposed.",
                entry.Cancellation.Token);
        }
    }

    private void NotifyStateChanged(KeyedBackgroundWorkSnapshot<TKey> snapshot)
    {
        Delegate[] handlers = StateChanged?.GetInvocationList() ?? [];
        foreach (Delegate handler in handlers)
        {
            try
            {
                ((Action<KeyedBackgroundWorkSnapshot<TKey>>)handler)(snapshot);
            }
            catch
            {
                // A diagnostic/status observer must never replace the work result.
            }
        }
    }

    private static KeyedBackgroundWorkSnapshot<TKey> CreateSnapshot(TKey key, Entry entry) =>
        new(key, entry.Identity, entry.Revision, entry.State, entry.Exception);

    private sealed class Entry
    {
        public Entry(
            string identity,
            long revision,
            CancellationTokenSource cancellation)
        {
            Identity = identity;
            Revision = revision;
            Cancellation = cancellation;
            State = KeyedBackgroundWorkState.Queued;
            Completion = Task.FromResult(new KeyedBackgroundWorkOutcome<TValue>(
                KeyedBackgroundWorkState.Cancelled,
                default,
                null));
            StartSignal = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public string Identity { get; }

        public long Revision { get; }

        public CancellationTokenSource Cancellation { get; }

        public KeyedBackgroundWorkState State { get; set; }

        public bool IsActive => State is KeyedBackgroundWorkState.Queued or KeyedBackgroundWorkState.Running;

        public TValue? Value { get; set; }

        public Exception? Exception { get; set; }

        public Task<KeyedBackgroundWorkOutcome<TValue>> Completion { get; set; }

        public TaskCompletionSource StartSignal { get; }

        public KeyedBackgroundWorkTicket<TKey, TValue> CreateTicket(TKey key) =>
            new(key, Identity, Revision, Completion);

        public void RequestCancellation()
        {
            // Called after detachment under the queue lock. State can no longer change.
            if (!IsActive)
            {
                return;
            }

            try
            {
                Cancellation.Cancel();
            }
            finally
            {
                _ = Completion.ContinueWith(
                    _ => Cancellation.Dispose(),
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
    }
}
