using System.Numerics;

namespace DSTVER.Core.Rendering;

/// <summary>
/// The four surface presentations supported by the manufacturing viewport.
/// Contour overlays and marking layers are intentionally not render modes.
/// </summary>
public enum ViewportRenderMode
{
    TranslucentBlue,
    LightGray,
    ColoredFaces,
    Metal
}

/// <summary>
/// Pure, OpenGL-independent description of the passes needed for one viewport frame.
/// Keeping this decision separate from the GL calls makes the render-mode/overlay
/// relationship explicit and regression-testable.
/// </summary>
public readonly record struct ViewportRenderPlan(
    int TriangleShaderMode,
    float SurfaceAlpha,
    bool EnableSurfaceBlend,
    bool DrawContourOverlays,
    bool DrawGeometryMarkings,
    bool DrawTextMarkings);

public static class ViewportPresentationContract
{
    /// <summary>
    /// Hidden contours are drawn first as a subordinate through-model reference.
    /// The opaque strict-depth pass then replaces only genuinely visible fragments.
    /// </summary>
    public const float HiddenContourAlpha = 0.68f;

    /// <summary>
    /// Semantic lines must not be pulled toward the camera in clip space. Surface
    /// polygon offset provides coplanar separation without promoting rear lines.
    /// </summary>
    public const float SemanticLayerClipDepthBias = 0f;

    private static readonly Vector3 LightGraySurfaceValue = new(0.78f, 0.80f, 0.86f);

    private static readonly IReadOnlyList<ViewportRenderMode> SupportedModeValues =
        Array.AsReadOnly(
        [
            ViewportRenderMode.TranslucentBlue,
            ViewportRenderMode.LightGray,
            ViewportRenderMode.ColoredFaces,
            ViewportRenderMode.Metal
        ]);

    public static IReadOnlyList<ViewportRenderMode> SupportedModes => SupportedModeValues;

    /// <summary>
    /// Theme-independent neutral base used by Light Grey mode before directional shading.
    /// </summary>
    public static Vector3 LightGraySurface => LightGraySurfaceValue;

    /// <summary>
    /// Creates the frame plan. Overlay state affects only the contour pass; geometry
    /// and text markings remain visible for all four surface modes.
    /// </summary>
    public static ViewportRenderPlan CreatePlan(
        ViewportRenderMode mode,
        bool showContourOverlays)
    {
        (int shaderMode, float alpha, bool blend) = mode switch
        {
            ViewportRenderMode.TranslucentBlue => (4, 0.34f, true),
            ViewportRenderMode.LightGray => (1, 1f, false),
            ViewportRenderMode.ColoredFaces => (2, 1f, false),
            ViewportRenderMode.Metal => (3, 1f, false),
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown viewport render mode.")
        };

        return new ViewportRenderPlan(
            shaderMode,
            alpha,
            blend,
            DrawContourOverlays: showContourOverlays,
            DrawGeometryMarkings: true,
            DrawTextMarkings: true);
    }

    public static string GetDisplayName(ViewportRenderMode mode) => mode switch
    {
        ViewportRenderMode.TranslucentBlue => "Translucent Blue",
        ViewportRenderMode.LightGray => "Light Grey",
        ViewportRenderMode.ColoredFaces => "Colored Faces",
        ViewportRenderMode.Metal => "Metal Material",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown viewport render mode.")
    };
}
