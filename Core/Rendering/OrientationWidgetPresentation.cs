namespace DSTVER.Core.Rendering;

/// <summary>
/// The two deliberately independent orientation-widget presentations. This is not
/// a part render mode and must never control contours, markings, or geometry.
/// </summary>
public enum OrientationWidgetMode
{
    Classic,
    PlanarDirectionalArrows
}

/// <summary>
/// Pure setting-value contract for the orientation widget. The accepted strings
/// include the names written by the remote prototype, while its render-mode-matched
/// option is intentionally excluded to keep the widget independent from part shading.
/// </summary>
public static class OrientationWidgetPresentation
{
    public const string ClassicSettingValue = "Classic";
    public const string PlanarDirectionalArrowsSettingValue = "Directional Arrows";

    public static OrientationWidgetMode DefaultMode => OrientationWidgetMode.Classic;

    public static bool TryParse(string? value, out OrientationWidgetMode mode)
    {
        string candidate = value?.Trim() ?? string.Empty;
        if (candidate.Equals(ClassicSettingValue, StringComparison.OrdinalIgnoreCase))
        {
            mode = OrientationWidgetMode.Classic;
            return true;
        }

        if (candidate.Equals(
                PlanarDirectionalArrowsSettingValue,
                StringComparison.OrdinalIgnoreCase))
        {
            mode = OrientationWidgetMode.PlanarDirectionalArrows;
            return true;
        }

        mode = DefaultMode;
        return false;
    }

    public static string ToSettingValue(OrientationWidgetMode mode) => mode switch
    {
        OrientationWidgetMode.Classic => ClassicSettingValue,
        OrientationWidgetMode.PlanarDirectionalArrows =>
            PlanarDirectionalArrowsSettingValue,
        _ => throw new ArgumentOutOfRangeException(
            nameof(mode),
            mode,
            "Unknown orientation-widget mode.")
    };

    /// <summary>
    /// Only the Classic cube exposes the established face-picking interaction.
    /// Planar arrows are a display-only direction reference.
    /// </summary>
    public static bool SupportsFacePicking(OrientationWidgetMode mode) => mode switch
    {
        OrientationWidgetMode.Classic => true,
        OrientationWidgetMode.PlanarDirectionalArrows => false,
        _ => throw new ArgumentOutOfRangeException(
            nameof(mode),
            mode,
            "Unknown orientation-widget mode.")
    };
}
