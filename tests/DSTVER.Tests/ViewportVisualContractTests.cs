using System.Numerics;
using DSTVER.Core.Rendering;

namespace DSTVER.Tests;

public sealed class ViewportVisualContractTests
{
    [Fact]
    public void Palettes_UseNormalizedDistinctSemanticColorsForBothThemes()
    {
        foreach (ViewportTheme theme in Enum.GetValues<ViewportTheme>())
        {
            ViewportVisualPalette palette = ViewportVisualContract.ForTheme(theme);
            Vector3[] colors =
            [
                palette.Background,
                palette.SurfaceBase,
                palette.OrientationX,
                palette.OrientationY,
                palette.OrientationZ,
                palette.SemanticContour,
                palette.HiddenContour,
                palette.GeometryMarking,
                palette.TextMarking
            ];

            Assert.All(colors, AssertNormalizedColor);
            AssertPairwiseSeparated(
                palette.SemanticContour,
                palette.GeometryMarking,
                palette.TextMarking);
        }

        Assert.NotEqual(
            ViewportVisualContract.ForTheme(ViewportTheme.Light).Background,
            ViewportVisualContract.ForTheme(ViewportTheme.Dark).Background);
    }

    [Theory]
    [InlineData(ViewportTheme.Light)]
    [InlineData(ViewportTheme.Dark)]
    public void InspectionShading_IsTranslationAndWindingInvariant(ViewportTheme theme)
    {
        ViewportVisualPalette palette = ViewportVisualContract.ForTheme(theme);
        Vector3 normal = Vector3.Normalize(new Vector3(0.31f, -0.72f, 0.62f));

        Vector3 atOrigin = ViewportVisualContract.EvaluateInspectionShading(
            Vector3.Zero,
            normal,
            palette);
        Vector3 translated = ViewportVisualContract.EvaluateInspectionShading(
            new Vector3(12500f, -840f, 19.5f),
            normal,
            palette);
        Vector3 reversedWinding = ViewportVisualContract.EvaluateInspectionShading(
            Vector3.Zero,
            -normal,
            palette);

        AssertVectorNear(atOrigin, translated);
        AssertVectorNear(atOrigin, reversedWinding);
        AssertNormalizedColor(atOrigin);
    }

    [Theory]
    [InlineData(ViewportTheme.Light)]
    [InlineData(ViewportTheme.Dark)]
    public void FaceOrientation_IsTranslationAndWindingInvariant(ViewportTheme theme)
    {
        ViewportVisualPalette palette = ViewportVisualContract.ForTheme(theme);
        Vector3 normal = Vector3.Normalize(new Vector3(-0.45f, 0.22f, 0.87f));

        Vector3 atOrigin = ViewportVisualContract.EvaluateFaceOrientationColor(
            Vector3.Zero,
            normal,
            palette);
        Vector3 translated = ViewportVisualContract.EvaluateFaceOrientationColor(
            new Vector3(-9000f, 725f, 3100f),
            normal,
            palette);
        Vector3 reversedWinding = ViewportVisualContract.EvaluateFaceOrientationColor(
            Vector3.Zero,
            -normal,
            palette);

        AssertVectorNear(atOrigin, translated);
        AssertVectorNear(atOrigin, reversedWinding);
    }

    [Fact]
    public void FaceOrientation_AxisNormalsMapExactlyToPaletteColors()
    {
        ViewportVisualPalette palette = ViewportVisualContract.ForTheme(ViewportTheme.Dark);

        AssertVectorNear(
            palette.OrientationX,
            ViewportVisualContract.EvaluateFaceOrientationColor(Vector3.Zero, Vector3.UnitX, palette));
        AssertVectorNear(
            palette.OrientationY,
            ViewportVisualContract.EvaluateFaceOrientationColor(Vector3.Zero, -Vector3.UnitY, palette));
        AssertVectorNear(
            palette.OrientationZ,
            ViewportVisualContract.EvaluateFaceOrientationColor(Vector3.Zero, Vector3.UnitZ, palette));
    }

    [Fact]
    public void FaceOrientation_DiagonalNormalUsesSquaredAxisWeights()
    {
        ViewportVisualPalette palette = ViewportVisualContract.ForTheme(ViewportTheme.Light);
        Vector3 diagonal = Vector3.Normalize(Vector3.One);
        Vector3 expected =
            (palette.OrientationX + palette.OrientationY + palette.OrientationZ) / 3f;

        Vector3 actual = ViewportVisualContract.EvaluateFaceOrientationColor(
            new Vector3(100f, 200f, 300f),
            diagonal,
            palette);

        AssertVectorNear(expected, actual);
    }

    [Fact]
    public void InspectionDirectionsAndStrengths_FormAStableBoundedContract()
    {
        Assert.InRange(ViewportVisualContract.InspectionKeyDirection.Length(), 0.99999f, 1.00001f);
        Assert.InRange(ViewportVisualContract.InspectionFillDirection.Length(), 0.99999f, 1.00001f);
        Assert.Equal(
            1f,
            ViewportVisualContract.InspectionAmbientStrength +
            ViewportVisualContract.InspectionKeyStrength +
            ViewportVisualContract.InspectionFillStrength,
            precision: 6);

        ViewportVisualPalette palette = ViewportVisualContract.ForTheme(ViewportTheme.Dark);
        foreach (Vector3 normal in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            AssertNormalizedColor(ViewportVisualContract.EvaluateInspectionShading(
                Vector3.Zero,
                normal,
                palette));
        }
    }

    [Fact]
    public void ReferenceFunctions_RejectUndefinedFragmentInputs()
    {
        ViewportVisualPalette palette = ViewportVisualContract.ForTheme(ViewportTheme.Light);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ViewportVisualContract.EvaluateInspectionShading(Vector3.Zero, Vector3.Zero, palette));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ViewportVisualContract.EvaluateFaceOrientationColor(
                new Vector3(float.NaN, 0f, 0f),
                Vector3.UnitZ,
                palette));
    }

    [Fact]
    public void Palette_RejectsOutOfRangeColorChannels()
    {
        Vector3 valid = new(0.5f);

        Assert.Throws<ArgumentOutOfRangeException>(() => new ViewportVisualPalette(
            background: new Vector3(1.01f, 0f, 0f),
            surfaceBase: valid,
            orientationX: valid,
            orientationY: valid,
            orientationZ: valid,
            semanticContour: valid,
            hiddenContour: valid,
            geometryMarking: valid,
            textMarking: valid));
    }

    private static void AssertPairwiseSeparated(params Vector3[] colors)
    {
        for (int first = 0; first < colors.Length; first++)
        {
            for (int second = first + 1; second < colors.Length; second++)
            {
                Assert.True(
                    Vector3.Distance(colors[first], colors[second]) >= 0.18f,
                    $"Semantic colors {first} and {second} are too similar.");
            }
        }
    }

    private static void AssertNormalizedColor(Vector3 color)
    {
        Assert.True(float.IsFinite(color.X));
        Assert.True(float.IsFinite(color.Y));
        Assert.True(float.IsFinite(color.Z));
        Assert.InRange(color.X, 0f, 1f);
        Assert.InRange(color.Y, 0f, 1f);
        Assert.InRange(color.Z, 0f, 1f);
    }

    private static void AssertVectorNear(Vector3 expected, Vector3 actual, float epsilon = 1e-6f)
    {
        Assert.InRange(MathF.Abs(expected.X - actual.X), 0f, epsilon);
        Assert.InRange(MathF.Abs(expected.Y - actual.Y), 0f, epsilon);
        Assert.InRange(MathF.Abs(expected.Z - actual.Z), 0f, epsilon);
    }
}
