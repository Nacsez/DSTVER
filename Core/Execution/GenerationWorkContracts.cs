using System.Runtime.ExceptionServices;

namespace DSTVER.Core.Execution;

public readonly record struct GenerationId(long Value) : IComparable<GenerationId>
{
    public bool IsValid => Value > 0;

    public int CompareTo(GenerationId other) => Value.CompareTo(other.Value);

    public override string ToString() => $"G{Value}";
}

public enum GenerationWorkStatus
{
    Succeeded,
    Superseded,
    Cancelled,
    Failed,
    CoordinatorDisposed
}

public enum GenerationWorkStage
{
    Queued,
    Parsing,
    Building,
    Validating,
    Exporting,
    Publishing,
    Completed
}

public sealed record GenerationWorkProgress
{
    public GenerationWorkProgress(
        GenerationId generationId,
        string sourceIdentity,
        GenerationWorkStage stage,
        long completedUnits,
        long totalUnits,
        string message,
        DateTimeOffset timestampUtc)
    {
        if (!generationId.IsValid)
        {
            throw new ArgumentOutOfRangeException(nameof(generationId));
        }

        if (string.IsNullOrWhiteSpace(sourceIdentity))
        {
            throw new ArgumentException("A source identity is required.", nameof(sourceIdentity));
        }

        if (!Enum.IsDefined(stage))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unknown work stage.");
        }

        if (completedUnits < 0 || totalUnits < 0 || completedUnits > totalUnits)
        {
            throw new ArgumentOutOfRangeException(nameof(completedUnits));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A progress message is required.", nameof(message));
        }

        GenerationId = generationId;
        SourceIdentity = sourceIdentity.Trim();
        Stage = stage;
        CompletedUnits = completedUnits;
        TotalUnits = totalUnits;
        Message = message.Trim();
        TimestampUtc = timestampUtc.ToUniversalTime();
    }

    public GenerationId GenerationId { get; }

    public string SourceIdentity { get; }

    public GenerationWorkStage Stage { get; }

    public long CompletedUnits { get; }

    public long TotalUnits { get; }

    public string Message { get; }

    public DateTimeOffset TimestampUtc { get; }

    public double Fraction => TotalUnits == 0 ? 0.0 : (double)CompletedUnits / TotalUnits;
}

public sealed class GenerationWorkContext
{
    private readonly Action<GenerationWorkStage, long, long, string> reportProgress;

    internal GenerationWorkContext(
        GenerationId generationId,
        string sourceIdentity,
        CancellationToken cancellationToken,
        Action<GenerationWorkStage, long, long, string> reportProgress)
    {
        GenerationId = generationId;
        SourceIdentity = sourceIdentity;
        CancellationToken = cancellationToken;
        this.reportProgress = reportProgress;
    }

    public GenerationId GenerationId { get; }

    public string SourceIdentity { get; }

    public CancellationToken CancellationToken { get; }

    public void ReportProgress(
        GenerationWorkStage stage,
        long completedUnits,
        long totalUnits,
        string message)
    {
        reportProgress(stage, completedUnits, totalUnits, message);
    }
}

/// <summary>
/// Immutable completion evidence for one generation. Failures retain the original exception;
/// <see cref="RethrowFailure"/> uses ExceptionDispatchInfo to preserve its root stack.
/// </summary>
public sealed class GenerationWorkResult<T>
{
    internal GenerationWorkResult(
        GenerationId generationId,
        string sourceIdentity,
        GenerationWorkStatus status,
        bool isCurrentAtCompletion,
        bool hasValue,
        T? value,
        Exception? exception,
        DateTimeOffset startedAtUtc,
        DateTimeOffset completedAtUtc)
    {
        GenerationId = generationId;
        SourceIdentity = sourceIdentity;
        Status = status;
        IsCurrentAtCompletion = isCurrentAtCompletion;
        HasValue = hasValue;
        Value = value;
        Exception = exception;
        StartedAtUtc = startedAtUtc.ToUniversalTime();
        CompletedAtUtc = completedAtUtc.ToUniversalTime();
    }

    public GenerationId GenerationId { get; }

    public string SourceIdentity { get; }

    public GenerationWorkStatus Status { get; }

    public bool IsCurrentAtCompletion { get; }

    public bool HasValue { get; }

    public T? Value { get; }

    public Exception? Exception { get; }

    public DateTimeOffset StartedAtUtc { get; }

    public DateTimeOffset CompletedAtUtc { get; }

    public TimeSpan Duration => CompletedAtUtc - StartedAtUtc;

    public bool CanPublish =>
        Status == GenerationWorkStatus.Succeeded && IsCurrentAtCompletion && HasValue;

    public bool WasCancellationObserved => Exception is OperationCanceledException;

    public void RethrowFailure()
    {
        if (Status != GenerationWorkStatus.Failed || Exception is null)
        {
            return;
        }

        ExceptionDispatchInfo.Capture(Exception).Throw();
    }
}

public enum ExecutionLogLevel
{
    Trace,
    Information,
    Warning,
    Error
}

public static class ExecutionEventCodes
{
    public const string GenerationStarted = "EXEC-GENERATION-STARTED";
    public const string PriorGenerationCancelled = "EXEC-PRIOR-CANCELLED";
    public const string GenerationSucceeded = "EXEC-GENERATION-SUCCEEDED";
    public const string GenerationSuperseded = "EXEC-GENERATION-SUPERSEDED";
    public const string GenerationCancelled = "EXEC-GENERATION-CANCELLED";
    public const string GenerationFailed = "EXEC-GENERATION-FAILED";
    public const string PublicationSucceeded = "EXEC-PUBLICATION-SUCCEEDED";
    public const string PublicationRejected = "EXEC-PUBLICATION-REJECTED";
    public const string PublicationFailed = "EXEC-PUBLICATION-FAILED";
    public const string CancellationRequested = "EXEC-CANCELLATION-REQUESTED";
    public const string ProgressSinkFailed = "EXEC-PROGRESS-SINK-FAILED";
    public const string CancellationCallbackFailed = "EXEC-CANCELLATION-CALLBACK-FAILED";
    public const string CoordinatorDisposed = "EXEC-COORDINATOR-DISPOSED";
}

public sealed record ExecutionLogEntry(
    DateTimeOffset TimestampUtc,
    ExecutionLogLevel Level,
    string EventCode,
    string Message,
    GenerationId? GenerationId = null,
    string? SourceIdentity = null,
    Exception? Exception = null);

public interface IExecutionLogSink
{
    void Write(ExecutionLogEntry entry);
}
