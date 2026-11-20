using System.ComponentModel;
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
        private readonly LinkLabel messageLabel;
        private string statusMessage = "Ready. Press Ctrl+K for command search.";
        private string? actionCaption;
        internal event Action? ActionRequested;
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
                RowCount = 3
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));

            messageLabel = new LinkLabel { Text = statusMessage, AutoSize = false, Dock = DockStyle.Fill,
                Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false,
                LinkArea = new LinkArea(0, 0), TabStop = false };
            messageLabel.LinkClicked += (_, _) => ActionRequested?.Invoke();
            progressLabel = CreateLabel("Building geometry", ContentAlignment.MiddleRight);
            progressLabel.AutoSize = false;
            progressLabel.Margin = Padding.Empty;

            progress = new AntdUI.Progress
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Radius = 3,
                Text = "Working",
                UseSystemText = true,
                Value = 0f,
                Visible = true
            };

            progressLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                ColumnCount = 2,
                RowCount = 2,
                Visible = false
            };
            progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160f));
            progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            progressLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22f));
            progressLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));
            progressLayout.Controls.Add(progressLabel, 0, 0);
            progressLayout.Controls.Add(progress, 1, 0);

            lifecycleLabel = CreateLabel("○  NO DOCUMENT", ContentAlignment.MiddleRight);
            lifecycleLabel.Font = new Font(Font, FontStyle.Bold);
            lifecycleLabel.Margin = new Padding(8, 0, 0, 0);

            layout.Controls.Add(messageLabel, 0, 0);
            layout.Controls.Add(lifecycleLabel, 1, 0);
            layout.Controls.Add(progressLayout, 0, 2);
            layout.SetColumnSpan(progressLayout, 2);
            Controls.Add(layout);

            toolTip = new ToolTip { ShowAlways = true };
            toolTip.SetToolTip(messageLabel, messageLabel.Text);
            Resize += (_, _) => UpdateResponsiveLayout();
            FontChanged += (_, _) => UpdateResponsiveLayout();
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Message
        {
            get => statusMessage;
            set { statusMessage = value ?? string.Empty; UpdateActionText(); }
        }

        internal void SetAction(string? caption)
        {
            if (actionCaption == caption) return;
            actionCaption = caption;
            UpdateActionText();
        }

        private void UpdateActionText()
        {
            messageLabel.Text = actionCaption is null ? statusMessage : statusMessage + "   " + actionCaption;
            messageLabel.LinkArea = actionCaption is null ? new(0, 0) : new(statusMessage.Length + 3, actionCaption.Length);
            messageLabel.TabStop = actionCaption is not null;
            toolTip.SetToolTip(messageLabel, messageLabel.Text);
            UpdateResponsiveLayout();
        }

        public void ShowProgress(string stage, double? fraction = null)
        {
            string normalizedStage = string.IsNullOrWhiteSpace(stage)
                ? "Working"
                : stage.Trim();
            float normalizedFraction = fraction.HasValue
                ? Math.Clamp((float)fraction.Value, 0f, 1f)
                : 0f;
            string progressText = fraction.HasValue
                ? $"{Math.Round(normalizedFraction * 100f, MidpointRounding.AwayFromZero):0}%"
                : "Working";

            progressLabel.Text = normalizedStage;
            progress.Text = progressText;
            toolTip.SetToolTip(progressLabel, normalizedStage);
            toolTip.SetToolTip(progress, $"{normalizedStage}: {progressText}");
            progressLayout.Visible = true;
            progress.Loading = !fraction.HasValue;
            progress.Value = normalizedFraction;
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
            messageLabel.LinkColor = messageLabel.ActiveLinkColor = ThemeManager.EnsureAccentContrast(palette.Accent, palette.Chrome, 4.5d);
            progressLabel.ForeColor = palette.TextMuted;
            ApplyLifecycleColor();
            messageLabel.Font = font;
            progressLabel.Font = font;
            lifecycleLabel.Font = new Font(font.FontFamily, font.SizeInPoints, FontStyle.Bold);
            progress.Font = font;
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
            layout.SuspendLayout();
            progressLayout.SuspendLayout();
            try
            {
                int horizontalPadding = ScaleLogical(compactDensity ? 8 : 10);
                int verticalPadding = ScaleLogical(compactDensity ? 3 : 4);
                int columnGap = ScaleLogical(compactDensity ? 6 : 8);
                int rowGap = ScaleLogical(compactDensity ? 3 : 5);
                int textSafety = ScaleLogical(4);
                Padding = new Padding(horizontalPadding, verticalPadding, horizontalPadding, verticalPadding);

                int innerWidth = Math.Max(1, ClientSize.Width - Padding.Horizontal);
                // WinForms Label reserves glyph overhang and can wrap the words after a symbol.
                Size desiredLifecycleSize = AddTextSafety(
                    TextRenderer.MeasureText(lifecycleLabel.Text, lifecycleLabel.Font, Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix),
                    Math.Max(textSafety, lifecycleLabel.Font.Height / 2));
                int minimumMessageWidth = Math.Min(innerWidth, ScaleLogical(160));
                bool stackLifecycle =
                    desiredLifecycleSize.Width + columnGap + minimumMessageWidth > innerWidth;
                layout.ColumnStyles[1].Width = stackLifecycle ? 0f : desiredLifecycleSize.Width + columnGap;
                int messageWidth = stackLifecycle
                    ? innerWidth
                    : Math.Max(1, innerWidth - desiredLifecycleSize.Width - columnGap);
                Size messageSize = MeasureWrapped(messageLabel.Text, messageLabel.Font, messageWidth);
                int messageRowHeight = Math.Max(messageLabel.Font.Height, messageSize.Height) + textSafety;
                int lifecycleRowHeight = 0;

                layout.SetCellPosition(messageLabel, new TableLayoutPanelCellPosition(0, 0));
                if (stackLifecycle)
                {
                    layout.SetColumnSpan(messageLabel, 2);
                    layout.SetCellPosition(lifecycleLabel, new TableLayoutPanelCellPosition(0, 1));
                    layout.SetColumnSpan(lifecycleLabel, 2);
                    Size wrappedLifecycle = MeasureWrapped(
                        lifecycleLabel.Text,
                        lifecycleLabel.Font,
                        innerWidth);
                    lifecycleRowHeight = Math.Max(lifecycleLabel.Font.Height, wrappedLifecycle.Height) + textSafety;
                    lifecycleLabel.MinimumSize = new Size(0, lifecycleRowHeight);
                    lifecycleLabel.MaximumSize = Size.Empty;
                    lifecycleLabel.Margin = new Padding(0, rowGap, 0, 0);
                    layout.RowStyles[1].SizeType = SizeType.Absolute;
                    layout.RowStyles[1].Height = lifecycleRowHeight + rowGap;
                }
                else
                {
                    layout.SetColumnSpan(messageLabel, 1);
                    layout.SetCellPosition(lifecycleLabel, new TableLayoutPanelCellPosition(1, 0));
                    layout.SetColumnSpan(lifecycleLabel, 1);
                    messageRowHeight = Math.Max(messageRowHeight, desiredLifecycleSize.Height);
                    lifecycleLabel.MinimumSize = desiredLifecycleSize;
                    lifecycleLabel.MaximumSize = desiredLifecycleSize;
                    lifecycleLabel.Margin = new Padding(columnGap, 0, 0, 0);
                    layout.RowStyles[1].SizeType = SizeType.Absolute;
                    layout.RowStyles[1].Height = 0;
                }

                messageLabel.MinimumSize = new Size(0, messageRowHeight);
                messageLabel.MaximumSize = Size.Empty;
                layout.RowStyles[0].SizeType = SizeType.Absolute;
                layout.RowStyles[0].Height = messageRowHeight;

                int progressSurfaceHeight = 0;
                if (progressLayout.Visible)
                {
                    int progressGap = ScaleLogical(compactDensity ? 6 : 8);
                    int progressTextHeight = MeasureSingleLine("100%", progress.Font).Height;
                    int progressHeight = Math.Max(
                        ScaleLogical(compactDensity ? 18 : 20),
                        progressTextHeight + textSafety);
                    int minimumProgressWidth = Math.Max(
                        ScaleLogical(compactDensity ? 112 : 144),
                        MeasureSingleLine("Working", progress.Font).Width + ScaleLogical(56));
                    Size desiredStage = AddTextSafety(
                        MeasureSingleLine(progressLabel.Text, progressLabel.Font),
                        textSafety);
                    bool stackProgress = desiredStage.Width + progressGap + minimumProgressWidth > innerWidth;

                    progress.Padding = new Padding(0, 0, textSafety, 0);
                    progress.MinimumSize = new Size(0, progressHeight);
                    progress.MaximumSize = Size.Empty;
                    progressLayout.SetCellPosition(progressLabel, new TableLayoutPanelCellPosition(0, 0));
                    progressLayout.SetCellPosition(
                        progress,
                        new TableLayoutPanelCellPosition(stackProgress ? 0 : 1, stackProgress ? 1 : 0));

                    if (stackProgress)
                    {
                        int stageWidth = innerWidth;
                        Size wrappedStage = MeasureWrapped(
                            progressLabel.Text,
                            progressLabel.Font,
                            stageWidth);
                        int stageHeight = Math.Max(progressLabel.Font.Height, wrappedStage.Height) + textSafety;
                        progressLabel.MinimumSize = new Size(stageWidth, stageHeight);
                        progressLabel.MaximumSize = new Size(stageWidth, stageHeight);
                        progressLabel.Margin = Padding.Empty;
                        progressLabel.TextAlign = ContentAlignment.MiddleLeft;
                        progressLayout.SetColumnSpan(progressLabel, 2);
                        progressLayout.SetColumnSpan(progress, 2);
                        progressLayout.ColumnStyles[0].SizeType = SizeType.Percent;
                        progressLayout.ColumnStyles[0].Width = 100f;
                        progressLayout.ColumnStyles[1].SizeType = SizeType.Absolute;
                        progressLayout.ColumnStyles[1].Width = 0f;
                        progressLayout.RowStyles[0].SizeType = SizeType.Absolute;
                        progressLayout.RowStyles[0].Height = stageHeight;
                        progressLayout.RowStyles[1].SizeType = SizeType.Absolute;
                        progressLayout.RowStyles[1].Height = progressHeight + progressGap;
                        progress.Margin = new Padding(0, progressGap, 0, 0);
                        progressSurfaceHeight = stageHeight + progressGap + progressHeight;
                    }
                    else
                    {
                        int progressRowHeight = Math.Max(desiredStage.Height, progressHeight);
                        progressLabel.MinimumSize = new Size(desiredStage.Width, progressRowHeight);
                        progressLabel.MaximumSize = new Size(desiredStage.Width, progressRowHeight);
                        progressLabel.Margin = new Padding(0, 0, progressGap, 0);
                        progressLabel.TextAlign = ContentAlignment.MiddleRight;
                        progressLayout.SetColumnSpan(progressLabel, 1);
                        progressLayout.SetColumnSpan(progress, 1);
                        progressLayout.ColumnStyles[0].SizeType = SizeType.Absolute;
                        progressLayout.ColumnStyles[0].Width = desiredStage.Width + progressGap;
                        progressLayout.ColumnStyles[1].SizeType = SizeType.Percent;
                        progressLayout.ColumnStyles[1].Width = 100f;
                        progressLayout.RowStyles[0].SizeType = SizeType.Absolute;
                        progressLayout.RowStyles[0].Height = progressRowHeight;
                        progressLayout.RowStyles[1].SizeType = SizeType.Absolute;
                        progressLayout.RowStyles[1].Height = 0f;
                        int top = Math.Max(0, (progressRowHeight - progressHeight) / 2);
                        progress.Margin = new Padding(
                            0,
                            top,
                            0,
                            Math.Max(0, progressRowHeight - progressHeight - top));
                        progressSurfaceHeight = progressRowHeight;
                    }

                    layout.RowStyles[2].SizeType = SizeType.Absolute;
                    layout.RowStyles[2].Height = progressSurfaceHeight + rowGap;
                    progressLayout.Padding = new Padding(0, rowGap, 0, 0);
                }
                else
                {
                    layout.RowStyles[2].SizeType = SizeType.Absolute;
                    layout.RowStyles[2].Height = 0;
                    progressLayout.Padding = Padding.Empty;
                }

                int minimumHeight = ScaleLogical(compactDensity ? 28 : 32);
                int primaryRowsHeight = messageRowHeight +
                    (stackLifecycle ? rowGap + lifecycleRowHeight : 0);
                int targetHeight = UiLayoutMetrics.CalculateStatusSurfaceHeight(
                    primaryRowsHeight,
                    progressSurfaceHeight,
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
                progressLayout.ResumeLayout(false);
                layout.ResumeLayout(false);
                updatingLayout = false;
            }

            if (heightChanged)
            {
                Parent?.PerformLayout();
            }
            PerformLayout();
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
            // TextBoxControl permits a character break when a filename or diagnostic
            // token contains no whitespace. WordBreak alone returns the full unbroken
            // width and lets the status text disappear beyond the footer boundary.
            TextFormatFlags.WordBreak |
            TextFormatFlags.TextBoxControl |
            TextFormatFlags.NoPadding);

        private static Size AddTextSafety(Size measured, int safety) => new(
            measured.Width + Math.Max(0, safety),
            measured.Height + Math.Max(0, safety));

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
