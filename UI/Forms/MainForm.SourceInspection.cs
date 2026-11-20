using System.Diagnostics;
using System.Numerics;
using DSTVER.Core.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Rendering;

namespace DSTVER.UI.Forms;

public partial class MainForm
{
    private FileNode? inspectionOwner;
    private string? inspectionHash;
    private int inspectionLine;
    private long inspectionRevision;
    private SourceInspectionIndex? displayedInspection;
    private InspectionTarget? selectedTarget;
    private InspectionRenderer? inspectionRenderer;
    private bool captureCleanPicture;
    private bool farSide;
    private long inspectionInputTimestamp;

    private void InitializeSourceInspection()
    {
        dstvFileReader.LineSelected += (_, line) =>
        {
            if (inspectionOwner is null) return;
            inspectionInputTimestamp = Stopwatch.GetTimestamp();
            inspectionLine = line;
            UpdateInspectionPresentation();
            if (OverlayDebugLogger.IsEnabled)
                OverlayDebugLogger.Write($"[DSTV-INSPECTION] Snapshot={inspectionHash?[..12]}; Revision={inspectionRevision}; Line={line}; Segments={selectedTarget?.Vertices.Length / 2 ?? 0}; Result={displayedInspection?.Describe(line) ?? "waiting"}");
        };
        dstvFileReader.ClearRequested += () => { inspectionLine = 0; UpdateInspectionPresentation(); };
        dstvFileReader.FrameRequested += () =>
        {
            if (selectedTarget?.Bounds is not { } bounds) return;
            CancelPendingCameraMotion("frame inspected feature");
            var fitted = cameraController.FitPreservingOrientation(cameraState, bounds);
            cameraState = cameraController.RebindSceneBoundsPreservingView(fitted, cameraState.SceneBounds);
            UpdateHud();
            glControl.Invalidate();
        };
        dstvFileReader.IssueRequested += () => { if (inspectionOwner is not null) ShowBlockersFor(inspectionOwner); };
        dstvFileReader.VisibleChanged += (_, _) => glControl.Invalidate();
    }

    private void BindInspectionSource(FileNode? node)
    {
        string? hash = node?.SourceSnapshot?.Sha256;
        if (!ReferenceEquals(inspectionOwner, node) || !string.Equals(inspectionHash, hash, StringComparison.Ordinal))
            inspectionLine = 0;
        inspectionOwner = node;
        inspectionHash = hash;
        displayedInspection = null;
        UpdateInspectionPresentation();
    }

    private void PublishInspection(FileNode node, long revision, SourceInspectionIndex? index)
    {
        if (!ReferenceEquals(node, inspectionOwner) || index is null || index.SourceHash != inspectionHash) return;
        displayedInspection = index;
        inspectionRevision = revision;
        UpdateInspectionPresentation();
    }

    private bool IsFarSide() => selectedTarget?.Bounds is { } bounds &&
        Vector3.Dot(selectedTarget.Normal, cameraState.Position - bounds.Center) < 0;

    private void UpdateInspectionPresentation()
    {
        selectedTarget = inspectionLine > 0 ? displayedInspection?.Find(inspectionLine) : null;
        farSide = IsFarSide();
        string? description = null;
        if (inspectionLine > 0)
        {
            string detail = displayedInspection?.Describe(inspectionLine) ??
                (geometryFailureReason is null ? "Waiting for displayed geometry" : "No detailed geometry available");
            description = $"Line {inspectionLine} · {detail}" + (farSide ? " · Far side" : "");
        }
        dstvFileReader.PresentInspection(description, selectedTarget?.Bounds.HasValue == true,
            inspectionLine > 0 && selectedTarget?.Bounds is null && inspectionOwner is not null && HasBlockersFor(inspectionOwner),
            inspectionOwner is not null);
        glControl.Invalidate();
    }

    private void DrawInspection(ref OpenTK.Mathematics.Matrix4 mvp)
    {
        if (captureCleanPicture || inspectionRenderer is null || selectedTarget?.Bounds is null ||
            inspectorTabControl.SelectedIndex != 1 || splitCenterRight.Panel2Collapsed) return;
        if (IsFarSide() != farSide) UpdateInspectionPresentation();
        inspectionRenderer.Draw(selectedTarget, ref mvp, glControl.ClientSize, glControl.DeviceDpi,
            selectedTarget.Text.Contains("Display overlay", StringComparison.Ordinal));
    }
}
