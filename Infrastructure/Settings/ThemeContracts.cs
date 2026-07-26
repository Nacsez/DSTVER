using System.Drawing;

namespace DSTVER.Infrastructure.Settings
{
    public enum ThemeMode
    {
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
        Success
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
        public required Color ViewportBackground { get; init; }
        public int BaseSpacing { get; init; } = 8;
        public int RowHeight { get; init; } = 30;
        public int CompactRowHeight { get; init; } = 24;
    }

    public sealed class WorkspaceLayoutState
    {
        public int LeftPaneWidth { get; set; } = 240;
        public int CenterPaneWidth { get; set; } = 760;
        public int InspectorTabIndex { get; set; } = 0;
        public bool LeftPaneCollapsed { get; set; } = false;
        public bool RightPaneCollapsed { get; set; } = false;
        public bool CompactCommandBar { get; set; } = false;
    }
}
