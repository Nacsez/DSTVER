using System.Collections.Immutable;
using DSTVER.Core.Domain;
using DSTVER.Core.Semantics;
using SemanticVector3D = DSTVER.Core.Semantics.Vector3D;

namespace DSTVER.Core.Geometry.Canonical;

internal static class BPlateFaceFrames
{
    public static ImmutableArray<FaceFrame> Create(PlateDefinition plate)
    {
        double halfLength = plate.NominalLengthMm * 0.5;
        double halfHeight = plate.NominalHeightMm * 0.5;
        double halfThickness = plate.ThicknessMm * 0.5;
        var frontBackRegion = new RectangularMaterialRegion(
            plate.SourceMinimumX,
            plate.SourceMaximumX,
            plate.SourceMinimumY,
            plate.SourceMaximumY);
        var topBottomRegion = new RectangularMaterialRegion(
            plate.SourceMinimumX,
            plate.SourceMaximumX,
            0,
            plate.ThicknessMm);

        return
        [
            new FaceFrame(
                DstvFace.Front,
                'v',
                new SemanticVector3D(-halfLength, -halfHeight, halfThickness),
                new SemanticVector3D(1, 0, 0),
                new SemanticVector3D(0, 1, 0),
                new SemanticVector3D(0, 0, 1),
                frontBackRegion,
                new ConstantThicknessProvider(plate.ThicknessMm),
                CoordinateReferenceRule.FromRawQualifier(null)),
            new FaceFrame(
                DstvFace.Behind,
                'h',
                new SemanticVector3D(halfLength, -halfHeight, -halfThickness),
                new SemanticVector3D(-1, 0, 0),
                new SemanticVector3D(0, 1, 0),
                new SemanticVector3D(0, 0, -1),
                frontBackRegion,
                new ConstantThicknessProvider(plate.ThicknessMm),
                new CoordinateReferenceRule(CoordinateReferenceKind.Unresolved, "h-face-view-rule")),
            new FaceFrame(
                DstvFace.Top,
                'o',
                new SemanticVector3D(-halfLength, halfHeight, halfThickness),
                new SemanticVector3D(1, 0, 0),
                new SemanticVector3D(0, 0, -1),
                new SemanticVector3D(0, 1, 0),
                topBottomRegion,
                new ConstantThicknessProvider(plate.SourceHeightMm),
                CoordinateReferenceRule.FromRawQualifier(null)),
            new FaceFrame(
                DstvFace.Bottom,
                'u',
                new SemanticVector3D(-halfLength, -halfHeight, -halfThickness),
                new SemanticVector3D(1, 0, 0),
                new SemanticVector3D(0, 0, 1),
                new SemanticVector3D(0, -1, 0),
                topBottomRegion,
                new ConstantThicknessProvider(plate.SourceHeightMm),
                CoordinateReferenceRule.FromRawQualifier(null))
        ];
    }
}
