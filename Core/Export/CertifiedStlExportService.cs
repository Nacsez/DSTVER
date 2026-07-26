using DSTVER.Core.Domain;

namespace DSTVER.Core.Export;

/// <summary>
/// Public fail-closed certified STL pipeline: preflight, deterministic serialization,
/// independent read-back against source topology, then atomic destination replacement.
/// </summary>
public sealed class CertifiedStlExportService
{
    public async Task<CertifiedStlExportReport> ExportAsync(
        ExportRequest request,
        ExportSnapshot snapshot,
        ExportEvaluationContext context,
        IProgress<CertifiedStlExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(context);

        DateTimeOffset exportStarted = DateTimeOffset.UtcNow;
        long triangleCount = snapshot.Topology.Facets.Count;
        var stages = new List<ExportStageResult>();

        progress?.Report(new CertifiedStlExportProgress(
            CertifiedStlProgressStage.Preflight,
            0,
            triangleCount,
            "Evaluating certified STL eligibility; millimetres assumed."));

        DateTimeOffset eligibilityStarted = DateTimeOffset.UtcNow;
        ExportEligibility evaluated = ExportEligibilityEvaluator.Evaluate(request, snapshot, context);
        var blockingReasons = evaluated.BlockingReasons.ToList();
        if (request.Mode != ExportMode.CertifiedProduction)
        {
            blockingReasons.Add(new ExportBlockReason(
                CertifiedStlExportCodes.CertifiedModeRequired,
                "CertifiedStlExportService requires CertifiedProduction mode."));
        }

        if (request.Format is not (ExportFormat.StlAscii or ExportFormat.StlBinary))
        {
            blockingReasons.Add(new ExportBlockReason(
                CertifiedStlExportCodes.StlFormatRequired,
                "CertifiedStlExportService accepts only deterministic ASCII or binary STL."));
        }

        ExportEligibility eligibility = blockingReasons.Count == 0
            ? ExportEligibility.Eligible()
            : ExportEligibility.Blocked(blockingReasons);
        DateTimeOffset eligibilityCompleted = DateTimeOffset.UtcNow;
        if (!eligibility.IsEligible)
        {
            stages.Add(new ExportStageResult(
                ExportStage.Eligibility,
                ExportStageStatus.Blocked,
                eligibilityStarted,
                eligibilityCompleted,
                $"Certified STL preflight blocked with {blockingReasons.Count} reason(s); no file was written; millimetres assumed.",
                blockingReasons[0].Code));
            var blockedPipeline = new ExportReport(
                ExportOutcome.Blocked,
                request,
                snapshot,
                eligibility,
                stages,
                exportStarted,
                DateTimeOffset.UtcNow);
            return new CertifiedStlExportReport(blockedPipeline, readBackValidation: null);
        }

        stages.Add(new ExportStageResult(
            ExportStage.Eligibility,
            ExportStageStatus.Succeeded,
            eligibilityStarted,
            eligibilityCompleted,
            "Certified STL preflight passed; millimetres assumed."));

        ExportStage activeStage = ExportStage.Serialization;
        DateTimeOffset activeStageStarted = DateTimeOffset.UtcNow;
        StlReadBackValidationReport? readBackValidation = null;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            AtomicDestinationResult destination = await AtomicExportDestination.WriteValidatedAsync(
                    request.DestinationPath,
                    async (stream, token) =>
                    {
                        activeStage = ExportStage.Serialization;
                        activeStageStarted = DateTimeOffset.UtcNow;
                        try
                        {
                            await DeterministicStlSerializer.WriteAsync(
                                    stream,
                                    request.Format,
                                    snapshot.Topology,
                                    progress,
                                    token)
                                .ConfigureAwait(false);
                            stages.Add(new ExportStageResult(
                                ExportStage.Serialization,
                                ExportStageStatus.Succeeded,
                                activeStageStarted,
                                DateTimeOffset.UtcNow,
                                $"Serialized {triangleCount} deterministic STL facets; millimetres assumed."));
                            activeStage = ExportStage.AtomicCommit;
                            activeStageStarted = DateTimeOffset.UtcNow;
                        }
                        catch (OperationCanceledException)
                        {
                            AddTerminalStageIfMissing(
                                stages,
                                ExportStage.Serialization,
                                ExportStageStatus.Cancelled,
                                activeStageStarted,
                                CertifiedStlExportCodes.Cancelled,
                                "STL serialization was cancelled; prior destination preserved; millimetres assumed.");
                            throw;
                        }
                        catch (Exception exception)
                        {
                            AddTerminalStageIfMissing(
                                stages,
                                ExportStage.Serialization,
                                ExportStageStatus.Failed,
                                activeStageStarted,
                                CertifiedStlExportCodes.SerializationFailed,
                                $"STL serialization failed: {exception.Message}");
                            throw;
                        }
                    },
                    async (temporaryPath, token) =>
                    {
                        activeStage = ExportStage.IndependentValidation;
                        activeStageStarted = DateTimeOffset.UtcNow;
                        try
                        {
                            readBackValidation = await StlReadBackValidator.ValidateAsync(
                                    temporaryPath,
                                    request.Format,
                                    snapshot.Topology,
                                    request.Tolerances,
                                    progress,
                                    token)
                                .ConfigureAwait(false);
                            if (!readBackValidation.IsValid)
                            {
                                string issueSummary = string.Join(
                                    "; ",
                                    readBackValidation.Issues.Select(issue => $"{issue.Code}: {issue.Message}"));
                                AddTerminalStageIfMissing(
                                    stages,
                                    ExportStage.IndependentValidation,
                                    ExportStageStatus.Failed,
                                    activeStageStarted,
                                    CertifiedStlExportCodes.ReadBackFailed,
                                    $"Independent STL read-back failed: {issueSummary}");
                                throw new StlReadBackValidationException(issueSummary);
                            }

                            stages.Add(new ExportStageResult(
                                ExportStage.IndependentValidation,
                                ExportStageStatus.Succeeded,
                                activeStageStarted,
                                DateTimeOffset.UtcNow,
                                "Independent in-project STL triangle, bounds, dimensions, and volume checks passed; " +
                                "millimetres assumed. Release certification remains blocked: third-party reader and per-feature " +
                                "dimension validation are pending."));
                            activeStage = ExportStage.AtomicCommit;
                            activeStageStarted = DateTimeOffset.UtcNow;
                        }
                        catch (OperationCanceledException)
                        {
                            AddTerminalStageIfMissing(
                                stages,
                                ExportStage.IndependentValidation,
                                ExportStageStatus.Cancelled,
                                activeStageStarted,
                                CertifiedStlExportCodes.Cancelled,
                                "Independent STL read-back was cancelled; prior destination preserved.");
                            throw;
                        }
                        catch (StlReadBackValidationException)
                        {
                            throw;
                        }
                        catch (Exception exception)
                        {
                            AddTerminalStageIfMissing(
                                stages,
                                ExportStage.IndependentValidation,
                                ExportStageStatus.Failed,
                                activeStageStarted,
                                CertifiedStlExportCodes.ReadBackFailed,
                                $"Independent STL read-back failed: {exception.Message}");
                            throw;
                        }
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            DateTimeOffset commitCompleted = DateTimeOffset.UtcNow;
            stages.Add(new ExportStageResult(
                ExportStage.AtomicCommit,
                ExportStageStatus.Succeeded,
                activeStageStarted,
                commitCompleted,
                $"Atomically committed {destination.ByteCount} STL bytes; millimetres assumed."));
            progress?.Report(new CertifiedStlExportProgress(
                CertifiedStlProgressStage.AtomicCommit,
                triangleCount,
                triangleCount,
                "Certified STL committed atomically; millimetres assumed."));

            var successfulPipeline = new ExportReport(
                ExportOutcome.Succeeded,
                request,
                snapshot,
                eligibility,
                stages,
                exportStarted,
                commitCompleted,
                destination.ByteCount,
                destination.Sha256);
            progress?.Report(new CertifiedStlExportProgress(
                CertifiedStlProgressStage.Completed,
                triangleCount,
                triangleCount,
                "Internally validated STL export completed; millimetres assumed; release certification gates remain pending."));
            return new CertifiedStlExportReport(successfulPipeline, readBackValidation);
        }
        catch (OperationCanceledException)
        {
            AddTerminalStageIfMissing(
                stages,
                activeStage,
                ExportStageStatus.Cancelled,
                activeStageStarted,
                CertifiedStlExportCodes.Cancelled,
                "Certified STL export was cancelled; prior destination preserved; millimetres assumed.");
            var cancelledPipeline = new ExportReport(
                ExportOutcome.Cancelled,
                request,
                snapshot,
                eligibility,
                stages,
                exportStarted,
                DateTimeOffset.UtcNow);
            return new CertifiedStlExportReport(cancelledPipeline, readBackValidation);
        }
        catch (Exception exception)
        {
            string code = activeStage switch
            {
                ExportStage.Serialization => CertifiedStlExportCodes.SerializationFailed,
                ExportStage.IndependentValidation => CertifiedStlExportCodes.ReadBackFailed,
                _ => CertifiedStlExportCodes.AtomicCommitFailed
            };
            AddTerminalStageIfMissing(
                stages,
                activeStage,
                ExportStageStatus.Failed,
                activeStageStarted,
                code,
                $"Certified STL export failed before atomic commit: {exception.Message}");
            var failedPipeline = new ExportReport(
                ExportOutcome.Failed,
                request,
                snapshot,
                eligibility,
                stages,
                exportStarted,
                DateTimeOffset.UtcNow);
            return new CertifiedStlExportReport(failedPipeline, readBackValidation);
        }
    }

    private static void AddTerminalStageIfMissing(
        ICollection<ExportStageResult> stages,
        ExportStage stage,
        ExportStageStatus status,
        DateTimeOffset started,
        string code,
        string message)
    {
        if (stages.LastOrDefault() is ExportStageResult last &&
            last.Stage == stage &&
            last.Status is ExportStageStatus.Failed or ExportStageStatus.Cancelled)
        {
            return;
        }

        stages.Add(new ExportStageResult(
            stage,
            status,
            started,
            DateTimeOffset.UtcNow,
            message,
            code));
    }

    private sealed class StlReadBackValidationException : Exception
    {
        public StlReadBackValidationException(string message)
            : base(message)
        {
        }
    }
}
