using System.Collections.Immutable;
using System.Globalization;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry.Topology;
using DSTVER.Core.Parsing;
using DSTVER.Core.Semantics;

namespace DSTVER.Core.Geometry.Canonical;

/// <summary>
/// Managed canonical reference engine for the first certified B subset. It constructs indexed
/// double-precision topology directly from the source/semantic model and never converts legacy Mesh.
/// </summary>
public sealed class ManagedBCanonicalSolidEngine : ICanonicalSolidEngine
{
    public const string CurrentAlgorithmVersion = "managed-b-rectangular-prism-v2";
    public const string CurrentSemanticModelVersion = "dstv-semantic-v1";

    public string AlgorithmVersion => CurrentAlgorithmVersion;

    public CanonicalSolidBuildResult Build(
        DstvParseResult parseResult,
        CanonicalBuildOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(parseResult);
        options ??= new CanonicalBuildOptions();
        CanonicalBuildCacheKey cacheKey = CanonicalBuildCacheKey.Create(
            parseResult.SourceDocument.ContentHash,
            CurrentSemanticModelVersion,
            AlgorithmVersion,
            options);

        try
        {
            return BuildCore(parseResult, options, cacheKey);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Diagnostic diagnostic = CreateDiagnostic(
                "DSTV-CANONICAL-B-BUILD-FAILED",
                $"Canonical B construction failed: {exception.Message}",
                "No canonical topology was accepted; certified geometry/export are blocked.",
                "Inspect the diagnostic chain and correct the source or canonical engine defect.");
            return CreateNoTopologyResult(
                parseResult,
                cacheKey,
                GeometryFidelity.Failed,
                [diagnostic],
                parseResult.Part.OperationAccounting);
        }
    }

    private static CanonicalSolidBuildResult BuildCore(
        DstvParseResult parseResult,
        CanonicalBuildOptions options,
        CanonicalBuildCacheKey cacheKey)
    {
        if (!HasConsistentSourceIdentity(parseResult))
        {
            Diagnostic diagnostic = CreateDiagnostic(
                "DSTV-CANONICAL-SOURCE-STALE",
                "Parser, semantic model, and immutable source snapshot hashes do not match.",
                "Canonical geometry was not built because it could describe stale source bytes.",
                "Reload and parse one immutable SourceSnapshot before rebuilding.");
            return CreateNoTopologyResult(
                parseResult,
                cacheKey,
                GeometryFidelity.Failed,
                [diagnostic],
                parseResult.Part.OperationAccounting);
        }

        if (!string.Equals(parseResult.Part.Header.StCodeProfile, "B", StringComparison.OrdinalIgnoreCase))
        {
            Diagnostic diagnostic = CreateDiagnostic(
                "DSTV-CANONICAL-PROFILE-UNSUPPORTED",
                $"Managed B engine cannot build profile '{parseResult.Part.Header.StCodeProfile}'.",
                "No canonical topology was produced and export is blocked.",
                "Route the document to a certified engine for its profile code.",
                SourceSpan.AtLine(10),
                "HEADER-PROFILE",
                parseResult.Part.Header.StCodeProfile);
            return CreateNoTopologyResult(
                parseResult,
                cacheKey,
                GeometryFidelity.Unsupported,
                [diagnostic],
                parseResult.Part.OperationAccounting);
        }

        var header = parseResult.Part.Header;
        if (header.NbWebStartCut != 0 || header.NbWebEndCut != 0 || header.NbFlangeStartCut != 0 || header.NbFlangeEndCut != 0)
        {
            var diagnostic = CreateDiagnostic("DSTV-CANONICAL-SKEW-USES-PREVIEW",
                "The source specifies an angled end.", "The rectangular plate engine cannot certify this geometry.",
                "Use the cut visual model for display and faceted export.");
            return CreateNoTopologyResult(parseResult, cacheKey, GeometryFidelity.Unsupported, [diagnostic], parseResult.Part.OperationAccounting);
        }

        if (!TryReadPlateDimensions(parseResult.SourceDocument, out PlateDefinition nominalPlate, out Diagnostic? dimensionDiagnostic))
        {
            return CreateNoTopologyResult(
                parseResult,
                cacheKey,
                GeometryFidelity.Failed,
                [dimensionDiagnostic!],
                parseResult.Part.OperationAccounting);
        }

        DstvSourceRow[] operationRows = parseResult.SourceDocument.Rows
            .Where(row => row.Kind == DstvSourceRowKind.BlockData)
            .OrderBy(row => row.LineNumber)
            .ToArray();
        var engineDiagnostics = new List<Diagnostic>();
        PlateDefinition plate = nominalPlate;
        IReadOnlyDictionary<int, ContourSourceFeature>? contourOwnership = null;
        ContourSourceFeature? explicitClosure = null;
        bool operationsSupported = operationRows.Length == 0;

        if (operationRows.Length > 0 && operationRows.All(row => row.BlockCode == "AK"))
        {
            operationsSupported = TryResolveAxisAlignedAk(
                parseResult,
                nominalPlate,
                options.Tolerances,
                out plate,
                out contourOwnership,
                out explicitClosure,
                out Diagnostic? akDiagnostic);
            if (!operationsSupported)
            {
                engineDiagnostics.Add(akDiagnostic!);
            }
        }
        else if (operationRows.Length > 0)
        {
            foreach (DstvSourceRow row in operationRows)
            {
                engineDiagnostics.Add(CreateDiagnostic(
                    "DSTV-CANONICAL-B-OPERATION-UNSUPPORTED",
                    $"Block '{row.BlockCode}' is outside the managed B reference subset.",
                    "Nominal stock may be available for inspection, but exact/certified geometry and export are blocked.",
                    "Implement and validate this operation family in the canonical engine.",
                    row.Span,
                    $"{row.BlockCode ?? "UNKNOWN"}-L{row.LineNumber}",
                    row.RawText));
            }
        }

        RectangularBTopologyBuild topologyBuild = RectangularBTopologyBuilder.Build(
            plate,
            operationsSupported ? contourOwnership : null,
            operationsSupported ? explicitClosure : null);
        TopologyValidationReport validation = TopologyValidator.Validate(topologyBuild.Topology, options.Tolerances);
        engineDiagnostics.AddRange(ToDiagnostics(validation));

        HashSet<int> appliedLines = operationsSupported
            ? operationRows.Select(row => row.LineNumber).ToHashSet()
            : [];
        ImmutableArray<Diagnostic> diagnostics = ReconcileDiagnostics(
            parseResult,
            engineDiagnostics,
            appliedLines);
        ImmutableArray<OperationAccountingRecord> accounting = ReconcileAccounting(
            parseResult,
            topologyBuild.GeometryResultIdsByFeature,
            diagnostics);
        SemanticCompleteness semanticCompleteness = ResolveSemanticCompleteness(
            parseResult,
            diagnostics,
            accounting);
        bool allOperationsApplied = accounting.All(record => record.Status == OperationAccountingStatus.Applied);
        bool hasBlockingDiagnostics = diagnostics.Any(diagnostic => diagnostic.IsBlocking);
        bool exact = validation.IsValid &&
                     operationsSupported &&
                     allOperationsApplied &&
                     !hasBlockingDiagnostics &&
                     semanticCompleteness is (
                         SemanticCompleteness.Complete or SemanticCompleteness.CompleteWithDialectWarnings);

        GeometryFidelity fidelity = exact
            ? GeometryFidelity.ExactValidated
            : !validation.IsValid || semanticCompleteness == SemanticCompleteness.Invalid
                ? GeometryFidelity.Failed
                : GeometryFidelity.Unsupported;
        ExportEligibility eligibility = exact
            ? ExportEligibility.Eligible()
            : CreateBlockedEligibility(diagnostics, fidelity);
        var lifecycle = new PartLifecycleStatus(
            parseResult.SourceDocument.ContentHash,
            semanticCompleteness,
            fidelity,
            eligibility);
        ImmutableArray<FaceFrame> faceFrames = BPlateFaceFrames.Create(plate);
        string geometryHash = CanonicalGeometryHasher.Compute(
            topologyBuild.Topology,
            topologyBuild.SemanticEdges);
        var identity = new CanonicalGeometryIdentity(cacheKey, geometryHash);

        return new CanonicalSolidBuildResult(
            identity,
            topologyBuild.Topology,
            validation,
            faceFrames,
            topologyBuild.SemanticEdges,
            accounting,
            diagnostics,
            lifecycle);
    }

    private static bool TryResolveAxisAlignedAk(
        DstvParseResult parseResult,
        PlateDefinition nominalPlate,
        GeometryToleranceContext tolerances,
        out PlateDefinition plate,
        out IReadOnlyDictionary<int, ContourSourceFeature>? ownership,
        out ContourSourceFeature? explicitClosure,
        out Diagnostic? diagnostic)
    {
        plate = nominalPlate;
        ownership = null;
        explicitClosure = null;
        diagnostic = null;
        DstvSourceRow[] akHeaders = parseResult.SourceDocument.Rows
            .Where(row => row.Kind == DstvSourceRowKind.BlockHeader && row.BlockCode == "AK")
            .ToArray();
        ContourSourceFeature[] sourceContours = parseResult.SemanticPart.Contours
            .Where(contour => contour.BlockCode == "AK")
            .OrderBy(contour => contour.SourceRow.LineNumber)
            .ToArray();
        int akDataCount = parseResult.SourceDocument.Rows.Count(
            row => row.Kind == DstvSourceRowKind.BlockData && row.BlockCode == "AK");

        if (akHeaders.Length != 1 ||
            sourceContours.Length != akDataCount ||
            parseResult.SemanticPart.NotchInformation.Length > 0 ||
            sourceContours.Length is < 4 or > 5)
        {
            diagnostic = CreateAkDiagnostic(
                sourceContours,
                "A certified AK rectangle requires one block with four vertices and an optional repeated closing vertex.");
            return false;
        }

        double tolerance = tolerances.DimensionalToleranceMillimetres;
        if (sourceContours.Any(contour =>
                contour.Face != DstvFace.Front ||
                contour.EdgeIntent != ContourEdgeIntent.LineToNext ||
                Math.Abs(contour.SignedRadiusMm) > tolerance ||
                HasNonZeroPreparation(contour, tolerance) ||
                HasCoordinateSuffix(contour.SourceRow)))
        {
            diagnostic = CreateAkDiagnostic(
                sourceContours,
                "Only preparation-free, qualifier-free, front-face, line-only AK rectangles are supported.");
            return false;
        }

        var contours = sourceContours.ToList();
        if (AreClose(contours[0].Point, contours[^1].Point, tolerance))
        {
            explicitClosure = contours[^1];
            contours.RemoveAt(contours.Count - 1);
        }

        if (contours.Count != 4)
        {
            diagnostic = CreateAkDiagnostic(sourceContours, "AK does not contain exactly four unique rectangle corners.");
            return false;
        }

        double minX = contours.Min(contour => contour.Point.U);
        double maxX = contours.Max(contour => contour.Point.U);
        double minY = contours.Min(contour => contour.Point.V);
        double maxY = contours.Max(contour => contour.Point.V);
        if (maxX - minX <= tolerance ||
            maxY - minY <= tolerance ||
            minX < -tolerance ||
            minY < -tolerance ||
            maxX > nominalPlate.NominalLengthMm + tolerance ||
            maxY > nominalPlate.NominalHeightMm + tolerance)
        {
            diagnostic = CreateAkDiagnostic(
                sourceContours,
                "AK rectangle is degenerate or lies outside the nominal B plate domain.");
            return false;
        }

        var sideOwners = new Dictionary<int, ContourSourceFeature>();
        for (int index = 0; index < contours.Count; index++)
        {
            ContourSourceFeature current = contours[index];
            ContourSourceFeature next = contours[(index + 1) % contours.Count];
            if (!TryGetRectangleSide(current.Point, next.Point, minX, maxX, minY, maxY, tolerance, out int side) ||
                !sideOwners.TryAdd(side, current))
            {
                diagnostic = CreateAkDiagnostic(
                    sourceContours,
                    "AK vertices are not one ordered, non-self-intersecting axis-aligned rectangle.");
                return false;
            }
        }

        if (sideOwners.Count != 4)
        {
            diagnostic = CreateAkDiagnostic(sourceContours, "AK does not account for all four rectangle sides exactly once.");
            return false;
        }

        plate = nominalPlate with
        {
            SourceMinimumX = minX,
            SourceMaximumX = maxX,
            SourceMinimumY = minY,
            SourceMaximumY = maxY
        };
        ownership = sideOwners;
        return true;
    }

    private static bool TryReadPlateDimensions(
        DstvSourceDocument document,
        out PlateDefinition plate,
        out Diagnostic? diagnostic)
    {
        plate = default!;
        diagnostic = null;
        if (!TryReadHeaderDouble(document, 11, out double length) ||
            !TryReadHeaderDouble(document, 12, out double height) ||
            !TryReadHeaderDouble(document, 15, out double webThickness) ||
            !TryReadHeaderDouble(document, 14, out double flangeThickness) ||
            !TryReadHeaderDouble(document, 13, out double flangeWidth))
        {
            diagnostic = CreateDiagnostic(
                "DSTV-CANONICAL-B-DIMENSION-INVALID",
                "Canonical B dimensions could not be read as finite invariant-culture doubles.",
                "No topology was produced and certified export is blocked.",
                "Correct header length, height, and thickness fields.",
                new SourceSpan(11, 1, 15, 1),
                "B-STOCK");
            return false;
        }

        double thickness = webThickness > 0
            ? webThickness
            : flangeThickness > 0
                ? flangeThickness
                : flangeWidth;
        if (length <= 0 || height <= 0 || thickness <= 0)
        {
            diagnostic = CreateDiagnostic(
                "DSTV-CANONICAL-B-DIMENSION-NONPOSITIVE",
                $"Canonical B requires positive length, height, and thickness; actual values are " +
                $"{length:R}, {height:R}, {thickness:R} mm.",
                "No topology was produced and certified export is blocked.",
                "Correct the B profile header dimensions.",
                new SourceSpan(11, 1, 15, 1),
                "B-STOCK");
            return false;
        }

        plate = new PlateDefinition(length, height, thickness, 0, length, 0, height);
        return true;
    }

    private static bool TryReadHeaderDouble(DstvSourceDocument document, int lineNumber, out double value)
    {
        value = 0;
        DstvSourceRow? row = document.Rows.Where(r => r.Kind == DstvSourceRowKind.Header).ElementAtOrDefault(lineNumber - 2);
        return row is not null &&
               double.TryParse(lineNumber == 11 ? row.RawText.Split(',')[0].Trim() : row.RawText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
               double.IsFinite(value);
    }

    private static ImmutableArray<OperationAccountingRecord> ReconcileAccounting(
        DstvParseResult parseResult,
        IReadOnlyDictionary<string, ImmutableArray<string>> geometryResults,
        ImmutableArray<Diagnostic> diagnostics)
    {
        var records = ImmutableArray.CreateBuilder<OperationAccountingRecord>();
        foreach (DstvSourceRow row in parseResult.SourceDocument.Rows
                     .Where(row => row.Kind == DstvSourceRowKind.BlockData)
                     .OrderBy(row => row.LineNumber))
        {
            string semanticKind = row.BlockCode ?? "UNKNOWN";
            string featureId = $"{semanticKind}-L{row.LineNumber}";
            if (geometryResults.TryGetValue(featureId, out ImmutableArray<string> resultIds) && !resultIds.IsEmpty)
            {
                records.Add(OperationAccountingRecord.Applied(
                    featureId,
                    [row.Span],
                    semanticKind,
                    resultIds));
                continue;
            }

            Diagnostic diagnostic = diagnostics.FirstOrDefault(candidate =>
                candidate.IsBlocking &&
                candidate.SourceSpan is not null &&
                candidate.SourceSpan.StartLine <= row.LineNumber &&
                candidate.SourceSpan.EndLine >= row.LineNumber) ?? CreateDiagnostic(
                    "DSTV-CANONICAL-B-OPERATION-UNSUPPORTED",
                    $"Operation {featureId} has no canonical B implementation.",
                    "The operation was not applied and certified export is blocked.",
                    "Implement and validate the operation in the canonical B engine.",
                    row.Span,
                    featureId,
                    row.RawText);
            records.Add(OperationAccountingRecord.Blocked(
                featureId,
                [row.Span],
                semanticKind,
                diagnostic));
        }

        return records.ToImmutable();
    }

    private static ImmutableArray<Diagnostic> ReconcileDiagnostics(
        DstvParseResult parseResult,
        IEnumerable<Diagnostic> engineDiagnostics,
        IReadOnlySet<int> appliedLines)
    {
        IEnumerable<Diagnostic> unresolvedParserDiagnostics = parseResult.Diagnostics.Where(diagnostic =>
            !IsResolvedAkDiagnostic(diagnostic, appliedLines));
        var diagnostics = unresolvedParserDiagnostics
            .Concat(engineDiagnostics)
            .Distinct()
            .OrderBy(diagnostic => diagnostic.SourceSpan?.StartLine ?? int.MaxValue)
            .ThenBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)
            .ToImmutableArray();

        if (parseResult.DialectAttributions.Any(attribution => !attribution.IsCertified))
        {
            var builder = diagnostics.ToBuilder();
            foreach (DstvDialectAttribution dialect in parseResult.DialectAttributions.Where(attribution => !attribution.IsCertified))
            {
                builder.Add(CreateDiagnostic(
                    "DSTV-CANONICAL-DIALECT-UNCERTIFIED",
                    $"Dialect adapter '{dialect.Name}' is not certified for canonical geometry.",
                    "Canonical geometry/export remain blocked even when preview semantics are available.",
                    "Use strict canonical input or certify the named dialect adapter.",
                    dialect.SourceSpan,
                    rawValue: dialect.Interpretation));
            }

            diagnostics = builder
                .Distinct()
                .OrderBy(diagnostic => diagnostic.SourceSpan?.StartLine ?? int.MaxValue)
                .ThenBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)
                .ToImmutableArray();
        }

        return diagnostics;
    }

    private static bool IsResolvedAkDiagnostic(Diagnostic diagnostic, IReadOnlySet<int> appliedLines)
    {
        return diagnostic.Code == "DSTV-CONTOUR-TOPOLOGY-NOT-YET-IMPLEMENTED" &&
               diagnostic.SourceSpan is not null &&
               diagnostic.SourceSpan.StartLine == diagnostic.SourceSpan.EndLine &&
               appliedLines.Contains(diagnostic.SourceSpan.StartLine);
    }

    private static SemanticCompleteness ResolveSemanticCompleteness(
        DstvParseResult parseResult,
        ImmutableArray<Diagnostic> diagnostics,
        ImmutableArray<OperationAccountingRecord> accounting)
    {
        if (parseResult.SemanticPart.Completeness == SemanticCompleteness.Invalid)
        {
            return SemanticCompleteness.Invalid;
        }

        if (diagnostics.Any(diagnostic => diagnostic.IsBlocking) ||
            accounting.Any(record => record.Status != OperationAccountingStatus.Applied))
        {
            return SemanticCompleteness.Incomplete;
        }

        return diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning) ||
               parseResult.DialectAttributions.Length > 0
            ? SemanticCompleteness.CompleteWithDialectWarnings
            : SemanticCompleteness.Complete;
    }

    private static IEnumerable<Diagnostic> ToDiagnostics(TopologyValidationReport validation)
    {
        foreach (TopologyValidationIssue issue in validation.Issues)
        {
            yield return new Diagnostic(
                $"DSTV-CANONICAL-{issue.Code}",
                issue.Severity == TopologyValidationSeverity.Error
                    ? DiagnosticSeverity.BlockingError
                    : issue.Severity == TopologyValidationSeverity.Warning
                        ? DiagnosticSeverity.Warning
                        : DiagnosticSeverity.Information,
                DiagnosticStage.Validation,
                issue.Message,
                issue.Severity == TopologyValidationSeverity.Error
                    ? "Canonical topology validation failed and certified export is blocked."
                    : "Canonical topology validation produced a non-blocking finding.",
                "Correct the source operation or canonical topology construction.",
                issue.Provenance?.SourceLine is int line ? SourceSpan.AtLine(line) : null,
                issue.Provenance?.SourceFeatureId);
        }
    }

    private static CanonicalSolidBuildResult CreateNoTopologyResult(
        DstvParseResult parseResult,
        CanonicalBuildCacheKey cacheKey,
        GeometryFidelity fidelity,
        IEnumerable<Diagnostic> additionalDiagnostics,
        IEnumerable<OperationAccountingRecord> accounting)
    {
        ImmutableArray<Diagnostic> diagnostics = parseResult.Diagnostics
            .Concat(additionalDiagnostics)
            .Distinct()
            .ToImmutableArray();
        ExportEligibility eligibility = CreateBlockedEligibility(diagnostics, fidelity);
        SemanticCompleteness semantic = parseResult.SemanticPart.Completeness;
        var lifecycle = new PartLifecycleStatus(
            parseResult.SourceDocument.ContentHash,
            semantic,
            fidelity,
            eligibility);
        return new CanonicalSolidBuildResult(
            new CanonicalGeometryIdentity(cacheKey, null),
            null,
            null,
            [],
            [],
            accounting,
            diagnostics,
            lifecycle);
    }

    private static ExportEligibility CreateBlockedEligibility(
        IEnumerable<Diagnostic> diagnostics,
        GeometryFidelity fidelity)
    {
        ExportBlockReason[] reasons = diagnostics
            .Where(diagnostic => diagnostic.IsBlocking)
            .Select(diagnostic => new ExportBlockReason(
                diagnostic.Code,
                diagnostic.Message,
                diagnostic.FeatureId,
                diagnostic.SourceSpan))
            .Distinct()
            .ToArray();
        if (reasons.Length == 0)
        {
            reasons =
            [
                new ExportBlockReason(
                    "DSTV-CANONICAL-NOT-EXACT",
                    $"Canonical geometry fidelity is {fidelity}; exact validated geometry is required.")
            ];
        }

        return ExportEligibility.Blocked(reasons);
    }

    private static bool HasConsistentSourceIdentity(DstvParseResult parseResult)
    {
        string hash = parseResult.SourceDocument.ContentHash;
        return string.Equals(hash, parseResult.SemanticPart.SourceSha256, StringComparison.Ordinal) &&
               parseResult.Part.SourceSnapshot is not null &&
               string.Equals(hash, parseResult.Part.SourceSnapshot.Sha256, StringComparison.Ordinal);
    }

    private static bool HasNonZeroPreparation(ContourSourceFeature contour, double tolerance)
    {
        return IsNonZero(contour.PrimaryPreparation, tolerance) ||
               IsNonZero(contour.SecondaryPreparation, tolerance);
    }

    private static bool IsNonZero(EdgePreparationSource? preparation, double tolerance)
    {
        return preparation is not null &&
               (Math.Abs(preparation.SignedPhiDegrees) > tolerance || Math.Abs(preparation.DepthMm) > tolerance);
    }

    private static bool HasCoordinateSuffix(DstvSourceRow row)
    {
        int offset = row.Lexemes.Length > 0 && row.Lexemes[0].Kind == DstvLexemeKind.FaceCode ? 1 : 0;
        return row.Lexemes.Skip(offset).Take(3).Any(lexeme => lexeme.Suffix is not null);
    }

    private static bool AreClose(LocalPoint2 left, LocalPoint2 right, double tolerance)
    {
        return Math.Abs(left.U - right.U) <= tolerance && Math.Abs(left.V - right.V) <= tolerance;
    }

    private static bool TryGetRectangleSide(
        LocalPoint2 start,
        LocalPoint2 end,
        double minX,
        double maxX,
        double minY,
        double maxY,
        double tolerance,
        out int side)
    {
        side = -1;
        if (Near(start.V, minY, tolerance) && Near(end.V, minY, tolerance))
        {
            side = 0;
        }
        else if (Near(start.U, maxX, tolerance) && Near(end.U, maxX, tolerance))
        {
            side = 1;
        }
        else if (Near(start.V, maxY, tolerance) && Near(end.V, maxY, tolerance))
        {
            side = 2;
        }
        else if (Near(start.U, minX, tolerance) && Near(end.U, minX, tolerance))
        {
            side = 3;
        }

        if (side < 0 || AreClose(start, end, tolerance))
        {
            return false;
        }

        bool startIsCorner = (Near(start.U, minX, tolerance) || Near(start.U, maxX, tolerance)) &&
                             (Near(start.V, minY, tolerance) || Near(start.V, maxY, tolerance));
        bool endIsCorner = (Near(end.U, minX, tolerance) || Near(end.U, maxX, tolerance)) &&
                           (Near(end.V, minY, tolerance) || Near(end.V, maxY, tolerance));
        return startIsCorner && endIsCorner;
    }

    private static bool Near(double value, double expected, double tolerance) =>
        Math.Abs(value - expected) <= tolerance;

    private static Diagnostic CreateAkDiagnostic(
        IReadOnlyCollection<ContourSourceFeature> contours,
        string message)
    {
        int startLine = contours.Count > 0 ? contours.Min(contour => contour.SourceRow.LineNumber) : 1;
        int endLine = contours.Count > 0 ? contours.Max(contour => contour.SourceRow.LineNumber) : startLine;
        return CreateDiagnostic(
            "DSTV-CANONICAL-B-AK-UNSUPPORTED",
            message,
            "Nominal stock may be displayed, but AK was not applied and certified export is blocked.",
            "Use one qualifier-free, preparation-free, front-face axis-aligned rectangle or extend the certified engine.",
            new SourceSpan(startLine, 1, endLine, 1),
            "AK");
    }

    private static Diagnostic CreateDiagnostic(
        string code,
        string message,
        string consequence,
        string remediation,
        SourceSpan? span = null,
        string? featureId = null,
        string? rawValue = null)
    {
        return new Diagnostic(
            code,
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Geometry,
            message,
            consequence,
            remediation,
            span,
            featureId,
            rawValue);
    }
}
