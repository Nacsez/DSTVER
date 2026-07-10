using DSTVER.Core.Domain;
using DSTVER.Core.Semantics;

namespace DSTVER.Tests;

public sealed class FaceFrameTests
{
    [Fact]
    public void FaceFrame_MapsAbsoluteLocalWorldMaterialAndThicknessConsistently()
    {
        var frame = new FaceFrame(
            DstvFace.Top,
            'o',
            new Vector3D(10, 20, 30),
            new Vector3D(1, 0, 0),
            new Vector3D(0, 0, 1),
            new Vector3D(0, -1, 0),
            new RectangularMaterialRegion(0, 100, 0, 50),
            new ConstantThicknessProvider(12.5),
            CoordinateReferenceRule.FromRawQualifier(null));

        LocalPoint2 sourcePoint = frame.SourceToLocal(25, 15);
        Vector3D world = frame.LocalToWorld(new LocalPoint3(sourcePoint.U, sourcePoint.V, 5));
        LocalPoint3 roundTrip = frame.WorldToLocal(world);

        Assert.Equal(new Vector3D(35, 15, 45), world);
        Assert.Equal(new LocalPoint3(25, 15, 5), roundTrip);
        Assert.True(frame.ContainsMaterial(sourcePoint, 0.05));
        Assert.False(frame.ContainsMaterial(new LocalPoint2(101, 15), 0.05));
        Assert.True(frame.TryGetLocalThickness(sourcePoint, out double thickness));
        Assert.Equal(12.5, thickness);
    }

    [Fact]
    public void FaceFrame_DoesNotGuessUnresolvedCoordinateQualifier()
    {
        CoordinateReferenceRule rule = CoordinateReferenceRule.FromRawQualifier("u");
        var frame = new FaceFrame(
            DstvFace.Front,
            'v',
            new Vector3D(0, 0, 0),
            new Vector3D(1, 0, 0),
            new Vector3D(0, 1, 0),
            new Vector3D(0, 0, 1),
            new RectangularMaterialRegion(0, 100, 0, 100),
            new ConstantThicknessProvider(10),
            rule);

        Assert.Equal(CoordinateReferenceKind.Unresolved, rule.Kind);
        Assert.Equal("u", rule.RawQualifier);
        Assert.Throws<NotSupportedException>(() => frame.SourceToLocal(10, 20));
    }
}
