using System.Drawing;

namespace DSTVER.Infrastructure.Settings
{
    public enum ThemeMode
    {
        System,
        Light,
        Dark
    }

    public enum ThemeColorToken
    {
        Surface,
        SurfaceAlt,
        Chrome,
        Card,
        InputSurface,
        TextPrimary,
        TextMuted,
        Accent,
        Border,
        SoftBorder,
        Separator,
        Danger,
        Success,
        Warning,
        Hover,
        Pressed,
        Selection,
        Focus,
        DisabledText
    }

    public sealed class ThemePalette
    {
        public required ThemeMode Mode { get; init; }
        public required Color Surface { get; init; }
        public required Color SurfaceAlt { get; init; }
        public required Color Chrome { get; init; }
        public required Color Card { get; init; }
        public required Color InputSurface { get; init; }
        public required Color TextPrimary { get; init; }
        public required Color TextMuted { get; init; }
        public required Color Accent { get; init; }
        public required Color Border { get; init; }
        public required Color SoftBorder { get; init; }
        public required Color Separator { get; init; }
        public required Color Danger { get; init; }
        public required Color Success { get; init; }
        public required Color Warning { get; init; }
        public required Color Hover { get; init; }
        public required Color Pressed { get; init; }
        public required Color Selection { get; init; }
        public required Color Focus { get; init; }
        public required Color DisabledText { get; init; }
        public required Color SuccessBackground { get; init; }
        public required Color WarningBackground { get; init; }
        public required Color DangerBackground { get; init; }
        public required Color ViewportBackground { get; init; }
        public int BaseSpacing { get; init; } = 8;
        public int RowHeight { get; init; } = 30;
        public int CompactRowHeight { get; init; } = 24;
    }

    public sealed record ThemeContext(
        ThemeMode Preference,
        ThemeMode EffectiveMode,
        ThemePalette Palette,
        bool Compact,
        string FontFamilyName,
        float FontSize)
    {
        public Font CreateFont(FontStyle style = FontStyle.Regular) =>
            new(FontFamilyName, FontSize, style);
    }

    public sealed class WorkspaceLayoutState
    {
        /// <summary>
        /// DPI at which pane widths were captured. Zero identifies layouts saved
        /// by versions that stored unqualified design-time pixel widths; those
        /// values are restored against the 96-DPI WinForms baseline.
        /// </summary>
        public int PaneWidthDpi { get; set; } = 0;
        public int LeftPaneWidth { get; set; } = 240;
        public int CenterPaneWidth { get; set; } = 760;
        /// <summary>
        /// Expanded inspector width. Zero identifies older layouts that only
        /// stored CenterPaneWidth and is resolved from that legacy measurement.
        /// </summary>
        public int RightPaneWidth { get; set; } = 0;
        public int InspectorTabIndex { get; set; } = 0;
        public bool LeftPaneCollapsed { get; set; } = false;
        public bool RightPaneCollapsed { get; set; } = false;
        public string WorkspacePartGroupBy { get; set; } = string.Empty;
        public string WorkspacePartSortBy { get; set; } = "Filename";
        public bool WorkspacePartSortDescending { get; set; } = true;
        // Read-only compatibility slot for layouts written by older builds. Current
        // builds ignore this value and derive command-bar density only from UiDensity;
        // newly captured layouts leave the slot at false.
        public bool CompactCommandBar { get; set; } = false;
    }
}
