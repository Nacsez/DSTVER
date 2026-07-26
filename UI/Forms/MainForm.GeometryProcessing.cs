using System.Diagnostics;
using DSTVER.Core.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Execution;
using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Canonical;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;

namespace DSTVER.UI.Forms
{
    public partial class MainForm
    {
        // Increment this whenever the CPU geometry contract changes. The source digest,
        // render tessellation, operation mode, and canonical engine version complete the
        // key so a session cache hit cannot revive stale topology.
        private const string GeometryCacheSchemaVersion = "dstver-display-geometry-v3";

        private void QueueGeometryProcessing(bool forceRebuild = false)
        {
            if (loadedPart is null || currentParseResult is null || mainFormClosing)
            {
                return;
            }

            DstvPartModel part = loadedPart;
            DstvParseResult parseResult = currentParseResult;
            int headerSignature = CalculateHeaderSignature();
            int arcSegments = GeometryTessellationLimits.ClampSegmentsPerCurve(
                appSettings.FeatureArcSegments);
            ICanonicalSolidEngine? canonicalEngine = canonicalEngineRegistry.TryResolve(
                part.Header.StCodeProfile,
                out ICanonicalSolidEngine resolvedEngine)
                ? resolvedEngine
                : null;
            string cacheKey = CreateGeometryCacheKey(
                part,
                arcSegments,
                canonicalEngine?.AlgorithmVersion);
            long requestVersion = checked(++geometryRequestVersion);

            requestedGeometryHeaderSignature = headerSignature;
            geometryBuildInProgress = true;
            geometryDirty = true;
            currentCanonicalResult = null;
            currentGeometryResult = null;
            currentDocumentStatus = null;
            pendingGeometryUpload = null;

            if (!forceRebuild &&
                geometryBuildCache.TryGet(
                    cacheKey,
                    out GeometryPresentationBuild cachedPresentation))
            {
                pendingGeometryPreview = null;
                pendingGeometryUpload = new GeometryFinalUpload(
                    requestVersion,
                    headerSignature,
                    cachedPresentation,
                    FromCache: true,
                    FitCamera: cameraFitPending);
                ShowGeometryProgress(
                    "Loading cached geometry",
                    "Detailed geometry is already processed; preparing the viewport.");
                if (projectTreeView.SelectedNode is TreeNode cachedNode &&
                    cachedNode.Tag is FileNode cachedFile)
                {
                    cachedNode.Text = $"{cachedFile.FileName} [CACHED]";
                }

                WriteGeometryDiagnostic(
                    "[DSTV-GEOMETRY-CACHE-HIT-UI] " +
                    $"Request={requestVersion}; CacheKey={cacheKey}; " +
                    $"Vertices={cachedPresentation.Geometry.SolidMesh.Vertices.Count}; " +
                    $"Triangles={cachedPresentation.Geometry.SolidMesh.Triangles.Count / 3}");
                RefreshCommandStates();
                glControl.Invalidate();
                return;
            }

            Mesh nominalPreview = CreateNominalPreviewMesh(part, arcSegments);
            PreparedRenderMeshBuffers nominalBuffers = RenderMesh.PrepareMeshBuffers(
                nominalPreview,
                contourOverlays: null,
                markingOverlays: null,
                debugProfileCode: part.Header.StCodeProfile,
                deriveFeatureEdges: true);
            pendingGeometryPreview = new GeometryPreviewUpload(
                requestVersion,
                headerSignature,
                nominalPreview,
                nominalBuffers,
                FitCamera: cameraFitPending);

            ShowGeometryProgress(
                forceRebuild
                    ? "Rebuilding geometry"
                    : "Preparing geometry",
                "A lightweight profile preview is available while detailed topology is processed.");
            RefreshCommandStates();
            glControl.Invalidate();

            WriteGeometryDiagnostic(
                "[DSTV-GEOMETRY-QUEUE] " +
                $"Request={requestVersion}; Source={part.SourceSnapshot?.Sha256 ?? part.ContentHash.ToString("X8")}; " +
                $"Profile={part.Header.StCodeProfile}; ArcSegments={arcSegments}; " +
                $"ForceRebuild={forceRebuild}; CacheKey={cacheKey}");

            _ = ProcessGeometryInBackgroundAsync(
                requestVersion,
                headerSignature,
                cacheKey,
                parseResult,
                part,
                canonicalEngine,
                arcSegments,
                forceRebuild,
                fitCamera: cameraFitPending);
        }

        private async Task ProcessGeometryInBackgroundAsync(
            long requestVersion,
            int headerSignature,
            string cacheKey,
            DstvParseResult parseResult,
            DstvPartModel part,
            ICanonicalSolidEngine? canonicalEngine,
            int arcSegments,
            bool forceRebuild,
            bool fitCamera)
        {
            var progress = new Progress<GenerationWorkProgress>(update =>
            {
                if (requestVersion != geometryRequestVersion || mainFormClosing)
                {
                    return;
                }

                UpdateGeometryProgress(update);
            });

            GenerationWorkResult<GeometryWorkPayload> result;
            try
            {
                result = await geometryWorkCoordinator.RunLatestAsync(
                    cacheKey,
                    async context =>
                    {
                        context.CancellationToken.ThrowIfCancellationRequested();
                        if (!forceRebuild &&
                            geometryBuildCache.TryGet(
                                cacheKey,
                                out GeometryPresentationBuild cached))
                        {
                            context.ReportProgress(
                                GenerationWorkStage.Publishing,
                                1,
                                1,
                                "Reusing cached detailed geometry.");
                            WriteGeometryDiagnostic(
                                "[DSTV-GEOMETRY-CACHE-HIT] " +
                                $"Request={requestVersion}; CacheKey={cacheKey}; " +
                                $"Vertices={cached.Geometry.SolidMesh.Vertices.Count}; " +
                                $"Triangles={cached.Geometry.SolidMesh.Triangles.Count / 3}");
                            return new GeometryWorkPayload(cached, FromCache: true);
                        }

                        await geometryBuildSemaphore
                            .WaitAsync(context.CancellationToken)
                            .ConfigureAwait(false);
                        try
                        {
                            // A prior generation may have completed while this one waited
                            // for the single exact-build lane.
                            if (!forceRebuild &&
                                geometryBuildCache.TryGet(
                                    cacheKey,
                                    out cached))
                            {
                                context.ReportProgress(
                                    GenerationWorkStage.Publishing,
                                    1,
                                    1,
                                    "Reusing cached detailed geometry.");
                                WriteGeometryDiagnostic(
                                    "[DSTV-GEOMETRY-CACHE-HIT-AFTER-WAIT] " +
                                    $"Request={requestVersion}; CacheKey={cacheKey}");
                                return new GeometryWorkPayload(cached, FromCache: true);
                            }

                            context.ReportProgress(
                                GenerationWorkStage.Building,
                                0,
                                0,
                                "Building detailed topology in the background.");
                            GeometryPresentationBuild presentation = BuildGeometryPresentation(
                                parseResult,
                                part,
                                canonicalEngine,
                                arcSegments,
                                context.CancellationToken);
                            context.CancellationToken.ThrowIfCancellationRequested();
                            context.ReportProgress(
                                GenerationWorkStage.Validating,
                                3,
                                4,
                                "Finalizing validated display geometry.");

                            long byteWeight = EstimateGeometryByteWeight(presentation);
                            CacheSetResult cacheResult = geometryBuildCache.Set(
                                cacheKey,
                                presentation,
                                byteWeight);
                            WriteGeometryDiagnostic(
                                "[DSTV-GEOMETRY-CACHE-STORE] " +
                                $"Request={requestVersion}; Result={cacheResult}; Bytes={byteWeight}; " +
                                $"Entries={geometryBuildCache.Count}; CacheBytes={geometryBuildCache.CurrentByteWeight}; " +
                                $"CacheKey={cacheKey}");
                            return new GeometryWorkPayload(presentation, FromCache: false);
                        }
                        finally
                        {
                            geometryBuildSemaphore.Release();
                        }
                    },
                    progress);
            }
            catch (ObjectDisposedException) when (mainFormClosing)
            {
                return;
            }

            if (mainFormClosing || requestVersion != geometryRequestVersion)
            {
                return;
            }

            if (!result.CanPublish)
            {
                if (result.Status == GenerationWorkStatus.Failed)
                {
                    HandleGeometryProcessingFailure(requestVersion, result.Exception);
                }

                return;
            }

            bool published = geometryWorkCoordinator.TryPublish(
                result,
                payload =>
                {
                    if (requestVersion != geometryRequestVersion || mainFormClosing)
                    {
                        return;
                    }

                    pendingGeometryUpload = new GeometryFinalUpload(
                        requestVersion,
                        headerSignature,
                        payload.Presentation,
                        payload.FromCache,
                        fitCamera);
                });
            if (!published || requestVersion != geometryRequestVersion || mainFormClosing)
            {
                return;
            }

            geometryProgressStatusLabel.Text = result.Value!.FromCache
                ? "Loading cached geometry"
                : "Uploading geometry";
            statusLabel.Text = result.Value.FromCache
                ? "Detailed geometry cache hit; preparing the viewport."
                : "Detailed geometry finished in the background; preparing the viewport.";
            glControl.Invalidate();
        }

        private GeometryPresentationBuild BuildGeometryPresentation(
            DstvParseResult parseResult,
            DstvPartModel part,
            ICanonicalSolidEngine? canonicalEngine,
            int arcSegments,
            CancellationToken cancellationToken)
        {
            var stopwatch = Stopwatch.StartNew();
            CanonicalSolidBuildResult? canonicalResult = null;
            string? canonicalFallbackNotice = null;

            cancellationToken.ThrowIfCancellationRequested();
            if (canonicalEngine is not null)
            {
                canonicalResult = canonicalEngine.Build(
                    parseResult,
                    new CanonicalBuildOptions(minimumCurveSegments: arcSegments));
                cancellationToken.ThrowIfCancellationRequested();
                if (canonicalResult.IsExactValidated &&
                    canonicalResult.Topology is not null &&
                    canonicalResult.Validation?.IsValid == true)
                {
                    try
                    {
                        CanonicalPresentationSnapshot presentation =
                            CanonicalPresentationAdapter.Create(canonicalResult);
                        var canonicalGeometry = new GeometryBuildResult
                        {
                            SolidMesh = presentation.SurfaceMesh,
                            Fidelity = canonicalResult.Fidelity,
                            Diagnostics = canonicalResult.Diagnostics,
                            OperationAccounting = canonicalResult.OperationAccounting,
                            ContourOverlays = presentation.SemanticEdgeOverlays.ToList()
                        };
                        PreparedRenderMeshBuffers renderBuffers =
                            PrepareDetailedRenderBuffers(
                                canonicalGeometry,
                                part,
                                cancellationToken);
                        stopwatch.Stop();
                        return new GeometryPresentationBuild(
                            canonicalGeometry,
                            renderBuffers,
                            canonicalResult,
                            IsCanonicalPresentation: true,
                            CanonicalFallbackNotice: null,
                            Duration: stopwatch.Elapsed);
                    }
                    catch (Exception exception) when (
                        exception is InvalidDataException or
                            NotSupportedException or
                            ArgumentException)
                    {
                        canonicalFallbackNotice =
                            $"Canonical presentation was unavailable ({exception.Message}); " +
                            "the validated display builder was used.";
                        canonicalResult = null;
                    }
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            GeometryBuildResult geometry = DstvGeometryBuilder.Build(
                part,
                CreateGeometryBuildOptions(arcSegments, cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
            PreparedRenderMeshBuffers preparedBuffers =
                PrepareDetailedRenderBuffers(geometry, part, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            stopwatch.Stop();
            return new GeometryPresentationBuild(
                geometry,
                preparedBuffers,
                canonicalResult,
                IsCanonicalPresentation: false,
                CanonicalFallbackNotice: canonicalFallbackNotice,
                Duration: stopwatch.Elapsed);
        }

        private static PreparedRenderMeshBuffers PrepareDetailedRenderBuffers(
            GeometryBuildResult geometry,
            DstvPartModel part,
            CancellationToken cancellationToken)
        {
            return RenderMesh.PrepareMeshBuffers(
                geometry.SolidMesh,
                geometry.ContourOverlays,
                geometry.MarkingOverlays,
                part.Header.StCodeProfile,
                deriveFeatureEdges: geometry.ProfileBoundarySourceMesh is not null,
                featureEdgeSourceMesh: geometry.ProfileBoundarySourceMesh,
                cancellationToken: cancellationToken);
        }

        private Mesh CreateNominalPreviewMesh(DstvPartModel part, int arcSegments)
        {
            try
            {
                Mesh mesh = UnifiedProfileMeshBuilder.BuildNominal(
                    part.Header,
                    arcSegments);
                WriteGeometryDiagnostic(
                    "[DSTV-GEOMETRY-NOMINAL-PREVIEW] " +
                    $"Profile={part.Header.StCodeProfile}; Vertices={mesh.Vertices.Count}; " +
                    $"Triangles={mesh.Triangles.Count / 3}");
                return mesh;
            }
            catch (Exception exception) when (
                exception is InvalidDataException or
                    ArgumentException or
                    NotSupportedException)
            {
                WriteGeometryDiagnostic(
                    $"[DSTV-GEOMETRY-NOMINAL-PREVIEW-SKIPPED] {exception.Message}");
                return new Mesh();
            }
        }

        private void ApplyPendingGeometryWork()
        {
            if (meshRenderer is null)
            {
                return;
            }

            if (pendingGeometryUpload is GeometryFinalUpload finalUpload &&
                finalUpload.RequestVersion == geometryRequestVersion)
            {
                pendingGeometryUpload = null;
                pendingGeometryPreview = null;
                GeometryPresentationBuild presentation = finalUpload.Presentation;
                GeometryBuildResult geometry = presentation.Geometry;

                var uploadStopwatch = Stopwatch.StartNew();
                meshRenderer.BuildFromPreparedBuffers(presentation.RenderBuffers);
                uploadStopwatch.Stop();
                currentGeometryResult = geometry;
                currentCanonicalResult = presentation.CanonicalResult;

                bool fitFinalCamera = finalUpload.FitCamera && cameraFitPending;
                if (fitFinalCamera)
                {
                    FitCameraToMesh(geometry.SolidMesh);
                }
                else
                {
                    RebindCameraToMeshPreservingView(geometry.SolidMesh);
                }

                lastBuiltHeaderSignature = finalUpload.HeaderSignature;
                requestedGeometryHeaderSignature = finalUpload.HeaderSignature;
                geometryDirty = false;
                geometryBuildInProgress = false;
                cameraFitPending = false;
                preserveCameraOnNextGeometryBuild = false;
                HideGeometryProgress();

                int additionalWarnings = presentation.IsCanonicalPresentation
                    ? presentation.CanonicalResult?.Diagnostics.Count(diagnostic => diagnostic.IsBlocking) ?? 0
                    : Math.Max(
                        0,
                        geometry.BuildWarnings.Count -
                        (loadedPart?.Warnings.Count ?? 0));
                RefreshDocumentStatus();
                string timing = finalUpload.FromCache
                    ? "session cache"
                    : $"{presentation.Duration.TotalMilliseconds:N0} ms background build";
                SetStatus(
                    additionalWarnings > 0
                        ? $"Geometry ready via {timing}; {additionalWarnings} blocking diagnostic(s)."
                        : $"Geometry ready via {timing}.");
                if (!string.IsNullOrWhiteSpace(presentation.CanonicalFallbackNotice))
                {
                    WriteGeometryDiagnostic(
                        $"[DSTV-CANONICAL-PRESENTATION-FALLBACK] {presentation.CanonicalFallbackNotice}");
                }

                WriteGeometryDiagnostic(
                    "[DSTV-GEOMETRY-PUBLISHED] " +
                    $"Request={finalUpload.RequestVersion}; FromCache={finalUpload.FromCache}; " +
                    $"DurationMs={presentation.Duration.TotalMilliseconds:F1}; " +
                    $"GlUploadMs={uploadStopwatch.Elapsed.TotalMilliseconds:F1}; " +
                    $"Vertices={geometry.SolidMesh.Vertices.Count}; " +
                    $"Triangles={geometry.SolidMesh.Triangles.Count / 3}; " +
                    $"ContourOverlays={geometry.ContourOverlays.Count}; " +
                    $"MarkingOverlays={geometry.MarkingOverlays.Count}");
                return;
            }

            if (pendingGeometryPreview is not GeometryPreviewUpload preview ||
                preview.RequestVersion != geometryRequestVersion)
            {
                return;
            }

            pendingGeometryPreview = null;
            meshRenderer.BuildFromPreparedBuffers(preview.RenderBuffers);
            if (preview.Mesh.Vertices.Count > 0)
            {
                if (preview.FitCamera)
                {
                    FitCameraToMesh(preview.Mesh);
                    // The nominal preview established the initial framing. Any orbit,
                    // pan, or zoom performed while detailed topology is building must
                    // survive the final mesh replacement.
                    cameraFitPending = false;
                }
                else
                {
                    RebindCameraToMeshPreservingView(preview.Mesh);
                }
            }

            WriteGeometryDiagnostic(
                "[DSTV-GEOMETRY-NOMINAL-PREVIEW-PUBLISHED] " +
                $"Request={preview.RequestVersion}; Vertices={preview.Mesh.Vertices.Count}; " +
                $"Triangles={preview.Mesh.Triangles.Count / 3}");
        }

        private void HandleGeometryProcessingFailure(long requestVersion, Exception? exception)
        {
            if (requestVersion != geometryRequestVersion || mainFormClosing)
            {
                return;
            }

            geometryBuildInProgress = false;
            pendingGeometryUpload = null;
            HideGeometryProgress();
            string message = exception?.Message ?? "Unknown geometry processing error.";
            statusLifecycleLabel.Text = "STATE: GEOMETRY ERROR";
            hudStatusLabel.Text = "State: GEOMETRY ERROR";
            SetStatus($"Detailed geometry failed; nominal preview retained: {message}");
            if (projectTreeView.SelectedNode is TreeNode selectedNode &&
                selectedNode.Tag is FileNode fileNode)
            {
                selectedNode.Text = $"{fileNode.FileName} [GEOMETRY ERROR]";
            }

            WriteGeometryDiagnostic(
                $"[DSTV-GEOMETRY-BACKGROUND-FAILED] Request={requestVersion}; {exception}");
            RefreshCommandStates();
            glControl.Invalidate();
        }

        private void ShowGeometryProgress(string stage, string detail)
        {
            geometryProgressStatusLabel.Text = stage;
            geometryProgressStatusLabel.Visible = true;
            geometryProgressBar.Style = ProgressBarStyle.Marquee;
            geometryProgressBar.MarqueeAnimationSpeed = 24;
            geometryProgressBar.Visible = true;
            statusLabel.Text = detail;
            statusLifecycleLabel.Text = "STATE: PROCESSING";
            hudStatusLabel.Text = "State: PROCESSING";
        }

        private void UpdateGeometryProgress(GenerationWorkProgress update)
        {
            geometryProgressStatusLabel.Text = update.Stage switch
            {
                GenerationWorkStage.Queued => "Queued",
                GenerationWorkStage.Building => "Building geometry",
                GenerationWorkStage.Validating => "Validating geometry",
                GenerationWorkStage.Publishing => "Loading geometry",
                GenerationWorkStage.Completed => "Geometry ready",
                _ => "Processing geometry"
            };
            if (update.TotalUnits > 0)
            {
                geometryProgressBar.Style = ProgressBarStyle.Blocks;
                geometryProgressBar.MarqueeAnimationSpeed = 0;
                geometryProgressBar.Minimum = 0;
                geometryProgressBar.Maximum = 100;
                geometryProgressBar.Value = Math.Clamp(
                    (int)Math.Round(update.Fraction * 100d),
                    0,
                    100);
            }
            else
            {
                geometryProgressBar.Style = ProgressBarStyle.Marquee;
                geometryProgressBar.MarqueeAnimationSpeed = 24;
            }

            statusLabel.Text = update.Message;
        }

        private void HideGeometryProgress()
        {
            geometryProgressBar.MarqueeAnimationSpeed = 0;
            geometryProgressBar.Visible = false;
            geometryProgressStatusLabel.Visible = false;
        }

        private void CancelGeometryProcessing()
        {
            checked
            {
                geometryRequestVersion++;
            }

            geometryWorkCoordinator.CancelCurrent();
            geometryBuildInProgress = false;
            requestedGeometryHeaderSignature = int.MinValue;
            pendingGeometryPreview = null;
            pendingGeometryUpload = null;
            HideGeometryProgress();
        }

        private static string CreateGeometryCacheKey(
            DstvPartModel part,
            int arcSegments,
            string? canonicalAlgorithmVersion)
        {
            string sourceIdentity = part.SourceSnapshot?.Sha256 ??
                                    $"content-{part.ContentHash:X8}";
            string engine = string.IsNullOrWhiteSpace(canonicalAlgorithmVersion)
                ? "validated-display-builder"
                : canonicalAlgorithmVersion.Trim();
            return string.Join(
                "|",
                GeometryCacheSchemaVersion,
                sourceIdentity,
                $"parser={ParserMode.CompatibleKnownDialects}-v1",
                $"segments={arcSegments}",
                $"mode={LegacyPreviewOperationMode.ValidatedSolidPreview}",
                $"builder={DstvGeometryBuilder.AlgorithmVersion}",
                $"engine={engine}");
        }

        private static long EstimateGeometryByteWeight(GeometryPresentationBuild presentation)
        {
            GeometryBuildResult result = presentation.Geometry;
            static long MeshWeight(Mesh? mesh) =>
                mesh is null
                    ? 0L
                    : (long)mesh.Vertices.Count * sizeof(float) * 3L +
                      (long)(mesh.Triangles.Count + mesh.Indices.Count) * sizeof(int);

            static long PolylineWeight(IEnumerable<Polyline3> lines) =>
                lines.Sum(line =>
                    64L + (long)line.Points.Count * sizeof(float) * 3L);

            static long CanonicalWeight(CanonicalSolidBuildResult? canonical)
            {
                if (canonical is null)
                {
                    return 0L;
                }

                // Canonical topology is retained alongside the float render mesh. Its
                // immutable arrays and TopologyIndex dictionaries deliberately share
                // element objects, so this is a conservative retained-memory estimate
                // rather than a serialized byte count.
                long weight =
                    2_048L +
                    (long)canonical.FaceFrames.Length * 384L +
                    (long)canonical.SemanticEdges.Length * 640L +
                    (long)canonical.OperationAccounting.Length * 320L +
                    (long)canonical.Diagnostics.Length * 256L +
                    (long)(canonical.Validation?.Issues.Count ?? 0) * 512L;
                if (canonical.Topology is not { } topology)
                {
                    return weight;
                }

                long elementCount =
                    topology.Vertices.Count +
                    topology.Edges.Count +
                    topology.Loops.Count +
                    topology.Faces.Count +
                    topology.Facets.Count +
                    topology.Shells.Count +
                    topology.Solids.Count;
                weight +=
                    (long)topology.Vertices.Count * 224L +
                    (long)topology.Edges.Count * 192L +
                    (long)topology.Loops.Count * 192L +
                    (long)topology.Faces.Count * 192L +
                    (long)topology.Facets.Count * 224L +
                    (long)topology.Shells.Count * 192L +
                    (long)topology.Solids.Count * 192L +
                    elementCount * 72L +
                    topology.Loops.Sum(loop => (long)loop.EdgeUses.Count * 8L) +
                    topology.Faces.Sum(face => (long)face.InnerLoopIds.Count * 4L) +
                    topology.Shells.Sum(shell => (long)shell.FaceIds.Count * 4L) +
                    topology.Solids.Sum(solid => (long)solid.ShellIds.Count * 4L);
                return weight;
            }

            long estimated =
                MeshWeight(result.SolidMesh) +
                MeshWeight(result.ProfileBoundarySourceMesh) +
                PolylineWeight(result.ContourOverlays) +
                PolylineWeight(result.MarkingOverlays) +
                (long)result.BuildWarnings.Count * 256L +
                (long)result.OperationAccounting.Length * 320L +
                (long)result.Diagnostics.Length * 256L +
                presentation.RenderBuffers.EstimatedByteWeight +
                CanonicalWeight(presentation.CanonicalResult);
            return Math.Max(1L, estimated);
        }

        private static void LogGeometryCacheEviction(
            string key,
            GeometryPresentationBuild value,
            CacheEvictionReason reason)
        {
            WriteGeometryDiagnostic(
                "[DSTV-GEOMETRY-CACHE-EVICT] " +
                $"Reason={reason}; CacheKey={key}; " +
                $"Vertices={value.Geometry.SolidMesh.Vertices.Count}; " +
                $"Triangles={value.Geometry.SolidMesh.Triangles.Count / 3}");
        }

        private sealed record GeometryPresentationBuild(
            GeometryBuildResult Geometry,
            PreparedRenderMeshBuffers RenderBuffers,
            CanonicalSolidBuildResult? CanonicalResult,
            bool IsCanonicalPresentation,
            string? CanonicalFallbackNotice,
            TimeSpan Duration);

        private sealed record GeometryWorkPayload(
            GeometryPresentationBuild Presentation,
            bool FromCache);

        private sealed record GeometryPreviewUpload(
            long RequestVersion,
            int HeaderSignature,
            Mesh Mesh,
            PreparedRenderMeshBuffers RenderBuffers,
            bool FitCamera);

        private sealed record GeometryFinalUpload(
            long RequestVersion,
            int HeaderSignature,
            GeometryPresentationBuild Presentation,
            bool FromCache,
            bool FitCamera);

        private sealed class DebugExecutionLogSink : IExecutionLogSink
        {
            public void Write(ExecutionLogEntry entry)
            {
                WriteGeometryDiagnostic(
                    "[DSTV-GEOMETRY-WORK] " +
                    $"Utc={entry.TimestampUtc:O}; Level={entry.Level}; Code={entry.EventCode}; " +
                    $"Generation={entry.GenerationId?.ToString() ?? "n/a"}; " +
                    $"Source={entry.SourceIdentity ?? "n/a"}; Message={entry.Message}");
                if (entry.Exception is not null)
                {
                    WriteGeometryDiagnostic(entry.Exception.ToString());
                }
            }
        }

        private static void WriteGeometryDiagnostic(string message)
        {
            Debug.WriteLine(message);
            OverlayDebugLogger.Write(message);
        }
    }
}
