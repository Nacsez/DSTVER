using System.Diagnostics;
using System.Collections.Immutable;
using DSTVER.Core.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Execution;
using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Canonical;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;
using DSTVER.Core.Status;

namespace DSTVER.UI.Forms
{
    public partial class MainForm
    {
        // Increment this whenever the CPU geometry contract changes. The source digest,
        // render tessellation, operation mode, and canonical engine version complete the
        // key so a session cache hit cannot revive stale topology.
        private long displayedMeshRequest = -1;
        private long publishedNominalRequest = -1;
        private string? geometryFailureReason;
        private const string GeometryCacheSchemaVersion = "dstver-display-geometry-v5";

        private KeyedBackgroundWorkTicket<FileNode, GeometryWorkPayload>? QueueGeometryProcessing(
            bool forceRebuild = false)
        {
            if (projectTreeView.SelectItem?.Tag is not FileNode fileNode ||
                fileNode.SourceSnapshot is null ||
                mainFormClosing)
            {
                return null;
            }

            KeyedBackgroundWorkTicket<FileNode, GeometryWorkPayload> ticket =
                QueuePartProcessing(fileNode, forceRebuild);
            if (forceRebuild ||
                !string.Equals(selectedProcessingIdentity, ticket.Identity, StringComparison.Ordinal))
            {
                CancelGeometryProcessing();
                selectedProcessingIdentity = ticket.Identity;
                currentGeometryResult = null;
                currentCanonicalResult = null;
                currentDocumentStatus = null;
                documentProcessingStateOverride = "PROCESSING";
                geometryBuildInProgress = true;
                int arcSegments = GeometryTessellationLimits.ClampSegmentsPerCurve(
                    appSettings.FeatureArcSegments);
                requestedGeometryHeaderSignature = loadedPart is null
                    ? int.MinValue
                    : CalculatePartHeaderSignature(loadedPart, arcSegments);
                StartSelectedGeometryPreview(
                    fileNode,
                    ticket.Identity,
                    ticket.Revision);
                if (partProcessingQueue.TryGetSnapshot(fileNode, out var snapshot))
                {
                    ApplyPartProcessingState(snapshot);
                }
            }

            return ticket;
        }

        private KeyedBackgroundWorkTicket<FileNode, GeometryWorkPayload> QueuePartProcessing(
            FileNode fileNode,
            bool forceRebuild = false)
        {
            SourceSnapshot snapshot = fileNode.SourceSnapshot ??
                throw new InvalidOperationException("A file must have an immutable source snapshot before processing.");
            int arcSegments = GeometryTessellationLimits.ClampSegmentsPerCurve(
                appSettings.FeatureArcSegments);
            string workIdentity = PartProcessingIdentity.Create(snapshot.Sha256, arcSegments);

            KeyedBackgroundWorkTicket<FileNode, GeometryWorkPayload> ticket =
                partProcessingQueue.Enqueue(
                    fileNode,
                    workIdentity,
                    context => BuildPartProcessingPayload(
                        fileNode,
                        snapshot,
                        arcSegments,
                        forceRebuild,
                        context),
                    force: forceRebuild);

            WriteGeometryDiagnostic(
                "[DSTV-PART-PROCESSING-QUEUED] " +
                $"File={fileNode.FileName}; Identity={workIdentity}; Revision={ticket.Revision}; " +
                $"ForceRebuild={forceRebuild}");
            return ticket;
        }

        private GeometryWorkPayload BuildPartProcessingPayload(
            FileNode fileNode,
            SourceSnapshot snapshot,
            int arcSegments,
            bool forceRebuild,
            KeyedBackgroundWorkContext<FileNode> context)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            GeometryProcessingPreview preview = GetOrCreateGeometryPreview(
                    fileNode,
                    snapshot,
                    arcSegments,
                    context.Identity,
                    context.Revision)
                .GetAwaiter()
                .GetResult();
            DstvParseResult parseResult = preview.ParseResult;
            DstvPartModel part = preview.Part;
            context.CancellationToken.ThrowIfCancellationRequested();

            ICanonicalSolidEngine? canonicalEngine = canonicalEngineRegistry.TryResolve(
                part.Header.StCodeProfile,
                out ICanonicalSolidEngine resolvedEngine)
                ? resolvedEngine
                : null;
            string cacheKey = CreateGeometryCacheKey(
                part,
                arcSegments,
                canonicalEngine?.AlgorithmVersion);
            int headerSignature = preview.HeaderSignature;
            context.CancellationToken.ThrowIfCancellationRequested();

            if (!forceRebuild &&
                geometryBuildCache.TryGet(cacheKey, out GeometryPresentationBuild cached))
            {
                WriteGeometryDiagnostic(
                    "[DSTV-GEOMETRY-CACHE-HIT] " +
                    $"File={fileNode.FileName}; Identity={context.Identity}; " +
                    $"Revision={context.Revision}; CacheKey={cacheKey}");
                return new GeometryWorkPayload(
                    parseResult,
                    part,
                    headerSignature,
                    cacheKey,
                    cached,
                    FromCache: true);
            }

            GeometryPresentationBuild presentation = BuildGeometryPresentation(
                parseResult,
                part,
                canonicalEngine,
                arcSegments,
                context.CancellationToken);
            context.CancellationToken.ThrowIfCancellationRequested();

            long byteWeight = EstimateGeometryByteWeight(presentation);
            CacheSetResult cacheResult = geometryBuildCache.Set(
                cacheKey,
                presentation,
                byteWeight);
            if (cacheResult is not CacheSetResult.RejectedOversized)
            {
                // Keep this registration alive through KeyedBackgroundWorkQueue's final
                // cancellation/current-entry checks. Removal can happen after this factory
                // returns but before the queue atomically retains its value; in that window
                // there is no payload for RemovePartProcessing to discover.
                _ = context.CancellationToken.Register(
                    () => RollBackUnpublishedGeometryCacheEntry(
                        cacheKey,
                        presentation,
                        fileNode,
                        context.Identity,
                        context.Revision,
                        "work cancellation"));
            }

            if (!partProcessingQueue.IsCurrent(
                    fileNode,
                    context.Identity,
                    context.Revision))
            {
                RollBackUnpublishedGeometryCacheEntry(
                    cacheKey,
                    presentation,
                    fileNode,
                    context.Identity,
                    context.Revision,
                    "stale revision after cache store");
                throw new OperationCanceledException(
                    "Geometry work was superseded after its cache store.",
                    context.CancellationToken);
            }
            context.CancellationToken.ThrowIfCancellationRequested();
            WriteGeometryDiagnostic(
                "[DSTV-GEOMETRY-CACHE-STORE] " +
                $"File={fileNode.FileName}; Identity={context.Identity}; Revision={context.Revision}; " +
                $"Result={cacheResult}; Bytes={byteWeight}; Entries={geometryBuildCache.Count}; " +
                $"CacheBytes={geometryBuildCache.CurrentByteWeight}; CacheKey={cacheKey}");
            return new GeometryWorkPayload(
                parseResult,
                part,
                headerSignature,
                cacheKey,
                presentation,
                FromCache: false);
        }

        private Task<GeometryProcessingPreview> GetOrCreateGeometryPreview(
            FileNode fileNode,
            SourceSnapshot snapshot,
            int arcSegments,
            string identity,
            long revision)
        {
            while (true)
            {
                if (geometryPreviewWork.TryGetValue(fileNode, out GeometryPreviewWork? existing) &&
                    existing.Revision == revision &&
                    string.Equals(existing.Identity, identity, StringComparison.Ordinal))
                {
                    return existing.Completion;
                }

                var cancellation = new CancellationTokenSource();
                Task<GeometryProcessingPreview> completion = Task.Run(
                    () => CreateGeometryPreview(
                        snapshot,
                        arcSegments,
                        identity,
                        revision,
                        cancellation.Token),
                    CancellationToken.None);
                var replacement = new GeometryPreviewWork(
                    identity,
                    revision,
                    cancellation,
                    completion);

                bool installed = existing is null
                    ? geometryPreviewWork.TryAdd(fileNode, replacement)
                    : geometryPreviewWork.TryUpdate(fileNode, replacement, existing);
                if (!installed)
                {
                    cancellation.Cancel();
                    _ = completion.ContinueWith(
                        task =>
                        {
                            _ = task.Exception;
                            cancellation.Dispose();
                        },
                        CancellationToken.None,
                        TaskContinuationOptions.ExecuteSynchronously,
                        TaskScheduler.Default);
                    continue;
                }

                existing?.Cancel();
                _ = completion.ContinueWith(
                    task =>
                    {
                        if (task.Status == TaskStatus.RanToCompletion &&
                            partProcessingQueue.IsCurrent(fileNode, identity, revision))
                        {
                            geometryPreviews[fileNode] = task.Result;
                            PostGeometryUi(() => HandleGeometryPreviewReady(fileNode, task.Result));
                        }
                        else if (task.Status != TaskStatus.RanToCompletion)
                        {
                            _ = task.Exception;
                            if (!partProcessingQueue.IsCurrent(fileNode, identity, revision))
                            {
                                RemoveGeometryPreviewWorkIfCurrent(fileNode, replacement);
                                replacement.DisposeCancellationWhenComplete();
                            }
                            WriteGeometryDiagnostic(
                                "[DSTV-GEOMETRY-NOMINAL-PREVIEW-WORK-ENDED] " +
                                $"File={fileNode.FileName}; Identity={identity}; Revision={revision}; " +
                                $"Status={task.Status}; Error={task.Exception?.GetBaseException().Message ?? "n/a"}");
                        }
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
                return completion;
            }
        }

        private GeometryProcessingPreview CreateGeometryPreview(
            SourceSnapshot snapshot,
            int arcSegments,
            string identity,
            long revision,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var parser = new TextParser();
            DstvParseResult parseResult = parser.ParsePart(
                snapshot,
                new DstvParserOptions { Mode = ParserMode.CompatibleKnownDialects });
            DstvPartModel part = parseResult.Part;
            cancellationToken.ThrowIfCancellationRequested();
            Mesh nominalPreview = CreateNominalPreviewMesh(part, arcSegments);
            PreparedRenderMeshBuffers nominalBuffers = RenderMesh.PrepareMeshBuffers(
                nominalPreview,
                contourOverlays: null,
                markingOverlays: null,
                debugProfileCode: part.Header.StCodeProfile,
                deriveFeatureEdges: true,
                cancellationToken: cancellationToken);
            return new GeometryProcessingPreview(
                identity,
                revision,
                parseResult,
                part,
                CalculatePartHeaderSignature(part, arcSegments),
                nominalPreview,
                nominalBuffers);
        }

        private void StartSelectedGeometryPreview(
            FileNode fileNode,
            string identity,
            long revision)
        {
            if (fileNode.SourceSnapshot is not SourceSnapshot snapshot)
            {
                return;
            }

            int arcSegments = GeometryTessellationLimits.ClampSegmentsPerCurve(
                appSettings.FeatureArcSegments);
            _ = GetOrCreateGeometryPreview(
                fileNode,
                snapshot,
                arcSegments,
                identity,
                revision);
        }

        private void HandlePartProcessingStateChanged(
            KeyedBackgroundWorkSnapshot<FileNode> snapshot)
        {
            PostGeometryUi(() => ApplyPartProcessingState(snapshot));
        }

        private void ApplyPartProcessingState(
            KeyedBackgroundWorkSnapshot<FileNode> snapshot)
        {
            if (mainFormClosing ||
                !partProcessingQueue.IsCurrent(
                    snapshot.Key,
                    snapshot.Identity,
                    snapshot.Revision))
            {
                return;
            }

            WriteGeometryDiagnostic(
                "[DSTV-PART-PROCESSING-STATE] " +
                $"File={snapshot.Key.FileName}; Identity={snapshot.Identity}; " +
                $"Revision={snapshot.Revision}; State={snapshot.State}; " +
                $"Error={snapshot.Exception?.Message ?? "n/a"}");
            GeometryWorkPayload? completedPayload = null;
            if (snapshot.State == KeyedBackgroundWorkState.Succeeded)
            {
                partProcessingQueue.TryGetSucceeded(
                    snapshot.Key,
                    snapshot.Identity,
                    out completedPayload);
            }
            IEnumerable<Diagnostic>? retainedFailureDiagnostics = null;
            if (snapshot.State == KeyedBackgroundWorkState.Failed &&
                geometryPreviews.TryGetValue(snapshot.Key, out GeometryProcessingPreview? failedPreview))
            {
                retainedFailureDiagnostics = failedPreview.ParseResult.Diagnostics
                    .Concat(failedPreview.Part.Diagnostics)
                    .Concat(failedPreview.Part.OperationAccounting
                        .Select(record => record.Diagnostic)
                        .OfType<Diagnostic>());
            }
            SetPartNodeState(
                snapshot.Key,
                ResolvePartProcessingDisplayState(snapshot.State, completedPayload),
                completedPayload,
                snapshot.Exception,
                retainedFailureDiagnostics);
            bool selected = projectTreeView.SelectItem?.Tag is FileNode selectedFile &&
                            ReferenceEquals(selectedFile, snapshot.Key) &&
                            string.Equals(
                                selectedProcessingIdentity,
                                snapshot.Identity,
                                StringComparison.Ordinal);

            switch (snapshot.State)
            {
                case KeyedBackgroundWorkState.Queued:
                case KeyedBackgroundWorkState.Running:
                    if (selected)
                    {
                        geometryBuildInProgress = true;
                        ShowGeometryProgress(
                            snapshot.State == KeyedBackgroundWorkState.Queued
                                ? "Queued for processing"
                                : "Processing geometry",
                            $"{snapshot.Key.FileName} is processing in the background. Navigation remains available.");
                        RefreshCommandStates();
                    }
                    break;

                case KeyedBackgroundWorkState.Succeeded:
                    geometryPreviews.TryRemove(snapshot.Key, out _);
                    RemoveGeometryPreviewWork(snapshot.Key, cancel: false);
                    if (selected && completedPayload is not null)
                    {
                        BindCompletedProcessingResult(
                            snapshot.Key,
                            snapshot.Identity,
                            snapshot.Revision,
                            completedPayload,
                            retainedResult: false);
                    }
                    break;

                case KeyedBackgroundWorkState.Failed:
                    geometryPreviews.TryRemove(snapshot.Key, out _);
                    RemoveGeometryPreviewWork(snapshot.Key, cancel: false);
                    if (selected)
                    {
                        HandleGeometryProcessingFailure(
                            geometryRequestVersion,
                            snapshot.Exception);
                    }
                    break;
            }
        }

        private void HandleGeometryPreviewReady(
            FileNode fileNode,
            GeometryProcessingPreview preview)
        {
            if (mainFormClosing ||
                !partProcessingQueue.IsCurrent(
                    fileNode,
                    preview.Identity,
                    preview.Revision) ||
                !partProcessingQueue.TryGetSnapshot(fileNode, out var workSnapshot) ||
                workSnapshot.State is not (
                    KeyedBackgroundWorkState.Queued or
                    KeyedBackgroundWorkState.Running) ||
                projectTreeView.SelectItem?.Tag is not FileNode selectedFile ||
                !ReferenceEquals(selectedFile, fileNode) ||
                !string.Equals(selectedProcessingIdentity, preview.Identity, StringComparison.Ordinal))
            {
                return;
            }

            currentParseResult = preview.ParseResult;
            loadedPart = preview.Part;
            headerizer = preview.Part.Header;
            requestedGeometryHeaderSignature = preview.HeaderSignature;
            pendingGeometryPreview = new GeometryPreviewUpload(
                geometryRequestVersion,
                fileNode,
                preview.Identity,
                preview.Revision,
                preview.HeaderSignature,
                preview.Mesh,
                preview.RenderBuffers,
                FitCamera: cameraFitPending);
            UpdateHud();
            RefreshCommandStates();
            glControl.Invalidate();
        }

        private void BindCompletedProcessingResult(
            FileNode fileNode,
            string identity,
            long revision,
            GeometryWorkPayload payload,
            bool retainedResult)
        {
            if (projectTreeView.SelectItem?.Tag is not FileNode selectedFile ||
                !ReferenceEquals(selectedFile, fileNode) ||
                !string.Equals(selectedProcessingIdentity, identity, StringComparison.Ordinal) ||
                !partProcessingQueue.IsCurrent(fileNode, identity, revision))
            {
                return;
            }

            currentParseResult = payload.ParseResult;
            loadedPart = payload.Part;
            headerizer = payload.Part.Header;
            currentGeometryResult = payload.Presentation.Geometry;
            currentCanonicalResult = payload.Presentation.CanonicalResult;
            currentDocumentStatus = null;
            documentProcessingStateOverride = null;
            requestedGeometryHeaderSignature = payload.HeaderSignature;
            geometryBuildInProgress = false;
            pendingGeometryPreview = null;
            pendingGeometryUpload = new GeometryFinalUpload(
                geometryRequestVersion,
                fileNode,
                identity,
                revision,
                payload.HeaderSignature,
                payload.Presentation,
                FromCache: retainedResult || payload.FromCache,
                FitCamera: cameraFitPending);
            RefreshDocumentStatus();
            RefreshCommandStates();
            glControl.Invalidate();

            WriteGeometryDiagnostic(
                "[DSTV-PART-RESULT-BOUND] " +
                $"File={fileNode.FileName}; Identity={identity}; Revision={revision}; " +
                $"RetainedResult={retainedResult}; GeometryCacheHit={payload.FromCache}");
        }

        private void PostGeometryUi(Action action)
        {
            if (mainFormClosing || IsDisposed || !IsHandleCreated)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(action);
                }
                catch (InvalidOperationException) when (mainFormClosing || IsDisposed)
                {
                    // Shutdown raced the worker notification.
                }
                return;
            }

            action();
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
                            DisplayedOverlaySourceLines = ImmutableHashSet<int>.Empty,
                            ContourOverlays = presentation.SemanticEdgeOverlays.ToList()
                        };
                        PreparedRenderMeshBuffers renderBuffers =
                            PrepareDetailedRenderBuffers(
                                canonicalGeometry,
                                parseResult, arcSegments,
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
            foreach (var notice in ContourDisplayNotice.Read(parseResult.SourceDocument, geometry))
                WriteGeometryDiagnostic($"[DSTV-CONTOUR-DISPLAY] File={part.FilePath}; Profile={part.Header.StCodeProfile}; " +
                    $"Code={notice.Code}; Lines={notice.Span?.StartLine}-{notice.Span?.EndLine}; Detail={notice.Message}");
            PreparedRenderMeshBuffers preparedBuffers =
                PrepareDetailedRenderBuffers(geometry, parseResult, arcSegments, cancellationToken);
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
            DstvParseResult parsed, int arcSegments,
            CancellationToken cancellationToken)
        {
            Mesh? featureEdgeSource =
                geometry.FeatureEdgeSourceMesh ??
                geometry.ProfileBoundarySourceMesh;
            var buffers = RenderMesh.PrepareMeshBuffers(
                geometry.SolidMesh,
                geometry.ContourOverlays,
                geometry.MarkingOverlays,
                parsed.Part.Header.StCodeProfile,
                deriveFeatureEdges: featureEdgeSource is not null,
                featureEdgeSourceMesh: featureEdgeSource,
                cancellationToken: cancellationToken);
            var inspection = SourceInspectionIndex.Build(parsed, geometry, buffers, arcSegments, cancellationToken);
            return buffers with { Inspection = inspection, PhysicalInspectionEdges = [] };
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

            if (pendingGeometryUpload is GeometryFinalUpload staleFinal &&
                (staleFinal.RequestVersion != geometryRequestVersion ||
                 !CanPublishPartWork(
                     staleFinal.FileNode,
                     staleFinal.Identity,
                     staleFinal.Revision)))
            {
                pendingGeometryUpload = null;
                WriteGeometryDiagnostic(
                    "[DSTV-GEOMETRY-FINAL-PUBLICATION-REJECTED] " +
                    $"File={staleFinal.FileNode.FileName}; Identity={staleFinal.Identity}; " +
                    $"Revision={staleFinal.Revision}; Request={staleFinal.RequestVersion}; " +
                    $"CurrentRequest={geometryRequestVersion}");
            }

            if (pendingGeometryUpload is GeometryFinalUpload finalUpload &&
                finalUpload.RequestVersion == geometryRequestVersion &&
                CanPublishPartWork(
                    finalUpload.FileNode,
                    finalUpload.Identity,
                    finalUpload.Revision))
            {
                pendingGeometryUpload = null;
                pendingGeometryPreview = null;
                GeometryPresentationBuild presentation = finalUpload.Presentation;
                GeometryBuildResult geometry = presentation.Geometry;

                var uploadStopwatch = Stopwatch.StartNew();
                meshRenderer.BuildFromPreparedBuffers(presentation.RenderBuffers);
                displayedMeshRequest = presentation.RenderBuffers.TriangleIndices.Length > 0 ? geometryRequestVersion : -1;
                publishedNominalRequest = -1;
                uploadStopwatch.Stop();
                currentGeometryResult = geometry;
                currentCanonicalResult = presentation.CanonicalResult;
                PublishInspection(finalUpload.FileNode, finalUpload.Revision, presentation.RenderBuffers.Inspection);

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
                HideGeometryProgressUnlessBatchActive();

                int internalBlockingDiagnosticCount = presentation.IsCanonicalPresentation
                    ? presentation.CanonicalResult?.Diagnostics.Count(diagnostic => diagnostic.IsBlocking) ?? 0
                    : Math.Max(
                        0,
                        geometry.BuildWarnings.Count -
                        (loadedPart?.Warnings.Count ?? 0));
                RefreshDocumentStatus();
                string timing = finalUpload.FromCache
                    ? "session cache"
                    : $"{presentation.Duration.TotalMilliseconds:N0} ms background build";
                if (!IsImportBatchProgressActive)
                {
                    SetStatus(displayedMeshRequest == geometryRequestVersion
                        ? $"Geometry ready via {timing}."
                        : "No solid model is displayed. Select the part in the workspace and press Ctrl+Enter for details.");
                }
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
                    $"InternalBlockingDiagnostics={internalBlockingDiagnosticCount}; " +
                    $"Vertices={geometry.SolidMesh.Vertices.Count}; " +
                    $"Triangles={geometry.SolidMesh.Triangles.Count / 3}; " +
                    $"ContourOverlays={geometry.ContourOverlays.Count}; " +
                    $"MarkingOverlays={geometry.MarkingOverlays.Count}");
                return;
            }

            if (pendingGeometryPreview is GeometryPreviewUpload stalePreview &&
                (stalePreview.RequestVersion != geometryRequestVersion ||
                 !CanPublishPartWork(
                     stalePreview.FileNode,
                     stalePreview.Identity,
                     stalePreview.Revision)))
            {
                pendingGeometryPreview = null;
                WriteGeometryDiagnostic(
                    "[DSTV-GEOMETRY-PREVIEW-PUBLICATION-REJECTED] " +
                    $"File={stalePreview.FileNode.FileName}; Identity={stalePreview.Identity}; " +
                    $"Revision={stalePreview.Revision}; Request={stalePreview.RequestVersion}; " +
                    $"CurrentRequest={geometryRequestVersion}");
            }

            if (pendingGeometryPreview is not GeometryPreviewUpload preview ||
                preview.RequestVersion != geometryRequestVersion ||
                !CanPublishPartWork(
                    preview.FileNode,
                    preview.Identity,
                    preview.Revision))
            {
                return;
            }

            pendingGeometryPreview = null;
            meshRenderer.BuildFromPreparedBuffers(preview.RenderBuffers);
            displayedMeshRequest = preview.RenderBuffers.TriangleIndices.Length > 0 ? geometryRequestVersion : -1;
            publishedNominalRequest = displayedMeshRequest;
            RefreshCommandStates();
            if (geometryFailureReason is not null) PresentGeometryFailure(geometryFailureReason);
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

        private bool CanPublishPartWork(
            FileNode fileNode,
            string identity,
            long revision)
        {
            return projectTreeView.SelectItem?.Tag is FileNode selectedFile &&
                   ReferenceEquals(selectedFile, fileNode) &&
                   string.Equals(selectedProcessingIdentity, identity, StringComparison.Ordinal) &&
                   partProcessingQueue.IsCurrent(fileNode, identity, revision);
        }

        private void HandleGeometryProcessingFailure(long requestVersion, Exception? exception)
        {
            if (requestVersion != geometryRequestVersion || mainFormClosing)
            {
                return;
            }

            geometryBuildInProgress = false;
            pendingGeometryUpload = null;
            HideGeometryProgressUnlessBatchActive();
            documentProcessingStateOverride = "PROCESSING ERROR";
            geometryFailureReason = exception?.Message ?? "Unknown geometry processing error.";
            PresentGeometryFailure(geometryFailureReason);
            WriteGeometryDiagnostic(
                $"[DSTV-GEOMETRY-BACKGROUND-FAILED] Request={requestVersion}; {exception}");
            RefreshCommandStates();
            glControl.Invalidate();
        }

        private void PresentGeometryFailure(string reason)
        {
            UpdateInspectionPresentation();
            string message = publishedNominalRequest == geometryRequestVersion
                ? $"Detailed geometry failed. The nominal stock is displayed. {reason}"
                : $"Detailed geometry failed. No model is displayed. {reason}";
            statusBar.SetLifecycle("PROCESSING ERROR", DocumentStatusBadge.Invalid, message);
            hudStatusLabel.Text = "State: PROCESSING ERROR";
            if (!IsImportBatchProgressActive) SetStatus(message);
        }

        private void ShowGeometryProgress(string stage, string detail)
        {
            documentProcessingStateOverride = "PROCESSING";
            if (!IsImportBatchProgressActive)
            {
                statusBar.ShowProgress(stage);
                statusBar.Message = detail;
            }
            statusBar.SetLifecycle("PROCESSING");
            hudStatusLabel.Text = "State: PROCESSING";
        }

        private bool IsImportBatchProgressActive => partBatchProgress.Capture().IsActive;

        private void HideGeometryProgressUnlessBatchActive()
        {
            if (!IsImportBatchProgressActive)
            {
                statusBar.HideProgress();
            }
        }

        private void CancelGeometryProcessing()
        {
            checked
            {
                geometryRequestVersion++;
            }

            geometryFailureReason = null;
            displayedInspection = null;
            UpdateInspectionPresentation();
            // Selection changes invalidate only pending viewport publication. Keyed CPU work
            // continues so navigating never discards useful processing for another loaded part.
            geometryBuildInProgress = false;
            requestedGeometryHeaderSignature = int.MinValue;
            pendingGeometryPreview = null;
            pendingGeometryUpload = null;
            selectedProcessingIdentity = null;
            HideGeometryProgressUnlessBatchActive();
        }

        private void RemovePartProcessing(
            FileNode fileNode,
            bool invalidateSourceReload = true)
        {
            // Cleanup must use the entry's retained identity rather than reconstructing one
            // from current settings. The user may have changed tessellation since this node
            // completed, but its secondary LRU entry must still be released.
            bool hasRetainedPayload = partProcessingQueue.TryGetCurrentSucceeded(
                    fileNode,
                    out GeometryWorkPayload payload);

            // Invalidate the authoritative queue identity first. A preview continuation can
            // otherwise repopulate geometryPreviews in the gap between preview cleanup and
            // CancelAndRemove.
            partProcessingQueue.CancelAndRemove(fileNode);
            if (invalidateSourceReload)
            {
                sourceReloadRequests.Invalidate(fileNode);
            }

            geometryPreviews.TryRemove(fileNode, out _);
            RemoveGeometryPreviewWork(fileNode, cancel: true);
            if (hasRetainedPayload)
            {
                geometryBuildCache.RemoveIfSameReference(
                    payload.CacheKey,
                    payload.Presentation);
            }
            ForgetWorkspacePartStatus(fileNode);
            ForgetWorkspacePartMetadata(fileNode);
        }

        private void RemoveGeometryPreviewWork(FileNode fileNode, bool cancel)
        {
            if (!geometryPreviewWork.TryRemove(fileNode, out GeometryPreviewWork? work))
            {
                return;
            }

            if (cancel)
            {
                work.Cancel();
            }
            else
            {
                work.DisposeCancellationWhenComplete();
            }
        }

        private void RemoveGeometryPreviewWorkIfCurrent(
            FileNode fileNode,
            GeometryPreviewWork expected)
        {
            ICollection<KeyValuePair<FileNode, GeometryPreviewWork>> entries = geometryPreviewWork;
            entries.Remove(new KeyValuePair<FileNode, GeometryPreviewWork>(fileNode, expected));
        }

        private void CancelAllGeometryPreviewWork()
        {
            foreach (FileNode fileNode in geometryPreviewWork.Keys.ToArray())
            {
                RemoveGeometryPreviewWork(fileNode, cancel: true);
            }

            geometryPreviews.Clear();
        }

        private void SetPartNodeState(
            FileNode fileNode,
            KeyedBackgroundWorkState state,
            GeometryWorkPayload? payload = null,
            Exception? exception = null,
            IEnumerable<Diagnostic>? retainedDiagnostics = null)
        {
            AntdUI.TreeItem? node = projectTreeView.PartItems
                .FirstOrDefault(item => ReferenceEquals(item.Tag, fileNode));
            if (node is null)
            {
                return;
            }

            WorkspacePartStatus status = ResolveWorkspacePartStatus(
                fileNode,
                state,
                payload,
                exception,
                retainedDiagnostics);
            SetWorkspacePartStatus(node, fileNode, status);
        }

        private static int CalculatePartHeaderSignature(
            DstvPartModel part,
            int arcSegments)
        {
            unchecked
            {
                return part.ContentHash * 23 + arcSegments.GetHashCode();
            }
        }

        private static bool HasUsableProcessedGeometry(GeometryBuildResult geometry) =>
            geometry.SolidMesh.Vertices.Count > 0 &&
            geometry.Fidelity is not (GeometryFidelity.Unsupported or GeometryFidelity.Failed);

        private static KeyedBackgroundWorkState ResolvePartProcessingDisplayState(
            KeyedBackgroundWorkState queueState,
            GeometryWorkPayload? payload) =>
            queueState == KeyedBackgroundWorkState.Succeeded &&
            (payload is null || !HasUsableProcessedGeometry(payload.Presentation.Geometry))
                ? KeyedBackgroundWorkState.Failed
                : queueState;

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
                (ReferenceEquals(
                    result.FeatureEdgeSourceMesh,
                    result.ProfileBoundarySourceMesh) ||
                 ReferenceEquals(
                    result.FeatureEdgeSourceMesh,
                    result.SolidMesh)
                        ? 0L
                        : MeshWeight(result.FeatureEdgeSourceMesh)) +
                PolylineWeight(result.ContourOverlays) +
                PolylineWeight(result.MarkingOverlays) +
                (long)result.DisplayedOverlaySourceLines.Count * 16L +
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
            DstvParseResult ParseResult,
            DstvPartModel Part,
            int HeaderSignature,
            string CacheKey,
            GeometryPresentationBuild Presentation,
            bool FromCache);

        private sealed record GeometryProcessingPreview(
            string Identity,
            long Revision,
            DstvParseResult ParseResult,
            DstvPartModel Part,
            int HeaderSignature,
            Mesh Mesh,
            PreparedRenderMeshBuffers RenderBuffers);

        private sealed record GeometryPreviewWork(
            string Identity,
            long Revision,
            CancellationTokenSource Cancellation,
            Task<GeometryProcessingPreview> Completion)
        {
            public void Cancel()
            {
                try
                {
                    Cancellation.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    return;
                }

                DisposeCancellationWhenComplete();
            }

            public void DisposeCancellationWhenComplete()
            {
                _ = Completion.ContinueWith(
                    _ => Cancellation.Dispose(),
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }

        private void RollBackUnpublishedGeometryCacheEntry(
            string cacheKey,
            GeometryPresentationBuild presentation,
            FileNode fileNode,
            string identity,
            long revision,
            string reason)
        {
            try
            {
                bool removed = geometryBuildCache.RemoveIfSameReference(
                    cacheKey,
                    presentation);
                WriteGeometryDiagnostic(
                    "[DSTV-GEOMETRY-CACHE-ROLLBACK] " +
                    $"File={fileNode.FileName}; Identity={identity}; Revision={revision}; " +
                    $"Reason={reason}; RemovedExactPresentation={removed}; CacheKey={cacheKey}");
            }
            catch (ObjectDisposedException) when (mainFormClosing)
            {
                // Shutdown disposed the cache while the worker's cancellation callback ran.
            }
        }

        private sealed record GeometryPreviewUpload(
            long RequestVersion,
            FileNode FileNode,
            string Identity,
            long Revision,
            int HeaderSignature,
            Mesh Mesh,
            PreparedRenderMeshBuffers RenderBuffers,
            bool FitCamera);

        private sealed record GeometryFinalUpload(
            long RequestVersion,
            FileNode FileNode,
            string Identity,
            long Revision,
            int HeaderSignature,
            GeometryPresentationBuild Presentation,
            bool FromCache,
            bool FitCamera);

        private static void WriteGeometryDiagnostic(string message)
        {
            Debug.WriteLine(message);
            OverlayDebugLogger.Write(message);
        }
    }
}
