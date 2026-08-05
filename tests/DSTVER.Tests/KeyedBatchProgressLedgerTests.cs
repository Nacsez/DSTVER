using DSTVER.Core.Execution;

namespace DSTVER.Tests;

public sealed class KeyedBatchProgressLedgerTests
{
    [Fact]
    public void OverlappingRegistrationsAggregateAndDeduplicateByKeyRevision()
    {
        var ledger = new KeyedBatchProgressLedger<string>();
        var a = new KeyedBatchWorkId<string>("a", 1);
        var b = new KeyedBatchWorkId<string>("b", 2);
        var c = new KeyedBatchWorkId<string>("c", 3);

        KeyedBatchRegistration<string> first = ledger.Register([a, b]);
        KeyedBatchRegistration<string> overlap = ledger.Register([b, c]);

        Assert.True(first.StartedNewBatch);
        Assert.False(overlap.StartedNewBatch);
        Assert.Equal(first.Generation, overlap.Generation);
        Assert.Equal([c], overlap.Added);
        Assert.Equal(3, overlap.Snapshot.Total);

        Assert.True(ledger.TryComplete(c, first.Generation, failed: false, out var afterC));
        Assert.Equal(1, afterC.Completed);
        Assert.True(ledger.TryComplete(a, first.Generation, failed: true, out var afterA));
        Assert.Equal(2, afterA.Completed);
        Assert.Equal(1, afterA.Failures);
        Assert.True(ledger.TryComplete(b, first.Generation, failed: false, out var complete));
        Assert.False(complete.IsActive);
        Assert.Equal(3, complete.Completed);
    }

    [Fact]
    public void EmptyRegistrationDoesNotOrphanActiveProgress()
    {
        var ledger = new KeyedBatchProgressLedger<string>();
        var work = new KeyedBatchWorkId<string>("part", 7);
        KeyedBatchRegistration<string> active = ledger.Register([work]);

        KeyedBatchRegistration<string> empty = ledger.Register([]);

        Assert.Equal(active.Generation, empty.Generation);
        Assert.Empty(empty.Added);
        Assert.True(empty.Snapshot.IsActive);
        Assert.Equal(1, empty.Snapshot.Total);
        Assert.True(ledger.TryComplete(work, active.Generation, failed: false, out _));
    }

    [Fact]
    public void ResetRejectsLateCompletionsAndNextWorkGetsNewGeneration()
    {
        var ledger = new KeyedBatchProgressLedger<string>();
        var oldWork = new KeyedBatchWorkId<string>("part", 1);
        KeyedBatchRegistration<string> oldBatch = ledger.Register([oldWork]);

        KeyedBatchProgressSnapshot reset = ledger.Reset();
        Assert.True(reset.Generation > oldBatch.Generation);
        Assert.False(ledger.TryComplete(
            oldWork,
            oldBatch.Generation,
            failed: false,
            out _));

        var newWork = new KeyedBatchWorkId<string>("part", 2);
        KeyedBatchRegistration<string> newBatch = ledger.Register([newWork]);
        Assert.True(newBatch.Generation > reset.Generation);
    }
}
