using System.Numerics;

namespace DSTVER.Core.Rendering;

/// <summary>
/// Theme variants supported by the OpenGL viewport. This Core contract intentionally
/// avoids a dependency on WinForms or <c>System.Drawing</c>.
/// </summary>
public enum ViewportTheme
{
    Light,
    Dark
}

/// <summary>
/// Rendering inputs expressed as normalized RGB values. The semantic,
/// geometry-marking, and text-marking colors are deliberately separate so the
/// viewport never has to infer an annotation's meaning from one shared line color.
/// </summary>
public readonly record struct ViewportVisualPalette
{
    public ViewportVisualPalette(
        Vector3 background,
        Vector3 surfaceBase,
        Vector3 orientationX,
        Vector3 orientationY,
        Vector3 orientationZ,
        Vector3 translucentSurface,
        Vector3 semanticContour,
        Vector3 hiddenContour,
        Vector3 geometryMarking,
        Vector3 textMarking)
    {
        Background = ValidateColor(background, nameof(background));
        SurfaceBase = ValidateColor(surfaceBase, nameof(surfaceBase));
        OrientationX = ValidateColor(orientationX, nameof(orientationX));
        OrientationY = ValidateColor(orientationY, nameof(orientationY));
        OrientationZ = ValidateColor(orientationZ, nameof(orientationZ));
        TranslucentSurface = ValidateColor(translucentSurface, nameof(translucentSurface));
        SemanticContour = ValidateColor(semanticContour, nameof(semanticContour));
        HiddenContour = ValidateColor(hiddenContour, nameof(hiddenContour));
        GeometryMarking = ValidateColor(geometryMarking, nameof(geometryMarking));
        TextMarking = ValidateColor(textMarking, nameof(textMarking));
    }

    public Vector3 Background { get; }

    public Vector3 SurfaceBase { get; }

    public Vector3 OrientationX { get; }

    public Vector3 OrientationY { get; }

    public Vector3 OrientationZ { get; }

    /// <summary>
    /// Base color for the translucent surface material. This remains independent
    /// from contour colors so a theme can maximize line contrast without changing
    /// the selected surface mode.
    /// </summary>
    public Vector3 TranslucentSurface { get; }

    public Vector3 SemanticContour { get; }

    public Vector3 HiddenContour { get; }

    public Vector3 GeometryMarking { get; }

    public Vector3 TextMarking { get; }

    private static Vector3 ValidateColor(Vector3 color, string parameterName)
    {
        if (!IsFinite(color) ||
            color.X < 0f || color.X > 1f ||
            color.Y < 0f || color.Y > 1f ||
            color.Z < 0f || color.Z > 1f)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                "Viewport colors must contain finite normalized RGB channels.");
        }

        return color;
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) &&
        float.IsFinite(value.Y) &&
        float.IsFinite(value.Z);
}

/// <summary>
/// Pure CPU references for the inexpensive manufacturing-viewport shader contract.
/// They isolate the shared normal-lighting tone and orientation base color; each GPU
/// mode then supplies its own material base, alpha, or metal highlight. The methods
/// accept a surface position to mirror a fragment shader's inputs, but these reference
/// results derive only from the surface normal. Moving an otherwise identical part
/// must therefore never change its appearance.
/// </summary>
public static class ViewportVisualContract
{
    public const float InspectionAmbientStrength = 0.34f;
    public const float InspectionKeyStrength = 0.52f;
    public const float InspectionFillStrength = 0.14f;
    public const float InspectionSurfaceToneFloor = 0.50f;

    private static readonly Vector3 InspectionKeyDirectionValue =
        Vector3.Normalize(new Vector3(0.35f, 0.82f, 0.45f));

    private static readonly Vector3 InspectionFillDirectionValue =
        Vector3.Normalize(new Vector3(-0.80f, 0.25f, 0.54f));

    private static readonly ViewportVisualPalette LightPalette = new(
        background: Rgb(217, 224, 232),
        surfaceBase: Rgb(99, 119, 137),
        orientationX: Rgb(69, 103, 127),
        orientationY: Rgb(115, 106, 87),
        orientationZ: Rgb(64, 111, 100),
        translucentSurface: Rgb(83, 111, 130),
        semanticContour: Rgb(192, 0, 120),
        hiddenContour: Rgb(63, 143, 109),
        geometryMarking: Rgb(152, 69, 0),
        textMarking: Rgb(111, 47, 141));

    private static readonly ViewportVisualPalette DarkPalette = new(
        background: Rgb(16, 18, 21),
        surfaceBase: Rgb(174, 184, 195),
        orientationX: Rgb(136, 168, 190),
        orientationY: Rgb(183, 170, 143),
        orientationZ: Rgb(131, 171, 158),
        translucentSurface: Rgb(114, 168, 199),
        semanticContour: Rgb(242, 209, 92),
        hiddenContour: Rgb(102, 149, 176),
        geometryMarking: Rgb(255, 157, 74),
        textMarking: Rgb(220, 145, 237));

    /// <summary>
    /// Normalized model-space direction for the primary, two-sided inspection light.
    /// </summary>
    public static Vector3 InspectionKeyDirection => InspectionKeyDirectionValue;

    /// <summary>
    /// Normalized model-space direction for the lower-strength fill light.
    /// </summary>
    public static Vector3 InspectionFillDirection => InspectionFillDirectionValue;

    public static ViewportVisualPalette ForTheme(ViewportTheme theme) =>
        theme switch
        {
            ViewportTheme.Light => LightPalette,
            ViewportTheme.Dark => DarkPalette,
            _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, "Unknown viewport theme.")
        };

    /// <summary>
    /// Evaluates a low-cost, two-sided diffuse shader suitable for inspection views.
    /// The absolute dot products make the result robust to inconsistent triangle
    /// winding while the fixed key and fill directions separate adjacent surfaces.
    /// </summary>
    public static Vector3 EvaluateInspectionShading(
        Vector3 surfacePosition,
        Vector3 surfaceNormal,
        ViewportVisualPalette palette)
    {
        ValidatePosition(surfacePosition);
        Vector3 normal = NormalizeSurfaceNormal(surfaceNormal);

        float key = MathF.Abs(Vector3.Dot(normal, InspectionKeyDirectionValue));
        float fill = MathF.Abs(Vector3.Dot(normal, InspectionFillDirectionValue));
        float intensity = Math.Clamp(
            InspectionAmbientStrength +
            (InspectionKeyStrength * key) +
            (InspectionFillStrength * fill),
            0f,
            1f);
        float surfaceTone = InspectionSurfaceToneFloor +
            ((1f - InspectionSurfaceToneFloor) * intensity);

        return ClampColor(palette.SurfaceBase * surfaceTone);
    }

    /// <summary>
    /// Maps the squared components of a normalized surface normal to three restrained
    /// axis colors. This follows face and curved-surface orientation without using
    /// radial position, texture sampling, branching, or expensive lighting.
    /// </summary>
    public static Vector3 EvaluateFaceOrientationColor(
        Vector3 surfacePosition,
        Vector3 surfaceNormal,
        ViewportVisualPalette palette)
    {
        ValidatePosition(surfacePosition);
        Vector3 normal = NormalizeSurfaceNormal(surfaceNormal);
        Vector3 weights = normal * normal;

        Vector3 color =
            (palette.OrientationX * weights.X) +
            (palette.OrientationY * weights.Y) +
            (palette.OrientationZ * weights.Z);
        return ClampColor(color);
    }

    private static Vector3 NormalizeSurfaceNormal(Vector3 normal)
    {
        if (!IsFinite(normal) || normal.LengthSquared() <= 1e-12f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(normal),
                "Surface normal must be finite and nonzero.");
        }

        return Vector3.Normalize(normal);
    }

    private static void ValidatePosition(Vector3 position)
    {
        if (!IsFinite(position))
        {
            throw new ArgumentOutOfRangeException(
                nameof(position),
                "Surface position must be finite.");
        }
    }

    private static Vector3 ClampColor(Vector3 color) =>
        Vector3.Clamp(color, Vector3.Zero, Vector3.One);

    private static Vector3 Rgb(byte red, byte green, byte blue) =>
        new(red / 255f, green / 255f, blue / 255f);

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) &&
        float.IsFinite(value.Y) &&
        float.IsFinite(value.Z);
}
