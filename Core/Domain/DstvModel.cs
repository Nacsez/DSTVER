using System.Numerics;
using System.Collections.Immutable;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Core.Domain
{
    public enum DstvFace
    {
        Front,
        Top,
        Bottom,
        Behind,
        Unknown
    }

    public static class DstvFaceParser
    {
        public static bool TryParse(string? token, out DstvFace face)
        {
            switch (token?.Trim().ToLowerInvariant())
            {
                case "v":
                    face = DstvFace.Front;
                    return true;
                case "o":
                    face = DstvFace.Top;
                    return true;
                case "u":
                    face = DstvFace.Bottom;
                    return true;
                case "h":
                    face = DstvFace.Behind;
                    return true;
                default:
                    face = DstvFace.Unknown;
                    return false;
            }
        }
    }

    public sealed class DstvParseWarning
    {
        public int LineNumber { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Message { get; init; } = string.Empty;

        public override string ToString()
        {
            string line = LineNumber > 0 ? $"L{LineNumber}: " : string.Empty;
            string code = string.IsNullOrWhiteSpace(Code) ? string.Empty : $"[{Code}] ";
            return $"{line}{code}{Message}";
        }

        /// <summary>
        /// Converts a legacy parser/build warning into the structured diagnostic contract.
        /// Callers can supply a more specific consequence and remediation when known.
        /// </summary>
        public Diagnostic ToDiagnostic(
            DiagnosticStage stage = DiagnosticStage.Parsing,
            string consequence = "The source interpretation may be incomplete.",
            string remediation = "Review the source row and the associated parser warning.")
        {
            return new Diagnostic(
                string.IsNullOrWhiteSpace(Code) ? "DSTV-LEGACY-WARNING" : Code,
                DiagnosticSeverity.Warning,
                stage,
                string.IsNullOrWhiteSpace(Message) ? "Legacy DSTV warning." : Message,
                consequence,
                remediation,
                LineNumber > 0 ? SourceSpan.AtLine(LineNumber) : null);
        }
    }

    public sealed class DstvContourPoint
    {
        public DstvFace Face { get; init; } = DstvFace.Front;
        public double X { get; init; }
        public double Y { get; init; }
        public double Radius { get; init; }
        // In DSTV's standard views (p. 8), X/Q is left-handed on o and h.
        // The sign in the file is the rotation seen by the outside observer.
        internal double RadiusInCoordinatePlane => Face is DstvFace.Top or DstvFace.Behind ? -Radius : Radius;

        public double Bevel { get; init; }
        public double BevelPrimaryAngleDeg { get; init; }
        public double BevelPrimaryDepth { get; init; }
        public double BevelSecondaryAngleDeg { get; init; }
        public double BevelSecondaryDepth { get; init; }
        public int LineNumber { get; init; }
        public List<double> ExtraValues { get; init; } = new();
    }

    public sealed class DstvContourBlock
    {
        public string Code { get; init; } = string.Empty;
        public int StartLine { get; init; }
        public DstvReferencePlaneDefinition? ReferencePlane { get; init; }
        public Dictionary<int, int> ReliefBoundaryLines { get; init; } = new();
        public List<DstvContourPoint> Points { get; init; } = new();
    }

    public sealed class DstvReferencePlaneDefinition
    {
        public int PlaneNumber { get; init; }
        public int StartLine { get; init; }
        public Vector3 Origin { get; init; }
        public Vector3 XAxisPoint { get; init; }
        public Vector3 YAxisPoint { get; init; }
    }

    public sealed class DstvHoleOperation
    {
        public int LineNumber { get; init; }
        public DstvFace Face { get; init; } = DstvFace.Front;
        public double X { get; init; }
        public double Y { get; init; }
        public double Diameter { get; init; }
        public double Depth { get; init; }
        public double? SlotLength { get; init; }
        public double? SlotWidth { get; init; }
        public double? Angle { get; init; }
        public bool IsCountersink { get; init; }
        public double? CountersinkAngleDeg { get; init; }
    }

    public sealed class DstvCutPlaneOperation
    {
        public int LineNumber { get; init; }
        public double PointX { get; init; }
        public double PointY { get; init; }
        public double PointZ { get; init; }
        public double NormalX { get; init; }
        public double NormalY { get; init; }
        public double NormalZ { get; init; }
    }

    public sealed class DstvMarkingOperation
    {
        public string Code { get; init; } = string.Empty;
        public int LineNumber { get; init; }
        public DstvFace Face { get; init; } = DstvFace.Front;
        public DstvReferencePlaneDefinition? ReferencePlane { get; init; }
        public double X { get; init; }
        public double Y { get; init; }
        public double AngleDeg { get; init; }
        public double LetterHeight { get; init; }
        public string Text { get; init; } = string.Empty;
    }

    public enum PolylineDisplayLayer
    {
        Unspecified,
        SemanticContour,
        GeometryMarking,
        TextMarking
    }

    public sealed class Polyline3
    {
        // Assigned during construction, before the completed display geometry is published.
        internal int SourceLine { get; set; }
        public List<Vector3> Points { get; init; } = new();
        public bool Closed { get; init; }
        public PolylineDisplayLayer DisplayLayer { get; init; } =
            PolylineDisplayLayer.Unspecified;
    }

    public sealed class DstvPartModel
    {
        public string FilePath { get; init; } = string.Empty;
        public int ContentHash { get; init; }
        public SourceSnapshot? SourceSnapshot { get; init; }
        public SemanticCompleteness SemanticCompleteness { get; init; } = SemanticCompleteness.Incomplete;
        public ImmutableArray<Diagnostic> Diagnostics { get; init; } = ImmutableArray<Diagnostic>.Empty;
        public ImmutableArray<OperationAccountingRecord> OperationAccounting { get; init; } =
            ImmutableArray<OperationAccountingRecord>.Empty;
        public PartLifecycleStatus? LifecycleStatus { get; init; }
        public Headerizer Header { get; init; } = new();
        public List<DstvContourBlock> PlaneContours { get; init; } = new();
        public List<(DstvReferencePlaneDefinition Plane, DstvHoleOperation Hole)> PlaneHoles { get; init; } = new();
        public List<DstvContourBlock> ProfileSections { get; init; } = new();
        public List<DstvContourBlock> OuterBorders { get; init; } = new();
        public List<DstvContourBlock> InnerBorders { get; init; } = new();
        public List<DstvHoleOperation> Holes { get; init; } = new();
        public List<DstvCutPlaneOperation> Cuts { get; init; } = new();
        public List<DstvMarkingOperation> Markings { get; init; } = new();
        public List<DstvContourBlock> ContourMarkings { get; init; } = new();
        public List<DstvReferencePlaneDefinition> ReferencePlanes { get; init; } = new();
        public List<DstvParseWarning> Warnings { get; init; } = new();
    }

    public enum LegacyPreviewOperationMode
    {
        /// <summary>
        /// Retains the historical sampled triangle-cut path for characterization tests and
        /// explicitly requested developer diagnostics only.
        /// </summary>
        ApproximateTriangleCuts,

        /// <summary>
        /// Builds responsive nominal stock and source-derived operation overlays without
        /// mutating the stock triangle mesh. Every unapplied operation remains blocking.
        /// </summary>
        SemanticOverlayOnly,

        /// <summary>
        /// Builds one coherent profile solid and applies supported BO/AK/IK operations with
        /// polygonal solid Boolean operations. Results remain beta/approximate until their
        /// semantic qualifiers and dimensions are certified, but an invalid or non-manifold
        /// Boolean result is rejected instead of entering rendering or export.
        /// </summary>
        ValidatedSolidPreview
    }

    public sealed class GeometryBuildOptions
    {
        public const int DefaultArcSegments = 24;
        public int ArcSegments { get; init; } = DefaultArcSegments;
        public LegacyPreviewOperationMode LegacyPreviewOperationMode { get; init; } =
            LegacyPreviewOperationMode.ApproximateTriangleCuts;
        public CancellationToken CancellationToken { get; init; }
    }

    public sealed class GeometryBuildResult
    {
        public Mesh SolidMesh { get; init; } = new();
        /// <summary>
        /// Stable pre-feature stock used by validation and dimensional regression checks.
        /// It is intentionally not required to contain every edge in <see cref="SolidMesh"/>.
        /// </summary>
        public Mesh? ProfileBoundarySourceMesh { get; init; }
        /// <summary>
        /// Topology-faithful source used to derive viewport feature edges. When present,
        /// this mesh contains only geometry that survived into the displayed solid.
        /// </summary>
        public Mesh? FeatureEdgeSourceMesh { get; init; }
        public GeometryFidelity Fidelity { get; init; } = GeometryFidelity.ApproximatePreview;
        public ImmutableArray<Diagnostic> Diagnostics { get; init; } = ImmutableArray<Diagnostic>.Empty;
        public ImmutableArray<OperationAccountingRecord> OperationAccounting { get; init; } =
            ImmutableArray<OperationAccountingRecord>.Empty;
        /// <summary>
        /// Source rows visibly represented by viewport-only markings. These rows are
        /// intentionally separate from <see cref="OperationAccounting"/> because
        /// marking overlays are not part of the exported solid mesh.
        /// </summary>
        public ImmutableHashSet<int> DisplayedOverlaySourceLines { get; init; } =
            ImmutableHashSet<int>.Empty;
        public List<Polyline3> ContourOverlays { get; init; } = new();
        public List<Polyline3> MarkingOverlays { get; init; } = new();
        public List<DstvParseWarning> BuildWarnings { get; init; } = new();
    }
}
