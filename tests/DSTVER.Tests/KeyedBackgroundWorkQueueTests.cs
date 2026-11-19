using System.Collections.Concurrent;
using DSTVER.Core.Execution;

namespace DSTVER.Tests;

public sealed class KeyedBackgroundWorkQueueTests
{
    [Fact]
    public async Task SameKeyAndIdentity_DeduplicatesAndRetainsCompletedResult()
    {
        using var queue = new KeyedBackgroundWorkQueue<string, object>(1);
        var transitions = new ConcurrentQueue<KeyedBackgroundWorkState>();
        queue.StateChanged += snapshot => transitions.Enqueue(snapshot.State);
        int executionCount = 0;
        var expected = new object();

        KeyedBackgroundWorkTicket<string, object> first = queue.Enqueue(
            "part-a",
            "source-a|options-1",
            _ =>
            {
                Interlocked.Increment(ref executionCount);
                return expected;
            });
        KeyedBackgroundWorkOutcome<object> firstOutcome = await first.Completion;
        KeyedBackgroundWorkTicket<string, object> retained = queue.Enqueue(
            "part-a",
            "source-a|options-1",
            _ => throw new InvalidOperationException("A retained result must not rebuild."));
        KeyedBackgroundWorkOutcome<object> retainedOutcome = await retained.Completion;

        Assert.Equal(1, executionCount);
        Assert.Equal(first.Revision, retained.Revision);
        Assert.Same(first.Completion, retained.Completion);
        Assert.True(firstOutcome.Succeeded);
        Assert.True(retainedOutcome.Succeeded);
        Assert.Same(expected, retainedOutcome.Value);
        Assert.Equal(
            [
                KeyedBackgroundWorkState.Queued,
                KeyedBackgroundWorkState.Running,
                KeyedBackgroundWorkState.Succeeded
            ],
            transitions.ToArray());
    }

    [Fact]
    public async Task Scheduler_BoundsConcurrencyWithoutBlockingEnqueueCaller()
    {
        using var queue = new KeyedBackgroundWorkQueue<string, string>(1);
        using var releaseFirst = new ManualResetEventSlim(false);
        var firstStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        int active = 0;
        int maximumActive = 0;

        KeyedBackgroundWorkTicket<string, string> first = queue.Enqueue(
            "part-a",
            "identity-a",
            _ =>
            {
                int nowActive = Interlocked.Increment(ref active);
                InterlockedExtensions.Max(ref maximumActive, nowActive);
                firstStarted.TrySetResult();
                releaseFirst.Wait(TimeSpan.FromSeconds(10));
                Interlocked.Decrement(ref active);
                return "A";
            });
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));

        KeyedBackgroundWorkTicket<string, string> second = queue.Enqueue(
            "part-b",
            "identity-b",
            _ =>
            {
                int nowActive = Interlocked.Increment(ref active);
                InterlockedExtensions.Max(ref maximumActive, nowActive);
                secondStarted.TrySetResult();
                Interlocked.Decrement(ref active);
                return "B";
            });

        await Task.Delay(75);
        Assert.False(secondStarted.Task.IsCompleted);
        releaseFirst.Set();

        Assert.True((await first.Completion).Succeeded);
        Assert.True((await second.Completion).Succeeded);
        Assert.Equal(1, maximumActive);
    }

    [Fact]
    public async Task ForcedRevision_PreventsSupersededCompletionFromReplacingLatestResult()
    {
        using var queue = new KeyedBackgroundWorkQueue<string, string>(1);
        using var releaseFirst = new ManualResetEventSlim(false);
        var firstStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        KeyedBackgroundWorkTicket<string, string> first = queue.Enqueue(
            "part-a",
            "identity-a",
            _ =>
            {
                firstStarted.TrySetResult();
                releaseFirst.Wait(TimeSpan.FromSeconds(10));
                return "stale";
            });
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));

        KeyedBackgroundWorkTicket<string, string> replacement = queue.Enqueue(
            "part-a",
            "identity-a",
            _ => "current",
            force: true);
        Assert.True(replacement.Revision > first.Revision);
        Assert.False(queue.IsCurrent("part-a", first.Identity, first.Revision));
        releaseFirst.Set();

        Assert.Equal(KeyedBackgroundWorkState.Cancelled, (await first.Completion).State);
        Assert.True((await replacement.Completion).Succeeded);
        Assert.True(queue.TryGetSucceeded("part-a", "identity-a", out string current));
        Assert.Equal("current", current);
    }

    [Fact]
    public async Task FailedIdentity_RemainsStableUntilExplicitlyForced()
    {
        using var queue = new KeyedBackgroundWorkQueue<string, string>(1);
        int attempts = 0;
        KeyedBackgroundWorkTicket<string, string> failed = queue.Enqueue(
            "part-a",
            "identity-a",
            _ =>
            {
                Interlocked.Increment(ref attempts);
                throw new InvalidDataException("bad source");
            });

        KeyedBackgroundWorkOutcome<string> firstOutcome = await failed.Completion;
        KeyedBackgroundWorkTicket<string, string> retainedFailure = queue.Enqueue(
            "part-a",
            "identity-a",
            _ => "must not run");

        Assert.Equal(KeyedBackgroundWorkState.Failed, firstOutcome.State);
        Assert.IsType<InvalidDataException>(firstOutcome.Exception);
        Assert.Equal(1, attempts);
        Assert.Same(failed.Completion, retainedFailure.Completion);
        Assert.True(queue.TryGetSnapshot("part-a", out var snapshot));
        Assert.Equal(KeyedBackgroundWorkState.Failed, snapshot.State);
    }

    [Fact]
    public async Task RemoveAndClear_ReleaseRetainedKeysAndPermitFreshWork()
    {
        using var queue = new KeyedBackgroundWorkQueue<string, string>(1);
        Assert.True((await queue.Enqueue("part-a", "identity-a", _ => "old").Completion).Succeeded);
        Assert.True((await queue.Enqueue("part-b", "identity-b", _ => "B").Completion).Succeeded);

        Assert.True(queue.CancelAndRemove("part-a"));
        Assert.False(queue.TryGetSnapshot("part-a", out _));
        Assert.True((await queue.Enqueue("part-a", "identity-a", _ => "new").Completion).Succeeded);
        Assert.True(queue.TryGetSucceeded("part-a", "identity-a", out string refreshed));
        Assert.Equal("new", refreshed);

        queue.Clear();
        Assert.False(queue.TryGetSnapshot("part-a", out _));
        Assert.False(queue.TryGetSnapshot("part-b", out _));
    }

    [Fact]
    public async Task CleanupLookup_ReturnsCurrentSucceededValueWithoutReconstructingOldIdentity()
    {
        using var queue = new KeyedBackgroundWorkQueue<string, string>(1);
        Assert.True((await queue.Enqueue(
            "part-a",
            "source-a|segments=24",
            _ => "cache-key-for-segments-24").Completion).Succeeded);

        // Simulate Settings now reporting a different tessellation identity. Identity-bound
        // lookup correctly misses, while cleanup can still release the retained old cache key.
        Assert.False(queue.TryGetSucceeded(
            "part-a",
            "source-a|segments=48",
            out _));
        Assert.True(queue.TryGetCurrentSucceeded("part-a", out string retained));
        Assert.Equal("cache-key-for-segments-24", retained);

        Assert.True(queue.CancelAndRemove("part-a"));
        Assert.False(queue.TryGetCurrentSucceeded("part-a", out _));
    }

    [Fact]
    public async Task CancellationAfterCacheStore_RollsBackTheExactUnpublishedValue()
    {
        using var queue = new KeyedBackgroundWorkQueue<string, object>(1);
        using var cache = new BoundedLruCache<string, object>(2, 100);
        var stored = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var presentation = new object();

        KeyedBackgroundWorkTicket<string, object> ticket = queue.Enqueue(
            "part-a",
            "identity-a",
            context =>
            {
                cache.Set("geometry-a", presentation, 10);
                _ = context.CancellationToken.Register(
                    () => cache.RemoveIfSameReference("geometry-a", presentation));
                stored.TrySetResult();
                context.CancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(10));
                context.CancellationToken.ThrowIfCancellationRequested();
                return presentation;
            });
        await stored.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(queue.CancelAndRemove("part-a"));
        KeyedBackgroundWorkOutcome<object> outcome = await ticket.Completion;

        Assert.Equal(KeyedBackgroundWorkState.Cancelled, outcome.State);
        Assert.False(cache.Contains("geometry-a"));
    }

    [Fact]
    public async Task Clear_RunsRollbackWhenDetachedWorkerFinishesBeforeItsCancellationIsSignalled()
    {
        using var queue = new KeyedBackgroundWorkQueue<string, object>(2);
        using var cache = new BoundedLruCache<string, object>(2, 100);
        using var releaseWorker = new ManualResetEventSlim();
        var firstReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var timeout = TimeSpan.FromSeconds(10);
        Task? secondCompletion = null;
        var first = queue.Enqueue("first", "first", context =>
        {
            context.CancellationToken.Register(() =>
            {
                releaseWorker.Set();
                Assert.True(secondCompletion!.Wait(timeout));
            });
            firstReady.SetResult();
            Assert.True(context.CancellationToken.WaitHandle.WaitOne(timeout));
            return new object();
        });
        var second = queue.Enqueue("second", "second", context =>
        {
            var value = new object();
            cache.Set("second", value, 10);
            context.CancellationToken.Register(() => cache.RemoveIfSameReference("second", value));
            secondReady.SetResult();
            Assert.True(releaseWorker.Wait(timeout));
            return value;
        });
        secondCompletion = second.Completion;
        await Task.WhenAll(firstReady.Task, secondReady.Task).WaitAsync(timeout);

        queue.Clear();

        Assert.Equal(KeyedBackgroundWorkState.Cancelled, (await first.Completion).State);
        Assert.Equal(KeyedBackgroundWorkState.Cancelled, (await second.Completion).State);
        Assert.False(cache.Contains("second"));
    }

    [Fact]
    public async Task LoadedNodeScope_RetainsMoreThanLegacyEightEntryCacheLimit()
    {
        using var queue = new KeyedBackgroundWorkQueue<int, object>(1);
        var expected = new Dictionary<int, object>();
        for (int key = 0; key < 12; key++)
        {
            var value = new object();
            expected.Add(key, value);
            Assert.True((await queue.Enqueue(
                key,
                $"identity-{key}",
                _ => value).Completion).Succeeded);
        }

        foreach ((int key, object value) in expected)
        {
            Assert.True(queue.TryGetSucceeded(key, $"identity-{key}", out object retained));
            Assert.Same(value, retained);
        }
    }

    [Fact]
    public async Task Dispose_CancelsActiveAndQueuedWork()
    {
        var queue = new KeyedBackgroundWorkQueue<string, string>(1);
        var firstStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        KeyedBackgroundWorkTicket<string, string> active = queue.Enqueue(
            "part-a",
            "identity-a",
            context =>
            {
                firstStarted.TrySetResult();
                context.CancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(10));
                context.CancellationToken.ThrowIfCancellationRequested();
                return "unexpected";
            });
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));

        // Prove the first item owns the single execution lane before adding the
        // item whose queued-disposal behavior this test is intended to exercise.
        // Semaphore waiter scheduling is not an enqueue-order guarantee.
        KeyedBackgroundWorkTicket<string, string> queued = queue.Enqueue(
            "part-b",
            "identity-b",
            _ => "unexpected");

        queue.Dispose();

        Assert.Equal(KeyedBackgroundWorkState.Cancelled, (await active.Completion).State);
        Assert.Equal(KeyedBackgroundWorkState.Cancelled, (await queued.Completion).State);
    }

    private static class InterlockedExtensions
    {
        public static void Max(ref int target, int value)
        {
            int current;
            do
            {
                current = Volatile.Read(ref target);
                if (value <= current)
                {
                    return;
                }
            }
            while (Interlocked.CompareExchange(ref target, value, current) != current);
        }
    }
}
