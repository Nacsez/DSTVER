using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Forms
{
    /// <summary>
    /// Read-only, responsive explanation of visual-model issues for one workspace part.
    /// </summary>
    internal sealed class PartBlockersDialog : Form
    {
        private readonly AppSettings appSettings;
        private readonly TableLayoutPanel rootLayout;
        private readonly Label partLabel;
        private readonly Label summaryLabel;
        private readonly RichTextBox detailsBox;
        private readonly FlowLayoutPanel buttonBar;
        private readonly Button closeButton;

        internal PartBlockersDialog(
            FileNode fileNode,
            WorkspacePartStatus status,
            AppSettings settings)
        {
            ArgumentNullException.ThrowIfNull(fileNode);
            ArgumentNullException.ThrowIfNull(status);
            ArgumentNullException.ThrowIfNull(settings);

            appSettings = settings;
            Text = "Part Display Issues";
            AccessibleName = "Part display issues";
            AccessibleDescription =
                "Source-linked limitations that affect the displayed model for one workspace part.";
            BrandIconProvider.ApplyWindowIcon(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(720, 560);
            MinimumSize = new Size(520, 360);

            rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(18)
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            partLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                AutoEllipsis = false,
                UseMnemonic = false,
                Text = fileNode.FileName,
                AccessibleName = "Part filename"
            };
            summaryLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                AutoEllipsis = false,
                UseMnemonic = false,
                Text = BuildSummary(status.Blockers.Length),
                AccessibleName = "Display issue summary"
            };
            detailsBox = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                DetectUrls = false,
                WordWrap = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                TabStop = true,
                Text = BuildDetails(fileNode, status),
                AccessibleName = "Display issue details",
                AccessibleDescription =
                    "Each display issue includes its code, source location, effect, and suggested next step."
            };
            buttonBar = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };
            closeButton = new Button
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Text = "Close",
                DialogResult = DialogResult.OK,
                AccessibleName = "Close display issue details"
            };
            buttonBar.Controls.Add(closeButton);

            rootLayout.Controls.Add(partLabel, 0, 0);
            rootLayout.Controls.Add(summaryLabel, 0, 1);
            rootLayout.Controls.Add(detailsBox, 0, 2);
            rootLayout.Controls.Add(buttonBar, 0, 3);
            Controls.Add(rootLayout);
            AcceptButton = closeButton;
            CancelButton = closeButton;

            ApplyTheme();
            NativeWindowTheme.TrackSystemTheme(this, () => appSettings, ApplyTheme);
            DpiChanged += (_, _) => ApplyTheme();
        }

        private void ApplyTheme()
        {
            ThemeContext theme = ThemeManager.GetContext(appSettings);
            ThemePalette palette = theme.Palette;
            ThemeManager.ConfigureAntdUi(theme);
            NativeWindowTheme.Apply(this, theme);
            FontManager.ApplyGlobalFont(this, theme.CreateFont());
            UiStyler.ApplyTheme(this, palette, theme.Compact);

            int spacing = ScaleLogical(theme.Compact ? 12 : 18);
            rootLayout.Padding = new Padding(spacing);
            partLabel.Font = new Font(Font.FontFamily, Font.SizeInPoints, FontStyle.Bold);
            partLabel.Margin = new Padding(0, 0, 0, ScaleLogical(5));
            summaryLabel.ForeColor = palette.Warning;
            summaryLabel.Margin = new Padding(0, 0, 0, ScaleLogical(12));
            detailsBox.BackColor = palette.Card;
            detailsBox.ForeColor = palette.TextPrimary;
            detailsBox.BorderStyle = BorderStyle.FixedSingle;
            detailsBox.Margin = Padding.Empty;
            buttonBar.Margin = new Padding(0, ScaleLogical(12), 0, 0);

            int textHeight = TextRenderer.MeasureText(
                "Ag",
                closeButton.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int buttonHeight = UiLayoutMetrics.CalculateTextControlHeight(
                textHeight,
                ScaleLogical(theme.Compact ? 5 : 7),
                ScaleLogical(34));
            int captionWidth = TextRenderer.MeasureText(
                closeButton.Text,
                closeButton.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
            closeButton.Padding = new Padding(
                ScaleLogical(18),
                ScaleLogical(3),
                ScaleLogical(18),
                ScaleLogical(3));
            closeButton.MinimumSize = new Size(
                captionWidth + closeButton.Padding.Horizontal,
                buttonHeight);
            closeButton.BackColor = palette.Accent;
            closeButton.ForeColor = palette.TextPrimary;
            closeButton.FlatStyle = FlatStyle.Flat;
            closeButton.FlatAppearance.BorderColor = palette.Border;
            rootLayout.PerformLayout();
        }

        internal static string BuildSummary(int blockerCount)
        {
            string noun = blockerCount == 1 ? "issue" : "issues";
            string verb = blockerCount == 1 ? "requires" : "require";
            return $"{blockerCount:N0} display {noun} {verb} attention.";
        }

        internal static string BuildDetails(
            FileNode fileNode,
            WorkspacePartStatus status)
        {
            var builder = new StringBuilder();
            builder.AppendLine($"Source: {fileNode.FilePath}");
            if (fileNode.SourceSnapshot is SourceSnapshot snapshot)
            {
                builder.AppendLine($"Source SHA-256: {snapshot.Sha256}");
            }
            builder.AppendLine();

            for (int index = 0; index < status.Blockers.Length; index++)
            {
                WorkspacePartIssue issue = status.Blockers[index];
                builder.AppendLine($"{index + 1}. {issue.Message}");
                builder.AppendLine($"Code: {issue.Code}");
                builder.AppendLine($"Stage: {issue.Stage}");
                builder.AppendLine($"Location: {issue.LocationText}");
                if (!string.IsNullOrWhiteSpace(issue.FeatureId))
                {
                    builder.AppendLine($"Feature: {issue.FeatureId}");
                }
                if (!string.IsNullOrWhiteSpace(issue.SourceText))
                {
                    builder.AppendLine($"Source context: {issue.SourceText}");
                }
                builder.AppendLine($"Effect: {issue.Consequence}");
                builder.AppendLine($"Next step: {issue.Remediation}");
                if (index < status.Blockers.Length - 1)
                {
                    builder.AppendLine();
                    builder.AppendLine(new string('-', 64));
                    builder.AppendLine();
                }
            }

            return builder.ToString().TrimEnd();
        }

        private int ScaleLogical(int logicalPixels) =>
            Math.Max(
                1,
                (int)Math.Ceiling(
                    Math.Max(0, logicalPixels) * Math.Max(96, DeviceDpi) / 96d));
    }
}
