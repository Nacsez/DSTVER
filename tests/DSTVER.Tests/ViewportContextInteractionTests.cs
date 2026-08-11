using System.Drawing;
using DSTVER.Core.Rendering.Camera;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class ViewportContextInteractionTests
{
    [Theory]
    [InlineData(8, 8, 103, 103, false)]
    [InlineData(8, 8, 104, 100, true)]
    [InlineData(16, 16, 107, 107, false)]
    [InlineData(16, 16, 108, 100, true)]
    public void RightPointerUsesTheSuppliedDpiAwareDragThreshold(
        int dragWidth,
        int dragHeight,
        int currentX,
        int currentY,
        bool expected)
    {
        Assert.Equal(
            expected,
            ViewportContextInteraction.HasExceededDragThreshold(
                new Point(100, 100),
                new Point(currentX, currentY),
                new Size(dragWidth, dragHeight)));
    }

    [Theory]
    [InlineData(false, 103, 103, true)]
    [InlineData(false, 104, 100, false)]
    [InlineData(true, 100, 100, false)]
    public void ContextMenuDecisionRechecksTheReleasePosition(
        bool dragObserved,
        int releaseX,
        int releaseY,
        bool expected)
    {
        Assert.Equal(
            expected,
            ViewportContextInteraction.ShouldShowContextMenu(
                new Point(100, 100),
                new Point(releaseX, releaseY),
                dragObserved,
                new Size(8, 8)));
    }

    [Fact]
    public void ContextMenuRequiresARecordedRightButtonPress()
    {
        Assert.False(ViewportContextInteraction.ShouldShowContextMenu(
            pressLocation: null,
            releaseLocation: new Point(100, 100),
            dragObserved: false,
            dragSize: new Size(8, 8)));
    }

    [Theory]
    [InlineData(true, false, 103, 103, false)]
    [InlineData(true, false, 104, 100, true)]
    [InlineData(true, true, 100, 100, true)]
    [InlineData(false, false, 100, 100, true)]
    public void RightPointerPanStartsOnlyAfterThresholdOrWithoutContextTracking(
        bool hasPress,
        bool dragObserved,
        int currentX,
        int currentY,
        bool expected)
    {
        Point? pressLocation = hasPress ? new Point(100, 100) : null;

        Assert.Equal(
            expected,
            ViewportContextInteraction.ShouldPan(
                pressLocation,
                new Point(currentX, currentY),
                dragObserved,
                new Size(8, 8)));
    }

    [Fact]
    public void FaceNavigationTargetsUseTheRequestedOrder()
    {
        (string Label, CanonicalCameraView View)[] targets =
            ViewportContextInteraction.GetFaceNavigationTargets().ToArray();

        Assert.Equal(
            ["Top", "Bottom", "Left", "Right", "Front", "Back"],
            targets.Select(target => target.Label));
        Assert.Equal(
            [
                CanonicalCameraView.Top,
                CanonicalCameraView.Bottom,
                CanonicalCameraView.Left,
                CanonicalCameraView.Right,
                CanonicalCameraView.Front,
                CanonicalCameraView.Back
            ],
            targets.Select(target => target.View));
    }

    [Fact]
    public void ViewportContextMenuDelegatesToTheExistingCameraOnlyResetCommand()
    {
        string contextSource = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.ViewportContext.cs"));
        string renderingSource = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));

        Assert.Contains(
            "ExecuteCommand(\"reset-view\")",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "ProjectExplorerSessionActions.CreateRemoveMenuItem(",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "ExecuteCommand(ProjectExplorerSessionActions.RemoveCommandId)",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "removeViewportPartMenuItem.Enabled = HasSelectedPart();",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "ApplyCameraUpdate(cameraNavigation.SnapCanonical(cameraState, view))",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "BeginViewportRightPointer(e.Location)",
            renderingSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "ContinueViewportRightPointer(e.Location)",
            renderingSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "CompleteViewportRightPointer(e.Location)",
            renderingSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "control.MouseDown += viewportOverlay_MouseDown;",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "control.MouseMove += viewportOverlay_MouseMove;",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "ContinueViewportRightPointer(",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "PanViewportFromPointer(location);",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "CompleteViewportRightPointer(",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "ApplyCameraUpdate(cameraNavigation.ResetAndFit(cameraState))",
            renderingSource,
            StringComparison.Ordinal);
    }
}
