using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DSTVER
{
    public partial class HelpForm : Form
    {
        private readonly AppSettings appSettings;
        private readonly string helpContentPath;

        public HelpForm(AppSettings settings)
        {
            InitializeComponent();

            appSettings = settings ?? new AppSettings();
            helpContentPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "HelpContent.html");
        }

        private void HelpForm_Load(object? sender, EventArgs e)
        {
            ApplyTheme();
            LoadHelpContent();
        }

        private void ApplyTheme()
        {
            var windowColor = ThemeManager.GetBackgroundColor(appSettings.WindowColor);
            BackColor = windowColor;

            var font = new Font("Segoe UI", appSettings.FontSize);
            FontManager.ApplyGlobalFont(this, font);
        }

        private void LoadHelpContent()
        {
            string html;
            if (File.Exists(helpContentPath))
            {
                html = File.ReadAllText(helpContentPath);
            }
            else
            {
                html = $"<html><head><meta charset='utf-8' /></head><body><h2>Help content is unavailable.</h2><p>The application could not find the help file at '<code>{helpContentPath}</code>'.</p></body></html>";
            }

            var backgroundColor = ThemeManager.GetBackgroundColor(appSettings.BackgroundColor);
            var themedStyles = $"<style>body {{ font-family: '{Font.Name}', sans-serif; font-size: {Font.SizeInPoints}pt; background-color: {ColorTranslator.ToHtml(backgroundColor)}; color: #1B1B1B; margin: 0; padding: 24px; }} h1, h2, h3 {{ color: #0F4C81; }} a {{ color: #0057b8; text-decoration: none; }} a:hover {{ text-decoration: underline; }}</style>";

            if (html.Contains("</head>", StringComparison.OrdinalIgnoreCase))
            {
                html = html.Replace("</head>", $"{themedStyles}</head>", StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                html = $"<html><head>{themedStyles}</head><body>{html}</body></html>";
            }

            helpBrowser.DocumentText = html;
        }

        private void helpBrowser_Navigating(object? sender, WebBrowserNavigatingEventArgs e)
        {
            if (e.Url != null && e.Url.Scheme.StartsWith("http"))
            {
                e.Cancel = true;
                try
                {
                    Process.Start(new ProcessStartInfo(e.Url.ToString()) { UseShellExecute = true });
                }
                catch (System.Exception ex)
                {
                    MessageBox.Show(this, $"Unable to open the requested link.{Environment.NewLine}{ex.Message}", "Navigation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
