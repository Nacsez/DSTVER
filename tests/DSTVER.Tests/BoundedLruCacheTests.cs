using System.Collections.Concurrent;
using DSTVER.Core.Execution;

namespace DSTVER.Tests;

public sealed class BoundedLruCacheTests
{
    [Fact]
    public void HitUpdatesRecencyAndItemEvictionIsDeterministic()
    {
        var evictions = new List<(string Key, CacheEvictionReason Reason)>();
        using var cache = new BoundedLruCache<string, string>(
            maximumItemCount: 2,
            maximumByteWeight: 100,
            (key, _, reason) => evictions.Add((key, reason)));

        Assert.Equal(CacheSetResult.Added, cache.Set("a", "A", 10));
        Assert.Equal(CacheSetResult.Added, cache.Set("b", "B", 10));
        Assert.True(cache.TryGet("a", out string value));
        Assert.Equal("A", value);
        Assert.Equal(CacheSetResult.Added, cache.Set("c", "C", 10));

        Assert.False(cache.Contains("b"));
        Assert.Equal(new[] { "c", "a" }, cache.GetKeysMostRecentFirst());
        Assert.Equal(("b", CacheEvictionReason.ItemCapacity), Assert.Single(evictions));
        Assert.Equal(2, cache.Count);
        Assert.Equal(20, cache.CurrentByteWeight);
    }

    [Fact]
    public void ByteWeightEvictionAndOversizedRejectionPreserveBounds()
    {
        var evictions = new List<(string Key, CacheEvictionReason Reason)>();
        using var cache = new BoundedLruCache<string, string>(
            maximumItemCount: 10,
            maximumByteWeight: 10,
            (key, _, reason) => evictions.Add((key, reason)));
        cache.Set("a", "A", 6);
        cache.Set("b", "B", 4);

        Assert.Equal(CacheSetResult.Added, cache.Set("c", "C", 5));

        Assert.False(cache.Contains("a"));
        Assert.True(cache.Contains("b"));
        Assert.True(cache.Contains("c"));
        Assert.Equal(9, cache.CurrentByteWeight);
        Assert.Equal(("a", CacheEvictionReason.ByteWeight), Assert.Single(evictions));

        Assert.Equal(CacheSetResult.RejectedOversized, cache.Set("b", "replacement", 11));
        Assert.True(cache.TryGet("b", out string preserved));
        Assert.Equal("B", preserved);
        Assert.Equal(9, cache.CurrentByteWeight);
    }

    [Fact]
    public void ReplacementRemovalClearAndDisposeCallbacksAreExplicit()
    {
        var callbacks = new List<(string Key, TrackedValue Value, CacheEvictionReason Reason)>();
        var cache = new BoundedLruCache<string, TrackedValue>(
            maximumItemCount: 4,
            maximumByteWeight: 100,
            (key, value, reason) =>
            {
                callbacks.Add((key, value, reason));
                value.Dispose();
            });
        var firstA = new TrackedValue("first-a");
        var secondA = new TrackedValue("second-a");
        var valueB = new TrackedValue("b");
        var valueC = new TrackedValue("c");
        cache.Set("a", firstA, 10);
        cache.Set("b", valueB, 10);

        Assert.Equal(CacheSetResult.Updated, cache.Set("a", secondA, 15));
        Assert.True(firstA.IsDisposed);
        Assert.True(cache.Remove("b"));
        Assert.True(valueB.IsDisposed);
        cache.Clear();
        Assert.True(secondA.IsDisposed);
        cache.Set("c", valueC, 5);
        cache.Dispose();

        Assert.True(valueC.IsDisposed);
        Assert.Equal(
            new[]
            {
                CacheEvictionReason.Replaced,
                CacheEvictionReason.Removed,
                CacheEvictionReason.Cleared,
                CacheEvictionReason.CacheDisposed
            },
            callbacks.Select(callback => callback.Reason));
        Assert.Throws<ObjectDisposedException>(() => cache.Set("d", new TrackedValue("d"), 1));
        Assert.Throws<ObjectDisposedException>(() => cache.TryGet("c", out _));
    }

    [Fact]
    public void ReusingSameImmutableReferenceDoesNotDisposeCachedValue()
    {
        int callbackCount = 0;
        using var cache = new BoundedLruCache<string, TrackedValue>(
            maximumItemCount: 2,
            maximumByteWeight: 100,
            (_, value, _) =>
            {
                callbackCount++;
                value.Dispose();
            });
        var value = new TrackedValue("same");
        cache.Set("key", value, 10);

        Assert.Equal(CacheSetResult.Updated, cache.Set("key", value, 20));

        Assert.False(value.IsDisposed);
        Assert.Equal(0, callbackCount);
        Assert.Equal(20, cache.CurrentByteWeight);
    }

    [Fact]
    public void ConditionalRemoval_UsesReferenceIdentityAndPreservesNewerReplacement()
    {
        using var cache = new BoundedLruCache<string, TrackedValue>(
            maximumItemCount: 2,
            maximumByteWeight: 100);
        var oldValue = new TrackedValue("old");
        var equalNameButDifferentReference = new TrackedValue("old");
        var newValue = new TrackedValue("new");
        cache.Set("part", oldValue, 10);

        Assert.False(cache.RemoveIfSameReference("part", equalNameButDifferentReference));
        Assert.True(cache.TryGet("part", out TrackedValue preservedOld));
        Assert.Same(oldValue, preservedOld);

        cache.Set("part", newValue, 12);
        Assert.False(cache.RemoveIfSameReference("part", oldValue));
        Assert.True(cache.TryGet("part", out TrackedValue preservedNew));
        Assert.Same(newValue, preservedNew);

        Assert.True(cache.RemoveIfSameReference("part", newValue));
        Assert.False(cache.Contains("part"));
    }

    [Fact]
    public void ConcurrentReadsAndWritesStayWithinBothBounds()
    {
        var evictions = new ConcurrentQueue<int>();
        using var cache = new BoundedLruCache<int, int>(
            maximumItemCount: 32,
            maximumByteWeight: 320,
            (key, _, _) => evictions.Enqueue(key));

        Parallel.For(0, 10_000, index =>
        {
            int key = index % 64;
            cache.Set(key, index, 10);
            cache.TryGet((key + 17) % 64, out _);
        });

        Assert.InRange(cache.Count, 1, 32);
        Assert.InRange(cache.CurrentByteWeight, 1, 320);
        IReadOnlyList<int> keys = cache.GetKeysMostRecentFirst();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.Equal(cache.Count, keys.Count);
        Assert.NotEmpty(evictions);
    }

    [Fact]
    public void EvictionCallbackRunsOutsideLockAndCanReenterCache()
    {
        BoundedLruCache<string, string>? cache = null;
        bool callbackObservedNewEntry = false;
        cache = new BoundedLruCache<string, string>(
            maximumItemCount: 1,
            maximumByteWeight: 10,
            (key, _, _) =>
            {
                if (key == "old")
                {
                    callbackObservedNewEntry = cache!.Contains("new");
                }
            });

        using (cache)
        {
            cache.Set("old", "old-value", 5);
            cache.Set("new", "new-value", 5);
            Assert.True(callbackObservedNewEntry);
        }
    }

    private sealed class TrackedValue(string name) : IDisposable
    {
        public string Name { get; } = name;

        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
