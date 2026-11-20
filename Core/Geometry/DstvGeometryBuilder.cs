using System.Numerics;
using LibTessDotNet;
using DSTVER.Core.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry.Topology;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;
using System.Collections.Immutable;

namespace DSTVER.Core.Geometry
{
    public static partial class DstvGeometryBuilder
    {
        public const string AlgorithmVersion = "validated-solid-preview-2026.08.17.1";

        private const float Epsilon = 1e-5f;
        private const float HoleCullTolerance = 0.15f;
        private const float MarkingSurfaceOffset = 0.2f;
        private const double CompoundHoleCenterToleranceMm = 0.05;
        private const double CompoundHoleDimensionToleranceMm = 0.05;

        private enum HoleCoordinateMode
        {
            BProfile,
            LegacyProfile
        }

        private enum HoleAxis
        {
            X,
            Y,
            Z
        }

        private readonly struct TriangleFace
        {
            public TriangleFace(Vector3 a, Vector3 b, Vector3 c)
            {
                A = a;
                B = b;
                C = c;
            }

            public Vector3 A { get; }
            public Vector3 B { get; }
            public Vector3 C { get; }
        }

        private readonly struct HoleCutDescriptor
        {
            public HoleCutDescriptor(
                DstvHoleOperation hole,
                HoleCoordinateMode coordinateMode,
                HoleAxis axis,
                int entrySign,
                float centerA,
                float centerB,
                float radius,
                bool isSlot,
                float slotHalfLength,
                float slotHalfWidth,
                float slotAngleRad,
                float entryCoord,
                float depth,
                bool isCountersink,
                float countersinkEndRadius)
            {
                Hole = hole;
                CoordinateMode = coordinateMode;
                Axis = axis;
                EntrySign = entrySign;
                CenterA = centerA;
                CenterB = centerB;
                Radius = radius;
                IsSlot = isSlot;
                SlotHalfLength = slotHalfLength;
                SlotHalfWidth = slotHalfWidth;
                SlotAngleRad = slotAngleRad;
                EntryCoord = entryCoord;
                Depth = depth;
                IsCountersink = isCountersink;
                CountersinkEndRadius = countersinkEndRadius;
            }

            public DstvHoleOperation Hole { get; }
            public HoleCoordinateMode CoordinateMode { get; }
            public HoleAxis Axis { get; }
            public int EntrySign { get; }
            public float CenterA { get; }
            public float CenterB { get; }
            public float Radius { get; }
            public bool IsSlot { get; }
            public float SlotHalfLength { get; }
            public float SlotHalfWidth { get; }
            public float SlotAngleRad { get; }
            public float EntryCoord { get; }
            public float Depth { get; }
            public bool IsCountersink { get; }
            public float CountersinkEndRadius { get; }
        }

        private readonly struct ContourEdgePreparation
        {
            public ContourEdgePreparation(float topInset, float bottomInset)
            {
                TopInset = topInset;
                BottomInset = bottomInset;
            }

            public float TopInset { get; }
            public float BottomInset { get; }
        }

        private sealed class ExpandedContour
        {
            public List<Vector2> Ring { get; set; } = new();
            public List<ContourEdgePreparation> EdgePreparations { get; } = new();
        }

        private readonly struct BProfileCountersinkGroup
        {
            public BProfileCountersinkGroup(
                DstvHoleOperation countersink,
                DstvHoleOperation core)
            {
                Countersink = countersink;
                Core = core;
            }

            public DstvHoleOperation Countersink { get; }
            public DstvHoleOperation Core { get; }
        }

        private readonly struct BProfileStagedHoleSurface
        {
            public BProfileStagedHoleSurface(
                int holeIndex,
                DstvFace entryFace,
                float shoulderDepth)
            {
                HoleIndex = holeIndex;
                EntryFace = entryFace;
                ShoulderDepth = shoulderDepth;
            }

            public int HoleIndex { get; }
            public DstvFace EntryFace { get; }
            public float ShoulderDepth { get; }
        }

        public static GeometryBuildResult Build(DstvPartModel part, GeometryBuildOptions? options = null)
        {
            options ??= new GeometryBuildOptions();
            options.CancellationToken.ThrowIfCancellationRequested();
            var warnings = new List<DstvParseWarning>(part.Warnings);
            bool overlayDebug = OverlayDebugLogger.ShouldLogProfile(part.Header.StCodeProfile);
            if (overlayDebug)
            {
                OverlayDebugLogger.Write(
                    $"Build start profile={part.Header.StCodeProfile} file={part.FilePath} holes={part.Holes.Count} " +
                    $"cuts={part.Cuts.Count} textMarkings={part.Markings.Count} contourMarkings={part.ContourMarkings.Count} arcSegments={options.ArcSegments}");
            }

            if (!string.Equals(part.Header.StCodeProfile, "B", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = 0,
                    Code = part.Header.StCodeProfile,
                    Message = options.LegacyPreviewOperationMode switch
                    {
                        LegacyPreviewOperationMode.ApproximateTriangleCuts =>
                            "Using legacy profile mesh for non-'B' profile. Directional BO hole cuts are applied where possible.",
                        LegacyPreviewOperationMode.ValidatedSolidPreview =>
                            "Attempting topology-validated coherent profile stock with supported AK, IK, and BO features applied to the physical preview.",
                        _ =>
                            "Using bounded legacy profile stock with source-mapped BO preview contours."
                    }
                });

                bool validatedSolidPreview =
                    options.LegacyPreviewOperationMode == LegacyPreviewOperationMode.ValidatedSolidPreview;
                HashSet<int> previewAppliedOperationLines = [];
                Mesh legacyMesh;
                Mesh? profileBoundarySourceMesh;
                Mesh? featureEdgeSourceMesh = null;
                if (validatedSolidPreview)
                {
                    var validatedAttemptWarnings = new List<DstvParseWarning>();
                    try
                    {
                        legacyMesh = BuildValidatedLegacySolidPreview(
                            part,
                            options,
                            validatedAttemptWarnings,
                            out profileBoundarySourceMesh,
                            out featureEdgeSourceMesh,
                            out previewAppliedOperationLines);
                        warnings.AddRange(validatedAttemptWarnings);
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        warnings.AddRange(validatedAttemptWarnings.Where(warning => warning.Code == "I-CONTOUR-RECOVERY"));
                        bool recoveredThroughHoles =
                            ValidatedProfileThroughHoleBuilder.TryBuild(
                                part,
                                options.ArcSegments,
                                options.CancellationToken,
                                out ValidatedProfileThroughHoleBuilder.RecoveryResult? recovery,
                                out string recoveryFailure) &&
                            recovery is not null;
                        if (recoveredThroughHoles)
                        {
                            legacyMesh = recovery!.SolidMesh;
                            profileBoundarySourceMesh =
                                UnifiedProfileMeshBuilder.BuildNominal(
                                    part.Header,
                                    options.ArcSegments);
                            // Feature edges come from the topology that is actually
                            // displayed. The separate profile-boundary snapshot remains
                            // nominal stock for validation and dimensional comparisons.
                            featureEdgeSourceMesh = legacyMesh;
                            previewAppliedOperationLines =
                                recovery.AppliedHoleLines.ToHashSet();

                            bool hasUnappliedOperations = part.OperationAccounting.Any(
                                operation => !operation.SourceSpans.Any(span =>
                                    previewAppliedOperationLines.Any(line =>
                                        line >= span.StartLine && line <= span.EndLine)));
                            string primaryFailureSummary = exception.Message
                                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                                .FirstOrDefault() ?? exception.GetType().Name;
                            warnings.Add(new DstvParseWarning
                            {
                                LineNumber = 0,
                                Code = hasUnappliedOperations
                                    ? "VALIDATED-SOLID-PREVIEW-PARTIAL"
                                    : "VALIDATED-SOLID-PREVIEW-RECOVERED",
                                Message =
                                    $"The primary validated-solid path was rejected ({primaryFailureSummary}). " +
                                    $"Recovered {recovery.AppliedHoleLines.Count} unambiguous through-BO " +
                                    "feature(s) as physical openings in a topology-validated nominal-wall " +
                                    "solid. Only those recovered BO source rows are counted as applied; " +
                                    "unapplied operations remain blocked in the disclosure."
                            });
                            warnings.Add(new DstvParseWarning
                            {
                                LineNumber = 0,
                                Code = "VALIDATED-SOLID-PREVIEW",
                                Message =
                                    $"Nominal-wall through-BO recovery passed the closed-manifold gate: " +
                                    $"{recovery.TopologyReport.AcceptedTriangleCount} triangles, " +
                                    $"{recovery.TopologyReport.BoundaryEdgeCount} boundary edges, " +
                                    $"{recovery.TopologyReport.NonManifoldEdgeCount} non-manifold edges."
                            });
                            foreach (string note in recovery.ConstructionNotes)
                            {
                                warnings.Add(new DstvParseWarning
                                {
                                    LineNumber = 0,
                                    Code = note.Contains(
                                        "not recovered",
                                        StringComparison.OrdinalIgnoreCase)
                                        ? "BO-SOLID-RECOVERY-OMITTED"
                                        : "VALIDATED-SOLID-RECOVERY-DETAIL",
                                    Message = note
                                });
                            }

                            int suppressedSourceContourCount =
                                part.OuterBorders.Count +
                                part.InnerBorders.Count +
                                part.Cuts.Count;
                            if (suppressedSourceContourCount > 0)
                            {
                                warnings.Add(new DstvParseWarning
                                {
                                    LineNumber = 0,
                                    Code = "FALLBACK-SOURCE-OVERLAY-SUPPRESSED",
                                    Message =
                                        "Suppressed unapplied source contours from the physical " +
                                        $"overlay (AK={part.OuterBorders.Count}, " +
                                        $"IK={part.InnerBorders.Count}, SC={part.Cuts.Count}). " +
                                        "Only BO entry/exit rings whose openings survived into the " +
                                        "validated solid remain eligible for inspection; " +
                                        "operation accounting distinguishes recovered geometry from " +
                                        "unapplied source intent."
                                });
                            }

                            if (overlayDebug)
                            {
                                OverlayDebugLogger.Write(
                                    $"Validated through-BO recovery profile={part.Header.StCodeProfile} " +
                                    $"applied={recovery.AppliedHoleLines.Count}/{part.Holes.Count} " +
                                    $"primaryFailure={exception} topology={recovery.TopologyReport.ToDiagnosticText()}");
                            }
                        }
                        else
                        {
                            previewAppliedOperationLines = [];
                            if (part.Header.StCodeProfile.Trim().ToUpperInvariant() is "C" or "SO")
                            {
                                try
                                {
                                    legacyMesh = BuildCustomSectionStock(part, options, out _);
                                    previewAppliedOperationLines = part.ProfileSections.SelectMany(r => r.Points.Select(p => p.LineNumber)).ToHashSet();
                                }
                                catch (Exception stockFailure) when (stockFailure is InvalidDataException or ArgumentException or InvalidOperationException)
                                {
                                    legacyMesh = new Mesh();
                                    var malformed = part.Warnings.FirstOrDefault(w => w.Code == "PR-INVALID");
                                    warnings.Add(new DstvParseWarning
                                    {
                                        LineNumber = malformed?.LineNumber ?? part.ProfileSections.FirstOrDefault()?.StartLine ?? 0,
                                        Code = "SECTION-STOCK-UNAVAILABLE",
                                        Message = malformed?.Message ?? stockFailure.Message
                                    });
                                }
                            }
                            else
                            {
                                legacyMesh = UnifiedProfileMeshBuilder.BuildNominal(part.Header, options.ArcSegments);
                            }
                            string stockMessage = legacyMesh.Triangles.Count > 0
                                ? "A coherent nominal section is shown. " : "No solid model is available. ";
                            warnings.Add(new DstvParseWarning
                            {
                                LineNumber = 0,
                                Code = "VALIDATED-SOLID-PREVIEW-BLOCKED",
                                Message =
                                    $"Validated solid feature build was rejected: {exception.Message} " +
                                    $"Nominal-wall through-BO recovery was unavailable: {recoveryFailure} " +
                                    stockMessage + "Unapplied AK, IK, and SC " +
                                    "contours remain available in the source data and operation " +
                                    "diagnostics instead of being drawn as physical model edges."
                            });
                            int suppressedSourceContourCount =
                                part.OuterBorders.Count +
                                part.InnerBorders.Count +
                                part.Cuts.Count;
                            if (suppressedSourceContourCount > 0)
                            {
                                warnings.Add(new DstvParseWarning
                                {
                                    LineNumber = 0,
                                    Code = "FALLBACK-SOURCE-OVERLAY-SUPPRESSED",
                                    Message =
                                        "Suppressed unapplied source contours from the physical " +
                                        $"overlay (AK={part.OuterBorders.Count}, " +
                                        $"IK={part.InnerBorders.Count}, SC={part.Cuts.Count}). " +
                                        "BO entry/exit rings are also suppressed unless their " +
                                        "openings survived into the validated solid."
                                });
                            }

                            profileBoundarySourceMesh = CloneMesh(legacyMesh);
                            featureEdgeSourceMesh = profileBoundarySourceMesh;
                        }
                    }
                }
                else
                {
                    legacyMesh = BuildLegacyProfileMesh(part.Header);
                    profileBoundarySourceMesh = null;
                }

                bool hasRenderableStock = legacyMesh.Vertices.Count >= 3 &&
                    legacyMesh.Triangles.Count >= 3;
                profileBoundarySourceMesh ??= hasRenderableStock
                    ? CloneMesh(legacyMesh)
                    : null;
                featureEdgeSourceMesh ??= profileBoundarySourceMesh;
                if (!hasRenderableStock)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = 0,
                        Code = "PROFILE-PREVIEW-UNSUPPORTED",
                        Message = $"No preview stock generator is available for profile '{part.Header.StCodeProfile}'."
                    });
                }
                List<TriangleFace> legacyHoleWallTriangles = new();
                if (hasRenderableStock &&
                    part.Holes.Count > 0 &&
                    options.LegacyPreviewOperationMode == LegacyPreviewOperationMode.ApproximateTriangleCuts)
                {
                    legacyHoleWallTriangles = ApplyDirectionalHoleCuts(
                        legacyMesh,
                        part.Holes,
                        part.Header,
                        options,
                        warnings,
                        HoleCoordinateMode.LegacyProfile);
                }
                else if (hasRenderableStock &&
                    part.Holes.Count > 0 &&
                    options.LegacyPreviewOperationMode == LegacyPreviewOperationMode.SemanticOverlayOnly)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = 0,
                        Code = "BO-PREVIEW",
                        Message = "Safe preview maps valid BO source boundaries without applying sampled triangle cuts."
                    });
                }

                options.CancellationToken.ThrowIfCancellationRequested();
                List<Polyline3> legacyContourOverlays =
                    hasRenderableStock &&
                    options.LegacyPreviewOperationMode is
                        LegacyPreviewOperationMode.SemanticOverlayOnly or
                        LegacyPreviewOperationMode.ValidatedSolidPreview
                        ? BuildBoundedPreviewContourOverlays(
                            part,
                            part.Header,
                            profileBoundarySourceMesh!,
                            HoleCoordinateMode.LegacyProfile,
                            options,
                            warnings,
                            // Applied AK/IK geometry already contributes edges through the
                            // physical boundary-source mesh. Unapplied fallback AK/IK/SC paths
                            // must not share that VBO: their offset source coordinates create
                            // false diagonals, bowties, and visible/X-ray classification errors
                            // on open profiles. In validated mode, bounded BO rings are admitted
                            // only when operation accounting confirms a physical opening.
                            includeManufacturingIntentContours: false,
                            physicallyAppliedHoleLines: validatedSolidPreview
                                ? previewAppliedOperationLines
                                : null)
                        : hasRenderableStock
                            ? BuildContourOverlays(
                                part,
                                part.Header,
                                legacyMesh,
                                HoleCoordinateMode.LegacyProfile,
                                options)
                            : [];
                options.CancellationToken.ThrowIfCancellationRequested();
                var legacyDisplayedOverlaySourceLines = new HashSet<int>();
                List<Polyline3> legacyMarkingOverlays = hasRenderableStock
                    ? BuildMarkingOverlays(
                        part,
                        part.Header,
                        legacyMesh,
                        HoleCoordinateMode.LegacyProfile,
                        options,
                        warnings,
                        legacyDisplayedOverlaySourceLines)
                    : [];
                AppendTriangleFacesToMesh(legacyMesh, legacyHoleWallTriangles);

                (ImmutableArray<Diagnostic> previewDiagnostics,
                    ImmutableArray<OperationAccountingRecord> previewAccounting) =
                    CreatePreviewOperationEvidence(part, previewAppliedOperationLines);

                var legacyResult = new GeometryBuildResult
                {
                    SolidMesh = legacyMesh,
                    ProfileBoundarySourceMesh = profileBoundarySourceMesh,
                    FeatureEdgeSourceMesh = featureEdgeSourceMesh,
                    Fidelity = hasRenderableStock
                        ? GeometryFidelity.ApproximatePreview
                        : GeometryFidelity.Unsupported,
                    Diagnostics = previewDiagnostics,
                    OperationAccounting = previewAccounting,
                    DisplayedOverlaySourceLines = legacyDisplayedOverlaySourceLines.ToImmutableHashSet(),
                    BuildWarnings = warnings,
                    ContourOverlays = legacyContourOverlays,
                    MarkingOverlays = legacyMarkingOverlays
                };

                if (overlayDebug)
                {
                    OverlayDebugLogger.Write(
                        $"Build done profile={part.Header.StCodeProfile} triangles={legacyResult.SolidMesh.Triangles.Count / 3} " +
                        $"contourPolylines={legacyResult.ContourOverlays.Count} markingPolylines={legacyResult.MarkingOverlays.Count} " +
                        $"warnings={legacyResult.BuildWarnings.Count}");
                }

                return legacyResult;
            }

            Mesh mesh;
            Mesh? bProfileBoundarySourceMesh = null;
            try
            {
                var previewAppliedOperationLines = new HashSet<int>();
                var topologyIntegratedHoles = new HashSet<DstvHoleOperation>();
                int plateWarningStart = warnings.Count;
                mesh = BuildBProfileMesh(
                    part,
                    options,
                    warnings,
                    previewAppliedOperationLines,
                    topologyIntegratedHoles);
                // A rounded or prepared broad-face plate can have an open edge after
                // tessellation. Retry from the same source before applying SC and BO.
                if (options.LegacyPreviewOperationMode == LegacyPreviewOperationMode.ValidatedSolidPreview &&
                    part.OuterBorders.Count + part.InnerBorders.Count > 0 &&
                    !RequiresPlanarPlateContours(part) &&
                    !PrintableMeshTopologyValidator.Validate(mesh, cancellationToken: options.CancellationToken).IsPrintable)
                {
                    var resolvedLines = new HashSet<int>();
                    var resolvedHoles = new HashSet<DstvHoleOperation>();
                    var alternativeWarnings = new List<DstvParseWarning>();
                    try
                    {
                        mesh = BuildPlanarPlateContours(part, options, alternativeWarnings, resolvedLines, resolvedHoles);
                        previewAppliedOperationLines = resolvedLines;
                        topologyIntegratedHoles = resolvedHoles;
                        warnings.RemoveRange(plateWarningStart, warnings.Count - plateWarningStart);
                        warnings.AddRange(alternativeWarnings);
                    }
                    catch (InvalidDataException failure)
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            Code = "PLATE-CONTOUR-TOPOLOGY",
                            LineNumber = part.OuterBorders.Concat(part.InnerBorders).First().StartLine,
                            Message = $"The plate contour shell failed validation and visual exchange preflight is required. {failure.Message}"
                        });
                    }
                }
                ApplyCutPlanes(
                    part.Cuts,
                    part.Header,
                    mesh,
                    warnings,
                    previewAppliedOperationLines);
                // Preserve AK/IK/SC boundaries, but capture them before directional-hole
                // refinement can turn the display mesh into dense triangle soup.
                bProfileBoundarySourceMesh = CloneMesh(mesh);

                double plateThickness = ResolvePlateThickness(part.Header);
                List<DstvHoleOperation> directionalHoles = part.Holes
                    .Where(hole =>
                        !topologyIntegratedHoles.Contains(hole) &&
                        (hole.Face is DstvFace.Top or DstvFace.Bottom ||
                         (hole.Face is DstvFace.Front or DstvFace.Behind &&
                          hole.Depth > 0 &&
                          hole.Depth < plateThickness)))
                    .ToList();

                List<TriangleFace> bProfileHoleWallTriangles = new();
                if (directionalHoles.Count > 0)
                {
                    bProfileHoleWallTriangles = ApplyDirectionalHoleCuts(
                        mesh,
                        directionalHoles,
                        part.Header,
                        options,
                        warnings,
                        HoleCoordinateMode.BProfile,
                        previewAppliedOperationLines);
                }

                List<Polyline3> contourOverlays = BuildContourOverlays(
                    part,
                    part.Header,
                    mesh,
                    HoleCoordinateMode.BProfile,
                    options,
                    topologyIntegratedHoles);
                var plateDisplayedOverlaySourceLines = new HashSet<int>();
                List<Polyline3> markingOverlays = BuildMarkingOverlays(
                    part,
                    part.Header,
                    mesh,
                    HoleCoordinateMode.BProfile,
                    options,
                    warnings,
                    plateDisplayedOverlaySourceLines);
                AppendTriangleFacesToMesh(mesh, bProfileHoleWallTriangles);

                var result = new GeometryBuildResult
                {
                    SolidMesh = mesh,
                    ProfileBoundarySourceMesh = bProfileBoundarySourceMesh,
                    FeatureEdgeSourceMesh = bProfileBoundarySourceMesh,
                    Fidelity = GeometryFidelity.ApproximatePreview,
                    BuildWarnings = warnings,
                    ContourOverlays = contourOverlays,
                    MarkingOverlays = markingOverlays
                };

                (ImmutableArray<Diagnostic> previewDiagnostics,
                    ImmutableArray<OperationAccountingRecord> previewAccounting) =
                    CreatePreviewOperationEvidence(
                        part,
                        previewAppliedOperationLines);
                result = new GeometryBuildResult
                {
                    SolidMesh = result.SolidMesh,
                    ProfileBoundarySourceMesh = result.ProfileBoundarySourceMesh,
                    FeatureEdgeSourceMesh = result.FeatureEdgeSourceMesh,
                    Fidelity = result.Fidelity,
                    Diagnostics = previewDiagnostics,
                    OperationAccounting = previewAccounting,
                    DisplayedOverlaySourceLines = plateDisplayedOverlaySourceLines.ToImmutableHashSet(),
                    ContourOverlays = result.ContourOverlays,
                    MarkingOverlays = result.MarkingOverlays,
                    BuildWarnings = result.BuildWarnings
                };

                if (overlayDebug)
                {
                    OverlayDebugLogger.Write(
                        $"Build done profile={part.Header.StCodeProfile} triangles={result.SolidMesh.Triangles.Count / 3} " +
                        $"contourPolylines={result.ContourOverlays.Count} markingPolylines={result.MarkingOverlays.Count} " +
                        $"warnings={result.BuildWarnings.Count}");
                }

                return result;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (part.OuterBorders.Count != 0 || part.InnerBorders.Count != 0)
                {
                    string reason = ex.Message.Split(['\r','\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? ex.Message;
                    foreach (var block in part.OuterBorders.Concat(part.InnerBorders))
                        warnings.Add(new DstvParseWarning { LineNumber = block.StartLine, Code = "CONTOUR-UNRESOLVED",
                            Message = $"Nominal plate shown. The contour assembly could not be displayed. {reason}" });
                    mesh = BuildBProfileMesh(new DstvPartModel { Header = part.Header }, options, [], new HashSet<int>(), new HashSet<DstvHoleOperation>());
                }
                else
                {
                    warnings.Add(new DstvParseWarning { Code = "GEOM", Message = $"Feature build failed, fallback mesh used: {ex.Message}" });
                    mesh = BuildLegacyProfileMesh(part.Header);
                }
                bProfileBoundarySourceMesh = CloneMesh(mesh);
            }

            var displayedOverlaySourceLines = new HashSet<int>();
            List<Polyline3> fallbackMarkingOverlays = BuildMarkingOverlays(
                part,
                part.Header,
                mesh,
                HoleCoordinateMode.BProfile,
                options,
                warnings,
                displayedOverlaySourceLines);
            (ImmutableArray<Diagnostic> fallbackDiagnostics,
                ImmutableArray<OperationAccountingRecord> fallbackAccounting) =
                CreatePreviewOperationEvidence(part);
            var fallbackResult = new GeometryBuildResult
            {
                SolidMesh = mesh,
                ProfileBoundarySourceMesh = bProfileBoundarySourceMesh,
                FeatureEdgeSourceMesh = bProfileBoundarySourceMesh,
                Fidelity = GeometryFidelity.ApproximatePreview,
                Diagnostics = fallbackDiagnostics,
                OperationAccounting = fallbackAccounting,
                DisplayedOverlaySourceLines = displayedOverlaySourceLines.ToImmutableHashSet(),
                BuildWarnings = warnings,
                ContourOverlays = [],
                MarkingOverlays = fallbackMarkingOverlays
            };

            if (overlayDebug)
            {
                OverlayDebugLogger.Write(
                    $"Build done profile={part.Header.StCodeProfile} triangles={fallbackResult.SolidMesh.Triangles.Count / 3} " +
                    $"contourPolylines={fallbackResult.ContourOverlays.Count} markingPolylines={fallbackResult.MarkingOverlays.Count} " +
                    $"warnings={fallbackResult.BuildWarnings.Count}");
            }

            return fallbackResult;
        }

        private static List<Polyline3> BuildBoundedPreviewContourOverlays(
            DstvPartModel part,
            Headerizer header,
            Mesh nominalStock,
            HoleCoordinateMode coordinateMode,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings,
            bool includeManufacturingIntentContours,
            IReadOnlySet<int>? physicallyAppliedHoleLines = null)
        {
            options.CancellationToken.ThrowIfCancellationRequested();

            // Generate each source hole independently from its descriptor. This guarantees
            // that one successfully mapped BO row cannot suppress another row's overlay,
            // while avoiding the globally subdivided cut mesh that caused the UI freeze.
            var overlays = new List<Polyline3>(
                part.Holes.Count * 2 +
                part.OuterBorders.Count +
                part.InnerBorders.Count);
            List<TriangleFace> triangles = ExtractTriangleSoup(nominalStock);
            int ringSegments = Math.Clamp(options.ArcSegments * 2, 24, 96);
            int boPolylineCount = 0;
            int suppressedUnappliedHoleCount = 0;
            foreach (DstvHoleOperation hole in part.Holes)
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                if (physicallyAppliedHoleLines is not null &&
                    !physicallyAppliedHoleLines.Contains(hole.LineNumber))
                {
                    suppressedUnappliedHoleCount++;
                    continue;
                }

                if (!TryCreateHoleCutDescriptor(
                        hole,
                        header,
                        coordinateMode,
                        triangles,
                        out HoleCutDescriptor descriptor,
                        out string mappingFailure))
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = hole.LineNumber,
                        Code = "BO-OVERLAY-OMITTED",
                        Message =
                            "Bounded BO source-intent evidence could not be mapped: " +
                            mappingFailure
                    });
                    continue;
                }

                int countBeforeHole = overlays.Count;
                AddDescriptorRing(overlays, descriptor, descriptor.EntryCoord, ringSegments);
                if (descriptor.Depth > Epsilon)
                {
                    float exitCoord = descriptor.EntrySign > 0
                        ? descriptor.EntryCoord - descriptor.Depth
                        : descriptor.EntryCoord + descriptor.Depth;
                    if (Math.Abs(exitCoord - descriptor.EntryCoord) > Epsilon)
                    {
                        AddDescriptorRing(overlays, descriptor, exitCoord, ringSegments);
                    }
                }

                boPolylineCount += overlays.Count - countBeforeHole;
            }

            if (suppressedUnappliedHoleCount > 0)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = 0,
                    Code = "UNAPPLIED-BO-OVERLAY-SUPPRESSED",
                    Message =
                        $"Suppressed {suppressedUnappliedHoleCount} BO source " +
                        "contour(s) because the corresponding opening was not " +
                        "recorded as applied in the displayed validated solid."
                });
            }

            if (includeManufacturingIntentContours)
            {
                int akPolylineCount = AppendBoundedSourceContourOverlays(
                    overlays,
                    part.OuterBorders,
                    header,
                    coordinateMode,
                    options,
                    warnings);
                int ikPolylineCount = AppendBoundedSourceContourOverlays(
                    overlays,
                    part.InnerBorders,
                    header,
                    coordinateMode,
                    options,
                    warnings);
                int scPolylineCount = AppendBoundedCutPlaneOverlays(
                    overlays,
                    part.Cuts,
                    header,
                    coordinateMode,
                    triangles,
                    options,
                    warnings);
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = 0,
                    Code = "SOURCE-INTENT-OVERLAY-EVIDENCE",
                    Message =
                        "Generated bounded source-intent polyline evidence: " +
                        $"BO={boPolylineCount}, AK={akPolylineCount}, " +
                        $"IK={ikPolylineCount}, SC={scPolylineCount}."
                });
            }

            return overlays;
        }

        private static int AppendBoundedSourceContourOverlays(
            ICollection<Polyline3> overlays,
            IReadOnlyList<DstvContourBlock> blocks,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings)
        {
            int appended = 0;
            int arcSegments = Math.Clamp(options.ArcSegments, 8, 96);
            float length = header.NbLength > 0 ? header.NbLength : 0f;
            foreach (DstvContourBlock block in blocks)
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                List<IGrouping<DstvFace, DstvContourPoint>> faceGroups = block.Points
                    .Where(point => point.Face != DstvFace.Unknown)
                    .GroupBy(point => point.Face)
                    .ToList();
                if (faceGroups.Count == 0)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = block.StartLine,
                        Code = $"{block.Code}-OVERLAY-OMITTED",
                        Message =
                            "Bounded source-intent contour evidence has no supported " +
                            "physical face mapping."
                    });
                    continue;
                }

                foreach (IGrouping<DstvFace, DstvContourPoint> faceGroup in faceGroups)
                {
                    List<DstvContourPoint> facePoints = faceGroup.ToList();
                    List<Vector2> ring = ExpandRawContour(
                        block.Code,
                        facePoints,
                        arcSegments,
                        warnings);
                    if (ring.Count < 3 ||
                        ring.Any(point =>
                            !float.IsFinite(point.X) ||
                            !float.IsFinite(point.Y)) ||
                        !TryCreateBoundedSourceFacePlacement(
                            faceGroup.Key,
                            header,
                            coordinateMode,
                            out PlanePlacement placement))
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = block.StartLine,
                            Code = $"{block.Code}-OVERLAY-OMITTED",
                            Message =
                                $"Bounded source-intent contour evidence for face " +
                                $"{faceGroup.Key} could not be mapped."
                        });
                        continue;
                    }

                    float faceSpan = faceGroup.Key is DstvFace.Front or DstvFace.Behind
                        ? header.NbProfileHeight
                        : ResolveTopBottomSpan(header, coordinateMode);
                    if (length <= Epsilon || faceSpan <= Epsilon)
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = block.StartLine,
                            Code = $"{block.Code}-OVERLAY-OMITTED",
                            Message =
                                "Bounded source-intent contour evidence has no finite " +
                                "nominal face domain."
                        });
                        continue;
                    }

                    List<Vector2> faceDomain = BuildDefaultOuter(length, faceSpan);
                    List<List<Vector2>> boundedPaths;
                    bool wasClipped;
                    if (IsPolylineInsideMaterialDomain(ring, closed: true, faceDomain))
                    {
                        boundedPaths = new List<List<Vector2>> { ring };
                        wasClipped = false;
                    }
                    else
                    {
                        boundedPaths = ClipPolylineToMaterialDomain(
                            ring,
                            closed: true,
                            faceDomain);
                        wasClipped = true;
                    }

                    if (boundedPaths.Count == 0)
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = block.StartLine,
                            Code = $"{block.Code}-OVERLAY-OMITTED",
                            Message =
                                $"Source contour on face {faceGroup.Key} does not " +
                                "intersect the bounded nominal face domain."
                        });
                        continue;
                    }

                    foreach (List<Vector2> path in boundedPaths)
                    {
                        if (path.Count < 2)
                        {
                            continue;
                        }

                        overlays.Add(new Polyline3
                        {
                            Closed = !wasClipped && path.Count >= 3,
                            Points = path
                                .Select(point => placement.PointAt(
                                    point.X,
                                    point.Y,
                                    MarkingSurfaceOffset))
                                .ToList()
                        });
                        appended++;
                    }
                }
            }

            return appended;
        }

        private static bool TryCreateBoundedSourceFacePlacement(
            DstvFace face,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            out PlanePlacement placement)
        {
            placement = default;
            var originProbe = new DstvHoleOperation
            {
                Face = face,
                X = 0,
                Y = 0,
                Diameter = 1
            };
            if (!TryResolveHoleMapping(
                    originProbe,
                    header,
                    coordinateMode,
                    out HoleAxis axis,
                    out int entrySign,
                    out float originA,
                    out float originB) ||
                !TryGetMarkingAxes(
                    coordinateMode,
                    axis,
                    entrySign,
                    0f,
                    out Vector3 axisX,
                    out Vector3 axisY))
            {
                return false;
            }

            float faceCoordinate =
                coordinateMode == HoleCoordinateMode.LegacyProfile &&
                TryResolvePreferredLegacyFacePlane(
                    header,
                    axis,
                    entrySign,
                    out float semanticCoordinate)
                    ? semanticCoordinate
                    : ResolveNominalFaceEntryCoordinate(header, axis, entrySign);
            if (!float.IsFinite(faceCoordinate))
            {
                return false;
            }

            Vector3 origin = ComposePointFromMapping(
                coordinateMode,
                axis,
                faceCoordinate,
                originA,
                originB);
            Vector3 normal = GetAxisVector(axis) * entrySign;
            if (coordinateMode == HoleCoordinateMode.LegacyProfile &&
                TryPlanarContourFrame(header, face, out var boundedFrame))
                axisY *= boundedFrame.SignQ;
            placement = new PlanePlacement(origin, axisX, axisY, normal);
            return true;
        }

        private static int AppendBoundedCutPlaneOverlays(
            ICollection<Polyline3> overlays,
            IReadOnlyList<DstvCutPlaneOperation> cuts,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            IReadOnlyList<TriangleFace> triangles,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings)
        {
            const int maximumSegmentsPerCut = 4_096;
            const float planeTolerance = 1e-4f;
            int appended = 0;
            foreach (DstvCutPlaneOperation cut in cuts)
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                Vector3 sourcePoint = new(
                    (float)cut.PointX,
                    (float)cut.PointY,
                    (float)cut.PointZ);
                Vector3 sourceNormal = new(
                    (float)cut.NormalX,
                    (float)cut.NormalY,
                    (float)cut.NormalZ);
                if (!IsFinite(sourcePoint) ||
                    !IsFinite(sourceNormal) ||
                    sourceNormal.LengthSquared() <= Epsilon)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = cut.LineNumber,
                        Code = "SC-OVERLAY-OMITTED",
                        Message =
                            "Bounded SC source-intent evidence requires a finite, " +
                            "non-zero plane normal."
                    });
                    continue;
                }

                Vector3 planePoint = MapPiecePointToWorld(
                    sourcePoint,
                    header,
                    coordinateMode);
                Vector3 planeNormal = coordinateMode == HoleCoordinateMode.BProfile
                    ? sourceNormal
                    : new Vector3(
                        sourceNormal.Y,
                        sourceNormal.Z,
                        sourceNormal.X);
                if (!IsFinite(planePoint) ||
                    !IsFinite(planeNormal) ||
                    planeNormal.LengthSquared() <= Epsilon)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = cut.LineNumber,
                        Code = "SC-OVERLAY-OMITTED",
                        Message =
                            "Bounded SC source-intent evidence could not map the " +
                            "source plane into preview coordinates."
                    });
                    continue;
                }

                planeNormal = Vector3.Normalize(planeNormal);
                var segments =
                    new Dictionary<ContourEdgeKey, (Vector3 A, Vector3 B)>();
                foreach (TriangleFace triangle in triangles)
                {
                    options.CancellationToken.ThrowIfCancellationRequested();
                    float da = Vector3.Dot(triangle.A - planePoint, planeNormal);
                    float db = Vector3.Dot(triangle.B - planePoint, planeNormal);
                    float dc = Vector3.Dot(triangle.C - planePoint, planeNormal);
                    if (Math.Abs(da) <= planeTolerance &&
                        Math.Abs(db) <= planeTolerance &&
                        Math.Abs(dc) <= planeTolerance)
                    {
                        continue;
                    }

                    var intersections = new List<Vector3>(3);
                    AppendPlaneEdgeIntersection(
                        intersections,
                        triangle.A,
                        da,
                        triangle.B,
                        db,
                        planeTolerance);
                    AppendPlaneEdgeIntersection(
                        intersections,
                        triangle.B,
                        db,
                        triangle.C,
                        dc,
                        planeTolerance);
                    AppendPlaneEdgeIntersection(
                        intersections,
                        triangle.C,
                        dc,
                        triangle.A,
                        da,
                        planeTolerance);
                    if (intersections.Count < 2 ||
                        !TrySelectFarthestPair(
                            intersections,
                            out Vector3 segmentA,
                            out Vector3 segmentB) ||
                        Vector3.DistanceSquared(segmentA, segmentB) <=
                            planeTolerance * planeTolerance)
                    {
                        continue;
                    }

                    segments.TryAdd(
                        ContourEdgeKey.Create(segmentA, segmentB),
                        (segmentA, segmentB));
                    if (segments.Count >= maximumSegmentsPerCut)
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = cut.LineNumber,
                            Code = "SC-OVERLAY-TRUNCATED",
                            Message =
                                $"Bounded SC source-intent evidence reached the " +
                                $"{maximumSegmentsPerCut} segment safety limit."
                        });
                        break;
                    }
                }

                if (segments.Count == 0)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = cut.LineNumber,
                        Code = "SC-OVERLAY-OMITTED",
                        Message =
                            "The SC source plane does not intersect the bounded " +
                            "nominal preview stock."
                    });
                    continue;
                }

                foreach ((Vector3 a, Vector3 b) in segments.Values)
                {
                    overlays.Add(new Polyline3
                    {
                        Closed = false,
                        Points = new List<Vector3> { a, b }
                    });
                    appended++;
                }
            }

            return appended;
        }

        private static void AppendPlaneEdgeIntersection(
            ICollection<Vector3> intersections,
            Vector3 a,
            float distanceA,
            Vector3 b,
            float distanceB,
            float tolerance)
        {
            if (Math.Abs(distanceA) <= tolerance)
            {
                AddUniquePoint(intersections, a, tolerance);
            }

            if (Math.Abs(distanceB) <= tolerance)
            {
                AddUniquePoint(intersections, b, tolerance);
            }

            bool crosses =
                (distanceA < -tolerance && distanceB > tolerance) ||
                (distanceA > tolerance && distanceB < -tolerance);
            if (!crosses)
            {
                return;
            }

            float denominator = distanceA - distanceB;
            if (Math.Abs(denominator) <= tolerance)
            {
                return;
            }

            float parameter = Math.Clamp(distanceA / denominator, 0f, 1f);
            AddUniquePoint(
                intersections,
                a + (b - a) * parameter,
                tolerance);
        }

        private static void AddUniquePoint(
            ICollection<Vector3> points,
            Vector3 candidate,
            float tolerance)
        {
            float toleranceSquared = tolerance * tolerance;
            if (points.Any(point =>
                    Vector3.DistanceSquared(point, candidate) <= toleranceSquared))
            {
                return;
            }

            points.Add(candidate);
        }

        private static bool TrySelectFarthestPair(
            IReadOnlyList<Vector3> points,
            out Vector3 first,
            out Vector3 second)
        {
            first = Vector3.Zero;
            second = Vector3.Zero;
            float greatestDistanceSquared = 0f;
            for (int left = 0; left < points.Count; left++)
            {
                for (int right = left + 1; right < points.Count; right++)
                {
                    float distanceSquared =
                        Vector3.DistanceSquared(points[left], points[right]);
                    if (distanceSquared <= greatestDistanceSquared)
                    {
                        continue;
                    }

                    greatestDistanceSquared = distanceSquared;
                    first = points[left];
                    second = points[right];
                }
            }

            return greatestDistanceSquared > 0f;
        }

        private static bool IsFinite(Vector3 point) =>
            float.IsFinite(point.X) &&
            float.IsFinite(point.Y) &&
            float.IsFinite(point.Z);

        private static void AddDescriptorRing(
            ICollection<Polyline3> overlays,
            HoleCutDescriptor descriptor,
            float planeCoord,
            int ringSegments)
        {
            List<Vector2> ring = BuildDescriptorFootprintRing(descriptor, planeCoord, ringSegments);
            if (ring.Count < 3)
            {
                return;
            }

            overlays.Add(new Polyline3
            {
                Closed = true,
                SourceLine = descriptor.Hole.LineNumber,
                Points = ring
                    .Select(point => ComposePointFromFootprintAndAxis(
                        descriptor.CoordinateMode,
                        descriptor.Axis,
                        planeCoord,
                        point.X,
                        point.Y))
                    .ToList()
            });
        }

        private static (
            ImmutableArray<Diagnostic> Diagnostics,
            ImmutableArray<OperationAccountingRecord> Accounting) CreatePreviewOperationEvidence(
                DstvPartModel part,
                IReadOnlySet<int>? previewAppliedOperationLines = null)
        {
            var diagnostics = part.Diagnostics.ToBuilder();
            var accounting = ImmutableArray.CreateBuilder<OperationAccountingRecord>(
                part.OperationAccounting.Length);
            previewAppliedOperationLines ??= new HashSet<int>();

            foreach (OperationAccountingRecord operation in part.OperationAccounting)
            {
                bool representedInPreview = operation.SourceSpans.Any(span =>
                    previewAppliedOperationLines.Any(line =>
                        line >= span.StartLine && line <= span.EndLine));
                if (representedInPreview)
                {
                    var previewAppliedDiagnostic = new Diagnostic(
                        "DSTV-PREVIEW-OPERATION-APPLIED-APPROXIMATELY",
                        DiagnosticSeverity.BlockingError,
                        DiagnosticStage.Geometry,
                        $"Operation {operation.SourceFeatureId} is represented wholly or " +
                        "partially in the topology-gated beta preview mesh, but it has not " +
                        "passed canonical semantic and dimensional certification.",
                        "The reference mesh contains this source-linked preview feature, while " +
                        "qualifiers such as preparations or analytic curvature may remain unresolved.",
                        "Review the feature disclosure and verify the beta mesh in the intended " +
                        "viewer or slicer.",
                        operation.SourceSpans[0],
                        operation.SourceFeatureId,
                        rawValue: operation.SemanticKind);
                    diagnostics.Add(previewAppliedDiagnostic);
                    accounting.Add(OperationAccountingRecord.PreviewApplied(
                        operation.SourceFeatureId,
                        operation.SourceSpans,
                        operation.SemanticKind,
                        [$"preview-solid:{operation.SourceFeatureId}"],
                        previewAppliedDiagnostic));
                    continue;
                }

                if (operation.Status == OperationAccountingStatus.Blocked &&
                    operation.Diagnostic is { IsBlocking: true })
                {
                    accounting.Add(operation);
                    continue;
                }

                var diagnostic = new Diagnostic(
                    "DSTV-PREVIEW-OPERATION-NOT-APPLIED",
                    DiagnosticSeverity.BlockingError,
                    DiagnosticStage.Geometry,
                    $"Operation {operation.SourceFeatureId} was not applied to the solid display mesh; its source definition remains available in the source data and operation disclosure.",
                    "The beta model export and physical viewport overlay omit this unapplied operation; its source definition remains available in the operation disclosure.",
                    "Review the operation disclosure and compare the display model with the source NC1 program.",
                    operation.SourceSpans[0],
                    operation.SourceFeatureId,
                    rawValue: operation.SemanticKind);
                diagnostics.Add(diagnostic);
                accounting.Add(OperationAccountingRecord.Blocked(
                    operation.SourceFeatureId,
                    operation.SourceSpans,
                    operation.SemanticKind,
                    diagnostic));
            }

            return (
                diagnostics
                    .Distinct()
                    .OrderBy(diagnostic => diagnostic.SourceSpan?.StartLine ?? int.MaxValue)
                    .ThenBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)
                    .ToImmutableArray(),
                accounting.ToImmutable());
        }

        private static Mesh CloneMesh(Mesh source)
        {
            var clone = new Mesh
            {
                Vertices = new List<Vector3>(source.Vertices),
                Indices = new List<int>(source.Indices)
            };
            clone.Triangles.AddRange(source.Triangles);
            return clone;
        }

        private static Mesh BuildBProfileMesh(
            DstvPartModel part,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings,
            ISet<int> previewAppliedOperationLines,
            ISet<DstvHoleOperation> topologyIntegratedHoles)
        {
            if (RequiresPlanarPlateContours(part))
            {
                return BuildPlanarPlateContours(part, options, warnings, previewAppliedOperationLines, topologyIntegratedHoles);
            }
            Headerizer header = part.Header;
            bool overlayDebug = OverlayDebugLogger.ShouldLogProfile(header.StCodeProfile);
            double length = header.NbLength > 0 ? header.NbLength : 1.0;
            double height = header.NbProfileHeight > 0 ? header.NbProfileHeight : 1.0;
            double thickness = ResolvePlateThickness(header);
            var integratedOperationLines = new HashSet<int>();

            List<Vector2> outerRing = BuildDefaultOuter(length, height);
            List<Vector2> outerTopRing = outerRing;
            List<Vector2> outerBottomRing = outerRing;
            ExpandedContour? expandedOuter = null;
            DstvContourBlock? appliedOuterContour = null;

            List<DstvContourBlock> outerCandidates = part.OuterBorders
                .Where(block => block.Points.Any(p => p.Face is DstvFace.Front or DstvFace.Behind))
                .ToList();

            if (outerCandidates.Count > 0)
            {
                expandedOuter = ExpandContourWithEdgePrep(outerCandidates[0], options.ArcSegments, warnings, (float)thickness);
                outerRing = expandedOuter.Ring;
                appliedOuterContour = outerCandidates[0];
                if (outerCandidates.Count > 1)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = outerCandidates[1].StartLine,
                        Code = "AK",
                        Message = "Multiple AK blocks found. Only the first front/back contour is applied."
                    });
                }
            }

            var holeRingsTop = new List<List<Vector2>>();
            var holeRingsBottom = new List<List<Vector2>>();
            var stagedHoleSurfaces = new List<BProfileStagedHoleSurface>();
            var stagedHoleOperationLines = new HashSet<int>();
            var stagedHoleOperations = new HashSet<DstvHoleOperation>();
            List<BProfileCountersinkGroup> countersinkGroups =
                FindBProfileCountersinkGroups(part.Holes, thickness);
            var countersinkGroupByOperation = new Dictionary<DstvHoleOperation, BProfileCountersinkGroup>();
            foreach (BProfileCountersinkGroup group in countersinkGroups)
            {
                countersinkGroupByOperation[group.Countersink] = group;
                countersinkGroupByOperation[group.Core] = group;
            }
            var appliedCountersinkGroups = new HashSet<DstvHoleOperation>();
            var rejectedCountersinkGroups = new HashSet<DstvHoleOperation>();
            IReadOnlyList<Vector2> materialDomain = outerRing.Count >= 3
                ? outerRing
                : BuildDefaultOuter(length, height);
            foreach (DstvContourBlock inner in part.InnerBorders)
            {
                if (!inner.Points.Any(p => p.Face is DstvFace.Front or DstvFace.Behind))
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = inner.StartLine,
                        Code = "IK",
                        Message = "Only front/back IK contours are supported for profile B in this version."
                    });
                    continue;
                }

                List<Vector2> ring = ExpandContour(inner, options.ArcSegments, warnings);
                if (ring.Count >= 3 &&
                    IsPolylineInsideMaterialDomain(
                        ring,
                        closed: true,
                        materialDomain))
                {
                    holeRingsTop.Add(ring);
                    holeRingsBottom.Add(new List<Vector2>(ring));
                    AddContourOperationLines(integratedOperationLines, inner);
                    continue;
                }

                warnings.Add(new DstvParseWarning
                {
                    LineNumber = inner.StartLine,
                    Code = "IK",
                    Message =
                        "IK contour was skipped because it did not form a bounded opening " +
                        "inside the applied B-profile material domain."
                });
            }

            int circleSegments = Math.Max(8, options.ArcSegments);
            foreach (DstvHoleOperation hole in part.Holes)
            {
                if (countersinkGroupByOperation.TryGetValue(
                        hole,
                        out BProfileCountersinkGroup countersinkGroup))
                {
                    DstvHoleOperation groupKey = countersinkGroup.Countersink;
                    if (appliedCountersinkGroups.Contains(groupKey))
                    {
                        continue;
                    }

                    if (!rejectedCountersinkGroups.Contains(groupKey))
                    {
                        List<Vector2> entryRing = BuildCircleRing(
                            (float)countersinkGroup.Countersink.X,
                            (float)countersinkGroup.Countersink.Y,
                            (float)(countersinkGroup.Countersink.Diameter * 0.5),
                            circleSegments);
                        List<Vector2> coreRing = BuildCircleRing(
                            (float)countersinkGroup.Core.X,
                            (float)countersinkGroup.Core.Y,
                            (float)(countersinkGroup.Core.Diameter * 0.5),
                            circleSegments);
                        bool stagedFootprintIsValid =
                            entryRing.Count >= 3 &&
                            coreRing.Count == entryRing.Count &&
                            IsPolylineInsideMaterialDomain(
                                entryRing,
                                closed: true,
                                materialDomain) &&
                            IsPolylineInsideMaterialDomain(
                                coreRing,
                                closed: true,
                                materialDomain);
                        if (stagedFootprintIsValid)
                        {
                            int stagedHoleIndex = holeRingsTop.Count;
                            if (countersinkGroup.Countersink.Face == DstvFace.Front)
                            {
                                holeRingsTop.Add(entryRing);
                                holeRingsBottom.Add(coreRing);
                            }
                            else
                            {
                                holeRingsTop.Add(coreRing);
                                holeRingsBottom.Add(entryRing);
                            }

                            stagedHoleSurfaces.Add(new BProfileStagedHoleSurface(
                                stagedHoleIndex,
                                countersinkGroup.Countersink.Face,
                                (float)countersinkGroup.Countersink.Depth));
                            stagedHoleOperations.Add(countersinkGroup.Countersink);
                            stagedHoleOperations.Add(countersinkGroup.Core);
                            if (countersinkGroup.Countersink.LineNumber > 0)
                            {
                                stagedHoleOperationLines.Add(
                                    countersinkGroup.Countersink.LineNumber);
                            }

                            if (countersinkGroup.Core.LineNumber > 0)
                            {
                                stagedHoleOperationLines.Add(
                                    countersinkGroup.Core.LineNumber);
                            }

                            appliedCountersinkGroups.Add(groupKey);
                            continue;
                        }

                        rejectedCountersinkGroups.Add(groupKey);
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = countersinkGroup.Countersink.LineNumber,
                            Code = "BO",
                            Message =
                                "Coaxial countersink/core stages were not integrated because " +
                                "their footprint does not lie inside the applied B-profile " +
                                "material domain. The directional preview path remains available."
                        });
                    }
                }

                if (hole.Face is DstvFace.Top or DstvFace.Bottom)
                {
                    continue;
                }

                if (hole.Face is not (DstvFace.Front or DstvFace.Behind))
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = hole.LineNumber,
                        Code = "BO",
                        Message = "Only front/back BO operations are applied for profile B in this version."
                    });
                    continue;
                }

                if (!double.IsFinite(hole.X) ||
                    !double.IsFinite(hole.Y) ||
                    !double.IsFinite(hole.Diameter) ||
                    hole.Diameter <= Epsilon ||
                    !double.IsFinite(hole.Depth) ||
                    hole.Depth < 0d ||
                    hole.SlotLength is double slotLength &&
                        (!double.IsFinite(slotLength) || slotLength <= Epsilon) ||
                    hole.SlotWidth is double slotWidth &&
                        !double.IsFinite(slotWidth) ||
                    hole.Angle is double angle &&
                        !double.IsFinite(angle))
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = hole.LineNumber,
                        Code = "BO",
                        Message = "BO operation was skipped because its physical descriptor is non-finite or non-positive."
                    });
                    continue;
                }

                if (hole.Depth > 0 && hole.Depth < thickness)
                {
                    if (!hole.IsCountersink)
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = hole.LineNumber,
                            Code = "BO",
                            Message = "Blind holes are rendered with directional BO cuts in this version."
                        });
                    }

                    continue;
                }

                List<Vector2> holeRing = hole.SlotLength.HasValue
                    ? BuildSlotRing(
                        (float)hole.X,
                        (float)hole.Y,
                        (float)hole.Diameter,
                        (float)hole.SlotLength.Value,
                        (float)(hole.SlotWidth ?? 0d),
                        (float)(hole.Angle ?? 0d),
                        circleSegments)
                    : BuildCircleRing(
                        (float)hole.X,
                        (float)hole.Y,
                        (float)(hole.Diameter * 0.5),
                        circleSegments);
                if (!IsPolylineInsideMaterialDomain(
                        holeRing,
                        closed: true,
                        materialDomain))
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = hole.LineNumber,
                        Code = "BO",
                        Message =
                            "BO operation was skipped because its footprint does not lie " +
                            "inside the applied B-profile material domain."
                    });
                    continue;
                }

                holeRingsTop.Add(holeRing);
                holeRingsBottom.Add(new List<Vector2>(holeRing));
                if (hole.LineNumber > 0)
                {
                    integratedOperationLines.Add(hole.LineNumber);
                }
            }

            if (outerRing.Count < 3)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = 0,
                    Code = "AK",
                    Message = "Outer contour is invalid. Falling back to default plate rectangle."
                });
                outerRing = BuildDefaultOuter(length, height);
                outerTopRing = outerRing;
                outerBottomRing = outerRing;
                expandedOuter = null;
                appliedOuterContour = null;
            }
            else
            {
                outerTopRing = outerRing;
                outerBottomRing = outerRing;
            }

            if (expandedOuter is not null &&
                expandedOuter.EdgePreparations.Count == outerRing.Count &&
                TryBuildBeveledSurfaceRings(
                    outerRing,
                    expandedOuter.EdgePreparations,
                    warnings,
                    outerCandidates[0].StartLine,
                    out List<Vector2> beveledTop,
                    out List<Vector2> beveledBottom))
            {
                outerTopRing = beveledTop;
                outerBottomRing = beveledBottom;
                if (overlayDebug)
                {
                    int topPrepEdges = expandedOuter.EdgePreparations.Count(prep => prep.TopInset > Epsilon);
                    int bottomPrepEdges = expandedOuter.EdgePreparations.Count(prep => prep.BottomInset > Epsilon);
                    float maxTopInset = expandedOuter.EdgePreparations.Count > 0
                        ? expandedOuter.EdgePreparations.Max(prep => prep.TopInset)
                        : 0f;
                    float maxBottomInset = expandedOuter.EdgePreparations.Count > 0
                        ? expandedOuter.EdgePreparations.Max(prep => prep.BottomInset)
                        : 0f;

                    OverlayDebugLogger.Write(
                        $"BProfile bevelPrep applied startLine={outerCandidates[0].StartLine} outerPoints={outerRing.Count} " +
                        $"topPrepEdges={topPrepEdges} bottomPrepEdges={bottomPrepEdges} " +
                        $"maxTopInset={maxTopInset:F3} maxBottomInset={maxBottomInset:F3} " +
                        $"topRingPoints={outerTopRing.Count} bottomRingPoints={outerBottomRing.Count}");
                }
            }
            else if (expandedOuter is not null && expandedOuter.EdgePreparations.Count != outerRing.Count)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = outerCandidates[0].StartLine,
                    Code = "AK",
                    Message = "Welding preparation data was ignored due to contour/edge mismatch."
                });

                if (overlayDebug)
                {
                    OverlayDebugLogger.Write(
                        $"BProfile bevelPrep ignored startLine={outerCandidates[0].StartLine} " +
                        $"outerPoints={outerRing.Count} edgePreparations={expandedOuter.EdgePreparations.Count}");
                }
            }

            if (!TryAlignCorrespondingRings(outerTopRing, outerBottomRing, out List<Vector2> alignedTopRing, out List<Vector2> alignedBottomRing))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = outerCandidates.Count > 0 ? outerCandidates[0].StartLine : 0,
                    Code = "AK",
                    Message = "Welding preparation generated an invalid contour pairing and was reverted."
                });

                outerTopRing = new List<Vector2>(outerRing);
                outerBottomRing = new List<Vector2>(outerRing);
                if (SignedArea(outerTopRing) < 0)
                {
                    outerTopRing.Reverse();
                    outerBottomRing.Reverse();
                }
            }
            else
            {
                outerTopRing = alignedTopRing;
                outerBottomRing = alignedBottomRing;
            }

            foreach (List<Vector2> hole in holeRingsTop.Concat(holeRingsBottom))
            {
                if (hole.Count < 3)
                {
                    continue;
                }

                if (SignedArea(hole) > 0)
                {
                    hole.Reverse();
                }
            }

            List<List<Vector2>> validTopHoleRings =
                holeRingsTop.Where(hole => hole.Count >= 3).ToList();
            List<List<Vector2>> validBottomHoleRings =
                holeRingsBottom.Where(hole => hole.Count >= 3).ToList();
            Mesh mesh = BuildExtrudedPolygonMesh(
                outerTopRing,
                outerBottomRing,
                validTopHoleRings,
                validBottomHoleRings,
                (float)length,
                (float)height,
                (float)thickness,
                stagedHoleSurfaces);
            if (mesh.Triangles.Count > 0)
            {
                if (appliedOuterContour is not null)
                {
                    AddContourOperationLines(
                        integratedOperationLines,
                        appliedOuterContour);
                }

                integratedOperationLines.UnionWith(stagedHoleOperationLines);
                topologyIntegratedHoles.UnionWith(stagedHoleOperations);
                previewAppliedOperationLines.UnionWith(integratedOperationLines);
            }

            return mesh;
        }

        private static List<BProfileCountersinkGroup> FindBProfileCountersinkGroups(
            IReadOnlyList<DstvHoleOperation> holes,
            double plateThickness)
        {
            var groups = new List<BProfileCountersinkGroup>();
            var claimedOperations = new HashSet<DstvHoleOperation>();
            foreach (DstvHoleOperation countersink in holes)
            {
                if (!IsSupportedBProfileCountersinkStage(
                        countersink,
                        plateThickness) ||
                    claimedOperations.Contains(countersink))
                {
                    continue;
                }

                List<DstvHoleOperation> compatibleCores = holes
                    .Where(core =>
                        !ReferenceEquals(core, countersink) &&
                        !claimedOperations.Contains(core) &&
                        IsSupportedBProfileThroughCore(
                            countersink,
                            core,
                            plateThickness))
                    .ToList();
                if (compatibleCores.Count != 1)
                {
                    // Zero matches stay on the existing single-row path. More than one
                    // match is ambiguous and must not be guessed into physical topology.
                    continue;
                }

                DstvHoleOperation core = compatibleCores[0];
                groups.Add(new BProfileCountersinkGroup(countersink, core));
                claimedOperations.Add(countersink);
                claimedOperations.Add(core);
            }

            return groups;
        }

        private static bool IsSupportedBProfileCountersinkStage(
            DstvHoleOperation hole,
            double plateThickness)
        {
            return
                hole.IsCountersink &&
                (hole.Face is DstvFace.Front or DstvFace.Behind) &&
                !hole.SlotLength.HasValue &&
                double.IsFinite(hole.X) &&
                double.IsFinite(hole.Y) &&
                double.IsFinite(hole.Diameter) &&
                hole.Diameter > CompoundHoleDimensionToleranceMm &&
                double.IsFinite(hole.Depth) &&
                hole.Depth > CompoundHoleDimensionToleranceMm &&
                hole.Depth < plateThickness - CompoundHoleDimensionToleranceMm &&
                hole.CountersinkAngleDeg is > 0 and < 180;
        }

        private static bool IsSupportedBProfileThroughCore(
            DstvHoleOperation countersink,
            DstvHoleOperation core,
            double plateThickness)
        {
            if (core.IsCountersink ||
                core.Face != countersink.Face ||
                core.SlotLength.HasValue ||
                !double.IsFinite(core.X) ||
                !double.IsFinite(core.Y) ||
                !double.IsFinite(core.Diameter) ||
                core.Diameter <= CompoundHoleDimensionToleranceMm ||
                core.Diameter >= countersink.Diameter -
                    CompoundHoleDimensionToleranceMm ||
                !double.IsFinite(core.Depth) ||
                core.Depth < -CompoundHoleDimensionToleranceMm ||
                (core.Depth > CompoundHoleDimensionToleranceMm &&
                 core.Depth < plateThickness - CompoundHoleDimensionToleranceMm))
            {
                return false;
            }

            double deltaX = core.X - countersink.X;
            double deltaY = core.Y - countersink.Y;
            if (Math.Sqrt(deltaX * deltaX + deltaY * deltaY) >
                CompoundHoleCenterToleranceMm)
            {
                return false;
            }

            float entryRadius = (float)(countersink.Diameter * 0.5);
            float expectedShoulderRadius = ResolveCountersinkEndRadius(
                countersink,
                entryRadius,
                (float)countersink.Depth);
            float coreRadius = (float)(core.Diameter * 0.5);
            float radiusTolerance = MathF.Max(
                (float)CompoundHoleDimensionToleranceMm,
                coreRadius * 0.005f);
            return Math.Abs(expectedShoulderRadius - coreRadius) <= radiusTolerance;
        }

        private static void AddContourOperationLines(
            ISet<int> operationLines,
            DstvContourBlock contour)
        {
            foreach (DstvContourPoint point in GetContourExpansionSourcePoints(contour))
            {
                if (point.LineNumber > 0 &&
                    double.IsFinite(point.X) &&
                    double.IsFinite(point.Y))
                {
                    operationLines.Add(point.LineNumber);
                }
            }
        }

        private static void ApplyCutPlanes(
            List<DstvCutPlaneOperation> cuts,
            Headerizer header,
            Mesh mesh,
            List<DstvParseWarning> warnings,
            ISet<int>? previewAppliedOperationLines = null)
        {
            if (cuts.Count == 0)
            {
                return;
            }

            float length = header.NbLength > 0 ? header.NbLength : 1f;
            float height = header.NbProfileHeight > 0 ? header.NbProfileHeight : 1f;
            float thickness = (float)ResolvePlateThickness(header);

            foreach (DstvCutPlaneOperation cut in cuts)
            {
                Vector3 point = new(
                    (float)(cut.PointX - length * 0.5f),
                    (float)(cut.PointY - height * 0.5f),
                    (float)(cut.PointZ - thickness * 0.5f));

                Vector3 normal = new((float)cut.NormalX, (float)cut.NormalY, (float)cut.NormalZ);
                if (!IsFiniteVector(point) ||
                    !IsFiniteVector(normal) ||
                    normal.LengthSquared() <= Epsilon)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = cut.LineNumber,
                        Code = "SC",
                        Message = "Cut skipped because its point or normal vector is non-finite, or its normal vector is zero."
                    });
                    continue;
                }

                Vector3 unitNormal = Vector3.Normalize(normal);
                bool hasPositiveDistance = false;
                bool hasNegativeDistance = false;
                foreach (Vector3 vertex in mesh.Vertices)
                {
                    float distance = Vector3.Dot(vertex - point, unitNormal);
                    hasPositiveDistance |= distance > Epsilon;
                    hasNegativeDistance |= distance < -Epsilon;
                    if (hasPositiveDistance && hasNegativeDistance)
                    {
                        break;
                    }
                }

                if (!hasPositiveDistance || !hasNegativeDistance)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = cut.LineNumber,
                        Code = "SC",
                        Message = "Cut skipped because its plane does not intersect the current physical mesh."
                    });
                    continue;
                }

                Mesh positive = MeshMath.PlaneCut(mesh, point, normal);
                Mesh negative = MeshMath.PlaneCut(mesh, point, -normal);

                int positiveTriangles = positive.Triangles.Count;
                int negativeTriangles = negative.Triangles.Count;

                Mesh selected = positiveTriangles >= negativeTriangles ? positive : negative;
                if (selected.Triangles.Count == 0)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = cut.LineNumber,
                        Code = "SC",
                        Message = "Cut would remove the full mesh. It was skipped."
                    });
                    continue;
                }

                mesh.Vertices = selected.Vertices;
                mesh.Indices = selected.Indices;
                mesh.Triangles.Clear();
                mesh.Triangles.AddRange(selected.Triangles);
                if (cut.LineNumber > 0)
                {
                    previewAppliedOperationLines?.Add(cut.LineNumber);
                }
            }
        }

        private static List<Polyline3> BuildContourOverlays(
            DstvPartModel part,
            Headerizer header,
            Mesh mesh,
            HoleCoordinateMode coordinateMode,
            GeometryBuildOptions options,
            ISet<DstvHoleOperation>? topologyIntegratedHoles = null)
        {
            var overlays = new List<Polyline3>();
            bool overlayDebug = OverlayDebugLogger.ShouldLogProfile(header.StCodeProfile);
            if (part.Holes.Count == 0)
            {
                if (overlayDebug)
                {
                    OverlayDebugLogger.Write("Contour overlays skipped: no holes in part.");
                }

                return overlays;
            }

            List<TriangleFace> triangles = ExtractTriangleSoup(mesh);
            if (triangles.Count == 0)
            {
                if (overlayDebug)
                {
                    OverlayDebugLogger.Write("Contour overlays skipped: no triangles in mesh.");
                }

                return overlays;
            }

            var descriptors = new List<HoleCutDescriptor>();
            foreach (DstvHoleOperation hole in part.Holes)
            {
                if (hole.Diameter <= Epsilon)
                {
                    continue;
                }

                if (!TryCreateHoleCutDescriptor(hole, header, coordinateMode, triangles, out HoleCutDescriptor descriptor, out _))
                {
                    continue;
                }

                descriptors.Add(descriptor);
            }

            if (descriptors.Count == 0)
            {
                if (overlayDebug)
                {
                    OverlayDebugLogger.Write("Contour overlays skipped: no valid hole descriptors.");
                }

                return overlays;
            }

            HashSet<DstvHoleOperation> groupedCoreEntryRows =
                coordinateMode == HoleCoordinateMode.BProfile &&
                topologyIntegratedHoles is not null
                    ? FindBProfileCountersinkGroups(
                            part.Holes,
                            ResolvePlateThickness(header))
                        .Where(group =>
                            topologyIntegratedHoles.Contains(group.Countersink) &&
                            topologyIntegratedHoles.Contains(group.Core))
                        .Select(group => group.Core)
                        .ToHashSet()
                    : [];
            float footprintPadding = MathF.Max(0.6f, 24f / Math.Max(8, options.ArcSegments));
            int smoothSegments = Math.Max(48, options.ArcSegments * 3);
            List<ContourEdgeCandidate> contourEdgeCandidates = ExtractContourEdgeCandidates(triangles);
            if (overlayDebug)
            {
                OverlayDebugLogger.Write(
                    $"Contour overlays begin profile={header.StCodeProfile} mode={coordinateMode} " +
                    $"descriptors={descriptors.Count} triangles={triangles.Count} contourEdges={contourEdgeCandidates.Count} " +
                    $"smoothSegments={smoothSegments} footprintPadding={footprintPadding:F3}");
            }

            for (int descriptorIndex = 0; descriptorIndex < descriptors.Count; descriptorIndex++)
            {
                HoleCutDescriptor descriptor = descriptors[descriptorIndex];
                float featureRadius = descriptor.IsSlot
                    ? Math.Max(descriptor.SlotHalfWidth, descriptor.SlotHalfLength + descriptor.SlotHalfWidth)
                    : descriptor.Radius;
                float planeTolerance = Math.Clamp(featureRadius * 0.08f, 0.2f, 1.25f);
                float expectedExitPlane = descriptor.EntrySign > 0
                    ? descriptor.EntryCoord - descriptor.Depth
                    : descriptor.EntryCoord + descriptor.Depth;
                float resolvedExitPlane = expectedExitPlane;

                if (overlayDebug)
                {
                    float exitRadius = ResolveHoleRadiusAtDepth(descriptor, descriptor.Depth);
                    OverlayDebugLogger.Write(
                        $"Contour descriptor[{descriptorIndex}] line={descriptor.Hole.LineNumber} face={descriptor.Hole.Face} " +
                        $"axis={descriptor.Axis} center=({descriptor.CenterA:F3},{descriptor.CenterB:F3}) " +
                        $"entrySign={descriptor.EntrySign} entryCoord={descriptor.EntryCoord:F3} depth={descriptor.Depth:F3} " +
                        $"radius={descriptor.Radius:F3} exitRadius={exitRadius:F3} slot={descriptor.IsSlot} " +
                        $"slotHalfLength={descriptor.SlotHalfLength:F3} slotHalfWidth={descriptor.SlotHalfWidth:F3} " +
                        $"slotAngleDeg={(descriptor.SlotAngleRad * 180f / MathF.PI):F3} countersink={descriptor.IsCountersink} " +
                        $"countersinkEndRadius={descriptor.CountersinkEndRadius:F3}");
                }

                ContourPlaneOverlayCandidate entrySupportCandidate = BuildSupportPlaneOverlayCandidate(
                    descriptor,
                    descriptor.EntryCoord,
                    triangles,
                    smoothSegments,
                    footprintPadding,
                    overlayDebug,
                    ContourOverlaySource.Support);
                ContourPlaneOverlayCandidate entryEdgeCandidate = BuildEdgePlaneOverlayCandidate(
                    descriptor,
                    descriptor.EntryCoord,
                    triangles,
                    contourEdgeCandidates,
                    smoothSegments,
                    footprintPadding,
                    ContourOverlaySource.Edge);
                ContourPlaneOverlayCandidate entryCandidate = SelectPreferredContourPlaneCandidate(
                    entrySupportCandidate,
                    entryEdgeCandidate);
                if (overlayDebug)
                {
                    LogContourPlaneCandidateSelection(
                        "entry",
                        descriptor,
                        new[] { entrySupportCandidate, entryEdgeCandidate },
                        entryCandidate);
                }

                List<Polyline3> entryOverlays = entryCandidate.Overlays;
                int entryRingPoints = entryCandidate.RingPointCount;
                int entrySupportedPoints = entryCandidate.SupportedPointCount;
                int entryPrunedPoints = entryCandidate.PrunedPointCount;
                float entryCoverage = entryCandidate.Coverage;
                float entryQuality = entryCandidate.Quality;
                bool entryDroppedAsArtifact = false;
                ContourOverlaySource entrySource = entryCandidate.Source;

                if (overlayDebug)
                {
                    LogContourPlaneEdgeProbe(
                        "entry",
                        descriptor,
                        descriptor.EntryCoord,
                        contourEdgeCandidates,
                        triangles,
                        smoothSegments,
                        footprintPadding);
                }

                int exitRingPoints = 0;
                int exitSupportedPoints = 0;
                int exitPrunedPoints = 0;
                int exitSegments = 0;
                bool usedExitFallback = false;
                float fallbackExitPlane = expectedExitPlane;
                int fallbackCandidateSamples = 0;
                float fallbackPlaneDelta = 0f;
                float fallbackCoverage = 0f;
                int edgeFallbackCandidateSamples = 0;
                float edgeFallbackPlaneDelta = 0f;
                float edgeFallbackCoverage = 0f;
                float exitCoverage = 0f;
                float exitQuality = 0f;
                bool exitDroppedAsArtifact = false;
                ContourOverlaySource? exitSource = null;
                var exitOverlays = new List<Polyline3>();
                bool hasDistinctExit = Math.Abs(expectedExitPlane - descriptor.EntryCoord) > planeTolerance * 1.5f;
                if (hasDistinctExit)
                {
                    var exitCandidates = new List<ContourPlaneOverlayCandidate>(4);

                    ContourPlaneOverlayCandidate exitSupportCandidate = BuildSupportPlaneOverlayCandidate(
                        descriptor,
                        expectedExitPlane,
                        triangles,
                        smoothSegments,
                        footprintPadding,
                        overlayDebug,
                        ContourOverlaySource.Support);
                    exitCandidates.Add(exitSupportCandidate);

                    ContourPlaneOverlayCandidate exitEdgeCandidate = BuildEdgePlaneOverlayCandidate(
                        descriptor,
                        expectedExitPlane,
                        triangles,
                        contourEdgeCandidates,
                        smoothSegments,
                        footprintPadding,
                        ContourOverlaySource.Edge);
                    exitCandidates.Add(exitEdgeCandidate);

                    bool poorExitSupport = IsContourPlaneLikelyArtifact(
                        exitSupportCandidate.SegmentCount,
                        exitSupportCandidate.Coverage,
                        descriptor.IsSlot);
                    if ((poorExitSupport || exitSupportCandidate.SegmentCount == 0) &&
                        TryResolveSupportedDescriptorPlaneCoordinate(
                            triangles,
                            descriptor,
                            expectedExitPlane,
                            planeTolerance,
                            footprintPadding,
                            out float resolvedPlane,
                            out fallbackCandidateSamples,
                            out fallbackPlaneDelta))
                    {
                        fallbackExitPlane = resolvedPlane;
                        if (Math.Abs(fallbackExitPlane - descriptor.EntryCoord) > planeTolerance * 1.25f)
                        {
                            ContourPlaneOverlayCandidate fallbackSupportCandidate = BuildSupportPlaneOverlayCandidate(
                                descriptor,
                                fallbackExitPlane,
                                triangles,
                                smoothSegments,
                                footprintPadding,
                                overlayDebug,
                                ContourOverlaySource.SupportFallback);
                            fallbackCoverage = fallbackSupportCandidate.Coverage;
                            if (fallbackSupportCandidate.HasOverlays)
                            {
                                exitCandidates.Add(fallbackSupportCandidate);
                            }
                        }
                    }

                    bool poorExitEdge = IsContourPlaneLikelyArtifact(
                        exitEdgeCandidate.SegmentCount,
                        exitEdgeCandidate.Coverage,
                        descriptor.IsSlot);
                    float edgeFallbackPlane = expectedExitPlane;
                    if ((poorExitEdge || exitEdgeCandidate.SegmentCount == 0) &&
                        TryResolveDescriptorExitPlaneFromEdgeCandidates(
                            descriptor,
                            expectedExitPlane,
                            triangles,
                            contourEdgeCandidates,
                            smoothSegments,
                            footprintPadding,
                            planeTolerance,
                            out edgeFallbackPlane,
                            out edgeFallbackCandidateSamples,
                            out edgeFallbackPlaneDelta,
                            out edgeFallbackCoverage) &&
                        Math.Abs(edgeFallbackPlane - descriptor.EntryCoord) > planeTolerance * 1.25f)
                    {
                        ContourPlaneOverlayCandidate fallbackEdgeCandidate = BuildEdgePlaneOverlayCandidate(
                            descriptor,
                            edgeFallbackPlane,
                            triangles,
                            contourEdgeCandidates,
                            smoothSegments,
                            footprintPadding,
                            ContourOverlaySource.EdgeFallback);
                        if (fallbackEdgeCandidate.HasOverlays)
                        {
                            exitCandidates.Add(fallbackEdgeCandidate);
                        }
                    }

                    ContourPlaneOverlayCandidate exitCandidate = SelectPreferredContourPlaneCandidate(exitCandidates);
                    if (overlayDebug)
                    {
                        LogContourPlaneCandidateSelection(
                            "exit",
                            descriptor,
                            exitCandidates,
                            exitCandidate);
                    }
                    exitOverlays = exitCandidate.Overlays;
                    exitSegments = exitCandidate.SegmentCount;
                    exitRingPoints = exitCandidate.RingPointCount;
                    exitSupportedPoints = exitCandidate.SupportedPointCount;
                    exitPrunedPoints = exitCandidate.PrunedPointCount;
                    exitCoverage = exitCandidate.Coverage;
                    exitQuality = exitCandidate.Quality;
                    exitSource = exitCandidate.Source;
                    resolvedExitPlane = exitCandidate.HasOverlays ? exitCandidate.PlaneCoord : expectedExitPlane;
                    usedExitFallback = exitCandidate.IsFallback;

                    if (overlayDebug)
                    {
                        LogContourPlaneEdgeProbe(
                            "exit-expected",
                            descriptor,
                            expectedExitPlane,
                            contourEdgeCandidates,
                            triangles,
                            smoothSegments,
                            footprintPadding);

                        if (fallbackCandidateSamples > 0)
                        {
                            LogContourPlaneEdgeProbe(
                                "exit-support-fallback",
                                descriptor,
                                fallbackExitPlane,
                                contourEdgeCandidates,
                                triangles,
                                smoothSegments,
                                footprintPadding);
                        }

                        if (edgeFallbackCandidateSamples > 0)
                        {
                            LogContourPlaneEdgeProbe(
                                "exit-edge-fallback",
                                descriptor,
                                edgeFallbackPlane,
                                contourEdgeCandidates,
                                triangles,
                                smoothSegments,
                                footprintPadding);
                        }

                        LogContourExitResolverProbe(
                            descriptor,
                            expectedExitPlane,
                            contourEdgeCandidates,
                            triangles,
                            smoothSegments,
                            footprintPadding,
                            planeTolerance);
                    }
                }

                bool entryPoor = IsContourPlaneLikelyArtifact(entryOverlays.Count, entryCoverage, descriptor.IsSlot);
                bool exitPoor = hasDistinctExit && IsContourPlaneLikelyArtifact(exitSegments, exitCoverage, descriptor.IsSlot);
                bool suppressGroupedCoreEntry =
                    groupedCoreEntryRows.Contains(descriptor.Hole);

                if (suppressGroupedCoreEntry)
                {
                    // A proven countersink/core pair has the larger countersink opening
                    // at this entry plane. The core cylinder begins at the shoulder, so a
                    // second core-radius entry ring would describe a physically false edge.
                    entryOverlays.Clear();
                    entrySupportedPoints = 0;
                    entryCoverage = 0f;
                    entryQuality = 0f;
                    entryDroppedAsArtifact = true;
                }
                else if (hasDistinctExit && entryPoor && !exitPoor)
                {
                    entryOverlays.Clear();
                    entrySupportedPoints = 0;
                    entryCoverage = 0f;
                    entryQuality = 0f;
                    entryDroppedAsArtifact = true;
                }
                else if (hasDistinctExit && exitPoor && !entryPoor)
                {
                    exitOverlays.Clear();
                    exitSegments = 0;
                    exitSupportedPoints = 0;
                    exitCoverage = 0f;
                    exitQuality = 0f;
                    exitDroppedAsArtifact = true;
                }
                else if (hasDistinctExit && entryPoor && exitPoor)
                {
                    if (entryQuality >= exitQuality)
                    {
                        exitOverlays.Clear();
                        exitSegments = 0;
                        exitSupportedPoints = 0;
                        exitCoverage = 0f;
                        exitQuality = 0f;
                        exitDroppedAsArtifact = true;
                    }
                    else
                    {
                        entryOverlays.Clear();
                        entrySupportedPoints = 0;
                        entryCoverage = 0f;
                        entryQuality = 0f;
                        entryDroppedAsArtifact = true;
                    }
                }
                else if (!hasDistinctExit && entryPoor)
                {
                    entryOverlays.Clear();
                    entrySupportedPoints = 0;
                    entryCoverage = 0f;
                    entryQuality = 0f;
                    entryDroppedAsArtifact = true;
                }

                if (entryOverlays.Count > 0)
                {
                    foreach (Polyline3 path in entryOverlays) path.SourceLine = descriptor.Hole.LineNumber;
                    overlays.AddRange(entryOverlays);
                }

                if (exitOverlays.Count > 0)
                {
                    foreach (Polyline3 path in exitOverlays) path.SourceLine = descriptor.Hole.LineNumber;
                    overlays.AddRange(exitOverlays);
                }

                if (overlayDebug)
                {
                    OverlayDebugLogger.Write(
                        $"Contour descriptor[{descriptorIndex}] line={descriptor.Hole.LineNumber} face={descriptor.Hole.Face} " +
                        $"axis={descriptor.Axis} entry={descriptor.EntryCoord:F3} exitExpected={expectedExitPlane:F3} " +
                        $"exitResolved={resolvedExitPlane:F3} depth={descriptor.Depth:F3} " +
                        $"entrySource={entrySource} exitSource={(exitSource.HasValue ? exitSource.Value.ToString() : "none")} " +
                        $"entrySegments={entryOverlays.Count} entrySupport={entrySupportedPoints}/{entryRingPoints} " +
                        $"entryPruned={entryPrunedPoints} entryCoverage={entryCoverage:F3} entryQuality={entryQuality:F3} " +
                        $"entryDropped={entryDroppedAsArtifact} groupedCoreEntrySuppressed={suppressGroupedCoreEntry} " +
                        $"exitSegments={exitSegments} exitSupport={exitSupportedPoints}/{exitRingPoints} " +
                        $"exitPruned={exitPrunedPoints} exitCoverage={exitCoverage:F3} exitQuality={exitQuality:F3} " +
                        $"exitDropped={exitDroppedAsArtifact} exitFallbackUsed={usedExitFallback} " +
                        $"exitFallbackSamples={fallbackCandidateSamples} exitFallbackDelta={fallbackPlaneDelta:F3} " +
                        $"exitFallbackCoverage={fallbackCoverage:F3} " +
                        $"edgeFallbackSamples={edgeFallbackCandidateSamples} edgeFallbackDelta={edgeFallbackPlaneDelta:F3} " +
                        $"edgeFallbackCoverage={edgeFallbackCoverage:F3}");
                }
            }

            if (overlayDebug)
            {
                OverlayDebugLogger.Write($"Contour overlays done: totalPolylines={overlays.Count}");
            }

            return overlays;
        }

        private static float ComputeContourCoverage(int supportedPoints, int ringPoints)
        {
            if (ringPoints <= 0 || supportedPoints <= 0)
            {
                return 0f;
            }

            return Math.Clamp((float)supportedPoints / ringPoints, 0f, 1f);
        }

        private static float ComputeContourQuality(int segmentCount, float coverage, int ringPoints)
        {
            if (segmentCount <= 0 || ringPoints <= 0)
            {
                return 0f;
            }

            float normalizedSegments = Math.Min(1f, segmentCount / Math.Max(8f, ringPoints * 0.2f));
            return coverage * 0.72f + normalizedSegments * 0.28f;
        }

        private static bool IsContourPlaneLikelyArtifact(int segmentCount, float coverage, bool isSlot)
        {
            int minSegments = isSlot ? 14 : 10;
            float minCoverage = isSlot ? 0.18f : 0.14f;
            return segmentCount < minSegments || coverage < minCoverage;
        }

        private static ContourPlaneOverlayCandidate BuildSupportPlaneOverlayCandidate(
            HoleCutDescriptor descriptor,
            float planeCoord,
            IReadOnlyList<TriangleFace> triangles,
            int ringSegments,
            float footprintPadding,
            bool logDiagnostics,
            ContourOverlaySource source)
        {
            List<Polyline3> overlays = BuildSmoothedDescriptorPlaneOverlays(
                descriptor,
                planeCoord,
                triangles,
                ringSegments,
                footprintPadding,
                out int ringPointCount,
                out int supportedPointCount,
                out int prunedPointCount,
                logDiagnostics);

            return new ContourPlaneOverlayCandidate(
                source,
                planeCoord,
                overlays,
                ringPointCount,
                supportedPointCount,
                prunedPointCount,
                0,
                0);
        }

        private static ContourPlaneOverlayCandidate BuildEdgePlaneOverlayCandidate(
            HoleCutDescriptor descriptor,
            float planeCoord,
            IReadOnlyList<TriangleFace> triangles,
            IReadOnlyList<ContourEdgeCandidate> contourEdgeCandidates,
            int ringSegments,
            float footprintPadding,
            ContourOverlaySource source)
        {
            List<Polyline3> overlays = BuildDescriptorPlaneEdgeOverlays(
                descriptor,
                planeCoord,
                triangles,
                contourEdgeCandidates,
                ringSegments,
                footprintPadding,
                out int ringPointCount,
                out int supportedPointCount,
                out int prunedPointCount,
                out _,
                out int matchedSegmentCount,
                out int keptComponentCount);

            return new ContourPlaneOverlayCandidate(
                source,
                planeCoord,
                overlays,
                ringPointCount,
                supportedPointCount,
                prunedPointCount,
                matchedSegmentCount,
                keptComponentCount);
        }

        private static ContourPlaneOverlayCandidate SelectPreferredContourPlaneCandidate(
            params ContourPlaneOverlayCandidate[] candidates)
        {
            return SelectPreferredContourPlaneCandidate((IReadOnlyList<ContourPlaneOverlayCandidate>)candidates);
        }

        private static ContourPlaneOverlayCandidate SelectPreferredContourPlaneCandidate(
            IReadOnlyList<ContourPlaneOverlayCandidate> candidates)
        {
            if (candidates.Count == 0)
            {
                return default;
            }

            int bestIndex = 0;
            float bestScore = float.MinValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                float score = ComputeContourSelectionScore(candidates[i]);
                if (score > bestScore + Epsilon)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            return candidates[bestIndex];
        }

        private static float ComputeContourSelectionScore(ContourPlaneOverlayCandidate candidate)
        {
            float score = candidate.Quality;
            if (!candidate.HasOverlays)
            {
                score -= 0.75f;
            }

            if (candidate.IsEdgeDerived)
            {
                score += 0.08f;
                if (candidate.Coverage >= 0.68f)
                {
                    score += 0.10f;
                }

                if (candidate.SegmentCount >= Math.Max(12, candidate.RingPointCount / 3))
                {
                    score += 0.06f;
                }
            }

            if (candidate.Coverage >= 0.9f)
            {
                score += 0.02f;
            }

            if (candidate.IsFallback)
            {
                score -= 0.02f;
            }

            score -= MathF.Min(0.18f, candidate.PrunedPointCount * 0.01f);
            return score;
        }

        private static bool IsEdgeNearDescriptorPlaneContour(
            Vector3 a,
            Vector3 b,
            HoleCutDescriptor descriptor,
            float planeCoord,
            float planeRadius,
            float planeTolerance,
            float footprintPadding)
        {
            float axisA = GetAxisValue(a, descriptor.Axis);
            float axisB = GetAxisValue(b, descriptor.Axis);
            if (!IsEdgeOnPlane(axisA, axisB, planeCoord, planeTolerance))
            {
                return false;
            }

            // Keep true contour loops on the entry/exit planes, not side-wall edges.
            if (Math.Abs(axisA - axisB) > planeTolerance * 1.8f)
            {
                return false;
            }

            Vector2 center = new(descriptor.CenterA, descriptor.CenterB);
            Vector2 footprintA = GetFootprintCoordinates(a, descriptor.CoordinateMode, descriptor.Axis);
            Vector2 footprintB = GetFootprintCoordinates(b, descriptor.CoordinateMode, descriptor.Axis);

            float featureRadius = descriptor.IsSlot
                ? Math.Max(descriptor.SlotHalfWidth, descriptor.SlotHalfLength + descriptor.SlotHalfWidth)
                : Math.Max(Epsilon, planeRadius);
            float searchRadius = featureRadius + footprintPadding;
            float searchRadiusSq = searchRadius * searchRadius;
            if (Vector2.DistanceSquared(center, footprintA) > searchRadiusSq &&
                Vector2.DistanceSquared(center, footprintB) > searchRadiusSq &&
                DistanceSquaredPointToSegment2D(center, footprintA, footprintB) > searchRadiusSq)
            {
                return false;
            }

            float contourTolerance = Math.Max(0.35f, footprintPadding * 0.75f);
            float featureSpanLimit = descriptor.IsSlot
                ? descriptor.SlotHalfLength * 2f + descriptor.SlotHalfWidth * 2f
                : planeRadius * 2f;

            if (Vector2.Distance(footprintA, footprintB) > featureSpanLimit + contourTolerance * 2f)
            {
                return false;
            }

            if (!descriptor.IsSlot)
            {
                return IsCircleContourSegmentMatch(footprintA, footprintB, center, planeRadius, contourTolerance);
            }

            return IsSlotContourSegmentMatch(footprintA, footprintB, descriptor, contourTolerance);
        }

        private static bool IsEdgeOnPlane(float axisA, float axisB, float planeCoord, float tolerance)
        {
            return Math.Abs(axisA - planeCoord) <= tolerance &&
                   Math.Abs(axisB - planeCoord) <= tolerance;
        }

        private static bool IsCircleContourSegmentMatch(Vector2 a, Vector2 b, Vector2 center, float radius, float tolerance)
        {
            float da = MathF.Sqrt(Vector2.DistanceSquared(a, center)) - radius;
            float db = MathF.Sqrt(Vector2.DistanceSquared(b, center)) - radius;

            if (Math.Abs(da) <= tolerance || Math.Abs(db) <= tolerance)
            {
                return true;
            }

            if (da * db < -tolerance * tolerance)
            {
                return true;
            }

            float distToSegment = MathF.Sqrt(DistanceSquaredPointToSegment2D(center, a, b));
            if (Math.Abs(distToSegment - radius) <= tolerance)
            {
                return true;
            }

            Vector2 midpoint = (a + b) * 0.5f;
            float midDelta = Math.Abs(MathF.Sqrt(Vector2.DistanceSquared(midpoint, center)) - radius);
            return midDelta <= tolerance * 1.35f;
        }

        private static bool IsSlotContourSegmentMatch(Vector2 a, Vector2 b, HoleCutDescriptor descriptor, float tolerance)
        {
            float ax = a.X - descriptor.CenterA;
            float ay = a.Y - descriptor.CenterB;
            float bx = b.X - descriptor.CenterA;
            float by = b.Y - descriptor.CenterB;

            bool insideA = IsPointInsideSlotFootprint(ax, ay, descriptor.SlotHalfLength, descriptor.SlotHalfWidth, descriptor.SlotAngleRad);
            bool insideB = IsPointInsideSlotFootprint(bx, by, descriptor.SlotHalfLength, descriptor.SlotHalfWidth, descriptor.SlotAngleRad);
            if (insideA != insideB)
            {
                return true;
            }

            float minDistance = float.MaxValue;
            float[] samples = { 0f, 0.125f, 0.25f, 0.375f, 0.5f, 0.625f, 0.75f, 0.875f, 1f };
            for (int i = 0; i < samples.Length; i++)
            {
                float t = samples[i];
                Vector2 p = a + (b - a) * t;
                float u = p.X - descriptor.CenterA;
                float v = p.Y - descriptor.CenterB;
                TransformToSlotLocal(u, v, descriptor.SlotAngleRad, out float localX, out float localY);
                float distanceToContour = GetDistanceToSlotContour(localX, localY, descriptor.SlotHalfLength, descriptor.SlotHalfWidth);
                minDistance = Math.Min(minDistance, distanceToContour);
                if (distanceToContour <= tolerance)
                {
                    return true;
                }
            }

            return minDistance <= tolerance * 1.2f;
        }

        private static List<Polyline3> BuildSmoothedDescriptorPlaneOverlays(
            HoleCutDescriptor descriptor,
            float planeCoord,
            IReadOnlyList<TriangleFace> triangles,
            int segments,
            float footprintPadding,
            out int ringPointCount,
            out int supportedPointCount,
            out int prunedPointCount,
            bool logDiagnostics)
        {
            float planeRadius = descriptor.IsSlot
                ? descriptor.SlotHalfWidth
                : ResolveHoleRadiusAtPlane(descriptor, planeCoord);
            List<Vector2> ring = descriptor.IsSlot
                ? BuildSlotRing(
                    descriptor.CenterA,
                    descriptor.CenterB,
                    descriptor.SlotHalfWidth * 2f,
                    descriptor.SlotHalfLength * 2f + descriptor.SlotHalfWidth * 2f,
                    descriptor.SlotHalfWidth * 2f,
                    descriptor.SlotAngleRad * 180f / MathF.PI,
                    segments)
                : BuildCircleRing(descriptor.CenterA, descriptor.CenterB, planeRadius, segments);

            ringPointCount = ring.Count;
            supportedPointCount = 0;
            prunedPointCount = 0;
            if (ring.Count < 3)
            {
                return new List<Polyline3>();
            }

            float featureRadius = descriptor.IsSlot
                ? Math.Max(descriptor.SlotHalfWidth, descriptor.SlotHalfLength + descriptor.SlotHalfWidth)
                : Math.Max(Epsilon, planeRadius);
            float planeTolerance = Math.Clamp(featureRadius * 0.08f, 0.2f, 1.25f);
            float supportRadius = Math.Max(0.85f, featureRadius * 0.22f + footprintPadding * 0.12f);
            bool[] supported = new bool[ring.Count];
            bool hasPlaneBounds = TryGetPlaneFootprintBounds(
                triangles,
                descriptor,
                planeCoord,
                planeTolerance,
                out Vector2 minPlaneFootprint,
                out Vector2 maxPlaneFootprint);
            float boundsMargin = Math.Max(0.15f, supportRadius * 0.12f);

            for (int i = 0; i < ring.Count; i++)
            {
                bool inBounds = !hasPlaneBounds || IsPointWithinFootprintBounds(ring[i], minPlaneFootprint, maxPlaneFootprint, boundsMargin);
                supported[i] = inBounds && HasSurfaceSupportAtFootprint(
                    triangles,
                    descriptor,
                    planeCoord,
                    ring[i],
                    planeTolerance,
                    supportRadius);
            }

            // Heal isolated one-step misses caused by centroid-only support probing.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < ring.Count; i++)
                {
                    if (supported[i])
                    {
                        continue;
                    }

                    int prev = (i - 1 + ring.Count) % ring.Count;
                    int next = (i + 1) % ring.Count;
                    bool inBounds = !hasPlaneBounds || IsPointWithinFootprintBounds(ring[i], minPlaneFootprint, maxPlaneFootprint, boundsMargin);
                    if (inBounds && supported[prev] && supported[next])
                    {
                        supported[i] = true;
                    }
                }
            }

            for (int i = 0; i < supported.Length; i++)
            {
                if (supported[i])
                {
                    supportedPointCount++;
                }
            }

            if (supportedPointCount > 0)
            {
                int minSupportRunLength = descriptor.IsSlot ? 4 : 3;
                prunedPointCount = PruneSmallSupportRuns(supported, minSupportRunLength);

                if (prunedPointCount > 0)
                {
                    supportedPointCount = 0;
                    for (int i = 0; i < supported.Length; i++)
                    {
                        if (supported[i])
                        {
                            supportedPointCount++;
                        }
                    }
                }
            }

            var overlays = new List<Polyline3>(ring.Count);
            const float minSegmentLength = 0.12f;
            for (int i = 0; i < ring.Count; i++)
            {
                int next = (i + 1) % ring.Count;
                if (!supported[i] || !supported[next])
                {
                    continue;
                }

                Vector3 a = ComposePointFromFootprintAndAxis(descriptor.CoordinateMode, descriptor.Axis, planeCoord, ring[i].X, ring[i].Y);
                Vector3 b = ComposePointFromFootprintAndAxis(descriptor.CoordinateMode, descriptor.Axis, planeCoord, ring[next].X, ring[next].Y);
                if ((b - a).LengthSquared() <= minSegmentLength * minSegmentLength)
                {
                    continue;
                }

                overlays.Add(new Polyline3
                {
                    Closed = false,
                    Points = new List<Vector3> { a, b }
                });
            }

            if (logDiagnostics)
            {
                string boundsSummary = hasPlaneBounds
                    ? $"({minPlaneFootprint.X:F2},{minPlaneFootprint.Y:F2})->({maxPlaneFootprint.X:F2},{maxPlaneFootprint.Y:F2})"
                    : "none";

                OverlayDebugLogger.Write(
                    $"Contour supportPlane line={descriptor.Hole.LineNumber} face={descriptor.Hole.Face} axis={descriptor.Axis} " +
                    $"plane={planeCoord:F3} planeRadius={planeRadius:F3} planeTolerance={planeTolerance:F3} " +
                    $"supportRadius={supportRadius:F3} bounds={boundsSummary} ringPoints={ringPointCount} " +
                    $"supported={supportedPointCount} pruned={prunedPointCount} segments={overlays.Count}");
            }

            return overlays;
        }

        private static void LogContourPlaneEdgeProbe(
            string label,
            HoleCutDescriptor descriptor,
            float planeCoord,
            IReadOnlyList<ContourEdgeCandidate> contourEdgeCandidates,
            IReadOnlyList<TriangleFace> triangles,
            int ringSegments,
            float footprintPadding)
        {
            List<Polyline3> overlays = BuildDescriptorPlaneEdgeOverlays(
                descriptor,
                planeCoord,
                triangles,
                contourEdgeCandidates,
                ringSegments,
                footprintPadding,
                out int ringPointCount,
                out int supportedPointCount,
                out int prunedPointCount,
                out float coverageRatio,
                out int matchedSegmentCount,
                out int keptComponentCount);

            OverlayDebugLogger.Write(
                $"Contour edgeProbe line={descriptor.Hole.LineNumber} label={label} face={descriptor.Hole.Face} axis={descriptor.Axis} " +
                $"plane={planeCoord:F3} ringPoints={ringPointCount} supported={supportedPointCount} " +
                $"pruned={prunedPointCount} overlays={overlays.Count} matchedSegments={matchedSegmentCount} " +
                $"keptComponents={keptComponentCount} coverage={coverageRatio:F3}");
        }

        private static void LogContourPlaneCandidateSelection(
            string label,
            HoleCutDescriptor descriptor,
            IReadOnlyList<ContourPlaneOverlayCandidate> candidates,
            ContourPlaneOverlayCandidate selected)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                ContourPlaneOverlayCandidate candidate = candidates[i];
                OverlayDebugLogger.Write(
                    $"Contour candidate line={descriptor.Hole.LineNumber} label={label} source={candidate.Source} " +
                    $"plane={candidate.PlaneCoord:F3} segments={candidate.SegmentCount} " +
                    $"supported={candidate.SupportedPointCount}/{candidate.RingPointCount} pruned={candidate.PrunedPointCount} " +
                    $"coverage={candidate.Coverage:F3} quality={candidate.Quality:F3} " +
                    $"score={ComputeContourSelectionScore(candidate):F3} " +
                    $"matchedSegments={candidate.MatchedSegmentCount} keptComponents={candidate.KeptComponentCount} " +
                    $"selected={candidate.Source == selected.Source && Math.Abs(candidate.PlaneCoord - selected.PlaneCoord) <= Epsilon}");
            }
        }

        private static void LogContourExitResolverProbe(
            HoleCutDescriptor descriptor,
            float expectedPlaneCoord,
            IReadOnlyList<ContourEdgeCandidate> contourEdgeCandidates,
            IReadOnlyList<TriangleFace> triangles,
            int ringSegments,
            float footprintPadding,
            float planeTolerance)
        {
            bool resolved = TryResolveDescriptorExitPlaneFromEdgeCandidates(
                descriptor,
                expectedPlaneCoord,
                triangles,
                contourEdgeCandidates,
                ringSegments,
                footprintPadding,
                planeTolerance,
                out float resolvedPlaneCoord,
                out int candidateSamples,
                out float planeDelta,
                out float resolvedCoverage);

            OverlayDebugLogger.Write(
                $"Contour edgeExitResolver line={descriptor.Hole.LineNumber} face={descriptor.Hole.Face} axis={descriptor.Axis} " +
                $"expectedPlane={expectedPlaneCoord:F3} resolved={resolved} resolvedPlane={resolvedPlaneCoord:F3} " +
                $"planeDelta={planeDelta:F3} coverage={resolvedCoverage:F3} candidateSamples={candidateSamples}");
        }

        private static bool TryResolveSupportedDescriptorPlaneCoordinate(
            IReadOnlyList<TriangleFace> triangles,
            HoleCutDescriptor descriptor,
            float targetPlaneCoord,
            float planeTolerance,
            float footprintPadding,
            out float resolvedPlaneCoord,
            out int candidateSamples,
            out float planeDelta)
        {
            resolvedPlaneCoord = targetPlaneCoord;
            candidateSamples = 0;
            planeDelta = 0f;

            if (triangles.Count == 0 || descriptor.Depth <= Epsilon)
            {
                return false;
            }

            float featureRadius = descriptor.IsSlot
                ? Math.Max(descriptor.SlotHalfWidth, descriptor.SlotHalfLength + descriptor.SlotHalfWidth)
                : descriptor.Radius;

            Vector2 center = new(descriptor.CenterA, descriptor.CenterB);
            float searchRadius = Math.Max(featureRadius * 3.4f, featureRadius + footprintPadding * 2.6f + 1.2f);
            float searchRadiusSq = searchRadius * searchRadius;

            float minDepthFromEntry = Math.Max(0.45f, planeTolerance * 1.1f);
            float maxDepthFromEntry = Math.Max(
                minDepthFromEntry + 0.5f,
                descriptor.Depth + Math.Max(3.0f, descriptor.Depth * 0.85f));

            float bucketSize = Math.Max(0.35f, planeTolerance * 0.8f);
            var buckets = new Dictionary<int, (float SumCoord, float SumWeight, int Samples)>();
            Vector3 axisVector = GetAxisVector(descriptor.Axis);
            const float minAxisAlignment = 0.58f;
            int totalCandidateSamples = 0;

            void AccumulateCandidate(Vector3 samplePoint, float alignment)
            {
                Vector2 footprint = GetFootprintCoordinates(samplePoint, descriptor.CoordinateMode, descriptor.Axis);
                float distanceSq = Vector2.DistanceSquared(footprint, center);
                if (distanceSq > searchRadiusSq)
                {
                    return;
                }

                float axisCoord = GetAxisValue(samplePoint, descriptor.Axis);
                float depthFromEntry = GetDepthFromEntry(descriptor, axisCoord);
                if (depthFromEntry < minDepthFromEntry || depthFromEntry > maxDepthFromEntry)
                {
                    return;
                }

                float candidateDelta = Math.Abs(axisCoord - targetPlaneCoord);
                float maxCandidateDelta = Math.Max(1.8f, descriptor.Depth * 1.05f + planeTolerance * 5f);
                if (candidateDelta > maxCandidateDelta)
                {
                    return;
                }

                int key = (int)MathF.Round(axisCoord / bucketSize);
                float distanceWeight = 1f / (1f + distanceSq);
                float weight = distanceWeight * (0.45f + alignment);
                if (!buckets.TryGetValue(key, out var bucket))
                {
                    bucket = (0f, 0f, 0);
                }

                bucket.SumCoord += axisCoord * weight;
                bucket.SumWeight += weight;
                bucket.Samples++;
                buckets[key] = bucket;
                totalCandidateSamples++;
            }

            for (int i = 0; i < triangles.Count; i++)
            {
                TriangleFace triangle = triangles[i];
                if (!TryGetTriangleNormal(triangle, out Vector3 normal))
                {
                    continue;
                }

                float axisAlignment = Math.Abs(Vector3.Dot(normal, axisVector));
                if (axisAlignment < minAxisAlignment)
                {
                    continue;
                }

                AccumulateCandidate(triangle.A, axisAlignment);
                AccumulateCandidate(triangle.B, axisAlignment);
                AccumulateCandidate(triangle.C, axisAlignment);
                AccumulateCandidate(GetTriangleCentroid(triangle), axisAlignment);
            }

            if (buckets.Count == 0)
            {
                return false;
            }

            float bestCoord = targetPlaneCoord;
            float bestDelta = float.MaxValue;
            float bestWeight = -1f;
            int bestSamples = -1;

            foreach ((float sumCoord, float sumWeight, int samples) in buckets.Values)
            {
                if (sumWeight <= Epsilon)
                {
                    continue;
                }

                float coord = sumCoord / sumWeight;
                float depthFromEntry = GetDepthFromEntry(descriptor, coord);
                if (depthFromEntry < minDepthFromEntry)
                {
                    continue;
                }

                float delta = Math.Abs(coord - targetPlaneCoord);
                if (delta < bestDelta - Epsilon ||
                    (Math.Abs(delta - bestDelta) <= Epsilon &&
                     (samples > bestSamples ||
                      (samples == bestSamples && sumWeight > bestWeight + Epsilon))))
                {
                    bestCoord = coord;
                    bestDelta = delta;
                    bestWeight = sumWeight;
                    bestSamples = samples;
                }
            }

            if (bestSamples <= 0)
            {
                return false;
            }

            float maxDelta = Math.Max(1.8f, descriptor.Depth * 0.95f + planeTolerance * 4f);
            if (bestDelta > maxDelta)
            {
                return false;
            }

            candidateSamples = totalCandidateSamples;
            resolvedPlaneCoord = bestCoord;
            planeDelta = bestDelta;
            return true;
        }

        private static float GetDepthFromEntry(HoleCutDescriptor descriptor, float axisCoord)
        {
            return descriptor.EntrySign > 0
                ? descriptor.EntryCoord - axisCoord
                : axisCoord - descriptor.EntryCoord;
        }

        private static int PruneSmallSupportRuns(bool[] supported, int minRunLength)
        {
            if (supported.Length == 0 || minRunLength <= 1)
            {
                return 0;
            }

            int anchor = Array.FindIndex(supported, value => !value);
            if (anchor < 0)
            {
                return 0;
            }

            var runs = new List<(int Start, int Length)>();
            int maxRunLength = 0;
            int index = (anchor + 1) % supported.Length;
            int processed = 0;

            while (processed < supported.Length)
            {
                if (!supported[index])
                {
                    index = (index + 1) % supported.Length;
                    processed++;
                    continue;
                }

                int runStart = index;
                int runLength = 0;
                while (processed < supported.Length && supported[index])
                {
                    runLength++;
                    index = (index + 1) % supported.Length;
                    processed++;
                }

                runs.Add((runStart, runLength));
                if (runLength > maxRunLength)
                {
                    maxRunLength = runLength;
                }
            }

            // Keep small runs when they are the only available contour support.
            if (maxRunLength < minRunLength * 2)
            {
                return 0;
            }

            int pruned = 0;
            foreach ((int start, int length) in runs)
            {
                if (length >= minRunLength)
                {
                    continue;
                }

                int cursor = start;
                for (int i = 0; i < length; i++)
                {
                    if (supported[cursor])
                    {
                        supported[cursor] = false;
                        pruned++;
                    }

                    cursor = (cursor + 1) % supported.Length;
                }
            }

            return pruned;
        }

        private static bool TryGetPlaneFootprintBounds(
            IReadOnlyList<TriangleFace> triangles,
            HoleCutDescriptor descriptor,
            float planeCoord,
            float planeTolerance,
            out Vector2 minBounds,
            out Vector2 maxBounds)
        {
            minBounds = new Vector2(float.MaxValue, float.MaxValue);
            maxBounds = new Vector2(float.MinValue, float.MinValue);
            bool found = false;
            Vector3 axisVector = GetAxisVector(descriptor.Axis);
            const float minAxisAlignment = 0.58f;
            float vertexPlaneTolerance = Math.Max(planeTolerance * 1.4f, 0.55f);

            for (int i = 0; i < triangles.Count; i++)
            {
                TriangleFace triangle = triangles[i];
                if (!TryGetTriangleNormal(triangle, out Vector3 normal))
                {
                    continue;
                }

                float axisAlignment = Math.Abs(Vector3.Dot(normal, axisVector));
                if (axisAlignment < minAxisAlignment)
                {
                    continue;
                }

                float axisA = GetAxisValue(triangle.A, descriptor.Axis);
                float axisB = GetAxisValue(triangle.B, descriptor.Axis);
                float axisC = GetAxisValue(triangle.C, descriptor.Axis);
                float triMin = Math.Min(axisA, Math.Min(axisB, axisC));
                float triMax = Math.Max(axisA, Math.Max(axisB, axisC));
                if (triMax < planeCoord - planeTolerance || triMin > planeCoord + planeTolerance)
                {
                    continue;
                }

                Vector3[] samples = { triangle.A, triangle.B, triangle.C };
                bool contributed = false;
                for (int sampleIndex = 0; sampleIndex < samples.Length; sampleIndex++)
                {
                    Vector3 sample = samples[sampleIndex];
                    if (Math.Abs(GetAxisValue(sample, descriptor.Axis) - planeCoord) > vertexPlaneTolerance)
                    {
                        continue;
                    }

                    Vector2 footprint = GetFootprintCoordinates(sample, descriptor.CoordinateMode, descriptor.Axis);
                    minBounds = Vector2.Min(minBounds, footprint);
                    maxBounds = Vector2.Max(maxBounds, footprint);
                    found = true;
                    contributed = true;
                }

                if (contributed)
                {
                    continue;
                }

                Vector3 centroid = GetTriangleCentroid(triangle);
                float centroidAxis = GetAxisValue(centroid, descriptor.Axis);
                if (Math.Abs(centroidAxis - planeCoord) <= planeTolerance * 1.6f)
                {
                    Vector2 footprint = GetFootprintCoordinates(centroid, descriptor.CoordinateMode, descriptor.Axis);
                    minBounds = Vector2.Min(minBounds, footprint);
                    maxBounds = Vector2.Max(maxBounds, footprint);
                    found = true;
                }
            }

            return found;
        }

        private static bool IsPointWithinFootprintBounds(Vector2 point, Vector2 minBounds, Vector2 maxBounds, float margin)
        {
            return point.X >= minBounds.X - margin &&
                   point.X <= maxBounds.X + margin &&
                   point.Y >= minBounds.Y - margin &&
                   point.Y <= maxBounds.Y + margin;
        }

        private static bool HasSurfaceSupportAtFootprint(
            IReadOnlyList<TriangleFace> triangles,
            HoleCutDescriptor descriptor,
            float planeCoord,
            Vector2 footprintPoint,
            float planeTolerance,
            float supportRadius)
        {
            float supportRadiusSq = supportRadius * supportRadius;
            Vector3 axisVector = GetAxisVector(descriptor.Axis);
            const float minAxisAlignment = 0.58f;
            float vertexPlaneTolerance = Math.Max(planeTolerance * 1.45f, 0.6f);

            for (int i = 0; i < triangles.Count; i++)
            {
                TriangleFace triangle = triangles[i];
                if (!TryGetTriangleNormal(triangle, out Vector3 normal))
                {
                    continue;
                }

                float axisAlignment = Math.Abs(Vector3.Dot(normal, axisVector));
                if (axisAlignment < minAxisAlignment)
                {
                    continue;
                }

                float axisA = GetAxisValue(triangle.A, descriptor.Axis);
                float axisB = GetAxisValue(triangle.B, descriptor.Axis);
                float axisC = GetAxisValue(triangle.C, descriptor.Axis);
                float triMin = Math.Min(axisA, Math.Min(axisB, axisC));
                float triMax = Math.Max(axisA, Math.Max(axisB, axisC));
                if (triMax < planeCoord - planeTolerance || triMin > planeCoord + planeTolerance)
                {
                    continue;
                }

                Vector3[] samples = { triangle.A, triangle.B, triangle.C };
                for (int sampleIndex = 0; sampleIndex < samples.Length; sampleIndex++)
                {
                    Vector3 sample = samples[sampleIndex];
                    if (Math.Abs(GetAxisValue(sample, descriptor.Axis) - planeCoord) > vertexPlaneTolerance)
                    {
                        continue;
                    }

                    Vector2 footprint = GetFootprintCoordinates(sample, descriptor.CoordinateMode, descriptor.Axis);
                    if (Vector2.DistanceSquared(footprint, footprintPoint) <= supportRadiusSq)
                    {
                        return true;
                    }
                }

                Vector3 centroid = GetTriangleCentroid(triangle);
                float centroidAxis = GetAxisValue(centroid, descriptor.Axis);
                if (Math.Abs(centroidAxis - planeCoord) > planeTolerance * 1.7f)
                {
                    continue;
                }

                Vector2 centroidFootprint = GetFootprintCoordinates(centroid, descriptor.CoordinateMode, descriptor.Axis);
                if (Vector2.DistanceSquared(centroidFootprint, footprintPoint) <= supportRadiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 ComposePointFromFootprintAndAxis(
            HoleCoordinateMode mode,
            HoleAxis axis,
            float axisCoord,
            float footprintU,
            float footprintV)
        {
            return mode switch
            {
                HoleCoordinateMode.BProfile => axis switch
                {
                    HoleAxis.Z => new Vector3(footprintU, footprintV, axisCoord),
                    HoleAxis.Y => new Vector3(footprintU, axisCoord, footprintV),
                    HoleAxis.X => new Vector3(axisCoord, footprintU, footprintV),
                    _ => new Vector3(footprintU, footprintV, axisCoord)
                },
                _ => axis switch
                {
                    HoleAxis.X => new Vector3(axisCoord, footprintV, footprintU),
                    HoleAxis.Y => new Vector3(footprintV, axisCoord, footprintU),
                    HoleAxis.Z => new Vector3(footprintU, footprintV, axisCoord),
                    _ => new Vector3(footprintU, footprintV, axisCoord)
                }
            };
        }

        private static void TransformToSlotLocal(float u, float v, float angleRad, out float localX, out float localY)
        {
            float cos = MathF.Cos(angleRad);
            float sin = MathF.Sin(angleRad);
            localX = u * cos + v * sin;
            localY = -u * sin + v * cos;
        }

        private static float GetDistanceToSlotContour(float localX, float localY, float halfLength, float halfWidth)
        {
            float absX = MathF.Abs(localX);
            float absY = MathF.Abs(localY);
            float dx = absX - halfLength;
            if (dx <= 0f)
            {
                return MathF.Abs(absY - halfWidth);
            }

            float radial = MathF.Sqrt(dx * dx + absY * absY);
            return MathF.Abs(radial - halfWidth);
        }

        private static List<ContourEdgeCandidate> ExtractContourEdgeCandidates(IReadOnlyList<TriangleFace> triangles)
        {
            if (triangles.Count == 0)
            {
                return new List<ContourEdgeCandidate>();
            }

            const float sharpEdgeCosineThreshold = 0.95f;
            const float minEdgeLength = 0.15f;
            var edgeMap = new Dictionary<ContourEdgeKey, ContourEdgeAccumulator>(triangles.Count * 3);

            foreach (TriangleFace triangle in triangles)
            {
                if (!TryGetTriangleNormal(triangle, out Vector3 normal))
                {
                    continue;
                }

                AccumulateContourEdge(edgeMap, triangle.A, triangle.B, normal);
                AccumulateContourEdge(edgeMap, triangle.B, triangle.C, normal);
                AccumulateContourEdge(edgeMap, triangle.C, triangle.A, normal);
            }

            var output = new List<ContourEdgeCandidate>(edgeMap.Count);
            foreach (ContourEdgeAccumulator edge in edgeMap.Values)
            {
                if (!edge.IsContourEdge(sharpEdgeCosineThreshold))
                {
                    continue;
                }

                if ((edge.B - edge.A).LengthSquared() <= minEdgeLength * minEdgeLength)
                {
                    continue;
                }

                output.Add(new ContourEdgeCandidate(edge.A, edge.B, edge.FaceCount));
            }

            return output;
        }

        private static void AccumulateContourEdge(
            Dictionary<ContourEdgeKey, ContourEdgeAccumulator> edgeMap,
            Vector3 a,
            Vector3 b,
            Vector3 normal)
        {
            ContourEdgeKey key = ContourEdgeKey.Create(a, b);
            if (!edgeMap.TryGetValue(key, out ContourEdgeAccumulator? accumulator))
            {
                edgeMap[key] = new ContourEdgeAccumulator(a, b, normal);
                return;
            }

            accumulator.AddFace(normal);
        }

        private readonly struct ContourEdgeCandidate
        {
            public ContourEdgeCandidate(Vector3 a, Vector3 b, int faceCount)
            {
                A = a;
                B = b;
                FaceCount = faceCount;
            }

            public Vector3 A { get; }
            public Vector3 B { get; }
            public int FaceCount { get; }
        }

        private readonly struct ContourQuantizedPoint : IComparable<ContourQuantizedPoint>
        {
            private const float Precision = 200f;

            public ContourQuantizedPoint(Vector3 point)
            {
                X = (int)MathF.Round(point.X * Precision);
                Y = (int)MathF.Round(point.Y * Precision);
                Z = (int)MathF.Round(point.Z * Precision);
            }

            public int X { get; }
            public int Y { get; }
            public int Z { get; }

            public int CompareTo(ContourQuantizedPoint other)
            {
                int x = X.CompareTo(other.X);
                if (x != 0)
                {
                    return x;
                }

                int y = Y.CompareTo(other.Y);
                if (y != 0)
                {
                    return y;
                }

                return Z.CompareTo(other.Z);
            }
        }

        private readonly struct ContourEdgeKey : IEquatable<ContourEdgeKey>
        {
            private ContourEdgeKey(ContourQuantizedPoint a, ContourQuantizedPoint b)
            {
                A = a;
                B = b;
            }

            public ContourQuantizedPoint A { get; }
            public ContourQuantizedPoint B { get; }

            public static ContourEdgeKey Create(Vector3 p0, Vector3 p1)
            {
                ContourQuantizedPoint a = new(p0);
                ContourQuantizedPoint b = new(p1);
                return a.CompareTo(b) <= 0 ? new ContourEdgeKey(a, b) : new ContourEdgeKey(b, a);
            }

            public bool Equals(ContourEdgeKey other) => A.Equals(other.A) && B.Equals(other.B);
            public override bool Equals(object? obj) => obj is ContourEdgeKey other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(A, B);
        }

        private sealed class ContourEdgeAccumulator
        {
            private const float NormalMergeCosineThreshold = 0.9995f;

            public ContourEdgeAccumulator(Vector3 a, Vector3 b, Vector3 firstNormal)
            {
                A = a;
                B = b;
                DistinctNormals = new List<Vector3>(4) { firstNormal };
                FaceCount = 1;
            }

            public Vector3 A { get; }
            public Vector3 B { get; }
            private List<Vector3> DistinctNormals { get; }
            public int FaceCount { get; private set; }

            public void AddFace(Vector3 normal)
            {
                FaceCount++;
                foreach (Vector3 existing in DistinctNormals)
                {
                    float dot = MathF.Abs(Vector3.Dot(existing, normal));
                    if (dot >= NormalMergeCosineThreshold)
                    {
                        return;
                    }
                }

                if (DistinctNormals.Count < 4)
                {
                    DistinctNormals.Add(normal);
                }
            }

            public bool IsContourEdge(float sharpEdgeCosineThreshold)
            {
                // Directional cuts leave true opening boundaries as single-face edges.
                if (FaceCount == 1)
                {
                    return true;
                }

                if (DistinctNormals.Count < 2)
                {
                    return false;
                }

                float minDot = 1f;
                for (int i = 0; i < DistinctNormals.Count; i++)
                {
                    for (int j = i + 1; j < DistinctNormals.Count; j++)
                    {
                        float dot = MathF.Abs(Vector3.Dot(DistinctNormals[i], DistinctNormals[j]));
                        minDot = MathF.Min(minDot, dot);
                    }
                }

                return minDot < sharpEdgeCosineThreshold;
            }
        }

        private readonly struct PlaneContourSegment
        {
            public PlaneContourSegment(Vector3 a, Vector3 b, Vector2 footprintA, Vector2 footprintB)
            {
                A = a;
                B = b;
                FootprintA = footprintA;
                FootprintB = footprintB;
                KeyA = new ContourQuantizedPoint(a);
                KeyB = new ContourQuantizedPoint(b);
                Length = Vector3.Distance(a, b);
            }

            public Vector3 A { get; }
            public Vector3 B { get; }
            public Vector2 FootprintA { get; }
            public Vector2 FootprintB { get; }
            public ContourQuantizedPoint KeyA { get; }
            public ContourQuantizedPoint KeyB { get; }
            public float Length { get; }
        }

        private enum ContourOverlaySource
        {
            Support,
            SupportFallback,
            Edge,
            EdgeFallback
        }

        private readonly struct ContourPlaneOverlayCandidate
        {
            public ContourPlaneOverlayCandidate(
                ContourOverlaySource source,
                float planeCoord,
                List<Polyline3> overlays,
                int ringPointCount,
                int supportedPointCount,
                int prunedPointCount,
                int matchedSegmentCount,
                int keptComponentCount)
            {
                Source = source;
                PlaneCoord = planeCoord;
                Overlays = overlays;
                RingPointCount = ringPointCount;
                SupportedPointCount = supportedPointCount;
                PrunedPointCount = prunedPointCount;
                MatchedSegmentCount = matchedSegmentCount;
                KeptComponentCount = keptComponentCount;
                Coverage = ComputeContourCoverage(supportedPointCount, ringPointCount);
                Quality = ComputeContourQuality(overlays.Count, Coverage, ringPointCount);
            }

            public ContourOverlaySource Source { get; }
            public float PlaneCoord { get; }
            public List<Polyline3> Overlays { get; }
            public int RingPointCount { get; }
            public int SupportedPointCount { get; }
            public int PrunedPointCount { get; }
            public int MatchedSegmentCount { get; }
            public int KeptComponentCount { get; }
            public float Coverage { get; }
            public float Quality { get; }
            public int SegmentCount => Overlays.Count;
            public bool HasOverlays => Overlays.Count > 0;
            public bool IsEdgeDerived => Source is ContourOverlaySource.Edge or ContourOverlaySource.EdgeFallback;
            public bool IsFallback => Source is ContourOverlaySource.SupportFallback or ContourOverlaySource.EdgeFallback;
        }

        private static List<Polyline3> BuildDescriptorPlaneEdgeOverlays(
            HoleCutDescriptor descriptor,
            float planeCoord,
            IReadOnlyList<TriangleFace> triangles,
            IReadOnlyList<ContourEdgeCandidate> contourEdgeCandidates,
            int ringSegments,
            float footprintPadding,
            out int ringPointCount,
            out int supportedPointCount,
            out int prunedPointCount,
            out float coverageRatio,
            out int matchedSegmentCount,
            out int keptComponentCount)
        {
            float planeRadius = descriptor.IsSlot
                ? descriptor.SlotHalfWidth
                : ResolveHoleRadiusAtPlane(descriptor, planeCoord);
            List<Vector2> referenceRing = descriptor.IsSlot
                ? BuildSlotRing(
                    descriptor.CenterA,
                    descriptor.CenterB,
                    descriptor.SlotHalfWidth * 2f,
                    descriptor.SlotHalfLength * 2f + descriptor.SlotHalfWidth * 2f,
                    descriptor.SlotHalfWidth * 2f,
                    descriptor.SlotAngleRad * 180f / MathF.PI,
                    ringSegments)
                : BuildCircleRing(descriptor.CenterA, descriptor.CenterB, planeRadius, ringSegments);

            ringPointCount = referenceRing.Count;
            supportedPointCount = 0;
            prunedPointCount = 0;
            coverageRatio = 0f;
            matchedSegmentCount = 0;
            keptComponentCount = 0;

            if (referenceRing.Count < 3 || (triangles.Count == 0 && contourEdgeCandidates.Count == 0))
            {
                return new List<Polyline3>();
            }

            float featureRadius = descriptor.IsSlot
                ? Math.Max(descriptor.SlotHalfWidth, descriptor.SlotHalfLength + descriptor.SlotHalfWidth)
                : Math.Max(Epsilon, planeRadius);
            float planeTolerance = Math.Clamp(featureRadius * 0.09f, 0.22f, 1.5f);
            float contourTolerance = Math.Max(0.45f, footprintPadding * 0.95f);
            float searchRadius = featureRadius + Math.Max(2.2f, footprintPadding * 2.25f);
            float searchRadiusSq = searchRadius * searchRadius;
            float maxSegmentLength = descriptor.IsSlot
                ? descriptor.SlotHalfLength * 2f + descriptor.SlotHalfWidth * 3.25f + 2.5f
                : planeRadius * 2.9f + 2.4f;
            float minSegmentLength = Math.Max(0.08f, featureRadius * 0.015f);
            Vector2 center = new(descriptor.CenterA, descriptor.CenterB);

            var matchedSegments = new List<PlaneContourSegment>(256);
            var dedup = new HashSet<ContourEdgeKey>();
            void TryAppendMatchedSegment(Vector3 segmentA, Vector3 segmentB)
            {
                if (!IsEdgeNearDescriptorPlaneContour(
                        segmentA,
                        segmentB,
                        descriptor,
                        planeCoord,
                        planeRadius,
                        planeTolerance,
                        footprintPadding))
                {
                    return;
                }

                Vector2 footprintA = GetFootprintCoordinates(segmentA, descriptor.CoordinateMode, descriptor.Axis);
                Vector2 footprintB = GetFootprintCoordinates(segmentB, descriptor.CoordinateMode, descriptor.Axis);
                Vector2 midpoint = (footprintA + footprintB) * 0.5f;
                if (Vector2.DistanceSquared(midpoint, center) > searchRadiusSq)
                {
                    return;
                }

                float segmentLength2D = Vector2.Distance(footprintA, footprintB);
                if (segmentLength2D < minSegmentLength || segmentLength2D > maxSegmentLength)
                {
                    return;
                }

                bool contourMatch = descriptor.IsSlot
                    ? IsSlotContourSegmentMatch(footprintA, footprintB, descriptor, contourTolerance * 1.25f)
                    : IsCircleContourSegmentMatch(footprintA, footprintB, center, planeRadius, contourTolerance * 1.25f);
                if (!contourMatch)
                {
                    return;
                }

                ContourEdgeKey key = ContourEdgeKey.Create(segmentA, segmentB);
                if (!dedup.Add(key))
                {
                    return;
                }

                matchedSegments.Add(new PlaneContourSegment(segmentA, segmentB, footprintA, footprintB));
            }

            for (int i = 0; i < triangles.Count; i++)
            {
                if (!TryGetTrianglePlaneContourSegment(
                        triangles[i],
                        descriptor.Axis,
                        planeCoord,
                        planeTolerance,
                        out Vector3 segmentA,
                        out Vector3 segmentB))
                {
                    continue;
                }

                TryAppendMatchedSegment(segmentA, segmentB);
            }

            for (int i = 0; i < contourEdgeCandidates.Count; i++)
            {
                ContourEdgeCandidate edge = contourEdgeCandidates[i];
                TryAppendMatchedSegment(edge.A, edge.B);
            }

            matchedSegmentCount = matchedSegments.Count;
            if (matchedSegments.Count == 0)
            {
                return new List<Polyline3>();
            }

            var pointToSegmentMap = new Dictionary<ContourQuantizedPoint, List<int>>(matchedSegments.Count * 2);
            for (int i = 0; i < matchedSegments.Count; i++)
            {
                AddPlaneSegmentIndex(pointToSegmentMap, matchedSegments[i].KeyA, i);
                AddPlaneSegmentIndex(pointToSegmentMap, matchedSegments[i].KeyB, i);
            }

            var componentEvaluations = new List<(List<int> Segments, float Score, float Coverage, float MeanDistance, float DanglingRatio, int CoverageBins)>();
            var visited = new bool[matchedSegments.Count];
            var queue = new Queue<int>();
            for (int i = 0; i < matchedSegments.Count; i++)
            {
                if (visited[i])
                {
                    continue;
                }

                visited[i] = true;
                queue.Enqueue(i);
                var component = new List<int>(32);

                while (queue.Count > 0)
                {
                    int segmentIndex = queue.Dequeue();
                    component.Add(segmentIndex);

                    EnqueueConnectedPlaneSegments(matchedSegments[segmentIndex].KeyA, pointToSegmentMap, visited, queue);
                    EnqueueConnectedPlaneSegments(matchedSegments[segmentIndex].KeyB, pointToSegmentMap, visited, queue);
                }

                EvaluatePlaneContourComponent(
                    component,
                    matchedSegments,
                    referenceRing,
                    descriptor,
                    contourTolerance,
                    out float coverage,
                    out float meanDistance,
                    out float danglingRatio,
                    out int coverageBins);

                float segmentWeight = Math.Min(1.25f, component.Count / Math.Max(6f, referenceRing.Count * 0.08f));
                float score = coverage * 4.2f +
                              segmentWeight -
                              meanDistance * 0.55f -
                              danglingRatio * 1.1f;

                componentEvaluations.Add((component, score, coverage, meanDistance, danglingRatio, coverageBins));
            }

            if (componentEvaluations.Count == 0)
            {
                return new List<Polyline3>();
            }

            float bestScore = componentEvaluations.Max(e => e.Score);
            float bestCoverage = componentEvaluations.Max(e => e.Coverage);
            float coverageFloor = Math.Max(0.22f, bestCoverage * 0.58f);
            float scoreFloor = bestScore - 1.15f;
            int minComponentSegmentCount = Math.Max(2, referenceRing.Count / 24);

            var keptComponents = componentEvaluations
                .Where(e =>
                    e.Segments.Count >= minComponentSegmentCount &&
                    e.Coverage >= coverageFloor &&
                    e.Score >= scoreFloor)
                .ToList();

            if (keptComponents.Count == 0)
            {
                keptComponents.Add(componentEvaluations
                    .OrderByDescending(e => e.Score)
                    .First());
            }

            keptComponentCount = keptComponents.Count;

            var keptSegmentIndices = new HashSet<int>();
            foreach ((List<int> segments, _, _, _, _, _) in keptComponents)
            {
                for (int i = 0; i < segments.Count; i++)
                {
                    keptSegmentIndices.Add(segments[i]);
                }
            }

            // Trim isolated short stubs that do not belong to a connected contour run.
            var endpointDegree = new Dictionary<ContourQuantizedPoint, int>(keptSegmentIndices.Count * 2);
            foreach (int segmentIndex in keptSegmentIndices)
            {
                PlaneContourSegment segment = matchedSegments[segmentIndex];
                IncrementDegree(endpointDegree, segment.KeyA);
                IncrementDegree(endpointDegree, segment.KeyB);
            }

            float stubLengthThreshold = MathF.Max(1.6f, featureRadius * 0.65f);
            if (keptSegmentIndices.Count > 8)
            {
                foreach (int segmentIndex in keptSegmentIndices.ToArray())
                {
                    PlaneContourSegment segment = matchedSegments[segmentIndex];
                    int degreeA = endpointDegree.TryGetValue(segment.KeyA, out int da) ? da : 0;
                    int degreeB = endpointDegree.TryGetValue(segment.KeyB, out int db) ? db : 0;
                    if (degreeA == 1 &&
                        degreeB == 1 &&
                        segment.Length <= stubLengthThreshold)
                    {
                        keptSegmentIndices.Remove(segmentIndex);
                        prunedPointCount++;
                    }
                }
            }

            if (keptSegmentIndices.Count == 0)
            {
                return new List<Polyline3>();
            }

            bool[] coverageBinsMask = new bool[referenceRing.Count];
            float coverageDistanceTolerance = Math.Max(
                contourTolerance * 1.85f,
                descriptor.IsSlot
                    ? descriptor.SlotHalfWidth * 0.42f + 0.75f
                    : planeRadius * 0.22f + 0.75f);

            foreach (int segmentIndex in keptSegmentIndices)
            {
                PlaneContourSegment segment = matchedSegments[segmentIndex];
                MarkCoverageBinsForSegment(segment, referenceRing, coverageBinsMask, coverageDistanceTolerance);
            }

            supportedPointCount = coverageBinsMask.Count(value => value);
            coverageRatio = referenceRing.Count > 0
                ? (float)supportedPointCount / referenceRing.Count
                : 0f;

            var overlays = new List<Polyline3>(keptSegmentIndices.Count);
            foreach (int segmentIndex in keptSegmentIndices)
            {
                PlaneContourSegment segment = matchedSegments[segmentIndex];
                overlays.Add(new Polyline3
                {
                    Closed = false,
                    Points = new List<Vector3> { segment.A, segment.B }
                });
            }

            return overlays;
        }

        private static bool TryResolveDescriptorExitPlaneFromEdgeCandidates(
            HoleCutDescriptor descriptor,
            float expectedPlaneCoord,
            IReadOnlyList<TriangleFace> triangles,
            IReadOnlyList<ContourEdgeCandidate> contourEdgeCandidates,
            int ringSegments,
            float footprintPadding,
            float planeTolerance,
            out float resolvedPlaneCoord,
            out int candidateSamples,
            out float planeDelta,
            out float resolvedCoverage)
        {
            resolvedPlaneCoord = expectedPlaneCoord;
            candidateSamples = 0;
            planeDelta = 0f;
            resolvedCoverage = 0f;

            if (triangles.Count == 0)
            {
                return false;
            }

            float featureRadius = descriptor.IsSlot
                ? Math.Max(descriptor.SlotHalfWidth, descriptor.SlotHalfLength + descriptor.SlotHalfWidth)
                : descriptor.Radius;
            Vector2 center = new(descriptor.CenterA, descriptor.CenterB);
            float searchRadius = Math.Max(featureRadius * 3.0f, featureRadius + footprintPadding * 3.0f + 1.0f);
            float searchRadiusSq = searchRadius * searchRadius;
            float minDepthFromEntry = Math.Max(0.45f, planeTolerance * 1.1f);
            float maxDepthFromEntry = Math.Max(minDepthFromEntry + 0.5f, descriptor.Depth + Math.Max(2.5f, descriptor.Depth * 0.8f));

            float bucketSize = Math.Max(0.25f, planeTolerance * 0.8f);
            var buckets = new Dictionary<int, (float SumCoord, float SumWeight, int Count)>();
            int localCandidateSamples = 0;

            for (int i = 0; i < triangles.Count; i++)
            {
                TriangleFace triangle = triangles[i];

                Vector3[] samples = { triangle.A, triangle.B, triangle.C, GetTriangleCentroid(triangle) };
                for (int sampleIndex = 0; sampleIndex < samples.Length; sampleIndex++)
                {
                    Vector3 sample = samples[sampleIndex];
                    Vector2 footprint = GetFootprintCoordinates(sample, descriptor.CoordinateMode, descriptor.Axis);
                    float distanceSq = Vector2.DistanceSquared(footprint, center);
                    if (distanceSq > searchRadiusSq)
                    {
                        continue;
                    }

                    float axisCoord = GetAxisValue(sample, descriptor.Axis);
                    float depthFromEntry = GetDepthFromEntry(descriptor, axisCoord);
                    if (depthFromEntry < minDepthFromEntry || depthFromEntry > maxDepthFromEntry)
                    {
                        continue;
                    }

                    int key = (int)MathF.Round(axisCoord / bucketSize);
                    float weight = 1f / (1f + distanceSq);
                    if (!buckets.TryGetValue(key, out var bucket))
                    {
                        bucket = (0f, 0f, 0);
                    }

                    bucket.SumCoord += axisCoord * weight;
                    bucket.SumWeight += weight;
                    bucket.Count++;
                    buckets[key] = bucket;
                    localCandidateSamples++;
                }
            }

            candidateSamples = localCandidateSamples;

            if (buckets.Count == 0)
            {
                return false;
            }

            var candidatePlanes = buckets.Values
                .Where(bucket => bucket.SumWeight > Epsilon && bucket.Count > 0)
                .Select(bucket => (Coord: bucket.SumCoord / bucket.SumWeight, Weight: bucket.SumWeight, Count: bucket.Count))
                .OrderBy(candidate => Math.Abs(candidate.Coord - expectedPlaneCoord))
                .ThenByDescending(candidate => candidate.Count)
                .Take(14)
                .ToList();

            if (candidatePlanes.Count == 0)
            {
                return false;
            }

            float bestScore = float.MinValue;
            float bestCoord = expectedPlaneCoord;
            float bestCoverage = 0f;
            bool found = false;

            for (int i = 0; i < candidatePlanes.Count; i++)
            {
                float candidatePlane = candidatePlanes[i].Coord;
                List<Polyline3> overlays = BuildDescriptorPlaneEdgeOverlays(
                    descriptor,
                    candidatePlane,
                    triangles,
                    contourEdgeCandidates,
                    ringSegments,
                    footprintPadding,
                    out int candidateRingPoints,
                    out int candidateSupportedPoints,
                    out int candidatePrunedPoints,
                    out float candidateCoverage,
                    out int candidateMatchedSegments,
                    out int candidateComponents);

                float delta = Math.Abs(candidatePlane - expectedPlaneCoord);
                float normalizedDelta = delta / Math.Max(2f, descriptor.Depth + planeTolerance * 2f);
                float matchedWeight = Math.Min(1.4f, candidateMatchedSegments / Math.Max(8f, candidateRingPoints * 0.18f));
                float score = candidateCoverage * 5f +
                              matchedWeight +
                              candidateComponents * 0.08f -
                              normalizedDelta * 0.65f -
                              candidatePrunedPoints * 0.015f;

                if (overlays.Count == 0)
                {
                    score -= 1.2f;
                }

                if (!found || score > bestScore + Epsilon)
                {
                    found = true;
                    bestScore = score;
                    bestCoord = candidatePlane;
                    bestCoverage = candidateCoverage;
                }
            }

            if (!found || bestCoverage < 0.18f)
            {
                return false;
            }

            resolvedPlaneCoord = bestCoord;
            planeDelta = Math.Abs(bestCoord - expectedPlaneCoord);
            resolvedCoverage = bestCoverage;
            return true;
        }

        private static bool TryGetTrianglePlaneContourSegment(
            TriangleFace triangle,
            HoleAxis axis,
            float planeCoord,
            float planeTolerance,
            out Vector3 segmentA,
            out Vector3 segmentB)
        {
            segmentA = Vector3.Zero;
            segmentB = Vector3.Zero;

            float axisA = GetAxisValue(triangle.A, axis);
            float axisB = GetAxisValue(triangle.B, axis);
            float axisC = GetAxisValue(triangle.C, axis);

            bool aOn = Math.Abs(axisA - planeCoord) <= planeTolerance;
            bool bOn = Math.Abs(axisB - planeCoord) <= planeTolerance;
            bool cOn = Math.Abs(axisC - planeCoord) <= planeTolerance;
            if (aOn && bOn && cOn)
            {
                // Coplanar triangles belong to the surface patch, not hole boundary contours.
                return false;
            }

            float dA = axisA - planeCoord;
            float dB = axisB - planeCoord;
            float dC = axisC - planeCoord;
            float pointMergeTolerance = Math.Max(0.04f, planeTolerance * 0.35f);
            float pointMergeToleranceSq = pointMergeTolerance * pointMergeTolerance;
            var points = new List<Vector3>(6);

            void AddUniquePoint(Vector3 point)
            {
                for (int i = 0; i < points.Count; i++)
                {
                    if (Vector3.DistanceSquared(points[i], point) <= pointMergeToleranceSq)
                    {
                        return;
                    }
                }

                points.Add(point);
            }

            void AccumulateEdge(Vector3 p0, Vector3 p1, float d0, float d1)
            {
                bool p0OnPlane = Math.Abs(d0) <= planeTolerance;
                bool p1OnPlane = Math.Abs(d1) <= planeTolerance;
                if (p0OnPlane)
                {
                    AddUniquePoint(p0);
                }

                if (p1OnPlane)
                {
                    AddUniquePoint(p1);
                }

                bool crossesPlane =
                    (d0 < -planeTolerance && d1 > planeTolerance) ||
                    (d0 > planeTolerance && d1 < -planeTolerance);
                if (!crossesPlane)
                {
                    return;
                }

                float t = d0 / (d0 - d1);
                Vector3 intersection = p0 + (p1 - p0) * t;
                AddUniquePoint(intersection);
            }

            AccumulateEdge(triangle.A, triangle.B, dA, dB);
            AccumulateEdge(triangle.B, triangle.C, dB, dC);
            AccumulateEdge(triangle.C, triangle.A, dC, dA);

            if (points.Count < 2)
            {
                return false;
            }

            float maxDistanceSq = float.MinValue;
            int bestA = 0;
            int bestB = 1;
            for (int i = 0; i < points.Count; i++)
            {
                for (int j = i + 1; j < points.Count; j++)
                {
                    float distanceSq = Vector3.DistanceSquared(points[i], points[j]);
                    if (distanceSq > maxDistanceSq)
                    {
                        maxDistanceSq = distanceSq;
                        bestA = i;
                        bestB = j;
                    }
                }
            }

            float minSegmentLength = Math.Max(0.08f, planeTolerance * 0.12f);
            if (maxDistanceSq <= minSegmentLength * minSegmentLength)
            {
                return false;
            }

            segmentA = points[bestA];
            segmentB = points[bestB];
            return true;
        }

        private static void AddPlaneSegmentIndex(
            Dictionary<ContourQuantizedPoint, List<int>> pointToSegmentMap,
            ContourQuantizedPoint point,
            int segmentIndex)
        {
            if (!pointToSegmentMap.TryGetValue(point, out List<int>? indices))
            {
                indices = new List<int>(4);
                pointToSegmentMap[point] = indices;
            }

            indices.Add(segmentIndex);
        }

        private static void EnqueueConnectedPlaneSegments(
            ContourQuantizedPoint point,
            Dictionary<ContourQuantizedPoint, List<int>> pointToSegmentMap,
            bool[] visited,
            Queue<int> queue)
        {
            if (!pointToSegmentMap.TryGetValue(point, out List<int>? segmentIndices))
            {
                return;
            }

            for (int i = 0; i < segmentIndices.Count; i++)
            {
                int segmentIndex = segmentIndices[i];
                if (visited[segmentIndex])
                {
                    continue;
                }

                visited[segmentIndex] = true;
                queue.Enqueue(segmentIndex);
            }
        }

        private static void EvaluatePlaneContourComponent(
            IReadOnlyList<int> componentSegmentIndices,
            IReadOnlyList<PlaneContourSegment> segments,
            IReadOnlyList<Vector2> referenceRing,
            HoleCutDescriptor descriptor,
            float contourTolerance,
            out float coverage,
            out float meanDistance,
            out float danglingRatio,
            out int coverageBins)
        {
            bool[] bins = new bool[referenceRing.Count];
            float distanceTolerance = Math.Max(
                contourTolerance * 1.85f,
                descriptor.IsSlot
                    ? descriptor.SlotHalfWidth * 0.42f + 0.75f
                    : descriptor.Radius * 0.22f + 0.75f);

            float distanceSum = 0f;
            int distanceSamples = 0;
            var degreeMap = new Dictionary<ContourQuantizedPoint, int>(componentSegmentIndices.Count * 2);

            for (int i = 0; i < componentSegmentIndices.Count; i++)
            {
                PlaneContourSegment segment = segments[componentSegmentIndices[i]];
                MarkCoverageBinsForSegment(segment, referenceRing, bins, distanceTolerance, out float nearestDistance);

                distanceSum += nearestDistance;
                distanceSamples++;

                IncrementDegree(degreeMap, segment.KeyA);
                IncrementDegree(degreeMap, segment.KeyB);
            }

            coverageBins = bins.Count(value => value);
            coverage = referenceRing.Count > 0
                ? (float)coverageBins / referenceRing.Count
                : 0f;
            meanDistance = distanceSamples > 0
                ? distanceSum / distanceSamples
                : float.MaxValue;

            int danglingEndpoints = degreeMap.Values.Count(value => value == 1);
            danglingRatio = degreeMap.Count > 0
                ? (float)danglingEndpoints / degreeMap.Count
                : 1f;
        }

        private static void MarkCoverageBinsForSegment(
            PlaneContourSegment segment,
            IReadOnlyList<Vector2> referenceRing,
            bool[] bins,
            float distanceTolerance)
        {
            MarkCoverageBinsForSegment(segment, referenceRing, bins, distanceTolerance, out _);
        }

        private static void MarkCoverageBinsForSegment(
            PlaneContourSegment segment,
            IReadOnlyList<Vector2> referenceRing,
            bool[] bins,
            float distanceTolerance,
            out float nearestDistance)
        {
            nearestDistance = float.MaxValue;
            if (referenceRing.Count == 0 || bins.Length == 0)
            {
                return;
            }

            float toleranceSq = distanceTolerance * distanceTolerance;
            float nearestDistanceSq = float.MaxValue;
            int nearestIndex = -1;
            bool marked = false;

            for (int i = 0; i < referenceRing.Count; i++)
            {
                float distanceSq = DistanceSquaredPointToSegment2D(referenceRing[i], segment.FootprintA, segment.FootprintB);
                if (distanceSq < nearestDistanceSq)
                {
                    nearestDistanceSq = distanceSq;
                    nearestIndex = i;
                }

                if (distanceSq <= toleranceSq)
                {
                    bins[i] = true;
                    marked = true;
                }
            }

            nearestDistance = nearestDistanceSq > 0f ? MathF.Sqrt(nearestDistanceSq) : 0f;
            if (!marked && nearestIndex >= 0 && nearestDistance <= distanceTolerance * 1.12f)
            {
                int count = bins.Length;
                bins[nearestIndex] = true;
                bins[(nearestIndex + 1) % count] = true;
                bins[(nearestIndex - 1 + count) % count] = true;
            }
        }

        private static int FindNearestRingIndex(Vector2 point, IReadOnlyList<Vector2> referenceRing, out float nearestDistance)
        {
            nearestDistance = float.MaxValue;
            if (referenceRing.Count == 0)
            {
                return -1;
            }

            int nearestIndex = -1;
            float nearestDistanceSq = float.MaxValue;
            for (int i = 0; i < referenceRing.Count; i++)
            {
                float distanceSq = Vector2.DistanceSquared(point, referenceRing[i]);
                if (distanceSq < nearestDistanceSq)
                {
                    nearestDistanceSq = distanceSq;
                    nearestIndex = i;
                }
            }

            nearestDistance = nearestDistanceSq > 0f ? MathF.Sqrt(nearestDistanceSq) : 0f;
            return nearestIndex;
        }

        private static void IncrementDegree(
            Dictionary<ContourQuantizedPoint, int> degreeMap,
            ContourQuantizedPoint point)
        {
            degreeMap.TryGetValue(point, out int current);
            degreeMap[point] = current + 1;
        }

        private readonly struct PlanePlacement
        {
            public PlanePlacement(Vector3 origin, Vector3 axisX, Vector3 axisY, Vector3 normal)
            {
                Origin = origin;
                AxisX = axisX;
                AxisY = axisY;
                Normal = normal;
            }

            public Vector3 Origin { get; }
            public Vector3 AxisX { get; }
            public Vector3 AxisY { get; }
            public Vector3 Normal { get; }

            public Vector3 PointAt(float x, float y, float normalOffset = 0f)
            {
                return Origin + AxisX * x + AxisY * y + Normal * normalOffset;
            }
        }

        private static List<Polyline3> BuildMarkingOverlays(
            DstvPartModel part,
            Headerizer header,
            Mesh mesh,
            HoleCoordinateMode coordinateMode,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings,
            ISet<int>? displayedOverlaySourceLines = null)
        {
            var overlays = new List<Polyline3>();
            if (part.Markings.Count == 0 && part.ContourMarkings.Count == 0)
            {
                return overlays;
            }

            List<TriangleFace> triangles = ExtractTriangleSoup(mesh);
            if (triangles.Count == 0)
            {
                return overlays;
            }

            AppendTextMarkingOverlays(
                overlays,
                part.Markings,
                header,
                coordinateMode,
                triangles,
                warnings,
                displayedOverlaySourceLines);
            AppendContourMarkingOverlays(
                overlays,
                part.ContourMarkings,
                part.OuterBorders,
                header,
                coordinateMode,
                triangles,
                options,
                warnings,
                displayedOverlaySourceLines);
            return overlays;
        }

        private static void AppendTextMarkingOverlays(
            List<Polyline3> overlays,
            IReadOnlyList<DstvMarkingOperation> markings,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            IReadOnlyList<TriangleFace> triangles,
            List<DstvParseWarning> warnings,
            ISet<int>? displayedOverlaySourceLines)
        {
            float capHeight = ManufacturingStrokeFont.CapHeight;
            var textSegments = new List<StrokeSegment2>();

            foreach (DstvMarkingOperation marking in markings)
            {
                int overlayCountBefore = overlays.Count;
                Vector3 center;
                Vector3 axisX;
                Vector3 axisY;
                Vector3 outwardNormal;

                if (marking.ReferencePlane is not null)
                {
                    if (!TryResolveReferencePlanePlacement(
                            marking.ReferencePlane,
                            header,
                            coordinateMode,
                            triangles,
                            (float)marking.X,
                            (float)marking.Y,
                            out PlanePlacement placement))
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = marking.LineNumber,
                            Code = marking.Code,
                            Message = "Marking skipped because the referenced plane definition is invalid."
                        });
                        continue;
                    }

                    if (!TryRotatePlaneAxes(placement.AxisX, placement.AxisY, (float)marking.AngleDeg, out axisX, out axisY))
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = marking.LineNumber,
                            Code = marking.Code,
                            Message = "Marking skipped due to unsupported plane orientation."
                        });
                        continue;
                    }

                    center = placement.PointAt((float)marking.X, (float)marking.Y, MarkingSurfaceOffset);
                    outwardNormal = placement.Normal;
                }
                else
                {
                    if (!TryResolveMarkingAnchor(marking, header, coordinateMode, triangles, out center, out HoleAxis axis, out int entrySign))
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = marking.LineNumber,
                            Code = marking.Code,
                            Message = "Marking skipped due to unsupported face mapping in the active profile coordinate mode."
                        });
                        continue;
                    }

                    if (!TryGetMarkingAxes(coordinateMode, axis, entrySign, (float)marking.AngleDeg, out axisX, out axisY))
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = marking.LineNumber,
                            Code = marking.Code,
                            Message = "Marking skipped due to unsupported face orientation."
                        });
                        continue;
                    }

                    outwardNormal = GetAxisVector(axis) * entrySign;
                }

                string text = string.IsNullOrWhiteSpace(marking.Text) ? marking.Code : marking.Text.Trim();
                ManufacturingStrokeFont.BuildSegments(text, textSegments, out _);
                if (textSegments.Count == 0)
                {
                    continue;
                }

                float letterHeight = (float)Math.Abs(marking.LetterHeight);
                if (letterHeight <= Epsilon)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = marking.LineNumber,
                        Code = marking.Code,
                        Message = "Marking skipped because text height is zero."
                    });
                    continue;
                }

                float scale = letterHeight / capHeight;

                float minX = float.MaxValue;
                float minY = float.MaxValue;
                float maxX = float.MinValue;
                foreach (StrokeSegment2 segment in textSegments)
                {
                    minX = Math.Min(minX, Math.Min(segment.Start.X, segment.End.X));
                    minY = Math.Min(minY, Math.Min(segment.Start.Y, segment.End.Y));
                    maxX = Math.Max(maxX, Math.Max(segment.Start.X, segment.End.X));
                }

                float xOffset = float.IsFinite(minX) ? -minX : 0f;
                float yOffset = float.IsFinite(minY) ? -minY : 0f;
                float textAdvanceExtent =
                    float.IsFinite(maxX) && float.IsFinite(minX)
                        ? Math.Max(0f, (maxX - minX) * scale)
                        : 0f;
                bool reflectAdvance = TextMarkingOrientation.RequiresAdvanceReflection(
                    axisX,
                    axisY,
                    outwardNormal);

                foreach (StrokeSegment2 segment in textSegments)
                {
                    float ax = (segment.Start.X + xOffset) * scale;
                    float ay = (segment.Start.Y + yOffset) * scale;
                    float bx = (segment.End.X + xOffset) * scale;
                    float by = (segment.End.Y + yOffset) * scale;

                    // Reflect inside the exact pre-existing advance extent. This corrects
                    // mirrored lettering without moving its insertion plane or footprint.
                    ax = TextMarkingOrientation.PlaceAdvanceCoordinate(
                        ax,
                        textAdvanceExtent,
                        reflectAdvance);
                    bx = TextMarkingOrientation.PlaceAdvanceCoordinate(
                        bx,
                        textAdvanceExtent,
                        reflectAdvance);

                    Vector3 a = center + axisX * ax + axisY * ay;
                    Vector3 b = center + axisX * bx + axisY * by;

                    overlays.Add(new Polyline3
                    {
                        Closed = false,
                        SourceLine = marking.LineNumber,
                        DisplayLayer = PolylineDisplayLayer.TextMarking,
                        Points = new List<Vector3> { a, b }
                    });
                }

                if (overlays.Count > overlayCountBefore && marking.LineNumber > 0)
                {
                    displayedOverlaySourceLines?.Add(marking.LineNumber);
                }
            }
        }

        private static void AppendContourMarkingOverlays(
            List<Polyline3> overlays,
            IReadOnlyList<DstvContourBlock> contourMarkings,
            IReadOnlyList<DstvContourBlock> outerBorders,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            IReadOnlyList<TriangleFace> triangles,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings,
            ISet<int>? displayedOverlaySourceLines)
        {
            foreach (DstvContourBlock block in contourMarkings)
            {
                int overlayCountBefore = overlays.Count;
                List<Vector2> ring = ExpandContour(block, options.ArcSegments, warnings);
                if (ring.Count < 2)
                {
                    continue;
                }

                PlanePlacement placement;
                if (block.ReferencePlane is not null)
                {
                    Vector2 sample = ring[0];
                    if (!TryResolveReferencePlanePlacement(
                            block.ReferencePlane,
                            header,
                            coordinateMode,
                            triangles,
                            sample.X,
                            sample.Y,
                            out placement))
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = block.StartLine,
                            Code = block.Code,
                            Message = "Contour marking skipped because the referenced plane definition is invalid."
                        });
                        continue;
                    }
                }
                else
                {
                    if (!TryResolveContourMarkingPlacement(block, header, coordinateMode, triangles, warnings, out placement))
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = block.StartLine,
                            Code = block.Code,
                            Message = "Contour marking skipped due to unsupported face mapping in the active profile coordinate mode."
                        });
                        continue;
                    }
                }

                bool sourceClosed = IsClosedContourBlock(block);
                if (!sourceClosed && block.ReferencePlane is null && block.Points.Count == 2)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = block.StartLine,
                        Code = "MARKING-OPEN-CONTOUR-DIALECT",
                        Message = "Two-point KO/PU construction geometry is accepted only as a compatible open-marking preview dialect."
                    });
                }

                List<List<Vector2>> localPaths = new() { ring };
                bool wasClipped = false;
                if (block.ReferencePlane is null &&
                    block.Points.FirstOrDefault(point => point.Face != DstvFace.Unknown) is { } facePoint &&
                    TryBuildFaceMaterialDomain(
                        facePoint.Face,
                        outerBorders,
                        header,
                        options,
                        warnings,
                        out List<Vector2> materialDomain) &&
                    !IsPolylineInsideMaterialDomain(ring, sourceClosed, materialDomain))
                {
                    wasClipped = true;
                    localPaths = ClipPolylineToMaterialDomain(ring, sourceClosed, materialDomain);
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = block.StartLine,
                        Code = "MARKING-CLIPPED-TO-MATERIAL",
                        Message = localPaths.Count > 0
                            ? "Open or out-of-domain KO/PU construction geometry was clipped to the mapped face material domain for preview."
                            : "KO/PU geometry did not intersect the mapped face material domain and was omitted from preview."
                    });
                }

                foreach (List<Vector2> localPath in localPaths)
                {
                    if (localPath.Count < 2)
                    {
                        continue;
                    }

                    var points = new List<Vector3>(localPath.Count);
                    foreach (Vector2 point in localPath)
                    {
                        points.Add(placement.PointAt(point.X, point.Y, MarkingSurfaceOffset));
                    }

                    overlays.Add(new Polyline3
                    {
                        Closed = sourceClosed && !wasClipped,
                        SourceLine = block.StartLine,
                        DisplayLayer = PolylineDisplayLayer.GeometryMarking,
                        Points = points
                    });
                }

                if (overlays.Count > overlayCountBefore)
                {
                    if (block.StartLine > 0)
                    {
                        displayedOverlaySourceLines?.Add(block.StartLine);
                    }

                    foreach (DstvContourPoint point in block.Points.Where(point => point.LineNumber > 0))
                    {
                        displayedOverlaySourceLines?.Add(point.LineNumber);
                    }
                }
            }
        }

        private static bool TryBuildFaceMaterialDomain(
            DstvFace face,
            IReadOnlyList<DstvContourBlock> outerBorders,
            Headerizer header,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings,
            out List<Vector2> materialDomain)
        {
            DstvContourBlock? matching = outerBorders.FirstOrDefault(block =>
                block.ReferencePlane is null && block.Points.Any(point => point.Face == face));
            if (matching is not null)
            {
                var proxy = new DstvContourBlock
                {
                    Code = "KO",
                    StartLine = matching.StartLine,
                    Points = matching.Points
                        .Where(point => point.Face == face)
                        .ToList()
                };
                materialDomain = ExpandContour(proxy, options.ArcSegments, warnings);
                if (materialDomain.Count >= 3)
                {
                    return true;
                }
            }

            float length = header.NbLength > 0 ? header.NbLength : 0f;
            float faceSpan = face is DstvFace.Front or DstvFace.Behind
                ? header.NbProfileHeight
                : header.NbFlangeWidth > 0
                    ? header.NbFlangeWidth
                    : header.NbProfileHeight;
            if (length <= Epsilon || faceSpan <= Epsilon)
            {
                materialDomain = new List<Vector2>();
                return false;
            }

            materialDomain = BuildDefaultOuter(length, faceSpan);
            return true;
        }

        private static bool IsPolylineInsideMaterialDomain(
            IReadOnlyList<Vector2> points,
            bool closed,
            IReadOnlyList<Vector2> domain)
        {
            if (points.Count < 2 || domain.Count < 3 ||
                points.Any(point => !IsPointInPolygonInclusive(point, domain)))
            {
                return false;
            }

            int segmentCount = closed ? points.Count : points.Count - 1;
            for (int i = 0; i < segmentCount; i++)
            {
                Vector2 start = points[i];
                Vector2 end = points[(i + 1) % points.Count];
                float sourceLength = Vector2.Distance(start, end);
                float retainedLength = ClipSegmentToMaterialDomain(start, end, domain)
                    .Sum(segment => Vector2.Distance(segment.Start, segment.End));
                if (retainedLength + 0.05f < sourceLength)
                {
                    return false;
                }
            }

            return true;
        }

        private static List<List<Vector2>> ClipPolylineToMaterialDomain(
            IReadOnlyList<Vector2> points,
            bool closed,
            IReadOnlyList<Vector2> domain)
        {
            var fragments = new List<List<Vector2>>();
            if (points.Count < 2 || domain.Count < 3)
            {
                return fragments;
            }

            int segmentCount = closed ? points.Count : points.Count - 1;
            for (int i = 0; i < segmentCount; i++)
            {
                Vector2 start = points[i];
                Vector2 end = points[(i + 1) % points.Count];
                foreach ((Vector2 clippedStart, Vector2 clippedEnd) in
                         ClipSegmentToMaterialDomain(start, end, domain))
                {
                    if (Vector2.DistanceSquared(clippedStart, clippedEnd) <= 1e-8f)
                    {
                        continue;
                    }

                    if (fragments.Count > 0 &&
                        Vector2.DistanceSquared(fragments[^1][^1], clippedStart) <= 0.0025f)
                    {
                        fragments[^1].Add(clippedEnd);
                    }
                    else
                    {
                        fragments.Add(new List<Vector2> { clippedStart, clippedEnd });
                    }
                }
            }

            return fragments;
        }

        private static List<(Vector2 Start, Vector2 End)> ClipSegmentToMaterialDomain(
            Vector2 start,
            Vector2 end,
            IReadOnlyList<Vector2> domain)
        {
            var parameters = new List<float> { 0f, 1f };
            Vector2 direction = end - start;
            for (int i = 0; i < domain.Count; i++)
            {
                Vector2 edgeStart = domain[i];
                Vector2 edgeEnd = domain[(i + 1) % domain.Count];
                Vector2 edgeDirection = edgeEnd - edgeStart;
                float denominator = Cross2D(direction, edgeDirection);
                if (Math.Abs(denominator) <= Epsilon)
                {
                    continue;
                }

                Vector2 offset = edgeStart - start;
                float t = Cross2D(offset, edgeDirection) / denominator;
                float u = Cross2D(offset, direction) / denominator;
                if (t >= -Epsilon && t <= 1f + Epsilon &&
                    u >= -Epsilon && u <= 1f + Epsilon)
                {
                    parameters.Add(Math.Clamp(t, 0f, 1f));
                }
            }

            float[] ordered = parameters
                .OrderBy(value => value)
                .DistinctBy(value => MathF.Round(value, 6))
                .ToArray();
            var retained = new List<(Vector2 Start, Vector2 End)>();
            for (int i = 0; i + 1 < ordered.Length; i++)
            {
                float startT = ordered[i];
                float endT = ordered[i + 1];
                if (endT - startT <= Epsilon)
                {
                    continue;
                }

                float midpointT = (startT + endT) * 0.5f;
                if (!IsPointInPolygonInclusive(start + direction * midpointT, domain))
                {
                    continue;
                }

                retained.Add((start + direction * startT, start + direction * endT));
            }

            return retained;
        }

        private static bool IsPointInPolygonInclusive(Vector2 point, IReadOnlyList<Vector2> polygon)
        {
            const float boundaryTolerance = 0.05f;
            float boundaryToleranceSq = boundaryTolerance * boundaryTolerance;
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[j];
                Vector2 b = polygon[i];
                if (DistanceSquaredPointToSegment2D(point, a, b) <= boundaryToleranceSq)
                {
                    return true;
                }

                bool crosses = (a.Y > point.Y) != (b.Y > point.Y) &&
                    point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X;
                if (crosses)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static float Cross2D(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

        private static bool TryResolveContourMarkingPlacement(
            DstvContourBlock block,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            IReadOnlyList<TriangleFace> triangles,
            List<DstvParseWarning> warnings,
            out PlanePlacement placement)
        {
            placement = default;
            DstvContourPoint? samplePoint = block.Points.FirstOrDefault(point => point.Face != DstvFace.Unknown);
            if (samplePoint is null)
            {
                return false;
            }

            DstvFace[] faces = block.Points
                .Select(point => point.Face)
                .Where(face => face != DstvFace.Unknown)
                .Distinct()
                .ToArray();
            if (faces.Length > 1)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = block.StartLine,
                    Code = block.Code,
                    Message = "Contour marking spans multiple faces; only a single-face contour marking is supported."
                });
                return false;
            }

            float searchRadius = ResolveContourMarkingSearchRadius(block.Points);
            if (!TryResolveFaceSurfacePoint(
                    samplePoint.Face,
                    (float)samplePoint.X,
                    (float)samplePoint.Y,
                    searchRadius,
                    header,
                    coordinateMode,
                    triangles,
                    out Vector3 surfacePoint,
                    out HoleAxis axis,
                    out int entrySign))
            {
                return false;
            }

            if (!TryGetMarkingAxes(coordinateMode, axis, entrySign, 0f, out Vector3 axisX, out Vector3 axisY))
            {
                return false;
            }

            Vector3 origin = surfacePoint - axisX * (float)samplePoint.X - axisY * (float)samplePoint.Y;
            Vector3 normal = GetAxisVector(axis) * entrySign;
            placement = new PlanePlacement(origin, axisX, axisY, normal);
            return true;
        }

        private static float ResolveContourMarkingSearchRadius(IReadOnlyList<DstvContourPoint> points)
        {
            if (points.Count == 0)
            {
                return 6f;
            }

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;
            foreach (DstvContourPoint point in points)
            {
                minX = Math.Min(minX, (float)point.X);
                minY = Math.Min(minY, (float)point.Y);
                maxX = Math.Max(maxX, (float)point.X);
                maxY = Math.Max(maxY, (float)point.Y);
            }

            float spanX = float.IsFinite(minX) && float.IsFinite(maxX) ? maxX - minX : 0f;
            float spanY = float.IsFinite(minY) && float.IsFinite(maxY) ? maxY - minY : 0f;
            // Placement needs only a local surface probe at the first marking point. Raw
            // KO/PU construction lines can span an entire member (or extend far outside it),
            // so their length must never expand the probe far enough to select another
            // parallel section face.
            return Math.Clamp(Math.Max(spanX, spanY) * 0.35f, 6f, 50f);
        }

        private static bool IsClosedContourBlock(DstvContourBlock block)
        {
            List<DstvContourPoint> raw = GetContourExpansionSourcePoints(block);
            if (raw.Count < 3)
            {
                return false;
            }

            Vector2 first = new((float)raw[0].X, (float)raw[0].Y);
            Vector2 last = new((float)raw[^1].X, (float)raw[^1].Y);
            return Vector2.DistanceSquared(first, last) <= 1e-8f;
        }

        private static List<DstvContourPoint> GetContourExpansionSourcePoints(DstvContourBlock block)
        {
            if (block.ReferencePlane is not null || IsContourMarkingCode(block.Code))
            {
                return block.Points.ToList();
            }

            return block.Points
                .Where(point => point.Face is DstvFace.Front or DstvFace.Behind)
                .ToList();
        }

        private static bool IsContourMarkingCode(string code)
        {
            return string.Equals(code, "KO", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(code, "PU", StringComparison.OrdinalIgnoreCase) ||
                   IsPlaneScopedCode(code, 'K') ||
                   IsPlaneScopedCode(code, 'P');
        }

        private static bool IsPlaneScopedCode(string code, char prefix)
        {
            return code.Length == 2 &&
                   char.ToUpperInvariant(code[0]) == prefix &&
                   char.IsDigit(code[1]);
        }

        private static bool TryResolveReferencePlanePlacement(
            DstvReferencePlaneDefinition plane,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            IReadOnlyList<TriangleFace> triangles,
            float sampleX,
            float sampleY,
            out PlanePlacement placement)
        {
            placement = default;

            Vector3 origin = MapPiecePointToWorld(plane.Origin, header, coordinateMode);
            Vector3 xAxisWorld = MapPiecePointToWorld(plane.XAxisPoint, header, coordinateMode) - origin;
            Vector3 yAxisWorld = MapPiecePointToWorld(plane.YAxisPoint, header, coordinateMode) - origin;
            if (xAxisWorld.LengthSquared() <= Epsilon || yAxisWorld.LengthSquared() <= Epsilon)
            {
                return false;
            }

            Vector3 axisX = Vector3.Normalize(xAxisWorld);
            Vector3 axisY = Vector3.Normalize(yAxisWorld);
            Vector3 normal = Vector3.Cross(axisX, axisY);
            if (normal.LengthSquared() <= Epsilon)
            {
                return false;
            }

            normal = Vector3.Normalize(normal);
            Vector3 samplePoint = origin + axisX * sampleX + axisY * sampleY;
            normal = AlignPlaneNormalToSurface(samplePoint, normal, triangles);
            placement = new PlanePlacement(origin, axisX, axisY, normal);
            return true;
        }

        private static Vector3 MapPiecePointToWorld(Vector3 point, Headerizer header, HoleCoordinateMode coordinateMode)
        {
            float length = header.NbLength > 0 ? header.NbLength : 1f;
            float height = header.NbProfileHeight > 0 ? header.NbProfileHeight : 1f;
            float topBottomSpan = ResolveTopBottomSpan(header, coordinateMode);

            return coordinateMode switch
            {
                HoleCoordinateMode.BProfile => new Vector3(
                    point.X - length * 0.5f,
                    point.Y - height * 0.5f,
                    point.Z - (float)ResolvePlateThickness(header) * 0.5f),
                _ => new Vector3(
                    point.Y - topBottomSpan * 0.5f,
                    point.Z - height * 0.5f,
                    point.X - length * 0.5f)
            };
        }

        private static Vector3 AlignPlaneNormalToSurface(
            Vector3 samplePoint,
            Vector3 normal,
            IReadOnlyList<TriangleFace> triangles)
        {
            const float minimumNormalAlignment = 0.9f;
            float bestDistanceSq = float.MaxValue;
            Vector3 bestNormal = Vector3.Zero;
            bool found = false;

            for (int i = 0; i < triangles.Count; i++)
            {
                TriangleFace triangle = triangles[i];
                if (!TryGetTriangleNormal(triangle, out Vector3 triangleNormal))
                {
                    continue;
                }

                // A thin part or a sample near an edge can make a perpendicular side-wall
                // centroid closer than the intended face. Such a wall cannot establish which
                // side of this reference plane is outward, and using it can leave reversed
                // text offset into the material.
                float normalAlignment = MathF.Abs(Vector3.Dot(triangleNormal, normal));
                if (normalAlignment < minimumNormalAlignment)
                {
                    continue;
                }

                Vector3 centroid = GetTriangleCentroid(triangle);
                float planeDistance = MathF.Abs(Vector3.Dot(centroid - samplePoint, normal));
                if (planeDistance > 3.0f)
                {
                    continue;
                }

                float distanceSq = Vector3.DistanceSquared(centroid, samplePoint);
                if (distanceSq >= bestDistanceSq)
                {
                    continue;
                }

                bestDistanceSq = distanceSq;
                bestNormal = triangleNormal;
                found = true;
            }

            if (found && Vector3.Dot(bestNormal, normal) < 0f)
            {
                return -normal;
            }

            return normal;
        }

        private static bool TryRotatePlaneAxes(
            Vector3 basisX,
            Vector3 basisY,
            float angleDeg,
            out Vector3 axisX,
            out Vector3 axisY)
        {
            if (basisX.LengthSquared() <= Epsilon || basisY.LengthSquared() <= Epsilon)
            {
                axisX = Vector3.Zero;
                axisY = Vector3.Zero;
                return false;
            }

            float angleRad = MathF.PI * angleDeg / 180f;
            float cos = MathF.Cos(angleRad);
            float sin = MathF.Sin(angleRad);

            axisX = basisX * cos + basisY * sin;
            axisY = basisY * cos - basisX * sin;

            if (axisX.LengthSquared() <= Epsilon || axisY.LengthSquared() <= Epsilon)
            {
                axisX = Vector3.Zero;
                axisY = Vector3.Zero;
                return false;
            }

            axisX = Vector3.Normalize(axisX);
            axisY = Vector3.Normalize(axisY);
            return true;
        }

        private static bool TryResolveMarkingAnchor(
            DstvMarkingOperation marking,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            IReadOnlyList<TriangleFace> triangles,
            out Vector3 center,
            out HoleAxis axis,
            out int entrySign)
        {
            axis = HoleAxis.Z;
            center = Vector3.Zero;
            entrySign = 1;

            if (!TryResolveFaceSurfacePoint(
                    marking.Face,
                    (float)marking.X,
                    (float)marking.Y,
                    Math.Max(3f, (float)Math.Abs(marking.LetterHeight) * 2f),
                    header,
                    coordinateMode,
                    triangles,
                    out center,
                    out axis,
                    out entrySign))
            {
                return false;
            }

            center += GetAxisVector(axis) * (entrySign * MarkingSurfaceOffset);
            return true;
        }

        private static bool TryResolveFaceSurfacePoint(
            DstvFace face,
            float x,
            float y,
            float searchRadius,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            IReadOnlyList<TriangleFace> triangles,
            out Vector3 point,
            out HoleAxis axis,
            out int entrySign)
        {
            axis = HoleAxis.Z;
            entrySign = 1;
            point = Vector3.Zero;

            var probe = new DstvHoleOperation
            {
                Face = face,
                X = x,
                Y = y,
                Diameter = 1.0
            };

            if (!TryResolveHoleMapping(probe, header, coordinateMode, out axis, out entrySign, out float centerA, out float centerB))
            {
                return false;
            }

            float entryCoord = coordinateMode == HoleCoordinateMode.BProfile
                ? ResolveNominalFaceEntryCoordinate(header, axis, entrySign)
                : ResolveFaceEntryCoordinate(
                    triangles,
                    header,
                    coordinateMode,
                    axis,
                    entrySign,
                    centerA,
                    centerB,
                    searchRadius);

            if (!float.IsFinite(entryCoord))
            {
                return false;
            }

            point = ComposePointFromMapping(coordinateMode, axis, entryCoord, centerA, centerB);
            return true;
        }

        private static float ResolveFaceEntryCoordinate(
            IReadOnlyList<TriangleFace> triangles,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            HoleAxis axis,
            int entrySign,
            float centerA,
            float centerB,
            float searchRadius)
        {
            float? preferredPlane = TryResolvePreferredLegacyFacePlane(
                header,
                axis,
                entrySign,
                out float semanticPlane)
                ? semanticPlane
                : null;
            return TryResolveProjectedFacePlane(
                triangles,
                coordinateMode,
                axis,
                entrySign,
                centerA,
                centerB,
                searchRadius,
                preferredPlane,
                out float projectedPlane)
                ? projectedPlane
                : float.NaN;
        }

        private static bool TryResolvePreferredLegacyFacePlane(
            Headerizer header,
            HoleAxis axis,
            int entrySign,
            out float planeCoordinate)
        {
            planeCoordinate = 0f;
            string profileCode = header.StCodeProfile?.Trim() ?? string.Empty;
            DstvFace face = axis == HoleAxis.X
                ? (entrySign > 0 ? DstvFace.Front : DstvFace.Behind)
                : (entrySign > 0 ? DstvFace.Top : DstvFace.Bottom);
            if (axis != HoleAxis.Z && TryPlanarContourFrame(header, face, out var frame))
            {
                planeCoordinate = entrySign > 0 ? frame.High : frame.Low;
                return true;
            }
            float halfDimension = profileCode.ToUpperInvariant() switch
            {
                "I" => axis switch
                {
                    HoleAxis.X when header.NbWebThickness > Epsilon => header.NbWebThickness * 0.5f,
                    HoleAxis.Y when header.NbProfileHeight > Epsilon => header.NbProfileHeight * 0.5f,
                    _ => 0f
                },
                "M" => axis switch
                {
                    HoleAxis.X when header.NbFlangeWidth > Epsilon => header.NbFlangeWidth * 0.5f,
                    HoleAxis.Y when header.NbProfileHeight > Epsilon => header.NbProfileHeight * 0.5f,
                    _ => 0f
                },
                _ => 0f
            };
            if (halfDimension <= Epsilon)
            {
                return false;
            }

            planeCoordinate = entrySign > 0 ? halfDimension : -halfDimension;
            return true;
        }

        private static bool TryResolveProjectedFacePlane(
            IReadOnlyList<TriangleFace> triangles,
            HoleCoordinateMode coordinateMode,
            HoleAxis axis,
            int entrySign,
            float centerA,
            float centerB,
            float searchRadius,
            float? preferredPlane,
            out float planeCoordinate)
        {
            planeCoordinate = 0f;
            bool found = false;
            float bestProjectedDistanceSq = float.MaxValue;
            Vector2 center = new(centerA, centerB);
            Vector3 axisVector = GetAxisVector(axis);
            // The modified legacy characterization mesh may already contain the hole
            // opening, so the BO center can legitimately sit one feature radius away
            // from the nearest surviving surface triangle. Normal alignment still
            // prevents end caps and unrelated section faces from becoming anchors.
            float edgeTolerance = Math.Max(0.75f, searchRadius);
            float edgeToleranceSq = edgeTolerance * edgeTolerance;

            foreach (TriangleFace triangle in triangles)
            {
                if (!TryGetTriangleNormal(triangle, out Vector3 normal) ||
                    Math.Abs(Vector3.Dot(normal, axisVector)) < 0.90f)
                {
                    continue;
                }

                Vector2 a = GetFootprintCoordinates(triangle.A, coordinateMode, axis);
                Vector2 b = GetFootprintCoordinates(triangle.B, coordinateMode, axis);
                Vector2 c = GetFootprintCoordinates(triangle.C, coordinateMode, axis);
                float distanceSq = 0f;
                if (!PointInTriangle2D(center, a, b, c))
                {
                    distanceSq = Math.Min(
                        DistanceSquaredPointToSegment2D(center, a, b),
                        Math.Min(
                            DistanceSquaredPointToSegment2D(center, b, c),
                            DistanceSquaredPointToSegment2D(center, c, a)));
                    if (distanceSq > edgeToleranceSq)
                    {
                        continue;
                    }
                }

                float candidate = (
                    GetAxisValue(triangle.A, axis) +
                    GetAxisValue(triangle.B, axis) +
                    GetAxisValue(triangle.C, axis)) / 3f;
                if (!float.IsFinite(candidate))
                {
                    continue;
                }

                const float semanticPlaneTolerance =
                    (float)(GeometryToleranceContext.DefaultDimensionalToleranceMillimetres * 2d);
                if (preferredPlane.HasValue &&
                    Math.Abs(candidate - preferredPlane.Value) > semanticPlaneTolerance)
                {
                    continue;
                }

                const float distanceTieToleranceSq = 0.0025f;
                bool better = !found ||
                    distanceSq < bestProjectedDistanceSq - distanceTieToleranceSq ||
                    (Math.Abs(distanceSq - bestProjectedDistanceSq) <= distanceTieToleranceSq &&
                     IsMoreOuterAxisCoordinate(candidate, planeCoordinate, entrySign));
                if (better)
                {
                    found = true;
                    bestProjectedDistanceSq = distanceSq;
                    planeCoordinate = candidate;
                }
            }

            return found;
        }

        private static bool IsMoreOuterAxisCoordinate(float candidate, float current, int entrySign)
        {
            if (entrySign > 0)
            {
                return candidate > current + Epsilon;
            }

            return candidate < current - Epsilon;
        }

        private static float ResolveOuterAxisCoordinate(IReadOnlyList<TriangleFace> triangles, HoleAxis axis, int entrySign)
        {
            (float axisMin, float axisMax) = GetAxisRange(triangles, axis);
            return entrySign > 0 ? axisMax : axisMin;
        }

        private static float ResolveNominalFaceEntryCoordinate(Headerizer header, HoleAxis axis, int entrySign)
        {
            float signedHalfValue;
            switch (axis)
            {
                case HoleAxis.Z:
                    signedHalfValue = (float)ResolvePlateThickness(header) * 0.5f;
                    break;
                case HoleAxis.Y:
                    signedHalfValue = header.NbProfileHeight > 0
                        ? header.NbProfileHeight * 0.5f
                        : (float)ResolvePlateThickness(header) * 0.5f;
                    break;
                case HoleAxis.X:
                    signedHalfValue = header.NbFlangeWidth > 0
                        ? header.NbFlangeWidth * 0.5f
                        : header.NbProfileHeight > 0
                            ? header.NbProfileHeight * 0.5f
                            : 0.5f;
                    break;
                default:
                    signedHalfValue = 0.5f;
                    break;
            }

            return entrySign > 0 ? signedHalfValue : -signedHalfValue;
        }

        private static Vector3 ComposePointFromMapping(
            HoleCoordinateMode coordinateMode,
            HoleAxis axis,
            float axisCoord,
            float centerA,
            float centerB)
        {
            return coordinateMode switch
            {
                HoleCoordinateMode.BProfile => axis switch
                {
                    HoleAxis.Z => new Vector3(centerA, centerB, axisCoord),
                    HoleAxis.Y => new Vector3(centerA, axisCoord, centerB),
                    HoleAxis.X => new Vector3(axisCoord, centerB, centerA),
                    _ => new Vector3(centerA, centerB, axisCoord)
                },
                _ => axis switch
                {
                    HoleAxis.X => new Vector3(axisCoord, centerB, centerA),
                    HoleAxis.Y => new Vector3(centerB, axisCoord, centerA),
                    HoleAxis.Z => new Vector3(centerA, centerB, axisCoord),
                    _ => new Vector3(centerA, centerB, axisCoord)
                }
            };
        }

        private static bool TryGetMarkingAxes(
            HoleCoordinateMode coordinateMode,
            HoleAxis normalAxis,
            int entrySign,
            float angleDeg,
            out Vector3 axisX,
            out Vector3 axisY)
        {
            Vector3 basisX;
            Vector3 basisY;

            switch (coordinateMode)
            {
                case HoleCoordinateMode.BProfile:
                    basisX = Vector3.UnitX;
                    basisY = normalAxis switch
                    {
                        HoleAxis.Z => Vector3.UnitY,
                        HoleAxis.Y => Vector3.UnitZ,
                        _ => Vector3.Zero
                    };
                    break;

                case HoleCoordinateMode.LegacyProfile:
                    switch (normalAxis)
                    {
                        case HoleAxis.X:
                            basisX = Vector3.UnitZ;
                            basisY = Vector3.UnitY;
                            break;
                        case HoleAxis.Y:
                            basisX = Vector3.UnitZ;
                            basisY = Vector3.UnitX;
                            break;
                        default:
                            basisX = Vector3.Zero;
                            basisY = Vector3.Zero;
                            break;
                    }
                    break;

                default:
                    axisX = Vector3.Zero;
                    axisY = Vector3.Zero;
                    return false;
            }

            if (basisX == Vector3.Zero || basisY == Vector3.Zero)
            {
                axisX = Vector3.Zero;
                axisY = Vector3.Zero;
                return false;
            }

            float angleRad = MathF.PI * angleDeg / 180f;
            float cos = MathF.Cos(angleRad);
            float sin = MathF.Sin(angleRad);

            axisX = basisX * cos + basisY * sin;
            axisY = basisY * cos - basisX * sin;

            if (axisX.LengthSquared() <= Epsilon || axisY.LengthSquared() <= Epsilon)
            {
                axisX = Vector3.Zero;
                axisY = Vector3.Zero;
                return false;
            }

            axisX = Vector3.Normalize(axisX);
            axisY = Vector3.Normalize(axisY);
            return true;
        }

        private static Mesh BuildLegacyProfileMesh(Headerizer header)
        {
            (float[] rawVerts, int vertCount) = ProfileRender.CalculateVerticesCount.RenderProfile(
                RoundProfileDesignation.Resolve(header),
                header.NbLength,
                header.NbWebThickness,
                header.NbFlangeWidth,
                header.NbProfileHeight,
                header.NbFlangeThickness);

            var mesh = new Mesh();
            for (int i = 0; i < vertCount; i++)
            {
                int offset = i * 6;
                mesh.Vertices.Add(new Vector3(rawVerts[offset], rawVerts[offset + 1], rawVerts[offset + 2]));
                mesh.Indices.Add(i);
                mesh.Triangles.Add(i);
            }

            return mesh;
        }

        private static Mesh BuildValidatedLegacySolidPreview(
            DstvPartModel part,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings,
            out Mesh profileBoundarySourceMesh,
            out Mesh featureEdgeSourceMesh,
            out HashSet<int> previewAppliedOperationLines)
        {
            options.CancellationToken.ThrowIfCancellationRequested();
            previewAppliedOperationLines = [];
            string profile = RoundProfileDesignation.Resolve(part.Header);
            if (string.Equals(part.Header.StCodeProfile?.Trim(), "R", StringComparison.OrdinalIgnoreCase))
            {
                if (profile == "R")
                {
                    string reason = "Generic R requires an explicit solid-round or tube designation consistent with the circular stock dimensions.";
                    warnings.Add(new DstvParseWarning { LineNumber = part.SourceSnapshot is null ? 0 : 9,
                        Code = "SECTION-STOCK-UNAVAILABLE", Message = reason });
                    previewAppliedOperationLines = [];
                    profileBoundarySourceMesh = featureEdgeSourceMesh = new Mesh();
                    return profileBoundarySourceMesh;
                }
                warnings.Add(new DstvParseWarning { LineNumber = part.SourceSnapshot is null ? 0 : 9, Code = "ROUND-DESIGNATION-RESOLVED",
                    Message = $"Generic R stock '{part.Header.StProfile}' identifies {(profile == "RO" ? "a round tube" : "a solid round bar")} ({profile})." });
            }
            if ((profile is "RU" or "RO") && (part.OuterBorders.Count != 0 || part.InnerBorders.Count != 0))
                return BuildDevelopedRound(part, options, warnings, out profileBoundarySourceMesh,
                    out featureEdgeSourceMesh, out previewAppliedOperationLines);
            if ((profile is "L" or "U" or "M" or "T") &&
                (profile == "U" && part.Holes.Count != 0 || part.OuterBorders.Count != 0 || part.InnerBorders.Count != 0 ||
                 part.Header.NbFlangeStartCut != 0 || part.Header.NbFlangeEndCut != 0 ||
                 part.Header.NbWebStartCut != 0 || part.Header.NbWebEndCut != 0))
                return BuildPlanarProfileContours(part, options, warnings, out profileBoundarySourceMesh,
                    out featureEdgeSourceMesh, out previewAppliedOperationLines);
            bool isIProfile = string.Equals(
                part.Header.StCodeProfile,
                "I",
                StringComparison.OrdinalIgnoreCase);
            if (isIProfile)
            {
                if (part.OuterBorders.Count != 0 || part.InnerBorders.Count != 0)
                {
                    var contourWarnings = new List<DstvParseWarning>();
                    try
                    {
                        Mesh shaped = BuildPlanarBeamContours(part, options, contourWarnings, out profileBoundarySourceMesh,
                            out featureEdgeSourceMesh, out previewAppliedOperationLines);
                        warnings.AddRange(contourWarnings);
                        return shaped;
                    }
                    catch (InvalidDataException exception)
                    {
                        warnings.Add(new DstvParseWarning { Code = "I-CONTOUR-RECOVERY",
                            Message = $"Face-contour assembly could not be verified ({exception.Message.Split('\n')[0]}). Trying the integrated web/flange construction." });
                    }
                }
                ValidateIntegratedISectionFeatureFaces(part);
            }

            if (profile is "C" or "SO")
            {
                return BuildSectionContours(part, options, warnings, out profileBoundarySourceMesh,
                    out featureEdgeSourceMesh, out previewAppliedOperationLines);
            }

            Mesh mesh = BuildValidatedLegacyStock(part, options, warnings);
            PrintableMeshTopologyReport report = PrintableMeshTopologyValidator.Validate(
                mesh,
                cancellationToken: options.CancellationToken);
            if (!report.IsPrintable)
            {
                throw new InvalidDataException(
                    "Coherent nominal profile validation failed. " +
                    report.ToDiagnosticText());
            }

            if (isIProfile && (part.Holes.Count > 0 || part.InnerBorders.Count > 0))
            {
                profileBoundarySourceMesh = CloneMesh(mesh);
                mesh = BuildValidatedIStockWithIntegratedThroughFeatures(
                    part,
                    options,
                    warnings);
                report = PrintableMeshTopologyValidator.Validate(
                    mesh,
                    cancellationToken: options.CancellationToken);
                if (!report.IsPrintable)
                {
                    throw new InvalidDataException(
                        "Integrated I-section feature validation failed. " +
                        report.ToDiagnosticText());
                }

                warnings.Add(new DstvParseWarning
                {
                    LineNumber = 0,
                    Code = "VALIDATED-SOLID-PREVIEW",
                    Message =
                        $"Built one closed polygonal I-section volume with {part.Holes.Count} " +
                        $"BO feature(s) and {part.InnerBorders.Count} IK contour(s). " +
                        $"Topology: {report.AcceptedTriangleCount} triangles, " +
                        $"{report.BoundaryEdgeCount} boundary edges, " +
                        $"{report.NonManifoldEdgeCount} non-manifold edges."
                });
                AddUnappliedCutPlaneWarning(part, warnings);
                previewAppliedOperationLines = CollectPreviewAppliedOperationLines(
                    part,
                    includeOuterContours: true);
                // The overlay edge source is the validated, feature-integrated
                // topology—not the nominal I section captured before its openings.
                featureEdgeSourceMesh = mesh;
                return mesh;
            }

            int appliedInnerContours = 0;
            foreach (DstvContourBlock inner in part.InnerBorders)
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                Mesh cutter = BuildValidatedIContourCutter(
                    part.Header,
                    inner,
                    options.ArcSegments,
                    warnings);
                mesh = RequireBooleanSuccess(
                    BspMeshBoolean.Subtract(
                        mesh,
                        cutter,
                        cancellationToken: options.CancellationToken),
                    $"IK contour at line {inner.StartLine}",
                    warnings);
                appliedInnerContours++;
            }

            // Preserve the historical pre-BO stock contract for validation probes.
            profileBoundarySourceMesh = CloneMesh(mesh);

            int appliedHoles = 0;
            foreach (DstvHoleOperation hole in part.Holes)
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                IReadOnlyList<TriangleFace> triangles = ExtractTriangleSoup(mesh);
                if (!TryCreateHoleCutDescriptor(
                        hole,
                        part.Header,
                        HoleCoordinateMode.LegacyProfile,
                        triangles,
                        out HoleCutDescriptor descriptor,
                        out string warningMessage))
                {
                    throw new InvalidDataException(
                        $"BO line {hole.LineNumber} could not be applied: {warningMessage}");
                }

                Mesh cutter = BuildValidatedHoleCutter(descriptor, options.ArcSegments);
                mesh = RequireBooleanSuccess(
                    BspMeshBoolean.Subtract(
                        mesh,
                        cutter,
                        cancellationToken: options.CancellationToken),
                    $"BO feature at line {hole.LineNumber}",
                    warnings);
                appliedHoles++;
            }

            report = PrintableMeshTopologyValidator.Validate(
                mesh,
                cancellationToken: options.CancellationToken);
            if (!report.IsPrintable)
            {
                throw new InvalidDataException(
                    "Feature-applied profile validation failed. " +
                    report.ToDiagnosticText());
            }

            warnings.Add(new DstvParseWarning
            {
                LineNumber = 0,
                Code = "VALIDATED-SOLID-PREVIEW",
                Message =
                    $"Built one closed polygonal volume with {appliedHoles} BO feature(s) " +
                    $"and {appliedInnerContours} IK contour(s). " +
                    $"Topology: {report.AcceptedTriangleCount} triangles, " +
                    $"{report.BoundaryEdgeCount} boundary edges, " +
                    $"{report.NonManifoldEdgeCount} non-manifold edges."
            });

            AddUnappliedCutPlaneWarning(part, warnings);

            previewAppliedOperationLines = CollectPreviewAppliedOperationLines(
                part,
                includeOuterContours: isIProfile);
            // Preserve only the edges of the solid that passed the final topology
            // gate. This keeps IK and BO boundaries aligned with the displayed mesh.
            featureEdgeSourceMesh = mesh;
            return mesh;
        }

        private static HashSet<int> CollectPreviewAppliedOperationLines(
            DstvPartModel part,
            bool includeOuterContours)
        {
            var lines = new HashSet<int>();
            foreach (DstvHoleOperation hole in part.Holes)
            {
                if (hole.LineNumber > 0)
                {
                    lines.Add(hole.LineNumber);
                }
            }

            AddContourLines(part.InnerBorders);
            if (includeOuterContours)
            {
                AddContourLines(part.OuterBorders);
            }

            return lines;

            void AddContourLines(IEnumerable<DstvContourBlock> contours)
            {
                foreach (DstvContourBlock contour in contours)
                {
                    if (contour.StartLine > 0)
                    {
                        lines.Add(contour.StartLine);
                    }

                    foreach (DstvContourPoint point in contour.Points)
                    {
                        if (point.LineNumber > 0)
                        {
                            lines.Add(point.LineNumber);
                        }
                    }
                }
            }
        }

        private static Mesh BuildValidatedIStockWithIntegratedThroughFeatures(
            DstvPartModel part,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings)
        {
            ValidateIntegratedISectionFeatureFaces(part);

            Headerizer header = part.Header;
            float length = RequirePositiveDimension(header.NbLength, "I-section length");
            float height = RequirePositiveDimension(header.NbProfileHeight, "I-section height");
            float width = RequirePositiveDimension(header.NbFlangeWidth, "I-section flange width");
            float webThickness = RequirePositiveDimension(header.NbWebThickness, "I-section web thickness");
            float flangeThickness = RequirePositiveDimension(header.NbFlangeThickness, "I-section flange thickness");
            if (webThickness >= width || flangeThickness * 2f >= height)
            {
                throw new InvalidDataException("I-section thicknesses do not fit the stated section dimensions.");
            }

            List<Vector2> webOuter = ResolveValidatedFaceOuterRing(
                part.OuterBorders,
                DstvFace.Front,
                DstvFace.Behind,
                length,
                height,
                options.ArcSegments,
                warnings);
            List<Vector2> topOuter = ResolveValidatedFaceOuterRing(
                part.OuterBorders,
                DstvFace.Top,
                DstvFace.Unknown,
                length,
                width,
                options.ArcSegments,
                warnings);
            List<Vector2> bottomOuter = ResolveValidatedFaceOuterRing(
                part.OuterBorders,
                DstvFace.Bottom,
                DstvFace.Unknown,
                length,
                width,
                options.ArcSegments,
                warnings);

            List<IReadOnlyList<Vector2>> webFeatures = BuildIntegratedFaceFeatureRings(
                part,
                DstvFace.Front,
                DstvFace.Behind,
                length,
                height,
                webThickness,
                options.ArcSegments,
                warnings);
            List<IReadOnlyList<Vector2>> topFeatures = BuildIntegratedFaceFeatureRings(
                part,
                DstvFace.Top,
                DstvFace.Unknown,
                length,
                width,
                flangeThickness,
                options.ArcSegments,
                warnings);
            List<IReadOnlyList<Vector2>> bottomFeatures = BuildIntegratedFaceFeatureRings(
                part,
                DstvFace.Bottom,
                DstvFace.Unknown,
                length,
                width,
                flangeThickness,
                options.ArcSegments,
                warnings);

            Mesh web = UnifiedProfileMeshBuilder.BuildPlanarRegion(
                CenterSourceRing(webOuter, length, height),
                webFeatures,
                -webThickness * 0.5f,
                webThickness * 0.5f,
                UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX);
            Mesh top = UnifiedProfileMeshBuilder.BuildPlanarRegion(
                CenterSourceRing(topOuter, length, width),
                topFeatures,
                height * 0.5f - flangeThickness,
                height * 0.5f,
                UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY);
            Mesh bottom = UnifiedProfileMeshBuilder.BuildPlanarRegion(
                CenterSourceRing(bottomOuter, length, width),
                bottomFeatures,
                -height * 0.5f,
                -height * 0.5f + flangeThickness,
                UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY);

            Mesh combined = RequireBooleanSuccess(
                BspMeshBoolean.Union(
                    web,
                    top,
                    cancellationToken: options.CancellationToken),
                "feature-integrated I-section web/top-flange union",
                warnings);
            combined = RequireBooleanSuccess(
                BspMeshBoolean.Union(
                    combined,
                    bottom,
                    cancellationToken: options.CancellationToken),
                "feature-integrated I-section web/bottom-flange union",
                warnings);
            AddISectionRootRadiusApproximationWarning(header, warnings);
            return combined;
        }

        private static void ValidateIntegratedISectionFeatureFaces(DstvPartModel part)
        {
            DstvHoleOperation? unsupportedHole = part.Holes.FirstOrDefault(
                hole => GetIntegratedISectionFaceGroup(hole.Face) < 0);
            if (unsupportedHole is not null)
            {
                throw new InvalidDataException(
                    $"BO line {unsupportedHole.LineNumber} has no supported physical " +
                    "I-section face and cannot be counted as applied.");
            }

            ValidateContourFaces(part.OuterBorders, "AK");
            ValidateContourFaces(part.InnerBorders, "IK");

            static void ValidateContourFaces(
                IEnumerable<DstvContourBlock> blocks,
                string code)
            {
                foreach (DstvContourBlock block in blocks)
                {
                    int[] groups = block.Points
                        .Select(point => GetIntegratedISectionFaceGroup(point.Face))
                        .Distinct()
                        .ToArray();
                    if (groups.Length != 1 || groups[0] < 0)
                    {
                        throw new InvalidDataException(
                            $"{code} contour at line {block.StartLine} is not bound to " +
                            "exactly one supported physical I-section face.");
                    }
                }
            }
        }

        private static int GetIntegratedISectionFaceGroup(DstvFace face) =>
            face switch
            {
                DstvFace.Front or DstvFace.Behind => 0,
                DstvFace.Top => 1,
                DstvFace.Bottom => 2,
                _ => -1
            };

        private static List<IReadOnlyList<Vector2>> BuildIntegratedFaceFeatureRings(
            DstvPartModel part,
            DstvFace primaryFace,
            DstvFace alternateFace,
            float sourceWidth,
            float sourceHeight,
            float materialThickness,
            int arcSegments,
            List<DstvParseWarning> warnings)
        {
            var rings = new List<IReadOnlyList<Vector2>>();
            foreach (DstvContourBlock inner in part.InnerBorders)
            {
                List<DstvContourPoint> points = inner.Points
                    .Where(point =>
                        point.Face == primaryFace ||
                        (alternateFace != DstvFace.Unknown && point.Face == alternateFace))
                    .ToList();
                if (points.Count == 0)
                {
                    continue;
                }

                if (points.Count != inner.Points.Count(point => point.Face != DstvFace.Unknown))
                {
                    throw new InvalidDataException(
                        $"IK contour at line {inner.StartLine} spans multiple faces.");
                }

                List<Vector2> ring = ExpandRawContour(
                    inner.Code,
                    points,
                    arcSegments,
                    warnings);
                if (ring.Count < 3)
                {
                    throw new InvalidDataException(
                        $"IK contour at line {inner.StartLine} has fewer than three usable points.");
                }

                rings.Add(CenterSourceRing(ring, sourceWidth, sourceHeight));
            }

            foreach (DstvHoleOperation hole in part.Holes.Where(hole =>
                         hole.Face == primaryFace ||
                         (alternateFace != DstvFace.Unknown && hole.Face == alternateFace)))
            {
                if (hole.Diameter <= Epsilon)
                {
                    throw new InvalidDataException(
                        $"BO line {hole.LineNumber} has a non-positive diameter.");
                }

                bool isThrough = hole.Depth <= Epsilon ||
                    hole.Depth >= materialThickness - 0.05f;
                if (!isThrough || hole.IsCountersink)
                {
                    throw new InvalidDataException(
                        $"BO line {hole.LineNumber} is blind or countersunk; the integrated " +
                        "I-section path currently requires an unambiguous through feature.");
                }

                List<Vector2> sourceRing = hole.SlotLength.HasValue
                    ? BuildSlotRing(
                        (float)hole.X,
                        (float)hole.Y,
                        (float)hole.Diameter,
                        (float)hole.SlotLength.Value,
                        (float)(hole.SlotWidth ?? 0d),
                        (float)(hole.Angle ?? 0d),
                        Math.Max(12, arcSegments))
                    : BuildCircleRing(
                        (float)hole.X,
                        (float)hole.Y,
                        (float)hole.Diameter * 0.5f,
                        Math.Max(16, arcSegments));
                rings.Add(CenterSourceRing(
                    sourceRing,
                    sourceWidth,
                    sourceHeight));
            }

            return rings;
        }

        private static void AddUnappliedCutPlaneWarning(
            DstvPartModel part,
            List<DstvParseWarning> warnings)
        {
            if (part.Cuts.Count == 0)
            {
                return;
            }

            warnings.Add(new DstvParseWarning
            {
                LineNumber = part.Cuts[0].LineNumber,
                Code = "SC-SOLID-PREVIEW",
                Message =
                    $"{part.Cuts.Count} SC cut-plane operation(s) were not applied to " +
                    "the validated polygonal volume. Each operation remains source-linked " +
                    "in the disclosure and is not drawn as a physical preview edge."
            });
        }

        private static Mesh BuildValidatedLegacyStock(
            DstvPartModel part,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings)
        {
            bool isIProfile = string.Equals(
                part.Header.StCodeProfile,
                "I",
                StringComparison.OrdinalIgnoreCase);
            if (!isIProfile || part.OuterBorders.Count == 0)
            {
                return UnifiedProfileMeshBuilder.BuildNominal(
                    part.Header,
                    options.ArcSegments);
            }

            Headerizer header = part.Header;
            float length = RequirePositiveDimension(header.NbLength, "I-section length");
            float height = RequirePositiveDimension(header.NbProfileHeight, "I-section height");
            float width = RequirePositiveDimension(header.NbFlangeWidth, "I-section flange width");
            float webThickness = RequirePositiveDimension(header.NbWebThickness, "I-section web thickness");
            float flangeThickness = RequirePositiveDimension(header.NbFlangeThickness, "I-section flange thickness");
            if (webThickness >= width || flangeThickness * 2f >= height)
            {
                throw new InvalidDataException("I-section thicknesses do not fit the stated section dimensions.");
            }

            List<Vector2> webRing = ResolveValidatedFaceOuterRing(
                part.OuterBorders,
                DstvFace.Front,
                DstvFace.Behind,
                length,
                height,
                options.ArcSegments,
                warnings);
            List<Vector2> topRing = ResolveValidatedFaceOuterRing(
                part.OuterBorders,
                DstvFace.Top,
                DstvFace.Unknown,
                length,
                width,
                options.ArcSegments,
                warnings);
            List<Vector2> bottomRing = ResolveValidatedFaceOuterRing(
                part.OuterBorders,
                DstvFace.Bottom,
                DstvFace.Unknown,
                length,
                width,
                options.ArcSegments,
                warnings);

            Mesh web = UnifiedProfileMeshBuilder.BuildPlanarRegion(
                CenterSourceRing(webRing, length, height),
                null,
                -webThickness * 0.5f,
                webThickness * 0.5f,
                UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX);
            Mesh top = UnifiedProfileMeshBuilder.BuildPlanarRegion(
                CenterSourceRing(topRing, length, width),
                null,
                height * 0.5f - flangeThickness,
                height * 0.5f,
                UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY);
            Mesh bottom = UnifiedProfileMeshBuilder.BuildPlanarRegion(
                CenterSourceRing(bottomRing, length, width),
                null,
                -height * 0.5f,
                -height * 0.5f + flangeThickness,
                UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY);

            Mesh combined = RequireBooleanSuccess(
                BspMeshBoolean.Union(
                    web,
                    top,
                    cancellationToken: options.CancellationToken),
                "I-section web/top-flange stock union",
                warnings);
            combined = RequireBooleanSuccess(
                BspMeshBoolean.Union(
                    combined,
                    bottom,
                    cancellationToken: options.CancellationToken),
                "I-section web/bottom-flange stock union",
                warnings);
            AddISectionRootRadiusApproximationWarning(header, warnings);

            warnings.Add(new DstvParseWarning
            {
                LineNumber = part.OuterBorders.Min(block => block.StartLine),
                Code = "AK-SOLID-PREVIEW",
                Message =
                    $"Applied {part.OuterBorders.Count} face-specific AK contour(s) to the " +
                    "I-section web/flange stock before BO subtraction."
            });
            return combined;
        }

        private static void AddISectionRootRadiusApproximationWarning(
            Headerizer header,
            ICollection<DstvParseWarning> warnings)
        {
            if (header.NbRadius <= Epsilon ||
                warnings.Any(warning =>
                    warning.Code == "I-ROOT-RADIUS-PREVIEW-APPROXIMATION"))
            {
                return;
            }

            warnings.Add(new DstvParseWarning
            {
                LineNumber = 0,
                Code = "I-ROOT-RADIUS-PREVIEW-APPROXIMATION",
                Message =
                    $"The face-integrated I-section solid uses sharp web/flange roots; " +
                    $"the declared {header.NbRadius:R} mm root radius is not represented " +
                    "in the beta preview. AK/IK/BO face contours are still applied " +
                    "to the physical mesh."
            });
        }

        private static List<Vector2> ResolveValidatedFaceOuterRing(
            IReadOnlyList<DstvContourBlock> blocks,
            DstvFace primaryFace,
            DstvFace alternateFace,
            float sourceWidth,
            float sourceHeight,
            int arcSegments,
            List<DstvParseWarning> warnings)
        {
            List<DstvContourBlock> candidates = blocks
                .Where(block => block.Points.Any(point =>
                    point.Face == primaryFace ||
                    (alternateFace != DstvFace.Unknown && point.Face == alternateFace)))
                .ToList();
            if (candidates.Count == 0)
            {
                return BuildDefaultOuter(sourceWidth, sourceHeight);
            }

            if (candidates.Count > 1)
            {
                throw new InvalidDataException(
                    $"Multiple AK contours target face {primaryFace}; a single unambiguous outer boundary is required.");
            }

            DstvContourBlock block = candidates[0];
            List<DstvContourPoint> points = block.Points
                .Where(point =>
                    point.Face == primaryFace ||
                    (alternateFace != DstvFace.Unknown && point.Face == alternateFace))
                .ToList();
            List<Vector2> ring = ExpandRawContour(
                block.Code,
                points,
                arcSegments,
                warnings);
            if (ring.Count < 3 || Math.Abs(SignedArea(ring)) <= 1e-8)
            {
                throw new InvalidDataException(
                    $"AK contour at line {block.StartLine} is not a valid closed material boundary.");
            }

            return ring;
        }

        private static List<Vector2> ExpandRawContour(
            string code,
            IReadOnlyList<DstvContourPoint> source,
            int arcSegments,
            List<DstvParseWarning> warnings)
        {
            List<DstvContourPoint> raw = source.ToList();
            DstvContourPoint? preparationPoint = raw.FirstOrDefault(point =>
                Math.Abs(point.BevelPrimaryAngleDeg) > 1e-6 ||
                Math.Abs(point.BevelPrimaryDepth) > 1e-6 ||
                Math.Abs(point.BevelSecondaryAngleDeg) > 1e-6 ||
                Math.Abs(point.BevelSecondaryDepth) > 1e-6);
            string preparationWarningCode =
                $"{code}-PREPARATION-PREVIEW-APPROXIMATION";
            if (preparationPoint is not null &&
                !warnings.Any(warning =>
                    warning.Code == preparationWarningCode &&
                    warning.LineNumber == preparationPoint.LineNumber))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = preparationPoint.LineNumber,
                    Code = preparationWarningCode,
                    Message =
                        $"{code} edge-preparation Phi/Y values are retained in the " +
                        "semantic model but are not depth-lofted by the face-integrated " +
                        "beta solid; its planar contour footprint is applied."
                });
            }

            if (raw.Count > 2)
            {
                Vector2 first = new((float)raw[0].X, (float)raw[0].Y);
                Vector2 last = new((float)raw[^1].X, (float)raw[^1].Y);
                if (Vector2.DistanceSquared(first, last) <= 1e-8f)
                {
                    raw.RemoveAt(raw.Count - 1);
                }
            }

            var expanded = new List<Vector2>();
            if (raw.Count < 3)
            {
                return expanded;
            }

            for (int index = 0; index < raw.Count; index++)
            {
                DstvContourPoint current = raw[index];
                DstvContourPoint next = raw[(index + 1) % raw.Count];
                Vector2 start = new((float)current.X, (float)current.Y);
                Vector2 end = new((float)next.X, (float)next.Y);
                if (expanded.Count == 0)
                {
                    expanded.Add(start);
                }

                if (Math.Abs(current.Radius) > 1e-6 &&
                    TryBuildArcSegment(
                        start,
                        end,
                        current.Radius,
                        arcSegments,
                        out List<Vector2>? arcPoints) &&
                    arcPoints is not null)
                {
                    expanded.AddRange(arcPoints);
                }
                else
                {
                    if (Math.Abs(current.Radius) > 1e-6)
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = current.LineNumber,
                            Code = code,
                            Message =
                                "Solid-preview contour arc could not be resolved and was " +
                                "replaced by a straight segment."
                        });
                    }

                    expanded.Add(end);
                }
            }

            return NormalizeRing(expanded);
        }

        private static List<Vector2> CenterSourceRing(
            IReadOnlyList<Vector2> ring,
            float sourceWidth,
            float sourceHeight) =>
            ring
                .Select(point => new Vector2(
                    point.X - sourceWidth * 0.5f,
                    point.Y - sourceHeight * 0.5f))
                .ToList();

        private static Mesh BuildValidatedIContourCutter(
            Headerizer header,
            DstvContourBlock block,
            int arcSegments,
            List<DstvParseWarning> warnings)
        {
            if (!string.Equals(header.StCodeProfile, "I", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"IK contour at line {block.StartLine} is currently supported only for I-section validated solids.");
            }

            DstvFace[] faces = block.Points
                .Select(point => point.Face)
                .Where(face => face != DstvFace.Unknown)
                .Distinct()
                .ToArray();
            if (faces.Length != 1)
            {
                throw new InvalidDataException(
                    $"IK contour at line {block.StartLine} must target exactly one supported section face.");
            }

            float length = RequirePositiveDimension(header.NbLength, "I-section length");
            float height = RequirePositiveDimension(header.NbProfileHeight, "I-section height");
            float width = RequirePositiveDimension(header.NbFlangeWidth, "I-section flange width");
            float webThickness = RequirePositiveDimension(header.NbWebThickness, "I-section web thickness");
            float flangeThickness = RequirePositiveDimension(header.NbFlangeThickness, "I-section flange thickness");
            const float overshoot = 0.05f;
            DstvFace face = faces[0];
            List<Vector2> ring = ExpandRawContour(
                block.Code,
                block.Points,
                arcSegments,
                warnings);
            if (ring.Count < 3)
            {
                throw new InvalidDataException(
                    $"IK contour at line {block.StartLine} has fewer than three usable points.");
            }

            return face switch
            {
                DstvFace.Front or DstvFace.Behind =>
                    UnifiedProfileMeshBuilder.BuildPlanarRegion(
                        CenterSourceRing(ring, length, height),
                        null,
                        -webThickness * 0.5f - overshoot,
                        webThickness * 0.5f + overshoot,
                        UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX),
                DstvFace.Top =>
                    UnifiedProfileMeshBuilder.BuildPlanarRegion(
                        CenterSourceRing(ring, length, width),
                        null,
                        height * 0.5f - flangeThickness - overshoot,
                        height * 0.5f + overshoot,
                        UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY),
                DstvFace.Bottom =>
                    UnifiedProfileMeshBuilder.BuildPlanarRegion(
                        CenterSourceRing(ring, length, width),
                        null,
                        -height * 0.5f - overshoot,
                        -height * 0.5f + flangeThickness + overshoot,
                        UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY),
                _ => throw new InvalidDataException(
                    $"IK contour face {face} at line {block.StartLine} is unsupported.")
            };
        }

        private static Mesh BuildValidatedHoleCutter(
            HoleCutDescriptor descriptor,
            int arcSegments)
        {
            const float overshoot = 0.05f;
            float outsidePlane = descriptor.EntryCoord + descriptor.EntrySign * overshoot;
            float beyondExitPlane =
                descriptor.EntryCoord - descriptor.EntrySign * (descriptor.Depth + overshoot);
            float minimumAxis = Math.Min(outsidePlane, beyondExitPlane);
            float maximumAxis = Math.Max(outsidePlane, beyondExitPlane);
            int ringSegments = descriptor.IsSlot
                ? Math.Max(12, arcSegments)
                : Math.Max(16, arcSegments);
            List<Vector2> minimumRing = BuildDescriptorFootprintRing(
                descriptor,
                minimumAxis,
                ringSegments);
            List<Vector2> maximumRing = BuildDescriptorFootprintRing(
                descriptor,
                maximumAxis,
                ringSegments);

            UnifiedProfileMeshBuilder.ExtrusionMapping mapping = descriptor.Axis switch
            {
                HoleAxis.X => UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX,
                HoleAxis.Y => UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY,
                HoleAxis.Z => UnifiedProfileMeshBuilder.ExtrusionMapping.CrossSectionXyAlongZ,
                _ => throw new ArgumentOutOfRangeException()
            };

            return UnifiedProfileMeshBuilder.BuildLoftedRegion(
                minimumRing,
                maximumRing,
                minimumAxis,
                maximumAxis,
                mapping);
        }

        private static Mesh RequireBooleanSuccess(
            MeshBooleanResult result,
            string operationDescription,
            List<DstvParseWarning>? warnings = null)
        {
            if (result.Succeeded && result.Mesh is not null)
            {
                foreach (string cleanupNote in result.CleanupNotes)
                {
                    warnings?.Add(new DstvParseWarning
                    {
                        LineNumber = 0,
                        Code = "MESH-BOOLEAN-CLEANUP",
                        Message = $"{operationDescription}: {cleanupNote}"
                    });
                }

                return result.Mesh;
            }

            string failure = result.Failure?.ToString() ?? "No Boolean failure detail was returned.";
            throw new InvalidDataException(
                $"{operationDescription} failed closed-manifold topology validation: {failure}");
        }

        private static float RequirePositiveDimension(float value, string name)
        {
            if (!float.IsFinite(value) || value <= Epsilon)
            {
                throw new InvalidDataException($"{name} must be finite and positive.");
            }

            return value;
        }

        private static List<TriangleFace> ApplyDirectionalHoleCuts(
            Mesh mesh,
            IReadOnlyList<DstvHoleOperation> holes,
            Headerizer header,
            GeometryBuildOptions options,
            List<DstvParseWarning> warnings,
            HoleCoordinateMode coordinateMode,
            ISet<int>? previewAppliedOperationLines = null)
        {
            if (holes.Count == 0)
            {
                return new List<TriangleFace>();
            }

            bool overlayDebug = OverlayDebugLogger.ShouldLogProfile(header.StCodeProfile);

            List<TriangleFace> triangles = ExtractTriangleSoup(mesh);
            if (triangles.Count == 0)
            {
                return new List<TriangleFace>();
            }

            int subdivisionLevel = coordinateMode == HoleCoordinateMode.LegacyProfile ? 1 : 0;
            if (options.ArcSegments >= 24)
            {
                subdivisionLevel++;
            }

            if (coordinateMode == HoleCoordinateMode.LegacyProfile && options.ArcSegments >= 32)
            {
                subdivisionLevel++;
            }

            if (coordinateMode == HoleCoordinateMode.LegacyProfile)
            {
                subdivisionLevel = Math.Max(subdivisionLevel, ComputeLegacySubdivisionLevel(holes, header));
            }

            subdivisionLevel = Math.Clamp(subdivisionLevel, 0, 5);
            for (int i = 0; i < subdivisionLevel; i++)
            {
                triangles = SubdivideTriangles(triangles);
            }

            var descriptors = new List<HoleCutDescriptor>();
            foreach (DstvHoleOperation hole in holes)
            {
                if (!TryCreateHoleCutDescriptor(hole, header, coordinateMode, triangles, out HoleCutDescriptor descriptor, out string warningMessage))
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = hole.LineNumber,
                        Code = "BO",
                        Message = warningMessage
                    });
                    continue;
                }

                descriptors.Add(descriptor);
            }

            if (descriptors.Count == 0)
            {
                return new List<TriangleFace>();
            }

            if (coordinateMode == HoleCoordinateMode.LegacyProfile)
            {
                triangles = RefineTrianglesNearDescriptors(
                    triangles,
                    descriptors,
                    options.ArcSegments,
                    maxIterations: 7);

                var refinedDescriptors = new List<HoleCutDescriptor>(descriptors.Count);
                foreach (HoleCutDescriptor descriptor in descriptors)
                {
                    if (TryCreateHoleCutDescriptor(descriptor.Hole, header, coordinateMode, triangles, out HoleCutDescriptor refreshed, out _))
                    {
                        refinedDescriptors.Add(refreshed);
                    }
                    else
                    {
                        refinedDescriptors.Add(descriptor);
                    }
                }

                descriptors = refinedDescriptors;
            }

            var kept = new List<TriangleFace>(triangles.Count);
            var descriptorApplied = new bool[descriptors.Count];
            foreach (TriangleFace triangle in triangles)
            {
                bool removeTriangle = false;

                for (int descriptorIndex = 0;
                     descriptorIndex < descriptors.Count;
                     descriptorIndex++)
                {
                    HoleCutDescriptor descriptor = descriptors[descriptorIndex];
                    if (ShouldCullTriangleForDescriptor(triangle, descriptor))
                    {
                        removeTriangle = true;
                        descriptorApplied[descriptorIndex] = true;
                    }
                }

                if (!removeTriangle)
                {
                    kept.Add(triangle);
                }
            }

            if (kept.Count == triangles.Count)
            {
                foreach (HoleCutDescriptor descriptor in descriptors)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = descriptor.Hole.LineNumber,
                        Code = "BO",
                        Message =
                            "Directional BO descriptor did not intersect enough physical " +
                            "mesh samples and was not applied."
                    });
                }

                return new List<TriangleFace>();
            }

            if (kept.Count == 0)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = 0,
                    Code = "BO",
                    Message = "Directional BO pass would remove the full mesh. It was skipped."
                });
                foreach (HoleCutDescriptor descriptor in descriptors)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = descriptor.Hole.LineNumber,
                        Code = "BO",
                        Message =
                            "Directional BO descriptor was not committed because the combined " +
                            "pass would remove the full physical mesh."
                    });
                }

                return new List<TriangleFace>();
            }

            RebuildMeshFromTriangles(mesh, kept);
            List<HoleCutDescriptor> appliedDescriptors = descriptors
                .Where((_, index) => descriptorApplied[index])
                .ToList();
            for (int descriptorIndex = 0;
                 descriptorIndex < descriptors.Count;
                 descriptorIndex++)
            {
                if (descriptorApplied[descriptorIndex])
                {
                    continue;
                }

                warnings.Add(new DstvParseWarning
                {
                    LineNumber = descriptors[descriptorIndex].Hole.LineNumber,
                    Code = "BO",
                    Message =
                        "Directional BO descriptor did not intersect enough physical " +
                        "mesh samples and was not applied."
                });
            }

            var wallMesh = new Mesh();
            AppendDirectionalHoleWallSurfaces(
                wallMesh,
                appliedDescriptors,
                triangles,
                options,
                header,
                overlayDebug);
            foreach (HoleCutDescriptor descriptor in appliedDescriptors)
            {
                if (descriptor.Hole.LineNumber > 0)
                {
                    previewAppliedOperationLines?.Add(descriptor.Hole.LineNumber);
                }
            }

            return ExtractTriangleSoup(wallMesh);
        }

        private static void AppendDirectionalHoleWallSurfaces(
            Mesh mesh,
            IReadOnlyList<HoleCutDescriptor> descriptors,
            IReadOnlyList<TriangleFace> sourceTriangles,
            GeometryBuildOptions options,
            Headerizer header,
            bool logDiagnostics)
        {
            if (descriptors.Count == 0)
            {
                return;
            }

            int wallSegments = Math.Max(24, options.ArcSegments * 2);
            float footprintPadding = MathF.Max(0.6f, 24f / Math.Max(8, options.ArcSegments));
            List<ContourEdgeCandidate> contourEdgeCandidates = ExtractContourEdgeCandidates(sourceTriangles);
            int addedTriangles = 0;

            for (int descriptorIndex = 0; descriptorIndex < descriptors.Count; descriptorIndex++)
            {
                addedTriangles += AppendDirectionalHoleWallSurface(
                    mesh,
                    descriptors[descriptorIndex],
                    descriptorIndex,
                    descriptors,
                    sourceTriangles,
                    contourEdgeCandidates,
                    wallSegments,
                    footprintPadding,
                    logDiagnostics);
            }

            if (logDiagnostics && addedTriangles > 0)
            {
                OverlayDebugLogger.Write(
                    $"HoleWall surfaces profile={header.StCodeProfile} descriptors={descriptors.Count} " +
                    $"wallSegments={wallSegments} trianglesAdded={addedTriangles}");
            }
        }

        private static int AppendDirectionalHoleWallSurface(
            Mesh mesh,
            HoleCutDescriptor descriptor,
            int descriptorIndex,
            IReadOnlyList<HoleCutDescriptor> descriptors,
            IReadOnlyList<TriangleFace> sourceTriangles,
            IReadOnlyList<ContourEdgeCandidate> contourEdgeCandidates,
            int wallSegments,
            float footprintPadding,
            bool logDiagnostics)
        {
            if (descriptor.Depth <= Epsilon)
            {
                return 0;
            }

            float entryPlane = descriptor.EntryCoord;
            float exitPlane = descriptor.EntrySign > 0
                ? descriptor.EntryCoord - descriptor.Depth
                : descriptor.EntryCoord + descriptor.Depth;
            if (Math.Abs(exitPlane - entryPlane) <= Epsilon)
            {
                return 0;
            }

            List<Vector2> entryRing = BuildDescriptorFootprintRing(descriptor, entryPlane, wallSegments);
            List<Vector2> exitRing = BuildDescriptorFootprintRing(descriptor, exitPlane, wallSegments);
            if (entryRing.Count < 3 || exitRing.Count != entryRing.Count)
            {
                return 0;
            }

            int ringCount = entryRing.Count;
            var entryIndices = new int[ringCount];
            var exitIndices = new int[ringCount];
            for (int i = 0; i < ringCount; i++)
            {
                entryIndices[i] = AddVertex(
                    mesh,
                    ComposePointFromFootprintAndAxis(
                        descriptor.CoordinateMode,
                        descriptor.Axis,
                        entryPlane,
                        entryRing[i].X,
                        entryRing[i].Y));
                exitIndices[i] = AddVertex(
                    mesh,
                    ComposePointFromFootprintAndAxis(
                        descriptor.CoordinateMode,
                        descriptor.Axis,
                        exitPlane,
                        exitRing[i].X,
                        exitRing[i].Y));
            }

            int addedTriangles = 0;
            for (int i = 0; i < ringCount; i++)
            {
                int next = (i + 1) % ringCount;
                AddTriangle(mesh, entryIndices[i], exitIndices[i], exitIndices[next]);
                AddTriangle(mesh, entryIndices[i], exitIndices[next], entryIndices[next]);
                addedTriangles += 2;
            }

            bool hasExitContinuation = HasHoleContinuationAtPlane(
                descriptor,
                descriptorIndex,
                exitPlane,
                descriptors);

            ContourPlaneOverlayCandidate exitSupportCandidate = BuildSupportPlaneOverlayCandidate(
                descriptor,
                exitPlane,
                sourceTriangles,
                Math.Max(24, wallSegments),
                footprintPadding,
                false,
                ContourOverlaySource.Support);

            bool hasExitSurfaceSupport =
                exitSupportCandidate.HasOverlays &&
                exitSupportCandidate.Coverage >= 0.55f &&
                exitSupportCandidate.SegmentCount >= Math.Max(8, exitSupportCandidate.RingPointCount / 12);

            ContourPlaneOverlayCandidate exitEdgeCandidate = BuildEdgePlaneOverlayCandidate(
                descriptor,
                exitPlane,
                sourceTriangles,
                contourEdgeCandidates,
                Math.Max(24, wallSegments),
                footprintPadding,
                ContourOverlaySource.Edge);

            bool hasExitEdgeOpening =
                exitEdgeCandidate.HasOverlays &&
                exitEdgeCandidate.Coverage >= 0.55f &&
                exitEdgeCandidate.SegmentCount >= Math.Max(8, exitEdgeCandidate.RingPointCount / 12);

            bool generatedCap = false;
            if (!hasExitContinuation && !hasExitSurfaceSupport && !hasExitEdgeOpening)
            {
                Vector3 center = ComposePointFromFootprintAndAxis(
                    descriptor.CoordinateMode,
                    descriptor.Axis,
                    exitPlane,
                    descriptor.CenterA,
                    descriptor.CenterB);
                int centerIndex = AddVertex(mesh, center);
                for (int i = 0; i < ringCount; i++)
                {
                    int next = (i + 1) % ringCount;
                    AddTriangle(mesh, centerIndex, exitIndices[next], exitIndices[i]);
                    addedTriangles++;
                }

                generatedCap = true;
            }

            if (logDiagnostics)
            {
                float exitRadius = ResolveHoleRadiusAtPlane(descriptor, exitPlane);
                OverlayDebugLogger.Write(
                    $"HoleWall descriptor line={descriptor.Hole.LineNumber} face={descriptor.Hole.Face} axis={descriptor.Axis} " +
                    $"entryPlane={entryPlane:F3} exitPlane={exitPlane:F3} exitRadius={exitRadius:F3} " +
                    $"segments={ringCount} continuation={hasExitContinuation} exitSurface={hasExitSurfaceSupport} exitEdgeOpen={hasExitEdgeOpening} " +
                    $"generatedCap={generatedCap} trianglesAdded={addedTriangles}");
            }

            return addedTriangles;
        }

        private static List<Vector2> BuildDescriptorFootprintRing(
            HoleCutDescriptor descriptor,
            float planeCoord,
            int ringSegments)
        {
            if (descriptor.IsSlot)
            {
                return BuildSlotRing(
                    descriptor.CenterA,
                    descriptor.CenterB,
                    descriptor.SlotHalfWidth * 2f,
                    descriptor.SlotHalfLength * 2f + descriptor.SlotHalfWidth * 2f,
                    descriptor.SlotHalfWidth * 2f,
                    descriptor.SlotAngleRad * 180f / MathF.PI,
                    ringSegments);
            }

            return BuildCircleRing(
                descriptor.CenterA,
                descriptor.CenterB,
                ResolveHoleRadiusAtPlane(descriptor, planeCoord),
                ringSegments);
        }

        private static bool HasHoleContinuationAtPlane(
            HoleCutDescriptor descriptor,
            int descriptorIndex,
            float planeCoord,
            IReadOnlyList<HoleCutDescriptor> descriptors)
        {
            for (int i = 0; i < descriptors.Count; i++)
            {
                if (i == descriptorIndex)
                {
                    continue;
                }

                HoleCutDescriptor other = descriptors[i];
                if (other.Axis != descriptor.Axis ||
                    other.CoordinateMode != descriptor.CoordinateMode ||
                    other.IsSlot != descriptor.IsSlot)
                {
                    continue;
                }

                float centerTolerance = descriptor.IsSlot
                    ? Math.Max(1.0f, descriptor.SlotHalfWidth * 0.2f)
                    : Math.Max(0.75f, descriptor.Radius * 0.08f);
                if (Math.Abs(other.CenterA - descriptor.CenterA) > centerTolerance ||
                    Math.Abs(other.CenterB - descriptor.CenterB) > centerTolerance)
                {
                    continue;
                }

                float otherDepthAtPlane = GetDepthFromEntry(other, planeCoord);
                if (otherDepthAtPlane < -0.8f || otherDepthAtPlane > other.Depth + 0.8f)
                {
                    continue;
                }

                if (!DoDescriptorFootprintsMatchAtPlane(descriptor, other, planeCoord))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private static bool DoDescriptorFootprintsMatchAtPlane(
            HoleCutDescriptor a,
            HoleCutDescriptor b,
            float planeCoord)
        {
            if (a.IsSlot != b.IsSlot)
            {
                return false;
            }

            if (!a.IsSlot)
            {
                float radiusA = ResolveHoleRadiusAtPlane(a, planeCoord);
                float radiusB = ResolveHoleRadiusAtPlane(b, planeCoord);
                float tolerance = Math.Max(0.75f, Math.Max(radiusA, radiusB) * 0.06f);
                return Math.Abs(radiusA - radiusB) <= tolerance;
            }

            float lengthTolerance = Math.Max(0.9f, Math.Max(a.SlotHalfLength, b.SlotHalfLength) * 0.08f);
            float widthTolerance = Math.Max(0.75f, Math.Max(a.SlotHalfWidth, b.SlotHalfWidth) * 0.08f);
            return Math.Abs(a.SlotHalfLength - b.SlotHalfLength) <= lengthTolerance &&
                   Math.Abs(a.SlotHalfWidth - b.SlotHalfWidth) <= widthTolerance &&
                   Math.Abs(a.SlotAngleRad - b.SlotAngleRad) <= 0.015f;
        }

        private static List<TriangleFace> RefineTrianglesNearDescriptors(
            IReadOnlyList<TriangleFace> source,
            IReadOnlyList<HoleCutDescriptor> descriptors,
            int arcSegments,
            int maxIterations)
        {
            if (source.Count == 0 || descriptors.Count == 0 || maxIterations <= 0)
            {
                return source.ToList();
            }

            var working = source.ToList();
            for (int iteration = 0; iteration < maxIterations; iteration++)
            {
                bool subdivided = false;
                var next = new List<TriangleFace>(working.Count * 2);

                foreach (TriangleFace triangle in working)
                {
                    if (!ShouldSubdivideTriangleNearDescriptors(triangle, descriptors, arcSegments))
                    {
                        next.Add(triangle);
                        continue;
                    }

                    subdivided = true;
                    Vector3 ab = (triangle.A + triangle.B) * 0.5f;
                    Vector3 bc = (triangle.B + triangle.C) * 0.5f;
                    Vector3 ca = (triangle.C + triangle.A) * 0.5f;

                    next.Add(new TriangleFace(triangle.A, ab, ca));
                    next.Add(new TriangleFace(ab, triangle.B, bc));
                    next.Add(new TriangleFace(ca, bc, triangle.C));
                    next.Add(new TriangleFace(ab, bc, ca));
                }

                working = next;
                if (!subdivided)
                {
                    break;
                }
            }

            return working;
        }

        private static bool ShouldSubdivideTriangleNearDescriptors(
            TriangleFace triangle,
            IReadOnlyList<HoleCutDescriptor> descriptors,
            int arcSegments)
        {
            float maxEdge = GetMaxEdgeLength(triangle);
            Vector3 centroid = GetTriangleCentroid(triangle);
            float axisMinX = Math.Min(triangle.A.X, Math.Min(triangle.B.X, triangle.C.X));
            float axisMaxX = Math.Max(triangle.A.X, Math.Max(triangle.B.X, triangle.C.X));
            float axisMinY = Math.Min(triangle.A.Y, Math.Min(triangle.B.Y, triangle.C.Y));
            float axisMaxY = Math.Max(triangle.A.Y, Math.Max(triangle.B.Y, triangle.C.Y));
            float axisMinZ = Math.Min(triangle.A.Z, Math.Min(triangle.B.Z, triangle.C.Z));
            float axisMaxZ = Math.Max(triangle.A.Z, Math.Max(triangle.B.Z, triangle.C.Z));

            foreach (HoleCutDescriptor descriptor in descriptors)
            {
                float targetEdge = ResolveDescriptorTargetEdgeLength(descriptor, arcSegments);

                if (maxEdge <= targetEdge)
                {
                    continue;
                }

                if (!IntersectsDescriptorDepthBand(descriptor, axisMinX, axisMaxX, axisMinY, axisMaxY, axisMinZ, axisMaxZ, targetEdge))
                {
                    continue;
                }

                if (IntersectsDescriptorFootprint(triangle, descriptor, targetEdge * 2f))
                {
                    return true;
                }

                float footprintRadius = descriptor.IsSlot
                    ? descriptor.SlotHalfLength + descriptor.SlotHalfWidth
                    : descriptor.Radius;

                if (IsPointNearHoleFootprint(centroid, descriptor.CoordinateMode, descriptor.Axis, descriptor.CenterA, descriptor.CenterB, footprintRadius + targetEdge * 2f))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IntersectsDescriptorDepthBand(
            HoleCutDescriptor descriptor,
            float minX,
            float maxX,
            float minY,
            float maxY,
            float minZ,
            float maxZ,
            float margin)
        {
            float axisMin;
            float axisMax;
            switch (descriptor.Axis)
            {
                case HoleAxis.X:
                    axisMin = minX;
                    axisMax = maxX;
                    break;
                case HoleAxis.Y:
                    axisMin = minY;
                    axisMax = maxY;
                    break;
                default:
                    axisMin = minZ;
                    axisMax = maxZ;
                    break;
            }

            GetDescriptorDepthBounds(descriptor, out float minDepthCoord, out float maxDepthCoord);
            minDepthCoord -= margin;
            maxDepthCoord += margin;

            return axisMax >= minDepthCoord && axisMin <= maxDepthCoord;
        }

        private static void GetDescriptorDepthBounds(HoleCutDescriptor descriptor, out float minCoord, out float maxCoord)
        {
            if (descriptor.EntrySign > 0)
            {
                minCoord = descriptor.EntryCoord - descriptor.Depth - HoleCullTolerance;
                maxCoord = descriptor.EntryCoord + HoleCullTolerance;
            }
            else
            {
                minCoord = descriptor.EntryCoord - HoleCullTolerance;
                maxCoord = descriptor.EntryCoord + descriptor.Depth + HoleCullTolerance;
            }
        }

        private static float GetMaxEdgeLength(TriangleFace triangle)
        {
            float ab = Vector3.Distance(triangle.A, triangle.B);
            float bc = Vector3.Distance(triangle.B, triangle.C);
            float ca = Vector3.Distance(triangle.C, triangle.A);
            return Math.Max(ab, Math.Max(bc, ca));
        }

        private static float ResolveDescriptorTargetEdgeLength(HoleCutDescriptor descriptor, int arcSegments)
        {
            int segments = Math.Max(24, arcSegments * 2);
            float roundRadius = descriptor.IsSlot
                ? Math.Max(Epsilon, descriptor.SlotHalfWidth)
                : Math.Max(Epsilon, descriptor.Radius);

            float chord = 2f * roundRadius * MathF.Sin(MathF.PI / segments);
            float featureWidth = descriptor.IsSlot
                ? Math.Max(Epsilon, descriptor.SlotHalfWidth * 2f)
                : Math.Max(Epsilon, descriptor.Radius * 2f);

            float proportional = featureWidth * 0.08f;
            float candidate = MathF.Min(MathF.Max(0.3f, proportional), MathF.Max(0.3f, chord));
            return MathF.Max(0.3f, candidate);
        }

        private static bool IntersectsDescriptorFootprint(TriangleFace triangle, HoleCutDescriptor descriptor, float padding)
        {
            Vector2 center = new(descriptor.CenterA, descriptor.CenterB);
            Vector2 a = GetFootprintCoordinates(triangle.A, descriptor.CoordinateMode, descriptor.Axis);
            Vector2 b = GetFootprintCoordinates(triangle.B, descriptor.CoordinateMode, descriptor.Axis);
            Vector2 c = GetFootprintCoordinates(triangle.C, descriptor.CoordinateMode, descriptor.Axis);

            float radius = descriptor.IsSlot
                ? descriptor.SlotHalfLength + descriptor.SlotHalfWidth
                : descriptor.Radius;
            float testRadius = Math.Max(0.3f, radius + padding);
            float testRadiusSq = testRadius * testRadius;

            if (PointInTriangle2D(center, a, b, c))
            {
                return true;
            }

            if (Vector2.DistanceSquared(center, a) <= testRadiusSq ||
                Vector2.DistanceSquared(center, b) <= testRadiusSq ||
                Vector2.DistanceSquared(center, c) <= testRadiusSq)
            {
                return true;
            }

            if (DistanceSquaredPointToSegment2D(center, a, b) <= testRadiusSq ||
                DistanceSquaredPointToSegment2D(center, b, c) <= testRadiusSq ||
                DistanceSquaredPointToSegment2D(center, c, a) <= testRadiusSq)
            {
                return true;
            }

            return false;
        }

        private static bool PointInTriangle2D(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Sign2D(p, a, b);
            float d2 = Sign2D(p, b, c);
            float d3 = Sign2D(p, c, a);

            bool hasNeg = d1 < -Epsilon || d2 < -Epsilon || d3 < -Epsilon;
            bool hasPos = d1 > Epsilon || d2 > Epsilon || d3 > Epsilon;
            return !(hasNeg && hasPos);
        }

        private static float Sign2D(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.X - p3.X) * (p2.Y - p3.Y) - (p2.X - p3.X) * (p1.Y - p3.Y);
        }

        private static float DistanceSquaredPointToSegment2D(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float abLenSq = ab.LengthSquared();
            if (abLenSq <= Epsilon)
            {
                return Vector2.DistanceSquared(p, a);
            }

            float t = Vector2.Dot(p - a, ab) / abLenSq;
            t = Math.Clamp(t, 0f, 1f);
            Vector2 projection = a + ab * t;
            return Vector2.DistanceSquared(p, projection);
        }

        private static bool ShouldCullTriangleForDescriptor(TriangleFace triangle, HoleCutDescriptor descriptor)
        {
            Vector3 abMid = (triangle.A + triangle.B) * 0.5f;
            Vector3 bcMid = (triangle.B + triangle.C) * 0.5f;
            Vector3 caMid = (triangle.C + triangle.A) * 0.5f;
            Vector3 centroid = GetTriangleCentroid(triangle);

            int insideCount = 0;
            if (IsPointInsideHoleVolume(triangle.A, descriptor)) insideCount++;
            if (IsPointInsideHoleVolume(triangle.B, descriptor)) insideCount++;
            if (IsPointInsideHoleVolume(triangle.C, descriptor)) insideCount++;
            if (IsPointInsideHoleVolume(abMid, descriptor)) insideCount++;
            if (IsPointInsideHoleVolume(bcMid, descriptor)) insideCount++;
            if (IsPointInsideHoleVolume(caMid, descriptor)) insideCount++;
            if (IsPointInsideHoleVolume(centroid, descriptor)) insideCount++;

            return insideCount >= 4;
        }

        private static bool IsPointInsideHoleVolume(Vector3 point, HoleCutDescriptor descriptor)
        {
            float axisCoordinate = GetAxisValue(point, descriptor.Axis);
            float depthFromEntry = descriptor.EntrySign > 0
                ? descriptor.EntryCoord - axisCoordinate
                : axisCoordinate - descriptor.EntryCoord;

            if (depthFromEntry < -HoleCullTolerance)
            {
                return false;
            }

            if (depthFromEntry > descriptor.Depth + HoleCullTolerance)
            {
                return false;
            }

            return IsPointInsideHoleFootprint(point, descriptor, depthFromEntry);
        }

        private static bool TryCreateHoleCutDescriptor(
            DstvHoleOperation hole,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            IReadOnlyList<TriangleFace> triangles,
            out HoleCutDescriptor descriptor,
            out string warningMessage)
        {
            descriptor = default;
            warningMessage = string.Empty;

            if (hole.Diameter <= Epsilon)
            {
                warningMessage = "Directional BO row skipped because diameter is non-positive.";
                return false;
            }

            if (!TryResolveHoleMapping(hole, header, coordinateMode, out HoleAxis axis, out int entrySign, out float centerA, out float centerB))
            {
                warningMessage = "Directional BO row skipped because face mapping is unsupported.";
                return false;
            }

            float radius = Math.Max(Epsilon, (float)(hole.Diameter * 0.5));
            bool hasSlotData = hole.SlotLength.HasValue;
            bool isSlot = hasSlotData;

            float slotHalfLength = 0f;
            float slotHalfWidth = radius;
            float slotAngleRad = 0f;

            if (hasSlotData)
            {
                ResolveSlotHalfExtents(
                    (float)hole.Diameter,
                    (float)hole.SlotLength!.Value,
                    (float)(hole.SlotWidth ?? 0d),
                    out slotHalfLength,
                    out slotHalfWidth);

                radius = slotHalfWidth;
                slotAngleRad = MathF.PI * (float)(hole.Angle ?? 0d) / 180f;
            }

            EstimateHoleEntryAndDepth(
                hole,
                header,
                coordinateMode,
                triangles,
                axis,
                entrySign,
                centerA,
                centerB,
                radius,
                isSlot,
                slotHalfLength,
                slotHalfWidth,
                slotAngleRad,
                out float entryCoord,
                out float depth);

            if (!float.IsFinite(entryCoord) || !float.IsFinite(depth) || depth <= Epsilon)
            {
                warningMessage = "Directional BO row skipped because no local material surface/depth could be resolved at its face coordinates.";
                return false;
            }

            bool isCountersink = hole.IsCountersink && !isSlot && depth > Epsilon;
            float countersinkEndRadius = radius;
            if (isCountersink)
            {
                countersinkEndRadius = ResolveCountersinkEndRadius(hole, radius, depth);
                if (countersinkEndRadius >= radius - Epsilon)
                {
                    isCountersink = false;
                    countersinkEndRadius = radius;
                }
            }

            descriptor = new HoleCutDescriptor(
                hole,
                coordinateMode,
                axis,
                entrySign,
                centerA,
                centerB,
                radius,
                isSlot,
                slotHalfLength,
                slotHalfWidth,
                slotAngleRad,
                entryCoord,
                depth,
                isCountersink,
                countersinkEndRadius);

            return true;
        }

        private static bool TryResolveHoleMapping(
            DstvHoleOperation hole,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            out HoleAxis axis,
            out int entrySign,
            out float centerA,
            out float centerB)
        {
            float length = header.NbLength > 0 ? header.NbLength : 1f;
            float height = header.NbProfileHeight > 0 ? header.NbProfileHeight : 1f;
            float topBottomSpan = ResolveTopBottomSpan(header, coordinateMode);

            centerA = 0f;
            centerB = 0f;
            axis = HoleAxis.Z;
            entrySign = 1;

            switch (coordinateMode)
            {
                case HoleCoordinateMode.BProfile:
                    switch (hole.Face)
                    {
                        case DstvFace.Front:
                            axis = HoleAxis.Z;
                            entrySign = 1;
                            centerA = (float)hole.X - length * 0.5f;
                            centerB = (float)hole.Y - height * 0.5f;
                            return true;
                        case DstvFace.Behind:
                            axis = HoleAxis.Z;
                            entrySign = -1;
                            centerA = (float)hole.X - length * 0.5f;
                            centerB = (float)hole.Y - height * 0.5f;
                            return true;
                        case DstvFace.Top:
                            axis = HoleAxis.Y;
                            entrySign = 1;
                            centerA = (float)hole.X - length * 0.5f;
                            centerB = (float)hole.Y - topBottomSpan * 0.5f;
                            return true;
                        case DstvFace.Bottom:
                            axis = HoleAxis.Y;
                            entrySign = -1;
                            centerA = (float)hole.X - length * 0.5f;
                            centerB = (float)hole.Y - topBottomSpan * 0.5f;
                            return true;
                        default:
                            return false;
                    }

                case HoleCoordinateMode.LegacyProfile:
                    if ((string.Equals(header.StCodeProfile, "L", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(header.StCodeProfile, "U", StringComparison.OrdinalIgnoreCase)) &&
                        hole.Face is DstvFace.Bottom or DstvFace.Top)
                    {
                        axis = HoleAxis.Y;
                        entrySign = hole.Face == DstvFace.Bottom ? -1 : 1;
                        centerA = (float)hole.X - length * .5f;
                        centerB = topBottomSpan * .5f - (float)hole.Y;
                        return true;
                    }
                    switch (hole.Face)
                    {
                        case DstvFace.Front:
                            axis = HoleAxis.X;
                            entrySign = 1;
                            centerA = (float)hole.X - length * 0.5f;
                            centerB = (float)hole.Y - height * 0.5f;
                            return true;
                        case DstvFace.Behind:
                            axis = HoleAxis.X;
                            entrySign = -1;
                            centerA = (float)hole.X - length * 0.5f;
                            centerB = (float)hole.Y - height * 0.5f;
                            return true;
                        case DstvFace.Top:
                            axis = HoleAxis.Y;
                            entrySign = 1;
                            centerA = (float)hole.X - length * 0.5f;
                            centerB = (float)hole.Y - topBottomSpan * 0.5f;
                            return true;
                        case DstvFace.Bottom:
                            axis = HoleAxis.Y;
                            entrySign = -1;
                            centerA = (float)hole.X - length * 0.5f;
                            centerB = (float)hole.Y - topBottomSpan * 0.5f;
                            return true;
                        default:
                            return false;
                    }

                default:
                    return false;
            }
        }

        private static void EstimateHoleEntryAndDepth(
            DstvHoleOperation hole,
            Headerizer header,
            HoleCoordinateMode coordinateMode,
            IReadOnlyList<TriangleFace> triangles,
            HoleAxis axis,
            int entrySign,
            float centerA,
            float centerB,
            float radius,
            bool isSlot,
            float slotHalfLength,
            float slotHalfWidth,
            float slotAngleRad,
            out float entryCoord,
            out float depth)
        {
            var positiveCoords = new List<float>();
            var negativeCoords = new List<float>();

            float searchRadius = isSlot
                ? Math.Max(radius, slotHalfLength + slotHalfWidth)
                : radius;
            searchRadius = Math.Max(2f, searchRadius * 1.75f);

            if (coordinateMode == HoleCoordinateMode.LegacyProfile)
            {
                float sampledEntry = ResolveFaceEntryCoordinate(
                    triangles,
                    header,
                    coordinateMode,
                    axis,
                    entrySign,
                    centerA,
                    centerB,
                    searchRadius);

                entryCoord = sampledEntry;

                if (hole.Depth > 0)
                {
                    depth = Math.Max(0.5f, (float)hole.Depth);
                    return;
                }

                depth = ResolveFallbackHoleDepth(hole.Face, header, coordinateMode);
                return;
            }

            foreach (TriangleFace triangle in triangles)
            {
                if (!TryGetTriangleNormal(triangle, out Vector3 normal))
                {
                    continue;
                }

                float alignment = Vector3.Dot(normal, GetAxisVector(axis));
                if (Math.Abs(alignment) < 0.55f)
                {
                    continue;
                }

                Vector3 centroid = GetTriangleCentroid(triangle);
                if (!IsPointNearHoleFootprint(centroid, coordinateMode, axis, centerA, centerB, searchRadius))
                {
                    continue;
                }

                float axisValue = GetAxisValue(centroid, axis);
                if (alignment >= 0f)
                {
                    positiveCoords.Add(axisValue);
                }
                else
                {
                    negativeCoords.Add(axisValue);
                }
            }

            (float axisMin, float axisMax) = GetAxisRange(triangles, axis);
            entryCoord = entrySign > 0
                ? (positiveCoords.Count > 0 ? positiveCoords.Max() : axisMax)
                : (negativeCoords.Count > 0 ? negativeCoords.Min() : axisMin);

            float oppositeCoord = entrySign > 0
                ? (negativeCoords.Count > 0 ? negativeCoords.Max() : axisMin)
                : (positiveCoords.Count > 0 ? positiveCoords.Min() : axisMax);

            float throughDepth = Math.Abs(entryCoord - oppositeCoord);
            float fallbackDepth = ResolveFallbackHoleDepth(hole.Face, header, coordinateMode);

            if (hole.Depth > 0)
            {
                depth = Math.Max(0.5f, (float)hole.Depth);
                return;
            }

            bool hasOpposite = entrySign > 0
                ? negativeCoords.Count > 0
                : positiveCoords.Count > 0;

            if (!hasOpposite || throughDepth < 0.25f)
            {
                depth = fallbackDepth;
                return;
            }

            depth = Math.Max(0.5f, Math.Min(throughDepth, fallbackDepth));
        }

        private static float ResolveCountersinkEndRadius(DstvHoleOperation hole, float entryRadius, float depth)
        {
            if (entryRadius <= Epsilon || depth <= Epsilon)
            {
                return Math.Max(Epsilon, entryRadius);
            }

            if (!hole.CountersinkAngleDeg.HasValue)
            {
                return entryRadius;
            }

            float includedAngleDeg = MathF.Abs((float)hole.CountersinkAngleDeg.Value);
            if (includedAngleDeg <= Epsilon || includedAngleDeg >= 179.5f)
            {
                return entryRadius;
            }

            float halfAngleRad = includedAngleDeg * 0.5f * MathF.PI / 180f;
            float tangent = MathF.Abs(MathF.Tan(halfAngleRad));
            if (!float.IsFinite(tangent) || tangent <= Epsilon)
            {
                return entryRadius;
            }

            float resolved = entryRadius - depth * tangent;
            return Math.Clamp(resolved, 0f, entryRadius);
        }

        private static float ResolveTopBottomSpan(Headerizer header, HoleCoordinateMode mode)
        {
            if (mode == HoleCoordinateMode.BProfile)
            {
                return (float)ResolvePlateThickness(header);
            }

            if (header.NbFlangeWidth > 0)
            {
                return header.NbFlangeWidth;
            }

            if (header.NbProfileHeight > 0)
            {
                return header.NbProfileHeight;
            }

            return (float)ResolvePlateThickness(header);
        }

        private static float ResolveFallbackHoleDepth(DstvFace face, Headerizer header, HoleCoordinateMode mode)
        {
            if (mode == HoleCoordinateMode.BProfile)
            {
                if (face is DstvFace.Top or DstvFace.Bottom)
                {
                    if (header.NbProfileHeight > 0)
                    {
                        return Math.Max(0.5f, header.NbProfileHeight);
                    }

                    return Math.Max(0.5f, (float)ResolvePlateThickness(header));
                }

                return Math.Max(0.5f, (float)ResolvePlateThickness(header));
            }

            switch (face)
            {
                case DstvFace.Front:
                case DstvFace.Behind:
                    if (header.NbWebThickness > 0)
                    {
                        return Math.Max(0.5f, header.NbWebThickness);
                    }

                    if (header.NbFlangeThickness > 0)
                    {
                        return Math.Max(0.5f, header.NbFlangeThickness);
                    }
                    break;

                case DstvFace.Top:
                case DstvFace.Bottom:
                    if (header.NbFlangeThickness > 0)
                    {
                        return Math.Max(0.5f, header.NbFlangeThickness);
                    }

                    if (header.NbWebThickness > 0)
                    {
                        return Math.Max(0.5f, header.NbWebThickness);
                    }
                    break;
            }

            return Math.Max(0.5f, (float)ResolvePlateThickness(header));
        }

        private static int ComputeLegacySubdivisionLevel(IReadOnlyList<DstvHoleOperation> holes, Headerizer header)
        {
            float length = header.NbLength > 0 ? header.NbLength : 1f;
            float minFeature = float.MaxValue;

            foreach (DstvHoleOperation hole in holes)
            {
                if (hole.Diameter <= Epsilon)
                {
                    continue;
                }

                float feature = hole.SlotWidth.HasValue && hole.SlotWidth.Value > Epsilon
                    ? (float)hole.SlotWidth.Value
                    : (float)hole.Diameter;

                if (feature > Epsilon)
                {
                    minFeature = Math.Min(minFeature, feature);
                }
            }

            if (!float.IsFinite(minFeature) || minFeature <= Epsilon)
            {
                return 2;
            }

            // Target roughly one face segment per ~0.75x feature width along long members.
            float targetSegments = length / Math.Max(1f, minFeature * 0.75f);
            int level = (int)Math.Ceiling(Math.Log(Math.Max(1f, targetSegments), 2.0));
            return Math.Clamp(level, 2, 7);
        }

        private static List<TriangleFace> ExtractTriangleSoup(Mesh mesh)
        {
            var output = new List<TriangleFace>();
            List<int> source = mesh.Triangles.Count > 0 ? mesh.Triangles : mesh.Indices;
            if (source.Count < 3)
            {
                return output;
            }

            for (int i = 0; i + 2 < source.Count; i += 3)
            {
                int ia = source[i];
                int ib = source[i + 1];
                int ic = source[i + 2];
                if (ia < 0 || ib < 0 || ic < 0 ||
                    ia >= mesh.Vertices.Count || ib >= mesh.Vertices.Count || ic >= mesh.Vertices.Count)
                {
                    continue;
                }

                output.Add(new TriangleFace(mesh.Vertices[ia], mesh.Vertices[ib], mesh.Vertices[ic]));
            }

            return output;
        }

        private static List<TriangleFace> SubdivideTriangles(IReadOnlyList<TriangleFace> triangles)
        {
            var output = new List<TriangleFace>(triangles.Count * 4);

            foreach (TriangleFace triangle in triangles)
            {
                Vector3 ab = (triangle.A + triangle.B) * 0.5f;
                Vector3 bc = (triangle.B + triangle.C) * 0.5f;
                Vector3 ca = (triangle.C + triangle.A) * 0.5f;

                output.Add(new TriangleFace(triangle.A, ab, ca));
                output.Add(new TriangleFace(ab, triangle.B, bc));
                output.Add(new TriangleFace(ca, bc, triangle.C));
                output.Add(new TriangleFace(ab, bc, ca));
            }

            return output;
        }

        private static void RebuildMeshFromTriangles(Mesh mesh, IReadOnlyList<TriangleFace> triangles)
        {
            mesh.Vertices.Clear();
            mesh.Indices.Clear();
            mesh.Triangles.Clear();

            foreach (TriangleFace triangle in triangles)
            {
                int ia = mesh.Vertices.Count;
                mesh.Vertices.Add(triangle.A);
                int ib = mesh.Vertices.Count;
                mesh.Vertices.Add(triangle.B);
                int ic = mesh.Vertices.Count;
                mesh.Vertices.Add(triangle.C);

                mesh.Indices.Add(ia);
                mesh.Indices.Add(ib);
                mesh.Indices.Add(ic);
                mesh.Triangles.Add(ia);
                mesh.Triangles.Add(ib);
                mesh.Triangles.Add(ic);
            }
        }

        private static void AppendTriangleFacesToMesh(Mesh mesh, IReadOnlyList<TriangleFace> triangles)
        {
            if (triangles.Count == 0)
            {
                return;
            }

            foreach (TriangleFace triangle in triangles)
            {
                int ia = mesh.Vertices.Count;
                mesh.Vertices.Add(triangle.A);
                int ib = mesh.Vertices.Count;
                mesh.Vertices.Add(triangle.B);
                int ic = mesh.Vertices.Count;
                mesh.Vertices.Add(triangle.C);

                mesh.Indices.Add(ia);
                mesh.Indices.Add(ib);
                mesh.Indices.Add(ic);
                mesh.Triangles.Add(ia);
                mesh.Triangles.Add(ib);
                mesh.Triangles.Add(ic);
            }
        }

        private static Vector3 GetTriangleCentroid(TriangleFace triangle)
        {
            return (triangle.A + triangle.B + triangle.C) / 3f;
        }

        private static bool TryGetTriangleNormal(TriangleFace triangle, out Vector3 normal)
        {
            Vector3 cross = Vector3.Cross(triangle.B - triangle.A, triangle.C - triangle.A);
            if (cross.LengthSquared() <= Epsilon * Epsilon)
            {
                normal = Vector3.Zero;
                return false;
            }

            normal = Vector3.Normalize(cross);
            return true;
        }

        private static (float min, float max) GetAxisRange(IReadOnlyList<TriangleFace> triangles, HoleAxis axis)
        {
            float min = float.MaxValue;
            float max = float.MinValue;

            foreach (TriangleFace triangle in triangles)
            {
                min = Math.Min(min, GetAxisValue(triangle.A, axis));
                min = Math.Min(min, GetAxisValue(triangle.B, axis));
                min = Math.Min(min, GetAxisValue(triangle.C, axis));

                max = Math.Max(max, GetAxisValue(triangle.A, axis));
                max = Math.Max(max, GetAxisValue(triangle.B, axis));
                max = Math.Max(max, GetAxisValue(triangle.C, axis));
            }

            if (min > max)
            {
                return (0f, 0f);
            }

            return (min, max);
        }

        private static bool IsPointNearHoleFootprint(
            Vector3 point,
            HoleCoordinateMode mode,
            HoleAxis axis,
            float centerA,
            float centerB,
            float searchRadius)
        {
            Vector2 footprint = GetFootprintCoordinates(point, mode, axis);
            float da = footprint.X - centerA;
            float db = footprint.Y - centerB;
            return da * da + db * db <= searchRadius * searchRadius;
        }

        private static bool IsPointInsideHoleFootprint(Vector3 point, HoleCutDescriptor descriptor)
        {
            return IsPointInsideHoleFootprint(point, descriptor, 0f);
        }

        private static bool IsPointInsideHoleFootprint(Vector3 point, HoleCutDescriptor descriptor, float depthFromEntry)
        {
            Vector2 footprint = GetFootprintCoordinates(point, descriptor.CoordinateMode, descriptor.Axis);
            float u = footprint.X - descriptor.CenterA;
            float v = footprint.Y - descriptor.CenterB;

            if (!descriptor.IsSlot)
            {
                float radius = ResolveHoleRadiusAtDepth(descriptor, depthFromEntry);
                return u * u + v * v <= radius * radius;
            }

            return IsPointInsideSlotFootprint(u, v, descriptor.SlotHalfLength, descriptor.SlotHalfWidth, descriptor.SlotAngleRad);
        }

        private static float ResolveHoleRadiusAtDepth(HoleCutDescriptor descriptor, float depthFromEntry)
        {
            if (!descriptor.IsCountersink || descriptor.Depth <= Epsilon)
            {
                return descriptor.Radius;
            }

            float clampedDepth = Math.Clamp(depthFromEntry, 0f, descriptor.Depth);
            float t = descriptor.Depth > Epsilon ? clampedDepth / descriptor.Depth : 0f;
            return descriptor.Radius + (descriptor.CountersinkEndRadius - descriptor.Radius) * t;
        }

        private static float ResolveHoleRadiusAtPlane(HoleCutDescriptor descriptor, float planeCoord)
        {
            float depthFromEntry = GetDepthFromEntry(descriptor, planeCoord);
            return ResolveHoleRadiusAtDepth(descriptor, depthFromEntry);
        }

        private static bool IsPointInsideSlotFootprint(float u, float v, float slotHalfLength, float slotHalfWidth, float angleRad)
        {
            float cos = MathF.Cos(angleRad);
            float sin = MathF.Sin(angleRad);

            float localX = u * cos + v * sin;
            float localY = -u * sin + v * cos;

            float dx = MathF.Abs(localX) - slotHalfLength;
            if (dx <= 0f)
            {
                return MathF.Abs(localY) <= slotHalfWidth;
            }

            return dx * dx + localY * localY <= slotHalfWidth * slotHalfWidth;
        }

        private static Vector2 GetFootprintCoordinates(Vector3 point, HoleCoordinateMode mode, HoleAxis axis)
        {
            return mode switch
            {
                HoleCoordinateMode.BProfile => axis switch
                {
                    HoleAxis.Z => new Vector2(point.X, point.Y),
                    HoleAxis.Y => new Vector2(point.X, point.Z),
                    _ => new Vector2(point.Y, point.Z)
                },
                _ => axis switch
                {
                    HoleAxis.X => new Vector2(point.Z, point.Y),
                    HoleAxis.Y => new Vector2(point.Z, point.X),
                    _ => new Vector2(point.X, point.Y)
                }
            };
        }

        private static float GetAxisValue(Vector3 point, HoleAxis axis)
        {
            return axis switch
            {
                HoleAxis.X => point.X,
                HoleAxis.Y => point.Y,
                HoleAxis.Z => point.Z,
                _ => point.X
            };
        }

        private static Vector3 GetAxisVector(HoleAxis axis)
        {
            return axis switch
            {
                HoleAxis.X => Vector3.UnitX,
                HoleAxis.Y => Vector3.UnitY,
                HoleAxis.Z => Vector3.UnitZ,
                _ => Vector3.UnitX
            };
        }

        private static Mesh BuildExtrudedPolygonMesh(
            List<Vector2> outerTop,
            List<Vector2> outerBottom,
            List<List<Vector2>> holesTop,
            List<List<Vector2>> holesBottom,
            float length,
            float height,
            float thickness,
            IReadOnlyList<BProfileStagedHoleSurface>? stagedHoleSurfaces = null)
        {
            var mesh = new Mesh();
            float halfT = thickness * 0.5f;

            if (!TryAlignCorrespondingRings(outerTop, outerBottom, out List<Vector2> topOuterRing, out List<Vector2> bottomOuterRing))
            {
                return mesh;
            }

            var centerOffset = new Vector2(length, height) * .5f;
            AppendPlateCap(mesh, topOuterRing, holesTop, centerOffset, halfT, top: true);
            AppendPlateCap(mesh, bottomOuterRing, holesBottom, centerOffset, -halfT, top: false);

            var sideContours = new List<(List<Vector2> top, List<Vector2> bottom)>
            {
                (topOuterRing, bottomOuterRing)
            };

            int holePairCount = Math.Min(holesTop.Count, holesBottom.Count);
            IReadOnlyDictionary<int, BProfileStagedHoleSurface> stagedHoleByIndex =
                (stagedHoleSurfaces ?? Array.Empty<BProfileStagedHoleSurface>())
                .ToDictionary(surface => surface.HoleIndex);
            for (int holeIndex = 0; holeIndex < holePairCount; holeIndex++)
            {
                List<Vector2> topHoleRing = NormalizeRing(holesTop[holeIndex]);
                List<Vector2> bottomHoleRing = NormalizeRing(holesBottom[holeIndex]);
                if (topHoleRing.Count < 3 || bottomHoleRing.Count < 3 || topHoleRing.Count != bottomHoleRing.Count)
                {
                    continue;
                }

                if (stagedHoleByIndex.TryGetValue(
                        holeIndex,
                        out BProfileStagedHoleSurface stagedSurface))
                {
                    AppendBProfileStagedHoleWall(
                        mesh,
                        topHoleRing,
                        bottomHoleRing,
                        stagedSurface,
                        length,
                        height,
                        halfT);
                    continue;
                }

                sideContours.Add((topHoleRing, bottomHoleRing));
            }

            foreach ((List<Vector2> top, List<Vector2> bottom) contour in sideContours)
            {
                List<Vector2> topRing = contour.top;
                List<Vector2> bottomRing = contour.bottom;
                int ringCount = Math.Min(topRing.Count, bottomRing.Count);
                for (int i = 0; i < ringCount; i++)
                {
                    int next = (i + 1) % ringCount;
                    Vector2 top0 = topRing[i];
                    Vector2 top1 = topRing[next];
                    Vector2 bottom0 = bottomRing[i];
                    Vector2 bottom1 = bottomRing[next];

                    int t0 = AddVertex(mesh, new Vector3(top0.X - length * 0.5f, top0.Y - height * 0.5f, halfT));
                    int t1 = AddVertex(mesh, new Vector3(top1.X - length * 0.5f, top1.Y - height * 0.5f, halfT));
                    int b0 = AddVertex(mesh, new Vector3(bottom0.X - length * 0.5f, bottom0.Y - height * 0.5f, -halfT));
                    int b1 = AddVertex(mesh, new Vector3(bottom1.X - length * 0.5f, bottom1.Y - height * 0.5f, -halfT));

                    // Top-cap boundaries already follow their oriented ring: CCW for the
                    // outer perimeter and CW around voids. Traverse the wall's top edge in
                    // the opposite direction for both cases. Ring orientation itself makes
                    // the resulting normal point outward for stock and inward for a hole.
                    AddTriangle(mesh, t0, b0, b1);
                    AddTriangle(mesh, t0, b1, t1);
                }
            }

            return mesh;
        }

        private static void AppendPlateCap(Mesh mesh, List<Vector2> outer, List<List<Vector2>> holes,
            Vector2 centerOffset, float depth, bool top)
        {
            var tess = new Tess();
            AddContourToTess(tess, outer, true);
            foreach (var hole in holes) AddContourToTess(tess, hole, false);
            tess.Tessellate(WindingRule.NonZero, ElementType.Polygons, 3);

            var vertices = tess.Vertices.Select(v => new Vector2(v.Position.X, v.Position.Y) - centerOffset).ToArray();
            bool hasCollinearTriangle = false;
            for (int i = 0; i < tess.Elements.Length; i += 3)
            {
                int a = tess.Elements[i], b = tess.Elements[i + 1], c = tess.Elements[i + 2];
                if (a >= 0 && b >= 0 && c >= 0 && Math.Abs(Cross(vertices[b] - vertices[a], vertices[c] - vertices[a])) < 1e-7)
                {
                    hasCollinearTriangle = true;
                    break;
                }
            }
            void Face(int a, int b, int c)
            {
                if (top) AddTriangle(mesh, a, b, c);
                else AddTriangle(mesh, c, b, a);
            }

            // The tessellator can assign a zero-area ear to three consecutive points
            // on a straight rim. Keep the intermediate source vertex on both the cap and wall.
            if (hasCollinearTriangle && holes.Count == 0)
            {
                var center = outer.Aggregate(Vector2.Zero, (sum, p) => sum + p) / outer.Count;
                bool ccw = SignedArea(outer) > 0;
                bool seesEntireRim = Enumerable.Range(0, outer.Count).All(i =>
                    (ccw ? 1 : -1) * Cross(outer[(i + 1) % outer.Count] - outer[i], center - outer[i]) > 1e-7);
                if (seesEntireRim)
                {
                    int origin = AddVertex(mesh, new Vector3(center - centerOffset, depth));
                    var rim = outer.Select(p => AddVertex(mesh, new Vector3(p - centerOffset, depth))).ToArray();
                    for (int i = 0; i < rim.Length; i++)
                    {
                        int a = rim[i], b = rim[(i + 1) % rim.Length];
                        Face(origin, ccw ? a : b, ccw ? b : a);
                    }
                    return;
                }
            }

            var indices = vertices.Select(p => AddVertex(mesh, new Vector3(p, depth))).ToArray();
            for (int i = 0; i < tess.Elements.Length; i += 3)
            {
                int a = tess.Elements[i], b = tess.Elements[i + 1], c = tess.Elements[i + 2];
                if (a >= 0 && b >= 0 && c >= 0) Face(indices[a], indices[b], indices[c]);
            }
        }

        private static void AppendBProfileStagedHoleWall(
            Mesh mesh,
            IReadOnlyList<Vector2> topRing,
            IReadOnlyList<Vector2> bottomRing,
            BProfileStagedHoleSurface stagedSurface,
            float length,
            float height,
            float halfThickness)
        {
            float shoulderDepth = Math.Clamp(
                stagedSurface.ShoulderDepth,
                Epsilon,
                halfThickness * 2f - Epsilon);
            if (stagedSurface.EntryFace == DstvFace.Front)
            {
                float shoulderPlane = halfThickness - shoulderDepth;
                AppendClockwiseBProfileHoleWallSegment(
                    mesh,
                    bottomRing,
                    bottomRing,
                    -halfThickness,
                    shoulderPlane,
                    length,
                    height);
                AppendClockwiseBProfileHoleWallSegment(
                    mesh,
                    bottomRing,
                    topRing,
                    shoulderPlane,
                    halfThickness,
                    length,
                    height);
                return;
            }

            float behindShoulderPlane = -halfThickness + shoulderDepth;
            AppendClockwiseBProfileHoleWallSegment(
                mesh,
                bottomRing,
                topRing,
                -halfThickness,
                behindShoulderPlane,
                length,
                height);
            AppendClockwiseBProfileHoleWallSegment(
                mesh,
                topRing,
                topRing,
                behindShoulderPlane,
                halfThickness,
                length,
                height);
        }

        private static void AppendClockwiseBProfileHoleWallSegment(
            Mesh mesh,
            IReadOnlyList<Vector2> minimumRing,
            IReadOnlyList<Vector2> maximumRing,
            float minimumPlane,
            float maximumPlane,
            float length,
            float height)
        {
            int ringCount = Math.Min(minimumRing.Count, maximumRing.Count);
            if (ringCount < 3 ||
                minimumRing.Count != maximumRing.Count ||
                maximumPlane - minimumPlane <= Epsilon)
            {
                return;
            }

            for (int index = 0; index < ringCount; index++)
            {
                int next = (index + 1) % ringCount;
                Vector2 minimum0 = minimumRing[index];
                Vector2 minimum1 = minimumRing[next];
                Vector2 maximum0 = maximumRing[index];
                Vector2 maximum1 = maximumRing[next];

                int min0 = AddVertex(
                    mesh,
                    new Vector3(
                        minimum0.X - length * 0.5f,
                        minimum0.Y - height * 0.5f,
                        minimumPlane));
                int min1 = AddVertex(
                    mesh,
                    new Vector3(
                        minimum1.X - length * 0.5f,
                        minimum1.Y - height * 0.5f,
                        minimumPlane));
                int max0 = AddVertex(
                    mesh,
                    new Vector3(
                        maximum0.X - length * 0.5f,
                        maximum0.Y - height * 0.5f,
                        maximumPlane));
                int max1 = AddVertex(
                    mesh,
                    new Vector3(
                        maximum1.X - length * 0.5f,
                        maximum1.Y - height * 0.5f,
                        maximumPlane));

                // Hole rings are clockwise in the source plane. Traversing each
                // minimum-plane edge in that order produces a normal into the void;
                // the maximum edge is consequently reversed against the top cap.
                AddTriangle(mesh, min0, min1, max1);
                AddTriangle(mesh, min0, max1, max0);
            }
        }

        private static void AddContourToTess(Tess tess, List<Vector2> contour, bool outer)
        {
            List<Vector2> ring = NormalizeRing(contour);
            if (ring.Count < 3)
            {
                return;
            }

            bool shouldBeCcw = outer;
            bool isCcw = SignedArea(ring) > 0;
            if (isCcw != shouldBeCcw)
            {
                ring.Reverse();
            }

            var vertices = new ContourVertex[ring.Count];
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 point = ring[i];
                vertices[i] = new ContourVertex { Position = new Vec3(point.X, point.Y, 0f) };
            }
            tess.AddContour(vertices, ContourOrientation.Original);
        }

        private static List<Vector2> BuildDefaultOuter(double length, double height)
        {
            return new List<Vector2>
            {
                new(0f, 0f),
                new((float)length, 0f),
                new((float)length, (float)height),
                new(0f, (float)height)
            };
        }

        private static List<Vector2> ExpandContour(DstvContourBlock block, int arcSegments, List<DstvParseWarning> warnings)
        {
            return ExpandContourWithEdgePrep(block, arcSegments, warnings, thickness: 0f).Ring;
        }

        private static ExpandedContour ExpandContourWithEdgePrep(
            DstvContourBlock block,
            int arcSegments,
            List<DstvParseWarning> warnings,
            float thickness)
        {
            List<DstvContourPoint> raw = GetContourExpansionSourcePoints(block);

            var expanded = new ExpandedContour();
            if (raw.Count < 2)
            {
                return expanded;
            }

            Vector2 firstRaw = new((float)raw[0].X, (float)raw[0].Y);
            Vector2 lastRaw = new((float)raw[^1].X, (float)raw[^1].Y);
            if (raw.Count > 2 && Vector2.DistanceSquared(firstRaw, lastRaw) < 1e-8f)
            {
                raw.RemoveAt(raw.Count - 1);
            }

            if (raw.Count < 2)
            {
                return expanded;
            }

            for (int i = 0; i < raw.Count; i++)
            {
                DstvContourPoint current = raw[i];
                DstvContourPoint next = raw[(i + 1) % raw.Count];
                Vector2 start = new((float)current.X, (float)current.Y);
                Vector2 end = new((float)next.X, (float)next.Y);
                ContourEdgePreparation edgePreparation = BuildContourEdgePreparation(current, thickness, block.Code, warnings);

                if (expanded.Ring.Count == 0)
                {
                    expanded.Ring.Add(start);
                }

                if (Math.Abs(current.Radius) > 1e-6)
                {
                    if (TryBuildArcSegment(start, end, current.Radius, arcSegments, out List<Vector2>? arcPoints))
                    {
                        if (arcPoints is not null)
                        {
                            foreach (Vector2 arcPoint in arcPoints)
                            {
                                expanded.Ring.Add(arcPoint);
                                expanded.EdgePreparations.Add(edgePreparation);
                            }
                        }
                    }
                    else
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = current.LineNumber,
                            Code = block.Code,
                            Message = "Arc segment could not be resolved and was replaced by a straight line."
                        });
                        expanded.Ring.Add(end);
                        expanded.EdgePreparations.Add(edgePreparation);
                    }
                }
                else
                {
                    expanded.Ring.Add(end);
                    expanded.EdgePreparations.Add(edgePreparation);
                }
            }

            if (expanded.Ring.Count > 1 &&
                Vector2.DistanceSquared(expanded.Ring[0], expanded.Ring[^1]) < 1e-8f)
            {
                expanded.Ring.RemoveAt(expanded.Ring.Count - 1);
            }

            if (expanded.EdgePreparations.Count > expanded.Ring.Count)
            {
                expanded.EdgePreparations.RemoveRange(expanded.Ring.Count, expanded.EdgePreparations.Count - expanded.Ring.Count);
            }

            while (expanded.EdgePreparations.Count < expanded.Ring.Count)
            {
                expanded.EdgePreparations.Add(new ContourEdgePreparation(0f, 0f));
            }

            expanded.Ring = NormalizeRing(expanded.Ring);
            if (expanded.EdgePreparations.Count > expanded.Ring.Count)
            {
                expanded.EdgePreparations.RemoveRange(expanded.Ring.Count, expanded.EdgePreparations.Count - expanded.Ring.Count);
            }
            while (expanded.EdgePreparations.Count < expanded.Ring.Count)
            {
                expanded.EdgePreparations.Add(new ContourEdgePreparation(0f, 0f));
            }

            return expanded;
        }

        private static ContourEdgePreparation BuildContourEdgePreparation(
            DstvContourPoint contourPoint,
            float thickness,
            string code,
            List<DstvParseWarning> warnings)
        {
            float topInset = ComputeWeldPrepInset(
                contourPoint.BevelPrimaryAngleDeg,
                contourPoint.BevelPrimaryDepth,
                thickness,
                contourPoint.LineNumber,
                code,
                warnings);
            float bottomInset = ComputeWeldPrepInset(
                contourPoint.BevelSecondaryAngleDeg,
                contourPoint.BevelSecondaryDepth,
                thickness,
                contourPoint.LineNumber,
                code,
                warnings);

            return new ContourEdgePreparation(topInset, bottomInset);
        }

        private static float ComputeWeldPrepInset(
            double angleDeg,
            double depth,
            float thickness,
            int lineNumber,
            string code,
            List<DstvParseWarning> warnings)
        {
            if (thickness <= Epsilon || Math.Abs(angleDeg) <= 1e-6 || depth <= 1e-6)
            {
                return 0f;
            }

            double clampedDepth = Math.Clamp(depth, 0d, thickness);
            if (depth > thickness + 1e-6)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = lineNumber,
                    Code = code,
                    Message = "Welding preparation depth exceeded plate thickness and was clamped."
                });
            }

            double radians = Math.Abs(angleDeg) * Math.PI / 180.0;
            double tangent = Math.Tan(radians);
            if (double.IsNaN(tangent) || double.IsInfinity(tangent))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = lineNumber,
                    Code = code,
                    Message = "Welding preparation angle could not be resolved and was ignored."
                });
                return 0f;
            }

            tangent = Math.Abs(tangent);
            if (tangent <= 1e-6)
            {
                return 0f;
            }

            double inset = clampedDepth * tangent;
            return (float)Math.Max(0d, inset);
        }

        private static bool TryBuildBeveledSurfaceRings(
            List<Vector2> outerRing,
            List<ContourEdgePreparation> edgePreparations,
            List<DstvParseWarning> warnings,
            int startLine,
            out List<Vector2> topRing,
            out List<Vector2> bottomRing)
        {
            topRing = outerRing;
            bottomRing = outerRing;

            if (outerRing.Count < 3 || edgePreparations.Count != outerRing.Count)
            {
                return false;
            }

            bool hasTopPrep = edgePreparations.Any(prep => prep.TopInset > Epsilon);
            bool hasBottomPrep = edgePreparations.Any(prep => prep.BottomInset > Epsilon);
            if (!hasTopPrep && !hasBottomPrep)
            {
                return false;
            }

            float[] topInsets = edgePreparations.Select(prep => prep.TopInset).ToArray();
            float[] bottomInsets = edgePreparations.Select(prep => prep.BottomInset).ToArray();

            if (hasTopPrep && !TryBuildOffsetRingByEdgeInsets(outerRing, topInsets, out topRing))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = startLine,
                    Code = "AK",
                    Message = "Top-side welding preparation offsets could not be resolved; top contour fallback was used."
                });
                topRing = outerRing;
            }

            if (hasBottomPrep && !TryBuildOffsetRingByEdgeInsets(outerRing, bottomInsets, out bottomRing))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = startLine,
                    Code = "AK",
                    Message = "Bottom-side welding preparation offsets could not be resolved; bottom contour fallback was used."
                });
                bottomRing = outerRing;
            }

            if (!hasTopPrep)
            {
                topRing = outerRing;
            }

            if (!hasBottomPrep)
            {
                bottomRing = outerRing;
            }

            return true;
        }

        private static bool TryBuildOffsetRingByEdgeInsets(
            List<Vector2> sourceRing,
            float[] edgeInsets,
            out List<Vector2> offsetRing,
            bool outward = false,
            bool[]? preparationBreaks = null)
        {
            offsetRing = new List<Vector2>();
            int count = sourceRing.Count;
            if (count < 3 || edgeInsets.Length != count)
            {
                return false;
            }

            double signedArea = SignedArea(sourceRing);
            if (Math.Abs(signedArea) <= 1e-8)
            {
                return false;
            }

            bool ccw = signedArea > 0;
            var linePoints = new Vector2[count];
            var lineDirections = new Vector2[count];
            var inwardNormals = new Vector2[count];
            var appliedInsets = new float[count];

            for (int i = 0; i < count; i++)
            {
                Vector2 p0 = sourceRing[i];
                Vector2 p1 = sourceRing[(i + 1) % count];
                Vector2 edge = p1 - p0;
                float edgeLength = edge.Length();
                if (edgeLength <= 1e-6f)
                {
                    return false;
                }

                Vector2 direction = edge / edgeLength;
                Vector2 inward = ccw
                    ? new Vector2(-direction.Y, direction.X)
                    : new Vector2(direction.Y, -direction.X);
                if (outward)
                    inward = -inward;

                float inset = Math.Max(0f, edgeInsets[i]);
                appliedInsets[i] = inset;
                inwardNormals[i] = inward;
                linePoints[i] = p0 + inward * inset;
                lineDirections[i] = direction;
            }

            for (int i = 0; i < count; i++)
            {
                int prev = (i - 1 + count) % count;
                if (preparationBreaks?[i] == true)
                {
                    // Two collinear source edges can have different preparations.
                    // Keep both edge endpoints at the transition so the bevel ends
                    // here instead of gradually widening the neighbouring segment.
                    offsetRing.Add(sourceRing[i] + inwardNormals[prev] * appliedInsets[prev]);
                }
                if (TryIntersectLines2D(
                        linePoints[prev],
                        lineDirections[prev],
                        linePoints[i],
                        lineDirections[i],
                        out Vector2 intersection) &&
                    IsFiniteVector(intersection))
                {
                    offsetRing.Add(intersection);
                }
                else
                {
                    Vector2 fallback = sourceRing[i] + inwardNormals[i] * appliedInsets[i];
                    if (!IsFiniteVector(fallback))
                    {
                        return false;
                    }

                    offsetRing.Add(fallback);
                }
            }

            double resultArea = SignedArea(offsetRing);
            if (Math.Abs(resultArea) <= 1e-8)
            {
                return false;
            }

            if (signedArea * resultArea <= 0)
            {
                return false;
            }

            return !HasRingSelfIntersection(preparationBreaks is null ? offsetRing : NormalizeRing(offsetRing));
        }

        private static bool TryIntersectLines2D(
            Vector2 line1Point,
            Vector2 line1Direction,
            Vector2 line2Point,
            Vector2 line2Direction,
            out Vector2 intersection)
        {
            float cross = line1Direction.X * line2Direction.Y - line1Direction.Y * line2Direction.X;
            if (Math.Abs(cross) <= 1e-6f)
            {
                intersection = default;
                return false;
            }

            Vector2 delta = line2Point - line1Point;
            float t = (delta.X * line2Direction.Y - delta.Y * line2Direction.X) / cross;
            intersection = line1Point + line1Direction * t;
            return true;
        }

        private static bool IsFiniteVector(Vector2 value)
        {
            return !(float.IsNaN(value.X) ||
                     float.IsNaN(value.Y) ||
                     float.IsInfinity(value.X) ||
                     float.IsInfinity(value.Y));
        }

        private static bool IsFiniteVector(Vector3 value)
        {
            return float.IsFinite(value.X) &&
                   float.IsFinite(value.Y) &&
                   float.IsFinite(value.Z);
        }

        private static bool TryAlignCorrespondingRings(
            List<Vector2> topRingInput,
            List<Vector2> bottomRingInput,
            out List<Vector2> topRing,
            out List<Vector2> bottomRing)
        {
            topRing = NormalizeRing(topRingInput);
            bottomRing = NormalizeRing(bottomRingInput);

            if (topRing.Count < 3 || bottomRing.Count < 3 || topRing.Count != bottomRing.Count)
            {
                return false;
            }

            if (SignedArea(topRing) < 0)
            {
                topRing.Reverse();
            }

            if (SignedArea(bottomRing) < 0)
            {
                bottomRing.Reverse();
            }

            (double baselineScore, _) = EvaluateRingShift(topRing, bottomRing, 0);
            int bestShift = FindBestRingShift(topRing, bottomRing);
            if (bestShift != 0)
            {
                (double shiftedScore, float shiftedMaxDistance) = EvaluateRingShift(topRing, bottomRing, bestShift);
                float ringDiagonal = ComputeCombinedRingDiagonal(topRing, bottomRing);
                float maxAllowedDistance = Math.Max(10f, ringDiagonal * 0.2f);
                bool materiallyBetter = shiftedScore < baselineScore * 0.6d;
                bool reasonablePairing = shiftedMaxDistance <= maxAllowedDistance;

                if (materiallyBetter && reasonablePairing)
                {
                    bottomRing = RotateRing(bottomRing, bestShift);
                }
            }

            return true;
        }

        private static int FindBestRingShift(IReadOnlyList<Vector2> referenceRing, IReadOnlyList<Vector2> candidateRing)
        {
            int count = referenceRing.Count;
            if (count == 0 || candidateRing.Count != count)
            {
                return 0;
            }

            int bestShift = 0;
            double bestScore = double.MaxValue;
            for (int shift = 0; shift < count; shift++)
            {
                double score = 0d;
                for (int i = 0; i < count; i++)
                {
                    Vector2 a = referenceRing[i];
                    Vector2 b = candidateRing[(i + shift) % count];
                    float dx = a.X - b.X;
                    float dy = a.Y - b.Y;
                    score += dx * dx + dy * dy;
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    bestShift = shift;
                }
            }

            return bestShift;
        }

        private static (double score, float maxDistance) EvaluateRingShift(
            IReadOnlyList<Vector2> referenceRing,
            IReadOnlyList<Vector2> candidateRing,
            int shift)
        {
            int count = referenceRing.Count;
            if (count == 0 || candidateRing.Count != count)
            {
                return (double.MaxValue, float.MaxValue);
            }

            double score = 0d;
            float maxDistance = 0f;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = referenceRing[i];
                Vector2 b = candidateRing[(i + shift) % count];
                float dx = a.X - b.X;
                float dy = a.Y - b.Y;
                float distanceSq = dx * dx + dy * dy;
                score += distanceSq;
                maxDistance = Math.Max(maxDistance, MathF.Sqrt(distanceSq));
            }

            return (score, maxDistance);
        }

        private static float ComputeCombinedRingDiagonal(
            IReadOnlyList<Vector2> firstRing,
            IReadOnlyList<Vector2> secondRing)
        {
            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;

            for (int i = 0; i < firstRing.Count; i++)
            {
                Vector2 point = firstRing[i];
                minX = Math.Min(minX, point.X);
                minY = Math.Min(minY, point.Y);
                maxX = Math.Max(maxX, point.X);
                maxY = Math.Max(maxY, point.Y);
            }

            for (int i = 0; i < secondRing.Count; i++)
            {
                Vector2 point = secondRing[i];
                minX = Math.Min(minX, point.X);
                minY = Math.Min(minY, point.Y);
                maxX = Math.Max(maxX, point.X);
                maxY = Math.Max(maxY, point.Y);
            }

            if (!float.IsFinite(minX) || !float.IsFinite(minY) || !float.IsFinite(maxX) || !float.IsFinite(maxY))
            {
                return 0f;
            }

            float dx = maxX - minX;
            float dy = maxY - minY;
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        private static List<Vector2> RotateRing(IReadOnlyList<Vector2> ring, int shift)
        {
            int count = ring.Count;
            if (count == 0)
            {
                return new List<Vector2>();
            }

            int normalizedShift = ((shift % count) + count) % count;
            if (normalizedShift == 0)
            {
                return new List<Vector2>(ring);
            }

            var rotated = new List<Vector2>(count);
            for (int i = 0; i < count; i++)
            {
                rotated.Add(ring[(i + normalizedShift) % count]);
            }

            return rotated;
        }

        private static bool HasRingSelfIntersection(IReadOnlyList<Vector2> ring)
        {
            int count = ring.Count;
            if (count < 4)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                Vector2 a1 = ring[i];
                Vector2 a2 = ring[(i + 1) % count];

                for (int j = i + 1; j < count; j++)
                {
                    int iNext = (i + 1) % count;
                    int jNext = (j + 1) % count;

                    bool adjacent =
                        i == j ||
                        iNext == j ||
                        jNext == i ||
                        (i == 0 && jNext == 0);
                    if (adjacent)
                    {
                        continue;
                    }

                    Vector2 b1 = ring[j];
                    Vector2 b2 = ring[jNext];
                    if (SegmentsIntersect2D(a1, a2, b1, b2))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool SegmentsIntersect2D(Vector2 a1, Vector2 a2, Vector2 b1, Vector2 b2)
        {
            float o1 = Orientation2D(a1, a2, b1);
            float o2 = Orientation2D(a1, a2, b2);
            float o3 = Orientation2D(b1, b2, a1);
            float o4 = Orientation2D(b1, b2, a2);

            bool properIntersection =
                (o1 > Epsilon && o2 < -Epsilon || o1 < -Epsilon && o2 > Epsilon) &&
                (o3 > Epsilon && o4 < -Epsilon || o3 < -Epsilon && o4 > Epsilon);
            if (properIntersection)
            {
                return true;
            }

            return
                (Math.Abs(o1) <= Epsilon && IsPointOnSegment2D(a1, b1, a2)) ||
                (Math.Abs(o2) <= Epsilon && IsPointOnSegment2D(a1, b2, a2)) ||
                (Math.Abs(o3) <= Epsilon && IsPointOnSegment2D(b1, a1, b2)) ||
                (Math.Abs(o4) <= Epsilon && IsPointOnSegment2D(b1, a2, b2));
        }

        private static float Orientation2D(Vector2 a, Vector2 b, Vector2 c)
        {
            return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        }

        private static bool IsPointOnSegment2D(Vector2 a, Vector2 p, Vector2 b)
        {
            return p.X >= Math.Min(a.X, b.X) - Epsilon &&
                   p.X <= Math.Max(a.X, b.X) + Epsilon &&
                   p.Y >= Math.Min(a.Y, b.Y) - Epsilon &&
                   p.Y <= Math.Max(a.Y, b.Y) + Epsilon;
        }

        private static bool TryBuildArcSegment(Vector2 start, Vector2 end, double signedRadius, int baseSegments, out List<Vector2>? points)
        {
            points = new List<Vector2>();
            double radius = Math.Abs(signedRadius);
            if (radius <= 1e-6)
            {
                return false;
            }

            Vector2 chord = end - start;
            double chordLength = chord.Length();
            // Coordinates were narrowed to float before subtraction. A valid decimal
            // diameter such as 114.30 - 88.90 can round to just over 2 × 12.70 mm.
            float scale = Math.Max(Math.Max(Math.Abs(start.X), Math.Abs(end.X)), Math.Max(Math.Abs(start.Y), Math.Abs(end.Y)));
            double rounding = Math.Clamp(2d * (MathF.BitIncrement(scale) - scale), 1e-6, .01);
            if (chordLength <= 1e-6 || chordLength > radius * 2.0 + rounding)
            {
                return false;
            }
            radius = Math.Max(radius, chordLength / 2);

            Vector2 mid = (start + end) * 0.5f;
            Vector2 dir = Vector2.Normalize(chord);
            Vector2 perp = new(-dir.Y, dir.X);
            double halfChord = chordLength * 0.5;
            double hSquared = radius * radius - halfChord * halfChord;
            if (hSquared < 0)
            {
                return false;
            }

            float h = (float)Math.Sqrt(hSquared);
            Vector2 centerA = mid + perp * h;
            Vector2 centerB = mid - perp * h;

            Vector2 center = SelectArcCenter(centerA, centerB, start, end, signedRadius);
            double startAngle = Math.Atan2(start.Y - center.Y, start.X - center.X);
            double endAngle = Math.Atan2(end.Y - center.Y, end.X - center.X);

            double sweep = endAngle - startAngle;
            if (signedRadius >= 0)
            {
                while (sweep <= 0)
                {
                    sweep += Math.PI * 2;
                }
            }
            else
            {
                while (sweep >= 0)
                {
                    sweep -= Math.PI * 2;
                }
            }

            int segments = Math.Max(2, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI * 2) * Math.Max(8, baseSegments)));
            for (int i = 1; i <= segments; i++)
            {
                double angle = startAngle + sweep * i / segments;
                points.Add(new Vector2(
                    center.X + (float)(radius * Math.Cos(angle)),
                    center.Y + (float)(radius * Math.Sin(angle))));
            }
            return true;
        }

        private static Vector2 SelectArcCenter(Vector2 centerA, Vector2 centerB, Vector2 start, Vector2 end, double signedRadius)
        {
            double crossA = Cross(start - centerA, end - centerA);
            double crossB = Cross(start - centerB, end - centerB);
            bool positive = signedRadius >= 0;

            bool aMatches = positive ? crossA > 0 : crossA < 0;
            bool bMatches = positive ? crossB > 0 : crossB < 0;

            if (aMatches && !bMatches)
            {
                return centerA;
            }

            if (!aMatches && bMatches)
            {
                return centerB;
            }

            double distA = (start - centerA).LengthSquared();
            double distB = (start - centerB).LengthSquared();
            return distA <= distB ? centerA : centerB;
        }

        private static List<Vector2> BuildCircleRing(float cx, float cy, float radius, int segments)
        {
            var points = new List<Vector2>(segments);
            for (int i = 0; i < segments; i++)
            {
                float t = i / (float)segments;
                float angle = MathF.PI * 2f * (1f - t);
                points.Add(new Vector2(
                    cx + MathF.Cos(angle) * radius,
                    cy + MathF.Sin(angle) * radius));
            }

            return points;
        }

        private static List<Vector2> BuildSlotRing(float cx, float cy, float diameter, float slotLength, float slotWidth, float angleDeg, int segments)
        {
            ResolveSlotHalfExtents(diameter, slotLength, slotWidth, out float straightHalf, out float radius);

            int arcSegments = Math.Max(6, segments / 2);
            var local = new List<Vector2>();

            for (int i = 0; i <= arcSegments; i++)
            {
                float t = i / (float)arcSegments;
                float angle = -MathF.PI * 0.5f + t * MathF.PI;
                local.Add(new Vector2(straightHalf + MathF.Cos(angle) * radius, MathF.Sin(angle) * radius));
            }

            for (int i = 0; i <= arcSegments; i++)
            {
                float t = i / (float)arcSegments;
                float angle = MathF.PI * 0.5f + t * MathF.PI;
                local.Add(new Vector2(-straightHalf + MathF.Cos(angle) * radius, MathF.Sin(angle) * radius));
            }

            float rotation = angleDeg * MathF.PI / 180f;
            float cos = MathF.Cos(rotation);
            float sin = MathF.Sin(rotation);

            var world = new List<Vector2>(local.Count);
            foreach (Vector2 p in local)
            {
                float x = p.X * cos - p.Y * sin;
                float y = p.X * sin + p.Y * cos;
                world.Add(new Vector2(cx + x, cy + y));
            }

            if (SignedArea(world) > 0)
            {
                world.Reverse();
            }

            return world;
        }

        private static void ResolveSlotHalfExtents(float diameter, float slotLength, float slotWidth, out float slotHalfLength, out float slotHalfWidth)
        {
            float baseDiameter = Math.Max(Epsilon, diameter);

            float minor = slotWidth > Epsilon ? slotWidth : baseDiameter;
            minor = Math.Max(baseDiameter, minor);

            float major = slotLength > Epsilon ? slotLength : minor;
            major = Math.Max(major, minor);

            slotHalfWidth = minor * 0.5f;
            slotHalfLength = (major - minor) * 0.5f;
        }

        private static List<Vector2> NormalizeRing(List<Vector2> ring)
        {
            var output = ring
                .Where(p => !float.IsNaN(p.X) && !float.IsNaN(p.Y) && !float.IsInfinity(p.X) && !float.IsInfinity(p.Y))
                .ToList();

            if (output.Count > 1 && Vector2.DistanceSquared(output[0], output[^1]) < 1e-8f)
            {
                output.RemoveAt(output.Count - 1);
            }

            for (int i = output.Count - 1; i > 0; i--)
            {
                if (Vector2.DistanceSquared(output[i], output[i - 1]) < 1e-8f)
                {
                    output.RemoveAt(i);
                }
            }

            return output;
        }

        private static double SignedArea(List<Vector2> ring)
        {
            if (ring.Count < 3)
            {
                return 0;
            }

            double sum = 0;
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i];
                Vector2 b = ring[(i + 1) % ring.Count];
                sum += (double)a.X * b.Y - (double)b.X * a.Y;
            }

            return sum * 0.5;
        }

        private static int AddVertex(Mesh mesh, Vector3 vertex)
        {
            mesh.Vertices.Add(vertex);
            return mesh.Vertices.Count - 1;
        }

        private static void AddTriangle(Mesh mesh, int a, int b, int c)
        {
            mesh.Indices.Add(a);
            mesh.Indices.Add(b);
            mesh.Indices.Add(c);
            mesh.Triangles.Add(a);
            mesh.Triangles.Add(b);
            mesh.Triangles.Add(c);
        }

        private static double Cross(Vector2 a, Vector2 b)
        {
            return (double)a.X * b.Y - (double)a.Y * b.X;
        }

        private static double ResolvePlateThickness(Headerizer header)
        {
            if (header.NbWebThickness > 0)
            {
                return header.NbWebThickness;
            }

            if (header.NbFlangeThickness > 0)
            {
                return header.NbFlangeThickness;
            }

            if (header.NbFlangeWidth > 0)
            {
                return header.NbFlangeWidth;
            }

            return 1.0;
        }
    }
}
