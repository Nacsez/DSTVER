using System.IO;
using DSTVER.Core.Diagnostics;

namespace DSTVER.Tests;

public sealed class DiagnosticsTests
{
    [Fact]
    public void OverlayDebugLogger_OptInWritesTempSessionLog()
    {
#if DEBUG
        string? previous = Environment.GetEnvironmentVariable("DSTVER_OVERLAY_DEBUG");
        string marker = $"diagnostics-probe-{Guid.NewGuid():N}";
        try
        {
            Environment.SetEnvironmentVariable("DSTVER_OVERLAY_DEBUG", "1");
            OverlayDebugLogger.Write(marker);

            string logPath = OverlayDebugLogger.CurrentLogPath;
            Assert.StartsWith(Path.GetFullPath(Path.GetTempPath()), Path.GetFullPath(logPath), StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(logPath), $"Expected opt-in overlay debug log at {logPath}.");
            Assert.Contains(marker, File.ReadAllText(logPath));
        }
        finally
        {
            Environment.SetEnvironmentVariable("DSTVER_OVERLAY_DEBUG", previous);
        }
#else
        Assert.False(OverlayDebugLogger.IsEnabled);
#endif
    }
}
