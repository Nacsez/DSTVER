using System.Collections.Immutable;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Export;

public enum ExportOutcome
{
    Succeeded,
    Blocked,
    Failed,
    Cancelled
}

public enum ExportStage
{
    Eligibility,
    Serialization,
    AtomicCommit,
    IndependentValidation
}

public enum ExportStageStatus
{
    Succeeded,
    Blocked,
    Failed,
    Cancelled
}

/// <summary>Immutable timing and result evidence for one export pipeline stage.</summary>
public sealed record ExportStageResult
{
    public ExportStageResult(
        ExportStage stage,
        ExportStageStatus status,
        DateTimeOffset startedAtUtc,
        DateTimeOffset completedAtUtc,
        string message,
        string? code = null)
    {
        if (!Enum.IsDefined(stage))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unknown export stage.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown export stage status.");
        }

        DateTimeOffset started = startedAtUtc.ToUniversalTime();
        DateTimeOffset completed = completedAtUtc.ToUniversalTime();
        if (completed < started)
        {
            throw new ArgumentException("Export stage completion cannot precede its start.", nameof(completedAtUtc));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("An export stage message is required.", nameof(message));
        }

        if (status != ExportStageStatus.Succeeded && string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException(
                "A blocked, failed, or cancelled export stage requires a stable code.",
                nameof(code));
        }

        Stage = stage;
        Status = status;
        StartedAtUtc = started;
        CompletedAtUtc = completed;
        Message = message.Trim();
        Code = string.IsNullOrWhiteSpace(code) ? null : code.Trim();
    }

    public ExportStage Stage { get; }

    public ExportStageStatus Status { get; }

    public DateTimeOffset StartedAtUtc { get; }

    public DateTimeOffset CompletedAtUtc { get; }

    public TimeSpan Duration => CompletedAtUtc - StartedAtUtc;

    public string Message { get; }

    public string? Code { get; }
}

/// <summary>
/// Immutable machine-readable report for a completed, blocked, failed, or cancelled export.
/// Successful output is bound to its byte count and SHA-256 digest.
/// </summary>
public sealed class ExportReport
{
    public ExportReport(
        ExportOutcome outcome,
        ExportRequest request,
        ExportSnapshot snapshot,
        ExportEligibility eligibility,
        IEnumerable<ExportStageResult> stages,
        DateTimeOffset startedAtUtc,
        DateTimeOffset completedAtUtc,
        long? outputByteCount = null,
        string? outputSha256 = null)
    {
        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown export outcome.");
        }

        Request = request ?? throw new ArgumentNullException(nameof(request));
        Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        Eligibility = eligibility ?? throw new ArgumentNullException(nameof(eligibility));
        ArgumentNullException.ThrowIfNull(stages);

        ImmutableArray<ExportStageResult> copiedStages = stages.ToImmutableArray();
        if (copiedStages.Any(stage => stage is null))
        {
            throw new ArgumentException("Export stages cannot contain null values.", nameof(stages));
        }

        DateTimeOffset started = startedAtUtc.ToUniversalTime();
        DateTimeOffset completed = completedAtUtc.ToUniversalTime();
        if (completed < started)
        {
            throw new ArgumentException("Export completion cannot precede its start.", nameof(completedAtUtc));
        }

        switch (outcome)
        {
            case ExportOutcome.Succeeded:
                if (!eligibility.IsEligible)
                {
                    throw new ArgumentException("A successful export requires eligible preflight evidence.", nameof(eligibility));
                }

                if (outputByteCount is null or < 0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(outputByteCount),
                        outputByteCount,
                        "A successful export requires a non-negative output byte count.");
                }

                outputSha256 = ExportIdentityValidation.RequireSha256(outputSha256, nameof(outputSha256));
                break;
            case ExportOutcome.Blocked:
                if (eligibility.IsEligible)
                {
                    throw new ArgumentException("A blocked export requires blocked preflight evidence.", nameof(eligibility));
                }

                EnsureNoOutputIdentity(outputByteCount, outputSha256);
                break;
            case ExportOutcome.Failed:
            case ExportOutcome.Cancelled:
                EnsureNoOutputIdentity(outputByteCount, outputSha256);
                break;
        }

        Outcome = outcome;
        Stages = copiedStages;
        StartedAtUtc = started;
        CompletedAtUtc = completed;
        OutputByteCount = outputByteCount;
        OutputSha256 = outputSha256;
    }

    public ExportOutcome Outcome { get; }

    public ExportRequest Request { get; }

    public ExportSnapshot Snapshot { get; }

    public ExportEligibility Eligibility { get; }

    public ImmutableArray<ExportStageResult> Stages { get; }

    public DateTimeOffset StartedAtUtc { get; }

    public DateTimeOffset CompletedAtUtc { get; }

    public TimeSpan Duration => CompletedAtUtc - StartedAtUtc;

    public long? OutputByteCount { get; }

    public string? OutputSha256 { get; }

    public bool IsCertifiedOutput =>
        Outcome == ExportOutcome.Succeeded && Request.Mode == ExportMode.CertifiedProduction;

    private static void EnsureNoOutputIdentity(long? outputByteCount, string? outputSha256)
    {
        if (outputByteCount is not null || outputSha256 is not null)
        {
            throw new ArgumentException("Only a successful atomic export can carry output identity.");
        }
    }
}
