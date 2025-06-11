namespace DSTVER
{
    public class AppSettings
    {
        // define variables for loaded/saved settings
        // the below assigned valued are defaults when creating a new file when one does not exist
        public string ImportPath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        public string PartsPath { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Parts");
        public bool ReverseScrollWheel { get; set; } = false;
        public string BackgroundColor { get; set; } = "LightGray"; // Default color
        public string WindowColor { get; set; } = "LightGray";    // WinForms back‑color
        public int FontSize { get; set; } = 10;                    // default 10pt
    }
} 