using DSTVER.Core.Rendering.Camera;
using DSTVER.UI.Commands;

namespace DSTVER.UI.Forms
{
    internal static class FaceNavigationCommandCatalog
    {
        internal const string ParentCommandId = "view-faces";

        internal static string GetCommandId(CanonicalCameraView view) => view switch
        {
            CanonicalCameraView.Top => "view-face-top",
            CanonicalCameraView.Bottom => "view-face-bottom",
            CanonicalCameraView.Left => "view-face-left",
            CanonicalCameraView.Right => "view-face-right",
            CanonicalCameraView.Front => "view-face-front",
            CanonicalCameraView.Back => "view-face-back",
            _ => throw new ArgumentOutOfRangeException(
                nameof(view),
                view,
                "Unknown canonical camera view.")
        };
    }

    public partial class MainForm
    {
        private void AddFaceNavigationCommands()
        {
            var dropDownCommandIds = new List<string>();
            foreach ((string label, CanonicalCameraView view) in
                     ViewportContextInteraction.GetFaceNavigationTargets())
            {
                string commandId = FaceNavigationCommandCatalog.GetCommandId(view);
                dropDownCommandIds.Add(commandId);
                AddCommand(new UiCommand
                {
                    Id = commandId,
                    Text = label,
                    AccessibleName = $"View {label.ToLowerInvariant()} face",
                    Description =
                        $"Look directly at the {label.ToLowerInvariant()} face without changing the current target or zoom.",
                    Group = "View",
                    ShowInCommandBar = false,
                    Execute = () => SnapViewportToFace(view)
                });
            }

            AddCommand(new UiCommand
            {
                Id = FaceNavigationCommandCatalog.ParentCommandId,
                Text = "Faces",
                AccessibleName = "Choose viewport face",
                Description =
                    "Look directly at the top, bottom, left, right, front, or back face without changing the current target or zoom.",
                Group = "View",
                Presentation = CommandPresentation.Primary,
                DropDownCommandIds = dropDownCommandIds,
                Execute = ShowFaceNavigationDropDown
            });
        }

        private void ShowFaceNavigationDropDown() =>
            commandStrip.ShowDropDown(FaceNavigationCommandCatalog.ParentCommandId);

        private void ExecuteFaceNavigationCommand(CanonicalCameraView view) =>
            ExecuteCommand(FaceNavigationCommandCatalog.GetCommandId(view));
    }
}
