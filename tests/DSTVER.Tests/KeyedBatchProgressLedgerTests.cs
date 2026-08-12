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

    [Fact]
    public void AbandonKeys_RemovesAllRevisionsAndPreservesUnrelatedProgress()
    {
        var ledger = new KeyedBatchProgressLedger<string>();
        var removedRevisionOne = new KeyedBatchWorkId<string>("removed", 1);
        var removedRevisionTwo = new KeyedBatchWorkId<string>("removed", 2);
        var completed = new KeyedBatchWorkId<string>("completed", 3);
        var remaining = new KeyedBatchWorkId<string>("remaining", 4);
        KeyedBatchRegistration<string> batch = ledger.Register(
            [removedRevisionOne, removedRevisionTwo, completed, remaining]);
        Assert.True(ledger.TryComplete(
            completed,
            batch.Generation,
            failed: false,
            out _));

        int abandoned = ledger.AbandonKeys(
            ["removed", "removed", "not-registered"],
            out KeyedBatchProgressSnapshot afterAbandonment);

        Assert.Equal(2, abandoned);
        Assert.Equal(2, afterAbandonment.Total);
        Assert.Equal(1, afterAbandonment.Completed);
        Assert.Equal(0, afterAbandonment.Failures);
        Assert.True(afterAbandonment.IsActive);
        Assert.False(ledger.TryComplete(
            removedRevisionOne,
            batch.Generation,
            failed: true,
            out _));
        Assert.False(ledger.TryComplete(
            removedRevisionTwo,
            batch.Generation,
            failed: true,
            out _));
        Assert.True(ledger.TryComplete(
            remaining,
            batch.Generation,
            failed: false,
            out KeyedBatchProgressSnapshot complete));
        Assert.False(complete.IsActive);
        Assert.Equal(2, complete.Completed);
        Assert.Equal(0, complete.Failures);
    }

    [Fact]
    public void AbandonKeys_RemovesCompletedFailureFromSummary()
    {
        var ledger = new KeyedBatchProgressLedger<string>();
        var removedFailure = new KeyedBatchWorkId<string>("removed", 1);
        var remaining = new KeyedBatchWorkId<string>("remaining", 2);
        KeyedBatchRegistration<string> batch = ledger.Register(
            [removedFailure, remaining]);
        Assert.True(ledger.TryComplete(
            removedFailure,
            batch.Generation,
            failed: true,
            out KeyedBatchProgressSnapshot failed));
        Assert.Equal(1, failed.Failures);

        int abandoned = ledger.AbandonKeys(
            ["removed"],
            out KeyedBatchProgressSnapshot afterAbandonment);

        Assert.Equal(1, abandoned);
        Assert.Equal(1, afterAbandonment.Total);
        Assert.Equal(0, afterAbandonment.Completed);
        Assert.Equal(0, afterAbandonment.Failures);
        Assert.True(afterAbandonment.IsActive);
    }

    [Fact]
    public void AbandonKeys_LastTicketEndsBatchAndLateCompletionCannotResurrectIt()
    {
        var ledger = new KeyedBatchProgressLedger<string>();
        var removed = new KeyedBatchWorkId<string>("removed", 1);
        KeyedBatchRegistration<string> oldBatch = ledger.Register([removed]);

        int abandoned = ledger.AbandonKeys(
            ["removed"],
            out KeyedBatchProgressSnapshot empty);

        Assert.Equal(1, abandoned);
        Assert.Equal(0, empty.Total);
        Assert.Equal(0, empty.Completed);
        Assert.Equal(0, empty.Failures);
        Assert.False(empty.IsActive);
        Assert.False(ledger.TryComplete(
            removed,
            oldBatch.Generation,
            failed: true,
            out KeyedBatchProgressSnapshot afterLateCompletion));
        Assert.Equal(empty, afterLateCompletion);

        var newWork = new KeyedBatchWorkId<string>("new", 2);
        KeyedBatchRegistration<string> newBatch = ledger.Register([newWork]);
        Assert.True(newBatch.StartedNewBatch);
        Assert.True(newBatch.Generation > oldBatch.Generation);
        Assert.Equal(1, newBatch.Snapshot.Total);
    }

    [Fact]
    public void AbandonKeys_UnknownAndEmptySetsAreNoOps()
    {
        var ledger = new KeyedBatchProgressLedger<string>();
        var work = new KeyedBatchWorkId<string>("remaining", 1);
        KeyedBatchRegistration<string> batch = ledger.Register([work]);

        Assert.Equal(
            0,
            ledger.AbandonKeys(
                ["unknown"],
                out KeyedBatchProgressSnapshot afterUnknown));
        Assert.Equal(batch.Snapshot, afterUnknown);
        Assert.Equal(
            0,
            ledger.AbandonKeys(
                [],
                out KeyedBatchProgressSnapshot afterEmpty));
        Assert.Equal(batch.Snapshot, afterEmpty);
    }
}
