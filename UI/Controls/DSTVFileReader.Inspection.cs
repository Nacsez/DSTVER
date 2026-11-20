using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Controls;

public partial class DSTVFileReader
{
    private readonly Label inspectionStatus = new() { Name = "inspectionStatus", AutoSize = true, UseMnemonic = false, AccessibleRole = AccessibleRole.StatusBar };
    private readonly FlowLayoutPanel actions = new() { AutoSize = true, Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly Button frame = new() { Name = "frameFeature", Text = "Frame feature", AutoSize = true };
    private readonly Button clear = new() { Name = "clearHighlight", Text = "Clear highlight", AutoSize = true };
    private readonly Button issues = new() { Name = "viewIssue", Text = "View issue", AutoSize = true };
    private readonly CheckBox include = new() { Name = "includeHighlight", Text = "Include highlighted feature in picture", AutoSize = true };
    private bool bindingRows;
    internal event Action? FrameRequested;
    internal event Action? ClearRequested;
    internal event Action? IssueRequested;
    internal bool IncludeInPicture => include.Visible && include.Checked;

    private sealed class SourceTable(Func<Keys, bool> navigate) : AntdUI.Table
    {
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
            navigate(keyData) || base.ProcessCmdKey(ref msg, keyData);
    }

    private void InitializeInspectionControls()
    {
        linesListView.AccessibleName = "NC1 source lines";
        linesListView.AccessibleDescription = "Use Up or Down to inspect a line, Enter to inspect it again, and Escape to clear. Tab moves to feature actions.";
        linesListView.TabStop = true;
        linesListView.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && linesListView.SelectedIndex > 0)
                linesListView_SelectedIndexChanged(this, EventArgs.Empty);
        };
        var strip = new TableLayoutPanel { Name = "inspectionStrip", ColumnCount = 1, RowCount = 2, AutoSize = true, Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(5) };
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        strip.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        strip.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        strip.Controls.Add(inspectionStatus, 0, 0);
        strip.Controls.Add(actions, 0, 1);
        actions.Controls.AddRange([frame, clear, issues, include]);
        frame.Click += (_, _) => FrameRequested?.Invoke();
        clear.Click += (_, _) => { ClearRequested?.Invoke(); linesListView.Focus(); };
        issues.Click += (_, _) => IssueRequested?.Invoke();
        layoutRoot.RowCount = 2;
        layoutRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layoutRoot.Controls.Add(strip, 0, 1);
        strip.SizeChanged += (_, _) =>
            inspectionStatus.MaximumSize = new Size(Math.Max(40, strip.ClientSize.Width - strip.Padding.Horizontal - 6), 0);
        PresentInspection(null, false, false, false);
    }

    private void StyleInspection(ThemePalette colors)
    {
        inspectionStatus.ForeColor = colors.TextPrimary;
        foreach (var button in new[] { frame, clear, issues })
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = colors.SoftBorder;
            button.BackColor = colors.Card;
            button.ForeColor = colors.TextPrimary;
        }
        include.ForeColor = colors.TextPrimary;
        include.BackColor = colors.Surface;
    }

    internal void PresentInspection(string? description, bool canFrame, bool hasIssue, bool hasSource)
    {
        string text = description ?? (hasSource ? "Select a source line to inspect its feature." : "Open a part to inspect its source.");
        if (inspectionStatus.Text != text)
        {
            inspectionStatus.Text = text;
            inspectionStatus.AccessibleName = text;
            if (inspectionStatus.IsHandleCreated && description is not null)
                inspectionStatus.AccessibilityObject.RaiseAutomationNotification(
                    System.Windows.Forms.Automation.AutomationNotificationKind.Other,
                    System.Windows.Forms.Automation.AutomationNotificationProcessing.MostRecent, text);
        }
        frame.Enabled = canFrame;
        issues.Visible = hasIssue;
        include.Visible = canFrame;
        actions.Visible = description is not null;
        if (!canFrame) include.Checked = false;
    }

    internal void FocusSourceRow(int line, bool scroll)
    {
        if (line < 1 || line > visibleLines.Count) return;
        bindingRows = true;
        try
        {
            linesListView.SelectedIndex = line;
            if (scroll) linesListView.ScrollLine(line, false);
        }
        finally { bindingRows = false; }
    }

    private bool NavigateSource(Keys key)
    {
        if (visibleLines.Count == 0) return false;
        int row = Math.Max(1, linesListView.SelectedIndex);
        int page = Math.Max(1, linesListView.ClientSize.Height / Math.Max(1, linesListView.RowHeight ?? Font.Height + 6) - 1);
        switch (key)
        {
            case Keys.Up: row--; break;
            case Keys.Down: row = Math.Max(0, linesListView.SelectedIndex) + 1; break;
            case Keys.Home: row = 1; break;
            case Keys.End: row = visibleLines.Count; break;
            case Keys.PageUp: row -= page; break;
            case Keys.PageDown: row += page; break;
            case Keys.Space:
            case Keys.Enter: break;
            case Keys.Escape: ClearRequested?.Invoke(); return true;
            default: return false;
        }
        row = Math.Clamp(row, 1, visibleLines.Count);
        FocusSourceRow(row, true);
        LineSelected?.Invoke(this, row);
        return true;
    }
}
