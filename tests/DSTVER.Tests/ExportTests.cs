using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

[Trait("FixtureSource", "Local")]
public sealed class ExportTests
{
    [Fact]
    public void ExportAsStlAndStep_ProducesNonEmptyFiles()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("Sample1__D1__B_PL16X348__L503p16.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });
        Mesh mesh = result.SolidMesh;

        string outputDir = Path.Combine(Path.GetTempPath(), "dstver-export-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputDir);
        string stlPath = Path.Combine(outputDir, "sample.stl");
        string stepPath = Path.Combine(outputDir, "sample.step");

        try
        {
            MeshIO.ExportAsStl(mesh, stlPath);
            MeshIO.ExportAsStep(mesh, stepPath);

            Assert.True(File.Exists(stlPath));
            Assert.True(File.Exists(stepPath));
            Assert.True(new FileInfo(stlPath).Length > 0);
            Assert.True(new FileInfo(stepPath).Length > 0);
        }
        finally
        {
            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, recursive: true);
            }
        }
    }
}
