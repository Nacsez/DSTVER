using System.Diagnostics;
using DSTVER.Core.Diagnostics;
using OpenTK.GLControl;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace DSTVER.UI.Controls;

internal sealed class ViewportGlControl : GLControl
{
    private static readonly Version MinimumVersion = new(3, 3);

    public ViewportGlControl() => APIVersion = new Version(4, 6);

    protected override void OnHandleCreated(EventArgs e)
    {
        try
        {
            base.OnHandleCreated(e);
        }
        catch (GLFWException error) when (Context is null && APIVersion > MinimumVersion &&
                                          error.ErrorCode == ErrorCode.VersionUnavailable)
        {
            string message = $"[DSTV-OPENGL-FALLBACK] Driver rejected {APIVersion}. " +
                $"Retrying {MinimumVersion} Core. {error.Message}";
            Debug.WriteLine(message);
            OverlayDebugLogger.Write(message);
            APIVersion = MinimumVersion;
            base.OnHandleCreated(e);
        }
    }
}
