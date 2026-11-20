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
            // System theme changes can arrive while an article is already loaded. Refresh
            // the injected document palette immediately instead of waiting for navigation.
            ApplyDocumentTheme();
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
            string border = CssColor(palette.Border);
            string separator = CssColor(palette.Separator);
            string textPrimary = CssColor(palette.TextPrimary);
            string textMuted = CssColor(palette.TextMuted);
            string success = CssColor(palette.Success);
            string danger = CssColor(palette.Danger);
            // Documentation links intentionally use a stable, accessible blue instead of
            // the configurable command accent. User-selected accents that work on large
            // buttons can be difficult to read in article-sized text.
            string link = palette.Mode == ThemeMode.Dark ? "#8CCBFF" : "#075EA8";
            string focus = palette.Mode == ThemeMode.Dark ? "#F5C451" : "#8A4F00";
            string certifiedBackground = palette.Mode == ThemeMode.Dark ? "#173D29" : "#E6F4EA";
            string certifiedText = palette.Mode == ThemeMode.Dark ? "#A9E8BA" : "#176B3A";
            string pendingBackground = palette.Mode == ThemeMode.Dark ? "#493A0F" : "#FFF4CE";
            string pendingText = palette.Mode == ThemeMode.Dark ? "#FFE08A" : "#6B4F00";
            string blockedBackground = palette.Mode == ThemeMode.Dark ? "#4A2428" : "#FDE7E9";
            string blockedText = palette.Mode == ThemeMode.Dark ? "#FFB5BD" : "#8B1E2D";

            return $$"""
                body {
                    font-family: 'Segoe UI', Tahoma, sans-serif;
                    font-size: {{fontSize}};
                    background: {{surfaceAlt}};
                    color: {{textPrimary}};
                }

                h1,
                h2,
                h3,
                strong,
                .kb-nav-title {
                    color: {{textPrimary}};
                }

                a {
                    color: {{link}};
                }

                a:visited {
                    color: {{link}};
                }

                a:focus,
                .kb-nav a:focus,
                .kb-search-input:focus,
                .kb-search-button:focus {
                    outline: 2px solid {{focus}};
                }

                .kb-header {
                    background: {{surfaceAlt}};
                    border-color: {{separator}};
                }

                .kb-sidebar {
                    background: {{surface}};
                    border-color: {{border}};
                }

                .kb-tree-group,
                .kb-nav,
                .kb-table-wrap,
                .kb-callout,
                .kb-sidebar-note,
                .kb-search-input,
                .kb-search-button {
                    border-color: {{border}};
                }

                .kb-brand,
                .kb-subtitle,
                .kb-breadcrumbs,
                .kb-list-muted li,
                .kb-link-list li,
                .kb-meta,
                .kb-tree-label,
                .kb-sidebar-note,
                .kb-search-status {
                    color: {{textMuted}};
                }

                .kb-nav a {
                    color: {{textPrimary}};
                }

                .kb-nav a:hover,
                .kb-nav a.active,
                .kb-chip,
                .kb-command-highlight {
                    background: {{chrome}};
                    color: {{textPrimary}};
                }

                .kb-nav a:hover,
                .kb-nav a.active,
                .kb-summary {
                    border-left-color: {{link}};
                }

                .kb-table th,
                .kb-table td,
                .kb-article,
                .kb-fact,
                .kb-search-result,
                h2,
                .kb-section-divider,
                hr {
                    border-color: {{separator}};
                }

                .kb-table th,
                .kb-search-button {
                    background: {{chrome}};
                    color: {{textPrimary}};
                }

                .kb-table td:first-child {
                    color: {{textPrimary}};
                }

                .kb-content .kb-callout, .kb-content .kb-summary {
                    background: {{card}};
                    color: {{textPrimary}};
                }

                .kb-search-input {
                    background: {{surfaceAlt}};
                    color: {{textPrimary}};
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

                .kb-fact-value {
                    color: {{link}};
                }

                .kb-capability-certified {
                    background: {{certifiedBackground}};
                    color: {{certifiedText}};
                }

                .kb-capability-preview,
                .kb-capability-pending {
                    background: {{pendingBackground}};
                    color: {{pendingText}};
                }

                .kb-capability-unsupported,
                .kb-capability-missing {
                    background: {{blockedBackground}};
                    color: {{blockedText}};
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
