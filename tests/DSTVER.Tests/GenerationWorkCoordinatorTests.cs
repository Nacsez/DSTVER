using System.Collections.Concurrent;
using System.Diagnostics;
using DSTVER.Core.Execution;

namespace DSTVER.Tests;

public sealed class GenerationWorkCoordinatorTests
{
    [Fact]
    public async Task NewGeneration_CancelsPriorAndStaleCompletionCannotPublish()
    {
        await using var coordinator = new GenerationWorkCoordinator();
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<GenerationWorkResult<string>> firstTask = coordinator.RunLatestAsync(
            "source-old",
            async _ =>
            {
                firstStarted.TrySetResult();
                await releaseFirst.Task;
                return "old-result";
            });
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Task<GenerationWorkResult<string>> secondTask = coordinator.RunLatestAsync(
            "source-new",
            _ => Task.FromResult("new-result"));
        GenerationWorkResult<string> second = await secondTask;
        releaseFirst.TrySetResult();
        GenerationWorkResult<string> first = await firstTask;

        Assert.Equal(GenerationWorkStatus.Superseded, first.Status);
        Assert.False(first.IsCurrentAtCompletion);
        Assert.True(first.HasValue);
        Assert.Equal("old-result", first.Value);
        Assert.False(first.CanPublish);
        Assert.Equal(GenerationWorkStatus.Succeeded, second.Status);
        Assert.True(second.CanPublish);
        Assert.True(second.GenerationId.Value > first.GenerationId.Value);
        Assert.Equal("source-old", first.SourceIdentity);
        Assert.Equal("source-new", second.SourceIdentity);

        string? published = null;
        Assert.False(coordinator.TryPublish(first, value => published = value));
        Assert.True(coordinator.TryPublish(second, value => published = value));
        Assert.Equal("new-result", published);
        Assert.False(coordinator.TryPublish(second, _ => throw new InvalidOperationException("Must not publish twice.")));
    }

    [Fact]
    public async Task CooperativeSupersession_RespondsWithin250Milliseconds()
    {
        await using var coordinator = new GenerationWorkCoordinator();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<GenerationWorkResult<int>> firstTask = coordinator.RunLatestAsync(
            "source-one",
            async context =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, context.CancellationToken);
                return 1;
            });
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var stopwatch = Stopwatch.StartNew();
        Task<GenerationWorkResult<int>> secondTask = coordinator.RunLatestAsync(
            "source-two",
            _ => Task.FromResult(2));
        GenerationWorkResult<int> first = await firstTask.WaitAsync(TimeSpan.FromSeconds(2));
        stopwatch.Stop();
        GenerationWorkResult<int> second = await secondTask;

        Assert.True(
            stopwatch.Elapsed < TimeSpan.FromMilliseconds(250),
            $"Cooperative cancellation took {stopwatch.Elapsed.TotalMilliseconds:F1} ms.");
        Assert.Equal(GenerationWorkStatus.Superseded, first.Status);
        Assert.True(first.WasCancellationObserved);
        Assert.IsAssignableFrom<OperationCanceledException>(first.Exception);
        Assert.Equal(GenerationWorkStatus.Succeeded, second.Status);
    }

    [Fact]
    public async Task ProgressCarriesGenerationAndSourceIdentity()
    {
        await using var coordinator = new GenerationWorkCoordinator();
        var updates = new ConcurrentQueue<GenerationWorkProgress>();
        var progress = new InlineProgress<GenerationWorkProgress>(updates.Enqueue);

        GenerationWorkResult<int> result = await coordinator.RunLatestAsync(
            "sha256:abc",
            context =>
            {
                context.ReportProgress(GenerationWorkStage.Parsing, 2, 5, "Header parsed.");
                context.ReportProgress(GenerationWorkStage.Building, 4, 5, "Geometry built.");
                context.ReportProgress(GenerationWorkStage.Validating, 5, 5, "Topology validated.");
                return Task.FromResult(42);
            },
            progress);

        Assert.Equal(GenerationWorkStatus.Succeeded, result.Status);
        GenerationWorkProgress[] captured = updates.ToArray();
        Assert.Contains(captured, update => update.Stage == GenerationWorkStage.Queued);
        Assert.Contains(captured, update => update.Stage == GenerationWorkStage.Parsing);
        Assert.Contains(captured, update => update.Stage == GenerationWorkStage.Building);
        Assert.Contains(captured, update => update.Stage == GenerationWorkStage.Validating);
        Assert.Contains(captured, update => update.Stage == GenerationWorkStage.Completed);
        Assert.All(captured, update =>
        {
            Assert.Equal(result.GenerationId, update.GenerationId);
            Assert.Equal("sha256:abc", update.SourceIdentity);
            Assert.Equal(TimeSpan.Zero, update.TimestampUtc.Offset);
        });
        GenerationWorkProgress completed = Assert.Single(
            captured,
            update => update.Stage == GenerationWorkStage.Completed);
        Assert.Equal(1.0, completed.Fraction, precision: 12);
    }

    [Fact]
    public async Task StaleProgressIsSuppressedAfterNewGenerationStarts()
    {
        await using var coordinator = new GenerationWorkCoordinator();
        var updates = new ConcurrentQueue<GenerationWorkProgress>();
        var progress = new InlineProgress<GenerationWorkProgress>(updates.Enqueue);
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<GenerationWorkResult<int>> firstTask = coordinator.RunLatestAsync(
            "old",
            async context =>
            {
                firstStarted.TrySetResult();
                await releaseFirst.Task;
                context.ReportProgress(GenerationWorkStage.Building, 1, 1, "This is stale.");
                return 1;
            },
            progress);
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        GenerationWorkResult<int> second = await coordinator.RunLatestAsync(
            "new",
            _ => Task.FromResult(2),
            progress);
        releaseFirst.TrySetResult();
        GenerationWorkResult<int> first = await firstTask;

        Assert.Equal(GenerationWorkStatus.Superseded, first.Status);
        Assert.Equal(GenerationWorkStatus.Succeeded, second.Status);
        Assert.DoesNotContain(
            updates,
            update => update.GenerationId == first.GenerationId &&
                      update.Stage == GenerationWorkStage.Building);
    }

    [Fact]
    public async Task FailureResultAndLogRetainOriginalExceptionChain()
    {
        var log = new RecordingLogSink();
        await using var coordinator = new GenerationWorkCoordinator(log);
        var root = new FormatException("root format failure");
        var failure = new InvalidOperationException("outer build failure", root);

        GenerationWorkResult<int> result = await coordinator.RunLatestAsync<int>(
            "failing-source",
            _ => Task.FromException<int>(failure));

        Assert.Equal(GenerationWorkStatus.Failed, result.Status);
        Assert.Same(failure, result.Exception);
        Assert.Same(root, result.Exception?.InnerException);
        InvalidOperationException rethrown = Assert.Throws<InvalidOperationException>(result.RethrowFailure);
        Assert.Same(failure, rethrown);
        ExecutionLogEntry entry = Assert.Single(
            log.Entries,
            candidate => candidate.EventCode == ExecutionEventCodes.GenerationFailed);
        Assert.Same(failure, entry.Exception);
        Assert.Equal(result.GenerationId, entry.GenerationId);
        Assert.False(coordinator.TryPublish(result, _ => throw new InvalidOperationException()));
    }

    [Fact]
    public async Task ExternalCancellationIsExplicitInResult()
    {
        await using var coordinator = new GenerationWorkCoordinator();
        using var cancellation = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<GenerationWorkResult<int>> task = coordinator.RunLatestAsync(
            "cancel-me",
            async context =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, context.CancellationToken);
                return 1;
            },
            cancellationToken: cancellation.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        cancellation.Cancel();
        GenerationWorkResult<int> result = await task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(GenerationWorkStatus.Cancelled, result.Status);
        Assert.True(result.IsCurrentAtCompletion);
        Assert.True(result.WasCancellationObserved);
        Assert.False(result.HasValue);
        Assert.False(result.CanPublish);
    }

    [Fact]
    public async Task AsyncDisposalCancelsAndWaitsForActiveCleanup()
    {
        var log = new RecordingLogSink();
        var coordinator = new GenerationWorkCoordinator(log);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<GenerationWorkResult<int>> task = coordinator.RunLatestAsync(
            "dispose-me",
            async context =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, context.CancellationToken);
                return 1;
            });
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        await coordinator.DisposeAsync();
        GenerationWorkResult<int> result = await task;

        Assert.Equal(GenerationWorkStatus.CoordinatorDisposed, result.Status);
        Assert.True(result.WasCancellationObserved);
        Assert.Contains(log.Entries, entry => entry.EventCode == ExecutionEventCodes.CoordinatorDisposed);
        Assert.Throws<ObjectDisposedException>(() =>
        {
            _ = coordinator.RunLatestAsync(
                "after-dispose",
                _ => Task.FromResult(2));
        });
    }

    [Fact]
    public async Task ProgressSinkFailureIsLoggedWithoutReplacingWorkResult()
    {
        var log = new RecordingLogSink();
        await using var coordinator = new GenerationWorkCoordinator(log);
        var progress = new InlineProgress<GenerationWorkProgress>(_ =>
            throw new InvalidOperationException("progress UI failed"));

        GenerationWorkResult<int> result = await coordinator.RunLatestAsync(
            "progress-failure",
            context =>
            {
                context.ReportProgress(GenerationWorkStage.Parsing, 1, 1, "Parsed.");
                return Task.FromResult(9);
            },
            progress);

        Assert.Equal(GenerationWorkStatus.Succeeded, result.Status);
        Assert.Equal(9, result.Value);
        Assert.Contains(log.Entries, entry =>
            entry.EventCode == ExecutionEventCodes.ProgressSinkFailed &&
            entry.Exception is InvalidOperationException);
    }

    private sealed class InlineProgress<T>(Action<T> callback) : IProgress<T>
    {
        public void Report(T value) => callback(value);
    }

    private sealed class RecordingLogSink : IExecutionLogSink
    {
        private readonly ConcurrentQueue<ExecutionLogEntry> entries = new();

        public IReadOnlyCollection<ExecutionLogEntry> Entries => entries.ToArray();

        public void Write(ExecutionLogEntry entry) => entries.Enqueue(entry);
    }
}
