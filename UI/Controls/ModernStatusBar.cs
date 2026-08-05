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
        private readonly TableLayoutPanel progressLayout;
        private readonly Label messageLabel;
        private readonly Label progressLabel;
        private readonly AntdUI.Progress progress;
        private readonly Label lifecycleLabel;
        private readonly ToolTip toolTip;
        private ThemePalette? activePalette;
        private DocumentStatusBadge? activeBadge;
        private string activeLifecycleText = "NO DOCUMENT";
        private bool compactDensity;
        private bool updatingLayout;

        public ModernStatusBar()
        {
            AutoScaleMode = AutoScaleMode.Dpi;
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
                ColumnCount = 2,
                RowCount = 2
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));

            messageLabel = CreateLabel("Ready. Press Ctrl+K for command search.", ContentAlignment.MiddleLeft);
            progressLabel = CreateLabel("Building geometry", ContentAlignment.MiddleRight);
            progressLabel.AutoSize = false;
            progressLabel.Margin = Padding.Empty;

            progress = new AntdUI.Progress
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Radius = 3,
                Value = 0f,
                Visible = true
            };

            progressLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                ColumnCount = 2,
                RowCount = 1,
                Visible = false
            };
            progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160f));
            progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            progressLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            progressLayout.Controls.Add(progressLabel, 0, 0);
            progressLayout.Controls.Add(progress, 1, 0);

            lifecycleLabel = CreateLabel("○  NO DOCUMENT", ContentAlignment.MiddleRight);
            lifecycleLabel.Font = new Font(Font, FontStyle.Bold);
            lifecycleLabel.Margin = new Padding(8, 0, 0, 0);

            layout.Controls.Add(messageLabel, 0, 0);
            layout.Controls.Add(lifecycleLabel, 1, 0);
            layout.Controls.Add(progressLayout, 0, 1);
            layout.SetColumnSpan(progressLayout, 2);
            Controls.Add(layout);

            toolTip = new ToolTip { ShowAlways = true };
            toolTip.SetToolTip(messageLabel, messageLabel.Text);
            Resize += (_, _) => UpdateResponsiveLayout();
            FontChanged += (_, _) => UpdateResponsiveLayout();
        }

        public string Message
        {
            get => messageLabel.Text;
            set
            {
                messageLabel.Text = value ?? string.Empty;
                toolTip.SetToolTip(messageLabel, messageLabel.Text);
                UpdateResponsiveLayout();
            }
        }

        public void ShowProgress(string stage, double? fraction = null)
        {
            progressLabel.Text = stage;
            toolTip.SetToolTip(progressLabel, stage);
            progressLayout.Visible = true;
            progress.Loading = !fraction.HasValue;
            progress.Value = fraction.HasValue ? Math.Clamp((float)fraction.Value, 0f, 1f) : 0f;
            UpdateResponsiveLayout();
        }

        public void HideProgress()
        {
            progress.Loading = false;
            progressLayout.Visible = false;
            UpdateResponsiveLayout();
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
            UpdateResponsiveLayout();
        }

        public void ApplyTheme(ThemeContext theme)
        {
            ThemePalette palette = theme.Palette;
            activePalette = palette;
            compactDensity = theme.Compact;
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
            UpdateResponsiveLayout();
            Invalidate(true);
        }

        public override Size GetPreferredSize(Size proposedSize) =>
            new(Math.Max(1, proposedSize.Width), Math.Max(1, Height));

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

        private void UpdateResponsiveLayout()
        {
            if (updatingLayout || IsDisposed) return;

            bool heightChanged = false;
            updatingLayout = true;
            try
            {
                int horizontalPadding = ScaleLogical(compactDensity ? 8 : 10);
                int verticalPadding = ScaleLogical(compactDensity ? 3 : 4);
                int columnGap = ScaleLogical(compactDensity ? 6 : 8);
                int rowGap = progressLayout.Visible ? ScaleLogical(compactDensity ? 3 : 5) : 0;
                Padding = new Padding(horizontalPadding, verticalPadding, horizontalPadding, verticalPadding);

                Size lifecycleSize = MeasureSingleLine(lifecycleLabel.Text, lifecycleLabel.Font);
                int innerWidth = Math.Max(1, ClientSize.Width - Padding.Horizontal);
                int messageWidth = Math.Max(
                    ScaleLogical(80),
                    innerWidth - lifecycleSize.Width - columnGap);
                Size messageSize = MeasureWrapped(messageLabel.Text, messageLabel.Font, messageWidth);
                int messageRowHeight = Math.Max(
                    Math.Max(messageSize.Height, lifecycleSize.Height),
                    Math.Max(messageLabel.Font.Height, lifecycleLabel.Font.Height));

                messageLabel.MinimumSize = new Size(0, messageRowHeight);
                lifecycleLabel.MinimumSize = lifecycleSize;
                lifecycleLabel.Margin = new Padding(columnGap, 0, 0, 0);
                layout.RowStyles[0].SizeType = SizeType.Absolute;
                layout.RowStyles[0].Height = messageRowHeight;

                int progressRowHeight = 0;
                if (progressLayout.Visible)
                {
                    int progressGap = ScaleLogical(compactDensity ? 6 : 8);
                    int minimumProgressWidth = ScaleLogical(compactDensity ? 112 : 144);
                    Size desiredStage = MeasureSingleLine(progressLabel.Text, progressLabel.Font);
                    int maximumStageWidth = Math.Max(
                        ScaleLogical(96),
                        innerWidth - minimumProgressWidth - progressGap);
                    int stageWidth = Math.Min(desiredStage.Width, maximumStageWidth);
                    Size wrappedStage = MeasureWrapped(progressLabel.Text, progressLabel.Font, stageWidth);
                    int progressHeight = Math.Max(ScaleLogical(10), MeasureSingleLine("Ag", progressLabel.Font).Height / 2);
                    progressRowHeight = Math.Max(
                        Math.Max(wrappedStage.Height, progressHeight),
                        progressLabel.Font.Height);

                    progressLabel.MinimumSize = new Size(stageWidth, progressRowHeight);
                    progressLabel.MaximumSize = new Size(stageWidth, progressRowHeight);
                    progressLabel.Margin = new Padding(0, 0, progressGap, 0);
                    progress.Margin = new Padding(0, Math.Max(0, (progressRowHeight - progressHeight) / 2), 0,
                        Math.Max(0, progressRowHeight - progressHeight - ((progressRowHeight - progressHeight) / 2)));
                    progressLayout.ColumnStyles[0].SizeType = SizeType.Absolute;
                    progressLayout.ColumnStyles[0].Width = stageWidth + progressGap;
                    layout.RowStyles[1].SizeType = SizeType.Absolute;
                    layout.RowStyles[1].Height = progressRowHeight + rowGap;
                    progressLayout.Padding = new Padding(0, rowGap, 0, 0);
                }
                else
                {
                    layout.RowStyles[1].SizeType = SizeType.Absolute;
                    layout.RowStyles[1].Height = 0;
                    progressLayout.Padding = Padding.Empty;
                }

                int minimumHeight = ScaleLogical(compactDensity ? 28 : 32);
                int targetHeight = UiLayoutMetrics.CalculateStatusSurfaceHeight(
                    messageRowHeight,
                    progressRowHeight,
                    progressLayout.Visible,
                    verticalPadding,
                    rowGap,
                    minimumHeight);
                heightChanged = Height != targetHeight || MinimumSize.Height != targetHeight;
                if (heightChanged)
                {
                    MinimumSize = Size.Empty;
                    Height = targetHeight;
                }
                MinimumSize = new Size(0, targetHeight);
            }
            finally
            {
                updatingLayout = false;
            }

            if (heightChanged) Parent?.PerformLayout();
        }

        private Size MeasureSingleLine(string text, Font font) => TextRenderer.MeasureText(
            string.IsNullOrEmpty(text) ? " " : text,
            font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        private Size MeasureWrapped(string text, Font font, int width) => TextRenderer.MeasureText(
            string.IsNullOrEmpty(text) ? " " : text,
            font,
            new Size(Math.Max(1, width), int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

        private int ScaleLogical(int value) => Math.Max(
            1,
            (int)Math.Ceiling(value * Math.Max(96, DeviceDpi) / 96f));

        private static Label CreateLabel(string text, ContentAlignment alignment) => new()
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Text = text,
            TextAlign = alignment,
            AutoEllipsis = false,
            UseMnemonic = false
        };
    }
}
