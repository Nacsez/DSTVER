using System.Drawing;
using System.Windows.Forms;
using DSTVER.UI.Controls;

namespace DSTVER.Tests;

public sealed class WorkspacePartsHeaderTests
{
    public static IEnumerable<object[]> SupportedHeaderMetrics
    {
        get
        {
            foreach (int fontPoints in Enumerable.Range(8, 11))
            {
                foreach (bool compact in new[] { true, false })
                {
                    foreach (int dpi in new[] { 96, 144, 192 })
                    {
                        yield return [fontPoints, compact, dpi];
                    }
                }
            }
        }
    }

    [Fact]
    public void HeaderKeepsControlsTogetherAndStacksAtNarrowWidths() =>
        RunOnStaThread(() =>
    {
        using var header = new WorkspacePartsHeader
        {
            Font = new Font("Segoe UI", 18f),
            ClientSize = new Size(720, 180)
        };
        header.ClearGroupingButton.Visible = true;
        header.ApplyMetrics(compact: false, dpi: 192);
        header.PerformLayout();

        Assert.True(AbsoluteTop(header.GroupByButton) <= header.TitleLabel.Bottom);
        Assert.True(AbsoluteRight(header.ClearGroupingButton) <= header.ClientSize.Width - header.Padding.Right);

        // The main workspace enforces a 180-logical-pixel pane minimum, which is
        // 360 physical pixels at this 200% metrics pass.
        header.ClientSize = new Size(360, 260);
        header.PerformLayout();

        Assert.True(
            AbsoluteTop(header.GroupByButton) > header.TitleLabel.Bottom,
            $"Header={header.ClientSize}; Preferred={header.GetPreferredSize(new Size(360, 0))}; " +
            $"Title={header.TitleLabel.Bounds}; Flow={header.GroupByButton.Parent?.Bounds}; " +
            $"Group={header.GroupByButton.Bounds}; Clear={header.ClearGroupingButton.Bounds}");
        Assert.True(AbsoluteRight(header.ClearGroupingButton) <= header.ClientSize.Width - header.Padding.Right);
        Assert.True(header.GetPreferredSize(new Size(360, 0)).Height > header.TitleLabel.Height);
        Assert.Equal(AccessibleRole.ButtonMenu, header.GroupByButton.AccessibleRole);
        Assert.Equal(AccessibleRole.ButtonMenu, header.SortByButton.AccessibleRole);
        Assert.Equal(AccessibleRole.PushButton, header.SortDirectionButton.AccessibleRole);
        Assert.Equal(AccessibleRole.PushButton, header.ClearGroupingButton.AccessibleRole);
    });

    [Theory]
    [MemberData(nameof(SupportedHeaderMetrics))]
    public void MinimumPaneWidthKeepsTheTitleAndEveryControlVisible(
        int fontPoints,
        bool compact,
        int dpi) =>
        RunOnStaThread(() =>
    {
        int paneWidth = (int)Math.Ceiling(180 * dpi / 96d);
        using var header = new WorkspacePartsHeader
        {
            Font = new Font("Segoe UI", fontPoints * dpi / 96f, FontStyle.Bold)
        };
        header.TitleLabel.Text = "WORKSPACE PARTS";
        header.ClearGroupingButton.Visible = true;
        header.ApplyMetrics(compact, dpi);
        int preferredHeight = header.GetPreferredSize(new Size(paneWidth, 0)).Height;
        header.ClientSize = new Size(paneWidth, preferredHeight);
        header.PerformLayout();

        int contentRight = header.ClientSize.Width - header.Padding.Right;
        Assert.True(header.TitleLabel.Left >= header.Padding.Left);
        Assert.True(header.TitleLabel.Right <= contentRight);
        Assert.True(header.TitleLabel.Bottom <= header.ClientSize.Height - header.Padding.Bottom);
        foreach (Control button in new Control[]
                 {
                     header.GroupByButton,
                     header.SortByButton,
                     header.SortDirectionButton,
                     header.ClearGroupingButton
                 })
        {
            Assert.True(AbsoluteTop(button) >= header.Padding.Top);
            Assert.True(AbsoluteRight(button) <= contentRight);
            Assert.True(AbsoluteBottom(button) <= header.ClientSize.Height - header.Padding.Bottom);
        }
    });

    private static int AbsoluteTop(Control control) =>
        (control.Parent?.Top ?? 0) + control.Top;

    private static int AbsoluteRight(Control control) =>
        (control.Parent?.Left ?? 0) + control.Right;

    private static int AbsoluteBottom(Control control) =>
        (control.Parent?.Top ?? 0) + control.Bottom;

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        })
        {
            IsBackground = true,
            Name = "DSTVER Workspace Parts header test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
        if (failure is not null)
        {
            throw new AggregateException(failure);
        }
    }
}
