using System.Diagnostics;
using DSTVER.Core.Status;
using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;

namespace DSTVER.UI.Forms
{
    public partial class HelpForm : Form
    {
        private readonly AppSettings appSettings;
        private readonly string helpStartPagePath;

        public HelpForm(AppSettings settings)
        {
            InitializeComponent();
            BrandIconProvider.ApplyWindowIcon(this);
            appSettings = settings ?? new AppSettings();
            helpStartPagePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Help", "index.html");
            helpBrowser.DocumentCompleted += helpBrowser_DocumentCompleted;
            NativeWindowTheme.TrackSystemTheme(this, () => appSettings, ApplyTheme);
        }

        private void HelpForm_Load(object? sender, EventArgs e)
        {
            ApplyTheme();
            LoadHelpContent();
        }

        private void ApplyTheme()
        {
            ThemeContext theme = ThemeManager.GetContext(appSettings);
            ThemePalette palette = theme.Palette;
            ThemeManager.ConfigureAntdUi(theme);
            NativeWindowTheme.Apply(this, theme);
            BackColor = palette.Surface;
            Font font = theme.CreateFont();
            FontManager.ApplyGlobalFont(this, font);
            UiStyler.ApplyTheme(this, palette, UiStyler.IsCompact(appSettings));
        }

        private void LoadHelpContent()
        {
            if (File.Exists(helpStartPagePath))
            {
                helpBrowser.Navigate(new Uri(helpStartPagePath));
                return;
            }

            helpBrowser.DocumentText =
                $"<html><head><meta charset='utf-8' /><title>DSTVER Help</title></head><body>" +
                $"<h2>Help content is unavailable.</h2>" +
                $"<p>The application could not find the knowledge base home page at '<code>{helpStartPagePath}</code>'.</p>" +
                $"</body></html>";
        }

        private void helpBrowser_DocumentCompleted(object? sender, WebBrowserDocumentCompletedEventArgs e)
        {
            Uri? currentUrl = helpBrowser.Url;
            Uri? completedUrl = e.Url;
            if (currentUrl != null &&
                completedUrl != null &&
                !string.Equals(currentUrl.AbsoluteUri, completedUrl.AbsoluteUri, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ApplyDocumentTheme();
            ApplyCapabilityMatrix();

            string documentTitle = helpBrowser.DocumentTitle?.Trim() ?? string.Empty;
            Text = string.IsNullOrWhiteSpace(documentTitle)
                ? "DSTVER Help"
                : $"{documentTitle} - DSTVER Help";
        }

        private void ApplyCapabilityMatrix()
        {
            if (helpBrowser.Document is null)
            {
                return;
            }

            HtmlElement? host = helpBrowser.Document.GetElementById("dstver-capability-matrix");
            if (host is null)
            {
                return;
            }

            host.InnerHtml = CapabilityMatrixHtmlRenderer.Render(CapabilityRegistry.InitialBetaPolicy);
        }

        private void ApplyDocumentTheme()
        {
            if (helpBrowser.Document is null)
            {
                return;
            }

            HtmlElement? head = null;
            foreach (HtmlElement element in helpBrowser.Document.GetElementsByTagName("head"))
            {
                head = element;
                break;
            }

            if (head == null)
            {
                return;
            }

            HtmlElement? styleElement = helpBrowser.Document.GetElementById("dstver-runtime-theme") ??
                helpBrowser.Document.CreateElement("style");
            if (styleElement == null)
            {
                return;
            }

            styleElement.SetAttribute("type", "text/css");
            styleElement.SetAttribute("id", "dstver-runtime-theme");
            styleElement.InnerHtml = BuildDocumentThemeCss(ThemeManager.GetPalette(appSettings));
            if (styleElement.Parent == null)
            {
                head.AppendChild(styleElement);
            }
        }

        private string BuildDocumentThemeCss(ThemePalette palette)
        {
            string fontSize = $"{Font.SizeInPoints:0.##}pt";
            string surface = CssColor(palette.Surface);
            string surfaceAlt = CssColor(palette.SurfaceAlt);
            string card = CssColor(palette.Card);
            string chrome = CssColor(palette.Chrome);
            string accent = CssColor(palette.Accent);
            string border = CssColor(palette.Border);
            string separator = CssColor(palette.Separator);
            string textPrimary = CssColor(palette.TextPrimary);
            string textMuted = CssColor(palette.TextMuted);
            string success = CssColor(palette.Success);
            string danger = CssColor(palette.Danger);

            return $$"""
                body {
                    font-family: 'Segoe UI', Tahoma, sans-serif;
                    font-size: {{fontSize}};
                    background: {{surfaceAlt}};
                    color: {{textPrimary}};
                }

                a {
                    color: {{accent}};
                }

                .kb-header,
                .kb-nav,
                .kb-card,
                .kb-note,
                .kb-table-wrap,
                .kb-callout,
                .kb-stat,
                .kb-panel {
                    background: {{card}};
                    border-color: {{border}};
                }

                .kb-brand,
                .kb-subtitle,
                .kb-breadcrumbs,
                .kb-table td:first-child,
                .kb-list-muted li,
                .kb-link-list li,
                .kb-meta {
                    color: {{textMuted}};
                }

                .kb-nav a:hover,
                .kb-nav a.active,
                .kb-chip,
                .kb-command-highlight {
                    background: {{chrome}};
                }

                .kb-table th,
                .kb-section-divider,
                hr {
                    border-color: {{separator}};
                }

                code,
                pre,
                .kbd {
                    background: {{surface}};
                    border-color: {{border}};
                    color: {{textPrimary}};
                }

                .kb-callout-success {
                    border-left-color: {{success}};
                }

                .kb-callout-warning {
                    border-left-color: {{danger}};
                }
                """;
        }

        private static string CssColor(Color color)
        {
            return ColorTranslator.ToHtml(color);
        }

        private void helpBrowser_Navigating(object? sender, WebBrowserNavigatingEventArgs e)
        {
            if (e.Url != null && e.Url.Scheme.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
                try
                {
                    Process.Start(new ProcessStartInfo(e.Url.ToString()) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    ThemedDialog.Error(this, "Navigation Error", $"Unable to open the requested link.{Environment.NewLine}{ex.Message}");
                }
            }
        }
    }
}
