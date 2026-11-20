using System.Globalization;
using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;
using DSTVER.Core.Semantics;

namespace DSTVER.Tests;

public sealed class SemanticParserTests
{
    [Fact]
    public void ParseSnapshot_BindsExactSnapshotAndStableShaProjection()
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(false, "BO", "v 10 20 12 0", "EN");

        DstvParseResult result = DstvPartParser.Parse(
            snapshot,
            new DstvParserOptions { Mode = ParserMode.Strict });
        int expectedHash = unchecked((int)uint.Parse(
            snapshot.Sha256[..8],
            NumberStyles.HexNumber,
            CultureInfo.InvariantCulture));

        Assert.Same(snapshot, result.Part.SourceSnapshot);
        Assert.Same(snapshot, result.SourceDocument.Snapshot);
        Assert.Equal(snapshot.CanonicalPath, result.Part.FilePath);
        Assert.Equal(expectedHash, result.Part.ContentHash);
        Assert.Equal(snapshot.Sha256, result.SemanticPart.SourceSha256);
        Assert.Equal(SemanticCompleteness.Incomplete, result.Part.SemanticCompleteness);
        Assert.Empty(result.SemanticPart.FaceFrames);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-FACE-FRAME-NOT-YET-IMPLEMENTED" && diagnostic.IsBlocking);
        ThroughHoleFeature hole = Assert.IsType<ThroughHoleFeature>(Assert.Single(result.SemanticPart.HoleFeatures));
        Assert.Equal(12.0, hole.DiameterMm);
        Assert.IsType<CylindricalHoleStage>(Assert.Single(hole.Stages));
    }

    [Fact]
    public void ParsePath_IsCompatibilityWrapperOverOneExactSnapshot()
    {
        SourceSnapshot supplied = SyntheticDstvSource.Create(false, "BO", "v 10 20 12 0", "EN");
        string path = Path.Combine(Path.GetTempPath(), $"dstver-semantic-{Guid.NewGuid():N}.nc1");
        File.WriteAllBytes(path, supplied.Bytes.ToArray());

        try
        {
            DstvPartModel part = DstvPartParser.Parse(path);

            Assert.NotNull(part.SourceSnapshot);
            Assert.Equal(supplied.Sha256, part.SourceSnapshot.Sha256);
            Assert.Equal(Path.GetFullPath(path), part.SourceSnapshot.CanonicalPath);
            Assert.Equal(part.SourceSnapshot.CanonicalPath, part.FilePath);
            Assert.Single(part.Holes);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SeparatedFabricationCode_IsStrictBlockingOrNamedCompatibleDialect()
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(
            false,
            "BO",
            "v 10 20 12 0 l 30 12 45",
            "EN");

        DstvParseResult strict = DstvPartParser.Parse(
            snapshot,
            new DstvParserOptions { Mode = ParserMode.Strict });
        DstvParseResult compatible = DstvPartParser.Parse(
            snapshot,
            new DstvParserOptions { Mode = ParserMode.CompatibleKnownDialects });

        Assert.Contains(strict.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-DIALECT-SEPARATED-FABRICATION-CODE" && diagnostic.IsBlocking);
        DstvDialectAttribution attribution = Assert.Single(compatible.DialectAttributions);
        Assert.Equal(DstvDialectNames.SeparatedFabricationCode, attribution.Name);
        Assert.False(attribution.IsCertified);
        Assert.Contains(compatible.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-DIALECT-SEPARATED-FABRICATION-CODE" && !diagnostic.IsBlocking);
        Assert.IsType<SlotHoleFeature>(Assert.Single(compatible.SemanticPart.HoleFeatures));
        Assert.Equal(SemanticCompleteness.Incomplete, compatible.SemanticPart.Completeness);
    }

    [Theory]
    [InlineData("v NaN 20 12 0")]
    [InlineData("v 10 20 Infinity 0")]
    [InlineData("v 10 20 -12 0")]
    [InlineData("q 10 20 12 0")]
    public void MalformedBoData_IsInvalidAndSourceLinked(string row)
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(false, "BO", row, "EN");

        DstvParseResult result = DstvPartParser.Parse(snapshot);

        Assert.Equal(SemanticCompleteness.Invalid, result.SemanticPart.Completeness);
        Diagnostic diagnostic = Assert.Single(
            result.SemanticPart.Diagnostics,
            item => item.Code is "DSTV-BO-MALFORMED" or
                "DSTV-BO-MALFORMED-NUMERIC" or
                "DSTV-BO-NONPOSITIVE-DIAMETER");
        Assert.True(diagnostic.IsBlocking);
        Assert.NotNull(diagnostic.SourceSpan);
        Assert.Equal(row, diagnostic.RawValue);
        Assert.Empty(result.SemanticPart.HoleFeatures);
    }

    [Fact]
    public void NumericGrammar_IsInvariantAcrossCurrentCultures()
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(false, "BO", "v 10.5 20.25 12.75 0", "EN");
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            DstvParseResult german = DstvPartParser.Parse(snapshot);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            DstvParseResult english = DstvPartParser.Parse(snapshot);

            ThroughHoleFeature germanHole = Assert.IsType<ThroughHoleFeature>(Assert.Single(german.SemanticPart.HoleFeatures));
            ThroughHoleFeature englishHole = Assert.IsType<ThroughHoleFeature>(Assert.Single(english.SemanticPart.HoleFeatures));
            Assert.Equal(germanHole.Center, englishHole.Center);
            Assert.Equal(germanHole.DiameterMm, englishHole.DiameterMm);
            Assert.Equal(10.5, german.Part.Holes[0].X);
            Assert.Equal(10.5, english.Part.Holes[0].X);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void DecimalComma_IsAcceptedOnlyAsNamedBestEffortPreview()
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(false, "BO", "v 10,5 20 12 0", "EN");

        DstvParseResult compatible = DstvPartParser.Parse(
            snapshot,
            new DstvParserOptions { Mode = ParserMode.CompatibleKnownDialects });
        DstvParseResult preview = DstvPartParser.Parse(
            snapshot,
            new DstvParserOptions { Mode = ParserMode.PreviewBestEffort });

        Assert.Empty(compatible.SemanticPart.HoleFeatures);
        Assert.Equal(SemanticCompleteness.Invalid, compatible.SemanticPart.Completeness);
        ThroughHoleFeature previewHole = Assert.IsType<ThroughHoleFeature>(Assert.Single(preview.SemanticPart.HoleFeatures));
        Assert.Equal(10.5, previewHole.Center.U);
        Assert.Equal(DstvDialectNames.DecimalCommaPreview, Assert.Single(preview.DialectAttributions).Name);
        Assert.Equal(SemanticCompleteness.Incomplete, preview.SemanticPart.Completeness);
    }

    [Fact]
    public void MalformedHeaderNumericAndMissingEndMarker_AreInvalidNotSilentZeroes()
    {
        SourceSnapshot valid = SyntheticDstvSource.Create(false, "BO", "v 10 20 12 0");
        string malformedText = valid.Text.Replace(
            "\r\n1000.0\r\n",
            "\r\nnot-a-length\r\n",
            StringComparison.Ordinal);
        SourceSnapshot malformed = SourceSnapshot.FromBytes(
            "malformed-header.nc1",
            Encoding.UTF8.GetBytes(malformedText));

        DstvParseResult result = DstvPartParser.Parse(malformed);

        Assert.Equal(SemanticCompleteness.Invalid, result.SemanticPart.Completeness);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-HEADER-MALFORMED-NUMERIC" && diagnostic.IsBlocking);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-END-MARKER-MISSING" && diagnostic.IsBlocking);
    }

    [Fact]
    public void MissingEndMarkerAlone_IsIncompleteAndStillBlocksCertification()
    {
        SourceSnapshot valid = SyntheticDstvSource.Create(false, "EN");
        string withoutEnd = valid.Text[..valid.Text.LastIndexOf("EN", StringComparison.Ordinal)];
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "missing-end.nc1",
            Encoding.UTF8.GetBytes(withoutEnd));

        DstvParseResult result = DstvPartParser.Parse(snapshot);

        Assert.Equal(SemanticCompleteness.Incomplete, result.SemanticPart.Completeness);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-END-MARKER-MISSING" && diagnostic.IsBlocking);
    }

    [Fact]
    public void CompoundBoRows_CreateExplicitCountersinkAndOrderedStages()
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(
            false,
            "BO",
            "v 100 50 30 5s 0 0 90",
            "v 100 50 20 0",
            "EN");

        DstvParseResult result = DstvPartParser.Parse(snapshot);

        CountersinkHoleFeature feature = Assert.IsType<CountersinkHoleFeature>(
            Assert.Single(result.SemanticPart.HoleFeatures));
        Assert.Equal(30.0, feature.EntryDiameterMm);
        Assert.Equal(20.0, feature.CoreDiameterMm);
        Assert.Equal(5.0, feature.ShoulderDepthMm);
        Assert.Equal(90.0, feature.IncludedAngleDegrees);
        Assert.Collection(
            feature.Stages,
            stage => Assert.IsType<ConicalHoleStage>(stage),
            stage => Assert.IsType<CylindricalHoleStage>(stage));
        Assert.DoesNotContain(result.SemanticPart.Diagnostics, diagnostic =>
            diagnostic.Code.Contains("AMBIGUOUS", StringComparison.Ordinal));
    }

    [Fact]
    public void CompoundBoRows_WithoutAngleCreateExplicitCounterbore()
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(
            false,
            "BO",
            "v 100 50 30 5s",
            "v 100 50 20 0",
            "EN");

        DstvParseResult result = DstvPartParser.Parse(snapshot);

        CounterboreHoleFeature feature = Assert.IsType<CounterboreHoleFeature>(
            Assert.Single(result.SemanticPart.HoleFeatures));
        Assert.Equal(2, feature.Stages.Length);
        Assert.All(feature.Stages, stage => Assert.IsType<CylindricalHoleStage>(stage));
    }

    [Theory]
    [InlineData("v 100.10 50 20 0", "DSTV-BO-AMBIGUOUS-NEARLY-COAXIAL")]
    [InlineData("v 100 50 30 0", "DSTV-BO-AMBIGUOUS-DUPLICATE")]
    public void AmbiguousBoSequences_AreNotGroupedAndBlock(
        string secondRow,
        string expectedCode)
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(
            false,
            "BO",
            "v 100 50 30 5s",
            secondRow,
            "EN");

        DstvParseResult result = DstvPartParser.Parse(snapshot);

        Assert.Empty(result.SemanticPart.HoleFeatures);
        Assert.Contains(result.SemanticPart.Diagnostics, diagnostic =>
            diagnostic.Code == expectedCode && diagnostic.IsBlocking);
        Assert.Equal(SemanticCompleteness.Incomplete, result.SemanticPart.Completeness);
    }

    [Fact]
    public void UnresolvedContourQualifierPreparationAndNotchArePreservedAndBlocking()
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(
            false,
            "AK",
            "v 0u 0 0 45 5 -30 2",
            "t 12.5 4.0",
            "100 0 0",
            "0 100 0",
            "EN");

        DstvParseResult result = DstvPartParser.Parse(snapshot);
        DstvSourceRow preparedRow = Assert.Single(
            result.SourceDocument.Rows,
            row => row.RawText.Contains("0u", StringComparison.Ordinal));

        Assert.Equal("u", preparedRow.Lexemes[1].CoordinateQualifier);
        Assert.Equal(DstvNumericSign.Negative, preparedRow.Lexemes[6].Sign);
        ContourSourceFeature contour = Assert.Single(result.SemanticPart.Contours, item =>
            item.SourceRow.LineNumber == preparedRow.LineNumber);
        Assert.Equal(ContourEdgeIntent.LineToNext, contour.EdgeIntent);
        Assert.Equal(45.0, contour.PrimaryPreparation!.SignedPhiDegrees);
        Assert.Equal(5.0, contour.PrimaryPreparation.DepthMm);
        Assert.Equal(-30.0, contour.SecondaryPreparation!.SignedPhiDegrees);
        Assert.Equal("-30", contour.SecondaryPreparation.RawPhi);
        Assert.Equal("t", Assert.Single(result.SemanticPart.NotchInformation).Marker);
        Assert.Contains(result.SemanticPart.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-CONTOUR-QUALIFIER-NOT-YET-IMPLEMENTED");
        Assert.Contains(result.SemanticPart.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-CONTOUR-PREPARATION-NOT-YET-IMPLEMENTED");
        Assert.Contains(result.SemanticPart.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-RELIEF-BOUNDARY-REQUIRES-GEOMETRY");
        Assert.Equal(SemanticCompleteness.Incomplete, result.SemanticPart.Completeness);
    }

    [Fact]
    public void EveryManufacturingBlockDataRow_IsTypedOrExplicitlyUnresolved()
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(
            false,
            "BO",
            "v 10 20 12 0",
            "AK",
            "v 0 0 0",
            "100 0 0",
            "0 100 0",
            "IK",
            "v 20 20 5",
            "30 20 0",
            "20 30 0",
            "SC",
            "0 0 0 1 0 0",
            "SI",
            "v 10 20 0 8 MARK",
            "KO",
            "v 10 10 0",
            "20 10 0",
            "E1",
            "0 0 0",
            "1 0 0",
            "0 1 0",
            "S1",
            "10 20 0 8 PLANE",
            "ZZ",
            "producer-specific-row",
            "EN");

        DstvParseResult result = DstvPartParser.Parse(snapshot);
        int[] dataLines = result.SourceDocument.Rows
            .Where(row => row.Kind == DstvSourceRowKind.BlockData)
            .Select(row => row.LineNumber)
            .ToArray();
        var accountedLines = new HashSet<int>(
            result.SemanticPart.Contours.Select(contour => contour.SourceRow.LineNumber));
        accountedLines.UnionWith(result.SemanticPart.NotchInformation.Select(notch => notch.SourceRow.LineNumber));
        accountedLines.UnionWith(result.SemanticPart.UnresolvedOperations.Select(operation => operation.SourceRow.LineNumber));
        foreach (HoleFeature hole in result.SemanticPart.HoleFeatures)
        {
            accountedLines.UnionWith(hole.SourceSpans.Select(span => span.StartLine));
        }

        Assert.All(dataLines, line => Assert.Contains(line, accountedLines));
        Assert.Equal(dataLines.Length, result.Part.OperationAccounting.Length);
        Assert.Equal(
            dataLines.Length,
            result.Part.OperationAccounting.Select(record => record.SourceFeatureId).Distinct().Count());
        Assert.All(result.Part.OperationAccounting, record =>
        {
            Assert.Equal(OperationAccountingStatus.Blocked, record.Status);
            Assert.True(record.IsAccounted);
            Assert.True(record.BlocksCertification);
            Assert.Single(record.SourceSpans);
            Assert.Contains(record.SourceSpans[0].StartLine, dataLines);
            Assert.NotNull(record.Diagnostic);
            Assert.True(record.Diagnostic!.IsBlocking);
        });
        Assert.Equal(SemanticCompleteness.Incomplete, result.SemanticPart.Completeness);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "DSTV-SC-NOT-YET-IMPLEMENTED");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "DSTV-MARKING-NOT-YET-IMPLEMENTED");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "DSTV-CONTOUR-MARKING-NOT-YET-IMPLEMENTED");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "DSTV-REFERENCE-PLANE-NOT-YET-IMPLEMENTED");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "DSTV-PLANE-SCOPED-OPERATION-NOT-YET-IMPLEMENTED");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "DSTV-BLOCK-NOT-YET-IMPLEMENTED");
    }
}
