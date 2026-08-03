using DSTVER.Core.Status;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Controls
{
    /// <summary>
    /// Compact, theme-aware workspace status surface. Lifecycle state is always
    /// communicated with a symbol and text, never with color alone.
    /// </summary>
    internal sealed class ModernStatusBar : UserControl
    {
        private readonly TableLayoutPanel layout;
        private readonly Label messageLabel;
        private readonly Label progressLabel;
        private readonly AntdUI.Progress progress;
        private readonly Label lifecycleLabel;
        private readonly ToolTip toolTip;
        private ThemePalette? activePalette;
        private DocumentStatusBadge? activeBadge;
        private string activeLifecycleText = "NO DOCUMENT";

        public ModernStatusBar()
        {
            AutoSize = false;
            Height = 30;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            Padding = new Padding(10, 4, 10, 4);

            layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                ColumnCount = 4,
                RowCount = 1
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 154f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            messageLabel = CreateLabel("Ready. Press Ctrl+K for command search.", ContentAlignment.MiddleLeft);
            progressLabel = CreateLabel("Building geometry", ContentAlignment.MiddleRight);
            progressLabel.Margin = new Padding(12, 0, 8, 0);
            progressLabel.Visible = false;

            progress = new AntdUI.Progress
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 12, 4),
                Radius = 3,
                Value = 0f,
                Visible = false
            };

            lifecycleLabel = CreateLabel("○  NO DOCUMENT", ContentAlignment.MiddleRight);
            lifecycleLabel.Font = new Font(Font, FontStyle.Bold);
            lifecycleLabel.Margin = new Padding(8, 0, 0, 0);

            layout.Controls.Add(messageLabel, 0, 0);
            layout.Controls.Add(progressLabel, 1, 0);
            layout.Controls.Add(progress, 2, 0);
            layout.Controls.Add(lifecycleLabel, 3, 0);
            Controls.Add(layout);

            toolTip = new ToolTip { ShowAlways = true };
        }

        public string Message
        {
            get => messageLabel.Text;
            set => messageLabel.Text = value;
        }

        public void ShowProgress(string stage, double? fraction = null)
        {
            progressLabel.Text = stage;
            progressLabel.Visible = true;
            progress.Visible = true;
            progress.Loading = !fraction.HasValue;
            progress.Value = fraction.HasValue ? Math.Clamp((float)fraction.Value, 0f, 1f) : 0f;
        }

        public void HideProgress()
        {
            progress.Loading = false;
            progress.Visible = false;
            progressLabel.Visible = false;
        }

        public void SetLifecycle(string text, DocumentStatusBadge? badge = null, string? description = null)
        {
            string normalized = text.Replace("STATE:", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
            activeBadge = badge;
            activeLifecycleText = normalized;
            string symbol = badge switch
            {
                DocumentStatusBadge.Validated => "✓",
                DocumentStatusBadge.Approximate => "△",
                DocumentStatusBadge.Unsupported => "⊘",
                DocumentStatusBadge.Invalid => "✕",
                _ when normalized.Contains("PROCESS", StringComparison.OrdinalIgnoreCase) => "◌",
                _ when normalized.Contains("ERROR", StringComparison.OrdinalIgnoreCase) => "✕",
                _ => "○"
            };

            lifecycleLabel.Text = $"{symbol}  {normalized}";
            toolTip.SetToolTip(lifecycleLabel, description ?? string.Empty);
            ApplyLifecycleColor();
        }

        public void ApplyTheme(ThemeContext theme)
        {
            ThemePalette palette = theme.Palette;
            activePalette = palette;
            Font font = theme.CreateFont();
            BackColor = palette.Chrome;
            ForeColor = palette.TextPrimary;
            layout.BackColor = palette.Chrome;
            messageLabel.BackColor = Color.Transparent;
            progressLabel.BackColor = Color.Transparent;
            lifecycleLabel.BackColor = Color.Transparent;
            messageLabel.ForeColor = palette.TextMuted;
            progressLabel.ForeColor = palette.TextMuted;
            ApplyLifecycleColor();
            messageLabel.Font = font;
            progressLabel.Font = font;
            lifecycleLabel.Font = new Font(font.FontFamily, font.SizeInPoints, FontStyle.Bold);
            progress.Back = palette.InputSurface;
            progress.Fill = palette.Accent;
            progress.ForeColor = palette.TextPrimary;
            Height = Math.Max(theme.Compact ? 28 : 32, font.Height + 8);
            Padding = new Padding(theme.Compact ? 8 : 10, 4, theme.Compact ? 8 : 10, 4);
            Invalidate(true);
        }

        private void ApplyLifecycleColor()
        {
            if (activePalette is not ThemePalette palette) return;
            Color semantic = activeBadge switch
            {
                DocumentStatusBadge.Validated => palette.Success,
                DocumentStatusBadge.Approximate => palette.Warning,
                DocumentStatusBadge.Unsupported => palette.TextMuted,
                DocumentStatusBadge.Invalid => palette.Danger,
                _ when activeLifecycleText.Contains("PROCESS", StringComparison.OrdinalIgnoreCase) => palette.Accent,
                _ when activeLifecycleText.Contains("ERROR", StringComparison.OrdinalIgnoreCase) => palette.Danger,
                _ => palette.TextMuted
            };
            lifecycleLabel.ForeColor = SystemInformation.HighContrast
                ? semantic
                : ThemeManager.EnsureAccentContrast(semantic, palette.Chrome, 4.5d);
        }

        private static Label CreateLabel(string text, ContentAlignment alignment) => new()
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Text = text,
            TextAlign = alignment
        };
    }
}
