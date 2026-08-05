using DSTVER.Core.Execution;

namespace DSTVER.Tests;

public sealed class KeyedRequestGenerationTests
{
    [Fact]
    public void SameKeyIsDeduplicatedUntilMatchingRequestCompletes()
    {
        var requests = new KeyedRequestGeneration<string>();

        Assert.True(requests.TryBegin("part-a", out long first));
        Assert.True(requests.IsActive("part-a"));
        Assert.True(requests.IsCurrent("part-a", first));
        Assert.False(requests.TryBegin("part-a", out long duplicate));
        Assert.Equal(first, duplicate);

        Assert.True(requests.Complete("part-a", first));
        Assert.False(requests.IsActive("part-a"));
        Assert.True(requests.TryBegin("part-a", out long second));
        Assert.True(second > first);
    }

    [Fact]
    public void RemovalClearAndCloseInvalidationRejectStaleCompletions()
    {
        var requests = new KeyedRequestGeneration<string>();
        Assert.True(requests.TryBegin("part-a", out long removedRequest));
        Assert.True(requests.TryBegin("part-b", out long clearRequest));

        Assert.True(requests.Invalidate("part-a"));
        Assert.False(requests.IsCurrent("part-a", removedRequest));
        Assert.True(requests.TryBegin("part-a", out long replacementRequest));
        Assert.False(requests.Complete("part-a", removedRequest));
        Assert.True(requests.IsCurrent("part-a", replacementRequest));

        long invalidationGeneration = requests.InvalidateAll();
        Assert.True(invalidationGeneration > clearRequest);
        Assert.False(requests.IsCurrent("part-b", clearRequest));
        Assert.False(requests.Complete("part-b", clearRequest));
        Assert.False(requests.IsActive("part-b"));
    }
}
