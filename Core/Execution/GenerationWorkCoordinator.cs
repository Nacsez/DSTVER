namespace DSTVER.Core.Execution;

/// <summary>
/// Thread-pool coordinator for cancellable parse/build/validate/export-style work.
/// This is an integration foundation; it does not by itself move existing UI workflows.
/// </summary>
public sealed class GenerationWorkCoordinator : IDisposable, IAsyncDisposable
{
    private readonly object gate = new();
    private readonly IExecutionLogSink? logSink;
    private readonly TimeProvider timeProvider;
    private ActiveGeneration? activeGeneration;
    private long currentGenerationValue;
    private string? currentSourceIdentity;
    private long nextGenerationValue;
    private long publishedGenerationValue;
    private bool disposed;

    public GenerationWorkCoordinator(
        IExecutionLogSink? logSink = null,
        TimeProvider? timeProvider = null)
    {
        this.logSink = logSink;
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public GenerationId? CurrentGenerationId
    {
        get
        {
            lock (gate)
            {
                return currentGenerationValue > 0 ? new GenerationId(currentGenerationValue) : null;
            }
        }
    }

    public Task<GenerationWorkResult<T>> RunLatestAsync<T>(
        string sourceIdentity,
        Func<GenerationWorkContext, Task<T>> work,
        IProgress<GenerationWorkProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceIdentity))
        {
            throw new ArgumentException("A source identity is required.", nameof(sourceIdentity));
        }

        ArgumentNullException.ThrowIfNull(work);
        string normalizedSourceIdentity = sourceIdentity.Trim();
        ActiveGeneration? previous;
        ActiveGeneration current;

        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            previous = activeGeneration;
            var generationId = new GenerationId(checked(++nextGenerationValue));
            current = new ActiveGeneration(
                generationId,
                normalizedSourceIdentity,
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken));
            activeGeneration = current;
            currentGenerationValue = generationId.Value;
            currentSourceIdentity = normalizedSourceIdentity;
            publishedGenerationValue = 0;
        }

        if (previous is not null)
        {
            // Cancellation is deliberately requested before calling user-provided logging or
            // progress sinks, which may be slow or synchronously marshal to another thread.
            CancelActive(previous);
            WriteLog(
                ExecutionLogLevel.Information,
                ExecutionEventCodes.PriorGenerationCancelled,
                $"Cancelling prior {previous.GenerationId} because {current.GenerationId} superseded it.",
                previous.GenerationId,
                previous.SourceIdentity);
        }

        WriteLog(
            ExecutionLogLevel.Information,
            ExecutionEventCodes.GenerationStarted,
            $"Started {current.GenerationId} for source '{normalizedSourceIdentity}'.",
            current.GenerationId,
            normalizedSourceIdentity);
        ReportProgress(
            current,
            progress,
            GenerationWorkStage.Queued,
            0,
            0,
            "Work generation queued.");

        return ExecuteAsync(current, work, progress);
    }

    /// <summary>
    /// Atomically publishes the current successful generation at most once. The callback
    /// executes under the coordinator gate so another thread cannot supersede it mid-publish.
    /// </summary>
    public bool TryPublish<T>(GenerationWorkResult<T> result, Action<T> publisher)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(publisher);

        bool accepted = false;
        Exception? publicationException = null;
        lock (gate)
        {
            bool isCurrent = !disposed &&
                             result.CanPublish &&
                             result.GenerationId.Value == currentGenerationValue &&
                             string.Equals(result.SourceIdentity, currentSourceIdentity, StringComparison.Ordinal) &&
                             publishedGenerationValue != result.GenerationId.Value;
            if (isCurrent)
            {
                publishedGenerationValue = result.GenerationId.Value;
                try
                {
                    publisher(result.Value!);
                    accepted = true;
                }
                catch (Exception exception)
                {
                    if (currentGenerationValue == result.GenerationId.Value)
                    {
                        publishedGenerationValue = 0;
                    }

                    publicationException = exception;
                }
            }
        }

        if (publicationException is not null)
        {
            WriteLog(
                ExecutionLogLevel.Error,
                ExecutionEventCodes.PublicationFailed,
                $"Publication for {result.GenerationId} failed: {publicationException.Message}",
                result.GenerationId,
                result.SourceIdentity,
                publicationException);
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(publicationException).Throw();
        }

        WriteLog(
            accepted ? ExecutionLogLevel.Information : ExecutionLogLevel.Warning,
            accepted ? ExecutionEventCodes.PublicationSucceeded : ExecutionEventCodes.PublicationRejected,
            accepted
                ? $"Published {result.GenerationId} for source '{result.SourceIdentity}'."
                : $"Rejected publication for stale, unsuccessful, or already-published {result.GenerationId}.",
            result.GenerationId,
            result.SourceIdentity);
        return accepted;
    }

    public bool IsCurrent(GenerationId generationId, string sourceIdentity)
    {
        if (string.IsNullOrWhiteSpace(sourceIdentity))
        {
            return false;
        }

        lock (gate)
        {
            return !disposed &&
                   generationId.Value == currentGenerationValue &&
                   string.Equals(sourceIdentity, currentSourceIdentity, StringComparison.Ordinal);
        }
    }

    public bool CancelCurrent()
    {
        ActiveGeneration? current;
        lock (gate)
        {
            if (disposed || activeGeneration is null)
            {
                return false;
            }

            current = activeGeneration;
        }

        WriteLog(
            ExecutionLogLevel.Information,
            ExecutionEventCodes.CancellationRequested,
            $"Cancellation requested for {current.GenerationId}.",
            current.GenerationId,
            current.SourceIdentity);
        CancelActive(current);
        return true;
    }

    public void Dispose()
    {
        ActiveGeneration? active = BeginDispose(out bool firstDispose);
        if (active is not null)
        {
            CancelActive(active);
        }

        LogDisposalIfFirst(firstDispose, active);
    }

    public async ValueTask DisposeAsync()
    {
        ActiveGeneration? active = BeginDispose(out bool firstDispose);
        if (active is null)
        {
            LogDisposalIfFirst(firstDispose, active);
            return;
        }

        CancelActive(active);
        LogDisposalIfFirst(firstDispose, active);
        await active.Completion.ConfigureAwait(false);
    }

    private async Task<GenerationWorkResult<T>> ExecuteAsync<T>(
        ActiveGeneration generation,
        Func<GenerationWorkContext, Task<T>> work,
        IProgress<GenerationWorkProgress>? progress)
    {
        DateTimeOffset started = GetUtcNow();
        var context = new GenerationWorkContext(
            generation.GenerationId,
            generation.SourceIdentity,
            generation.Token,
            (stage, completed, total, message) =>
                ReportProgress(generation, progress, stage, completed, total, message));

        try
        {
            T value = await Task.Run(
                    async () =>
                    {
                        generation.Token.ThrowIfCancellationRequested();
                        return await work(context).ConfigureAwait(false);
                    },
                    CancellationToken.None)
                .ConfigureAwait(false);

            (GenerationWorkStatus status, bool isCurrent) = DetermineSuccessfulStatus(generation);
            DateTimeOffset completed = GetUtcNow();
            if (status == GenerationWorkStatus.Succeeded)
            {
                ReportProgress(
                    generation,
                    progress,
                    GenerationWorkStage.Completed,
                    1,
                    1,
                    "Current work generation completed successfully.");
                WriteLog(
                    ExecutionLogLevel.Information,
                    ExecutionEventCodes.GenerationSucceeded,
                    $"{generation.GenerationId} completed successfully in {(completed - started).TotalMilliseconds:F1} ms.",
                    generation.GenerationId,
                    generation.SourceIdentity);
            }
            else
            {
                WriteLog(
                    ExecutionLogLevel.Warning,
                    ExecutionEventCodes.GenerationSuperseded,
                    $"{generation.GenerationId} completed after it became stale; publication is prohibited.",
                    generation.GenerationId,
                    generation.SourceIdentity);
            }

            return new GenerationWorkResult<T>(
                generation.GenerationId,
                generation.SourceIdentity,
                status,
                isCurrent,
                hasValue: true,
                value,
                exception: null,
                started,
                completed);
        }
        catch (OperationCanceledException exception)
        {
            (GenerationWorkStatus status, bool isCurrent) = DetermineCancellationStatus(generation);
            DateTimeOffset completed = GetUtcNow();
            WriteLog(
                ExecutionLogLevel.Information,
                status == GenerationWorkStatus.Superseded
                    ? ExecutionEventCodes.GenerationSuperseded
                    : ExecutionEventCodes.GenerationCancelled,
                $"{generation.GenerationId} ended with {status}: {exception.Message}",
                generation.GenerationId,
                generation.SourceIdentity,
                exception);
            return new GenerationWorkResult<T>(
                generation.GenerationId,
                generation.SourceIdentity,
                status,
                isCurrent,
                hasValue: false,
                value: default,
                exception,
                started,
                completed);
        }
        catch (Exception exception)
        {
            bool isCurrent = IsCurrentGeneration(generation);
            DateTimeOffset completed = GetUtcNow();
            WriteLog(
                ExecutionLogLevel.Error,
                ExecutionEventCodes.GenerationFailed,
                $"{generation.GenerationId} failed: {exception.Message}",
                generation.GenerationId,
                generation.SourceIdentity,
                exception);
            return new GenerationWorkResult<T>(
                generation.GenerationId,
                generation.SourceIdentity,
                GenerationWorkStatus.Failed,
                isCurrent,
                hasValue: false,
                value: default,
                exception,
                started,
                completed);
        }
        finally
        {
            lock (gate)
            {
                if (ReferenceEquals(activeGeneration, generation))
                {
                    activeGeneration = null;
                }
            }

            generation.Complete();
        }
    }

    private void ReportProgress(
        ActiveGeneration generation,
        IProgress<GenerationWorkProgress>? progress,
        GenerationWorkStage stage,
        long completed,
        long total,
        string message)
    {
        if (progress is null)
        {
            return;
        }

        lock (gate)
        {
            if (disposed || generation.GenerationId.Value != currentGenerationValue)
            {
                return;
            }
        }

        var update = new GenerationWorkProgress(
            generation.GenerationId,
            generation.SourceIdentity,
            stage,
            completed,
            total,
            message,
            GetUtcNow());
        try
        {
            progress.Report(update);
        }
        catch (Exception exception)
        {
            WriteLog(
                ExecutionLogLevel.Error,
                ExecutionEventCodes.ProgressSinkFailed,
                $"Progress sink failed for {generation.GenerationId}: {exception.Message}",
                generation.GenerationId,
                generation.SourceIdentity,
                exception);
        }
    }

    private (GenerationWorkStatus Status, bool IsCurrent) DetermineSuccessfulStatus(
        ActiveGeneration generation)
    {
        lock (gate)
        {
            if (disposed)
            {
                return (GenerationWorkStatus.CoordinatorDisposed, false);
            }

            bool isCurrent = generation.GenerationId.Value == currentGenerationValue;
            return isCurrent
                ? (GenerationWorkStatus.Succeeded, true)
                : (GenerationWorkStatus.Superseded, false);
        }
    }

    private (GenerationWorkStatus Status, bool IsCurrent) DetermineCancellationStatus(
        ActiveGeneration generation)
    {
        lock (gate)
        {
            if (disposed)
            {
                return (GenerationWorkStatus.CoordinatorDisposed, false);
            }

            bool isCurrent = generation.GenerationId.Value == currentGenerationValue;
            return isCurrent
                ? (GenerationWorkStatus.Cancelled, true)
                : (GenerationWorkStatus.Superseded, false);
        }
    }

    private bool IsCurrentGeneration(ActiveGeneration generation)
    {
        lock (gate)
        {
            return !disposed && generation.GenerationId.Value == currentGenerationValue;
        }
    }

    private ActiveGeneration? BeginDispose(out bool firstDispose)
    {
        ActiveGeneration? active;
        lock (gate)
        {
            firstDispose = !disposed;
            disposed = true;
            publishedGenerationValue = 0;
            active = activeGeneration;
        }

        return active;
    }

    private void LogDisposalIfFirst(bool firstDispose, ActiveGeneration? active)
    {
        if (firstDispose)
        {
            WriteLog(
                ExecutionLogLevel.Information,
                ExecutionEventCodes.CoordinatorDisposed,
                "Generation work coordinator disposed; active work cancellation requested.",
                active?.GenerationId,
                active?.SourceIdentity);
        }
    }

    private void CancelActive(ActiveGeneration generation)
    {
        Exception? exception = generation.Cancel();
        if (exception is null)
        {
            return;
        }

        WriteLog(
            ExecutionLogLevel.Error,
            ExecutionEventCodes.CancellationCallbackFailed,
            $"A cancellation callback failed for {generation.GenerationId}: {exception.Message}",
            generation.GenerationId,
            generation.SourceIdentity,
            exception);
    }

    private DateTimeOffset GetUtcNow() => timeProvider.GetUtcNow();

    private void WriteLog(
        ExecutionLogLevel level,
        string eventCode,
        string message,
        GenerationId? generationId = null,
        string? sourceIdentity = null,
        Exception? exception = null)
    {
        if (logSink is null)
        {
            return;
        }

        try
        {
            logSink.Write(new ExecutionLogEntry(
                GetUtcNow(),
                level,
                eventCode,
                message,
                generationId,
                sourceIdentity,
                exception));
        }
        catch
        {
            // Work results retain the root cause. Logging infrastructure must never replace it.
        }
    }

    private sealed class ActiveGeneration
    {
        private readonly object cancellationGate = new();
        private readonly CancellationTokenSource cancellation;
        private readonly TaskCompletionSource completion = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        private bool completed;

        public ActiveGeneration(
            GenerationId generationId,
            string sourceIdentity,
            CancellationTokenSource cancellation)
        {
            GenerationId = generationId;
            SourceIdentity = sourceIdentity;
            this.cancellation = cancellation;
        }

        public GenerationId GenerationId { get; }

        public string SourceIdentity { get; }

        public CancellationToken Token => cancellation.Token;

        public Task Completion => completion.Task;

        public Exception? Cancel()
        {
            lock (cancellationGate)
            {
                if (completed)
                {
                    return null;
                }

                try
                {
                    cancellation.Cancel();
                    return null;
                }
                catch (Exception exception)
                {
                    return exception;
                }
            }
        }

        public void Complete()
        {
            lock (cancellationGate)
            {
                if (completed)
                {
                    return;
                }

                completed = true;
                cancellation.Dispose();
            }

            completion.TrySetResult();
        }
    }
}
