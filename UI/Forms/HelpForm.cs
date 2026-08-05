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
            ApplyDocumentTheme(theme);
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

            ApplyDocumentTheme(ThemeManager.GetContext(appSettings));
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

        private void ApplyDocumentTheme(ThemeContext theme)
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
            styleElement.InnerHtml = BuildDocumentThemeCss(theme);
            if (styleElement.Parent == null)
            {
                head.AppendChild(styleElement);
            }
        }

        private static string BuildDocumentThemeCss(ThemeContext theme)
        {
            ThemePalette palette = theme.Palette;
            string fontSize = $"{theme.FontSize:0.##}pt";
            string surface = CssColor(palette.Surface);
            string surfaceAlt = CssColor(palette.SurfaceAlt);
            string card = CssColor(palette.Card);
            string inputSurface = CssColor(palette.InputSurface);
            string accent = CssColor(palette.Accent);
            string border = CssColor(palette.Border);
            string softBorder = CssColor(palette.SoftBorder);
            string separator = CssColor(palette.Separator);
            string textPrimary = CssColor(palette.TextPrimary);
            string textMuted = CssColor(palette.TextMuted);
            string hover = CssColor(palette.Hover);
            string selection = CssColor(palette.Selection);
            string success = CssColor(palette.Success);
            string successBackground = CssColor(palette.SuccessBackground);
            string warning = CssColor(palette.Warning);
            string warningBackground = CssColor(palette.WarningBackground);
            string danger = CssColor(palette.Danger);
            string dangerBackground = CssColor(palette.DangerBackground);

            return $$"""
                html,
                body {
                    background: {{surface}};
                    color: {{textPrimary}};
                }

                body {
                    font-family: 'Segoe UI', Tahoma, sans-serif;
                    font-size: {{fontSize}};
                    scrollbar-arrow-color: {{textMuted}};
                    scrollbar-base-color: {{card}};
                    scrollbar-darkshadow-color: {{surface}};
                    scrollbar-face-color: {{card}};
                    scrollbar-highlight-color: {{border}};
                    scrollbar-shadow-color: {{border}};
                    scrollbar-track-color: {{surface}};
                }

                h1,
                h2,
                h3,
                strong {
                    color: {{textPrimary}};
                }

                a {
                    color: {{accent}};
                }

                a:focus {
                    outline: 2px solid {{accent}};
                    outline-offset: 2px;
                }

                .kb-wrap {
                    background: {{surface}};
                }

                .kb-header,
                .kb-nav,
                .kb-card,
                .kb-table-wrap,
                .kb-stat,
                .kb-panel {
                    background: {{card}};
                    border-color: {{border}};
                    color: {{textPrimary}};
                }

                .kb-header {
                    border-bottom-color: {{border}};
                }

                .kb-note {
                    background: {{surfaceAlt}};
                    border-color: {{softBorder}};
                    color: {{textPrimary}};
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

                .kb-stat-value {
                    color: {{accent}};
                }

                .kb-nav a:hover {
                    background: {{hover}};
                    color: {{textPrimary}};
                }

                .kb-nav a.active {
                    background: {{selection}};
                    color: {{textPrimary}};
                    font-weight: 600;
                }

                .kb-chip,
                .kb-command-highlight {
                    background: {{selection}};
                    color: {{textPrimary}};
                }

                .kb-table th {
                    background: {{surface}};
                    color: {{textPrimary}};
                }

                .kb-table th,
                .kb-table td,
                .kb-section-divider,
                hr {
                    border-color: {{separator}};
                }

                code,
                pre,
                .kbd {
                    background: {{inputSurface}};
                    border-color: {{softBorder}};
                    color: {{textPrimary}};
                }

                .kb-callout {
                    background: {{hover}};
                    border-color: {{border}};
                    border-left-color: {{accent}};
                    color: {{textPrimary}};
                }

                .kb-callout-success {
                    background: {{successBackground}};
                    border-left-color: {{success}};
                }

                .kb-callout-warning {
                    background: {{warningBackground}};
                    border-left-color: {{warning}};
                }

                .kb-capability-certified {
                    background: {{successBackground}};
                    color: {{success}};
                }

                .kb-capability-preview,
                .kb-capability-pending {
                    background: {{warningBackground}};
                    color: {{warning}};
                }

                .kb-capability-unsupported,
                .kb-capability-missing {
                    background: {{dangerBackground}};
                    color: {{danger}};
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
