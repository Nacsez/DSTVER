namespace DSTVER.Infrastructure.Settings
{
    public class AppSettings
    {
        public const int MinimumSupportedFontSize = 8;
        public const int MaximumSupportedFontSize = 18;
        public const int DefaultFontSize = 10;

        public string ImportPath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        public string PartsPath { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Parts");
        public string StlPath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        public string StepPath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        public bool ReverseScrollWheel { get; set; } = false;
        public bool ProcessAllPartsOnImport { get; set; } = false;

        // Legacy keys kept for migration compatibility.
        public string BackgroundColor { get; set; } = "LightGray";
        public string WindowColor { get; set; } = "LightGray";

        public string ThemeMode { get; set; } = "System";
        public string AccentColor { get; set; } = "#007ACC";
        public string UiDensity { get; set; } = "Comfortable";
        public bool ShowLineNumbers { get; set; } = true;
        public bool ShowStatusHints { get; set; } = true;
        public string LastWorkspaceLayout { get; set; } = string.Empty;
        public bool UseCompactCommandBar { get; set; } = false;
        public int FeatureArcSegments { get; set; } = 24;
        public string ViewRenderMode { get; set; } = "XRay";
        public string LastSolidRenderMode { get; set; } = "Shaded";
        public string RenderCubeMode { get; set; } = "Classic";
        public bool ShowFace { get; set; } = false;
        public string ButtonIconMode { get; set; } = "Simplified";

        public int FontSize { get; set; } = DefaultFontSize;
    }
}
