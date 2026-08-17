using DSTVER.Core.Export;
using DSTVER.Core.Rendering;

namespace DSTVER.Infrastructure.Settings
{
    public class AppSettings
    {
        public const int MinimumSupportedFontSize = 8;
        public const int MaximumSupportedFontSize = 18;
        public const int DefaultFontSize = 10;

        public string ImportPath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        public string PartsPath { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Parts");
        public string PartFolderAliases { get; set; } = string.Empty;
        public string StlPath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        public string StepPath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        public string ScreenshotFormat { get; set; } = ScreenshotExportSettings.DefaultFormat;
        public string StlNamingMask { get; set; } = ExportFileNaming.DefaultModelMask;
        public string StepNamingMask { get; set; } = ExportFileNaming.DefaultModelMask;
        public string ScreenshotNamingMask { get; set; } = ExportFileNaming.DefaultScreenshotMask;
        public bool ReverseScrollWheel { get; set; } = false;
        public bool ProcessAllPartsOnImport { get; set; } = false;

        // Legacy keys kept for migration compatibility.
        public string BackgroundColor { get; set; } = "LightGray";
        public string WindowColor { get; set; } = "LightGray";

        public string ThemeMode { get; set; } = "System";
        public string AccentColor { get; set; } = "#007ACC";
        public string ViewportBackground { get; set; } = ViewportBackgroundSettings.Default;
        public string UiDensity { get; set; } = "Comfortable";
        public IconDisplayMode CommandIconDisplay { get; set; } = IconDisplaySettings.DefaultMode;
        public bool ShowLineNumbers { get; set; } = true;
        public bool ShowStatusHints { get; set; } = true;
        public bool ShowViewportLegend { get; set; } = true;
        public bool SortGroupByFields { get; set; } = false;
        public string LastWorkspaceLayout { get; set; } = string.Empty;
        public bool UseCompactCommandBar { get; set; } = false;
        public int FeatureArcSegments { get; set; } = 24;
        public string ViewRenderMode { get; set; } = "TranslucentBlue";
        public bool ShowOverlayLines { get; set; } = true;
        public string RenderCubeMode { get; set; } =
            OrientationWidgetPresentation.ClassicSettingValue;
        public int OrientationWidgetSize { get; set; } =
            OrientationWidgetPresentation.DefaultSizeLevel;
        public bool ShowFace { get; set; } = false;

        public int FontSize { get; set; } = DefaultFontSize;

        /// <summary>
        /// Creates an isolated settings snapshot. Every property is either a value type or an
        /// immutable string, so a memberwise copy is sufficient and automatically includes new
        /// scalar settings added to this property bag.
        /// </summary>
        public AppSettings CreateSnapshot() => (AppSettings)MemberwiseClone();
    }
}
