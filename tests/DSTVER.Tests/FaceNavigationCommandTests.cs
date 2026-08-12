using System.Text.RegularExpressions;
using DSTVER.Core.Rendering.Camera;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class FaceNavigationCommandTests
{
    [Fact]
    public void CatalogMapsTheRequestedFaceOrderToStableCommandIds()
    {
        (string Label, CanonicalCameraView View)[] targets =
            ViewportContextInteraction.GetFaceNavigationTargets().ToArray();

        Assert.Equal(
            [
                "view-face-top",
                "view-face-bottom",
                "view-face-left",
                "view-face-right",
                "view-face-front",
                "view-face-back"
            ],
            targets.Select(target => FaceNavigationCommandCatalog.GetCommandId(target.View)));
    }

    [Fact]
    public void RibbonAndViewportMenuDispatchThroughTheSameHiddenFaceCommands()
    {
        string commandSource = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.FaceNavigationCommands.cs"));
        string contextSource = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.ViewportContext.cs"));

        Assert.Contains(
            "DropDownCommandIds = dropDownCommandIds",
            commandSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "Execute = () => SnapViewportToFace(view)",
            commandSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "ExecuteCommand(FaceNavigationCommandCatalog.GetCommandId(view))",
            commandSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "faceMenuItem.Click += (_, _) => ExecuteFaceNavigationCommand(view);",
            contextSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "ApplyCameraUpdate(cameraNavigation.SnapCanonical(cameraState, view))",
            contextSource,
            StringComparison.Ordinal);
    }

    [Fact]
    public void FacesRibbonCommandIsRegisteredBetweenResetAndRenderMode()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Commands.cs"));
        int resetIndex = source.IndexOf("Id = \"reset-view\"", StringComparison.Ordinal);
        int facesIndex = source.IndexOf("AddFaceNavigationCommands();", StringComparison.Ordinal);
        int renderIndex = source.IndexOf("Id = \"cycle-render-mode\"", StringComparison.Ordinal);

        Assert.True(resetIndex >= 0);
        Assert.True(facesIndex > resetIndex);
        Assert.True(renderIndex > facesIndex);
        Assert.Single(
            Regex.Matches(
                    source,
                    "AddFaceNavigationCommands\\(\\);",
                    RegexOptions.CultureInvariant)
                .Cast<Match>());
    }

    [Fact]
    public void OfflineHelpDocumentsBothEquivalentFaceNavigationRoutes()
    {
        string commands = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "Resources",
            "Help",
            "commands-and-shortcuts.html"));
        string viewer = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "Resources",
            "Help",
            "viewer-and-inspector.html"));

        Assert.Contains("Faces dropdown in the ribbon", commands, StringComparison.Ordinal);
        Assert.Contains("Top, Bottom, Left, Right, Front, and Back", commands, StringComparison.Ordinal);
        Assert.Contains("ribbon Faces dropdown", viewer, StringComparison.Ordinal);
        Assert.Contains("preserves the current zoom and viewport target", viewer, StringComparison.Ordinal);
    }
}
