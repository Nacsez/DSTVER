using System.IO;
using DSTVER.Core.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class DiagnosticsTests
{
    [Fact]
    public void Build_WritesOverlayDebugSessionLog_ForDevelopmentBuilds()
    {
#if DEBUG
        var part = DstvPartParser.Parse(TestPaths.Sample("3__D1__I_HEB400__L2000.nc1"));

        DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });

        string logPath = OverlayDebugLogger.CurrentLogPath;
        Assert.True(File.Exists(logPath), $"Expected overlay debug log at {logPath}.");

        string content = File.ReadAllText(logPath);
        Assert.Contains("Build start profile=I", content);
        Assert.Contains("Contour descriptor", content);
        Assert.Contains("Contour supportPlane", content);
        Assert.Contains("Contour edgeProbe", content);
#else
        Assert.False(OverlayDebugLogger.IsEnabled);
#endif
    }
}
