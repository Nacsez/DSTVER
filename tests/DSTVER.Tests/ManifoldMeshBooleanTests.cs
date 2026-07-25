using System.Numerics;
using DSTVER.Core.Geometry;

namespace DSTVER.Tests;

public sealed class ManifoldMeshBooleanTests
{
    [Fact]
    public void PrintableValidator_ClosedBox_IsSinglePositivePrintableVolume()
    {
        Mesh box = CreateBox(new Vector3(-1, -2, -3), new Vector3(1, 2, 3));

        PrintableMeshTopologyReport report = PrintableMeshTopologyValidator.Validate(box);

        Assert.True(report.IsPrintable, report.ToDiagnosticText());
        Assert.Equal(0, report.BoundaryEdgeCount);
        Assert.Equal(0, report.NonManifoldEdgeCount);
        Assert.Equal(0, report.WindingConflictCount);
        Assert.Equal(1, report.ConnectedComponentCount);
        Assert.Equal(48.0, report.SignedVolumeCubicMillimetres, precision: 8);

        PrintableMeshTopologyReport explodedReport =
            PrintableMeshTopologyValidator.Validate(ExplodeTriangleVertices(box));
        Assert.True(explodedReport.IsPrintable, explodedReport.ToDiagnosticText());
        Assert.True(explodedReport.InputVertexCount > explodedReport.WeldedVertexCount);
    }

    [Fact]
    public void PrintableValidator_UnreferencedOutlierCannotInflateSerializedMeshWeldPolicy()
    {
        Mesh baseline = CreateBox(new Vector3(-1, -2, -3), new Vector3(1, 2, 3));
        PrintableMeshTopologyReport baselineReport =
            PrintableMeshTopologyValidator.Validate(baseline);
        Mesh withUnusedOutlier = CreateBox(
            new Vector3(-1, -2, -3),
            new Vector3(1, 2, 3));
        withUnusedOutlier.Vertices.Add(new Vector3(1e12f, -1e12f, 1e12f));

        PrintableMeshTopologyReport outlierReport =
            PrintableMeshTopologyValidator.Validate(withUnusedOutlier);

        Assert.True(baselineReport.PassesClosedManifoldGate, baselineReport.ToDiagnosticText());
        Assert.True(outlierReport.PassesClosedManifoldGate, outlierReport.ToDiagnosticText());
        Assert.Equal(
            baselineReport.WeldToleranceMillimetres,
            outlierReport.WeldToleranceMillimetres);
        Assert.Equal(baselineReport.Bounds, outlierReport.Bounds);
        Assert.Equal(baselineReport.WeldedVertexCount, outlierReport.WeldedVertexCount);
        Assert.Equal(
            baselineReport.InputVertexCount + 1,
            outlierReport.InputVertexCount);
    }

    [Fact]
    public void PrintableValidator_ReportsStructuralFailureClassesAfterCoordinateWelding()
    {
        Mesh open = CreateBox(new Vector3(-1), new Vector3(1));
        open.Triangles.RemoveRange(open.Triangles.Count - 3, 3);
        open.Indices.RemoveRange(open.Indices.Count - 3, 3);
        PrintableMeshTopologyReport openReport = PrintableMeshTopologyValidator.Validate(open);
        Assert.False(openReport.IsPrintable);
        Assert.True(openReport.BoundaryEdgeCount > 0);

        Mesh duplicate = CreateBox(new Vector3(-1), new Vector3(1));
        duplicate.Triangles.AddRange(duplicate.Triangles.Take(3));
        duplicate.Indices.AddRange(duplicate.Indices.Take(3));
        PrintableMeshTopologyReport duplicateReport =
            PrintableMeshTopologyValidator.Validate(duplicate);
        Assert.False(duplicateReport.IsPrintable);
        Assert.Equal(1, duplicateReport.DuplicateFaceCount);

        Mesh winding = CreateBox(new Vector3(-1), new Vector3(1));
        (winding.Triangles[1], winding.Triangles[2]) =
            (winding.Triangles[2], winding.Triangles[1]);
        (winding.Indices[1], winding.Indices[2]) =
            (winding.Indices[2], winding.Indices[1]);
        PrintableMeshTopologyReport windingReport =
            PrintableMeshTopologyValidator.Validate(winding);
        Assert.False(windingReport.IsPrintable);
        Assert.True(windingReport.WindingConflictCount > 0);

        Mesh nonManifold = CreateBox(new Vector3(-1), new Vector3(1));
        nonManifold.Vertices.Add(new Vector3(0, -2, -1));
        nonManifold.Triangles.AddRange([0, 1, nonManifold.Vertices.Count - 1]);
        nonManifold.Indices.AddRange([0, 1, nonManifold.Vertices.Count - 1]);
        PrintableMeshTopologyReport nonManifoldReport =
            PrintableMeshTopologyValidator.Validate(nonManifold);
        Assert.False(nonManifoldReport.IsPrintable);
        Assert.True(nonManifoldReport.NonManifoldEdgeCount > 0);

        Mesh disconnected = Combine(
            CreateBox(new Vector3(-3, -1, -1), new Vector3(-1, 1, 1)),
            CreateBox(new Vector3(1, -1, -1), new Vector3(3, 1, 1)));
        PrintableMeshTopologyReport disconnectedReport =
            PrintableMeshTopologyValidator.Validate(disconnected);
        Assert.False(disconnectedReport.IsPrintable);
        Assert.Equal(2, disconnectedReport.ConnectedComponentCount);
    }

    [Fact]
    public void PrintableValidator_ReportsInvalidNonFiniteAndDegenerateTriangles()
    {
        Mesh invalid = CreateBox(new Vector3(-1), new Vector3(1));
        invalid.Vertices.Add(new Vector3(float.NaN, 0, 0));
        invalid.Triangles.AddRange([0, 0, 1]);
        invalid.Indices.AddRange([0, 0, 1]);
        invalid.Triangles.AddRange([0, 1, invalid.Vertices.Count]);
        invalid.Indices.AddRange([0, 1, invalid.Vertices.Count]);

        PrintableMeshTopologyReport report = PrintableMeshTopologyValidator.Validate(invalid);

        Assert.False(report.IsPrintable);
        Assert.Equal(1, report.NonFiniteVertexCount);
        Assert.Equal(1, report.DegenerateTriangleCount);
        Assert.Equal(1, report.InvalidIndexCount);
    }

    [Fact]
    public void Union_OverlappingBoxes_IsDeterministicClosedAndVolumeCorrect()
    {
        Mesh left = CreateBox(new Vector3(-1, -1, -1), new Vector3(1, 1, 1));
        Mesh right = CreateBox(new Vector3(0, -1, -1), new Vector3(2, 1, 1));

        MeshBooleanResult first = BspMeshBoolean.Union(left, right);
        MeshBooleanResult second = BspMeshBoolean.Union(left, right);

        Assert.True(first.Succeeded, first.Failure?.ToString());
        Assert.True(second.Succeeded, second.Failure?.ToString());
        Assert.NotNull(first.OutputValidation);
        Assert.True(first.OutputValidation!.IsPrintable, first.OutputValidation.ToDiagnosticText());
        Assert.Equal(12.0, first.OutputValidation.SignedVolumeCubicMillimetres, precision: 5);
        Assert.Equal(first.Mesh!.Vertices, second.Mesh!.Vertices);
        Assert.Equal(first.Mesh.Triangles, second.Mesh.Triangles);
        Assert.Equal(new Vector3(-1, -1, -1), first.OutputValidation.Bounds!.Value.Minimum);
        Assert.Equal(new Vector3(2, 1, 1), first.OutputValidation.Bounds.Value.Maximum);
    }

    [Fact]
    public void Union_GloballyInwardInput_IsNormalizedToPositiveWinding()
    {
        Mesh left = ReverseAllTriangles(
            CreateBox(new Vector3(-1, -1, -1), new Vector3(1, 1, 1)));
        Mesh right = CreateBox(new Vector3(0, -1, -1), new Vector3(2, 1, 1));

        MeshBooleanResult result = BspMeshBoolean.Union(left, right);

        Assert.True(result.Succeeded, result.Failure?.ToString());
        Assert.True(result.LeftInputValidation!.IsPrintable);
        Assert.True(result.OutputValidation!.SignedVolumeCubicMillimetres > 0);
        Assert.Equal(12.0, result.OutputValidation.SignedVolumeCubicMillimetres, precision: 5);
    }

    [Fact]
    public void Intersect_OverlappingBoxes_IsClosedAndVolumeCorrect()
    {
        Mesh left = CreateBox(new Vector3(-2, -2, -2), new Vector3(1, 2, 2));
        Mesh right = CreateBox(new Vector3(0, -1, -1), new Vector3(3, 1, 1));

        MeshBooleanResult result = BspMeshBoolean.Intersect(left, right);

        Assert.True(result.Succeeded, result.Failure?.ToString());
        Assert.NotNull(result.OutputValidation);
        Assert.True(
            result.OutputValidation!.IsPrintable,
            result.OutputValidation.ToDiagnosticText());
        Assert.Equal(4.0, result.OutputValidation.SignedVolumeCubicMillimetres, precision: 5);
        Assert.Equal(new Vector3(0, -1, -1), result.OutputValidation.Bounds!.Value.Minimum);
        Assert.Equal(new Vector3(1, 1, 1), result.OutputValidation.Bounds.Value.Maximum);
    }

    [Fact]
    public void Subtract_ThroughRectangularPrism_IsClosedAndVolumeCorrect()
    {
        Mesh stock = CreateBox(new Vector3(-2, -2, -2), new Vector3(2, 2, 2));
        Mesh cutter = CreateBox(new Vector3(-0.5f, -0.5f, -3), new Vector3(0.5f, 0.5f, 3));

        MeshBooleanResult result = BspMeshBoolean.Subtract(stock, cutter);

        Assert.True(result.Succeeded, result.Failure?.ToString());
        Assert.NotNull(result.OutputValidation);
        Assert.True(result.OutputValidation!.IsPrintable, result.OutputValidation.ToDiagnosticText());
        Assert.Equal(60.0, result.OutputValidation.SignedVolumeCubicMillimetres, precision: 5);
        Assert.Equal(new Vector3(-2), result.OutputValidation.Bounds!.Value.Minimum);
        Assert.Equal(new Vector3(2), result.OutputValidation.Bounds.Value.Maximum);
    }

    [Fact]
    public void Subtract_ThroughPolygonalCylinder_IsClosedAndPreservesExpectedBoreVolume()
    {
        const int segments = 24;
        const float radius = 0.75f;
        Mesh stock = CreateBox(new Vector3(-2, -2, -2), new Vector3(2, 2, 2));
        Mesh cutter = CreateCylinderAlongZ(Vector2.Zero, radius, -3, 3, segments);
        double polygonArea =
            segments * 0.5 * radius * radius * Math.Sin(2.0 * Math.PI / segments);
        double expectedVolume = 64.0 - polygonArea * 4.0;

        MeshBooleanResult result = BspMeshBoolean.Subtract(stock, cutter);

        Assert.True(result.Succeeded, result.Failure?.ToString());
        Assert.NotNull(result.OutputValidation);
        Assert.True(result.OutputValidation!.IsPrintable, result.OutputValidation.ToDiagnosticText());
        Assert.Equal(expectedVolume, result.OutputValidation.SignedVolumeCubicMillimetres, precision: 4);
    }

    [Fact]
    public void InvalidInput_ReturnsStructuredFailure_AndCancellationIsObserved()
    {
        Mesh open = CreateBox(new Vector3(-1), new Vector3(1));
        open.Triangles.RemoveRange(open.Triangles.Count - 3, 3);
        open.Indices.RemoveRange(open.Indices.Count - 3, 3);
        Mesh box = CreateBox(new Vector3(-1), new Vector3(1));

        MeshBooleanResult failed = BspMeshBoolean.Union(open, box);

        Assert.False(failed.Succeeded);
        Assert.Equal(MeshBooleanFailureCodes.InvalidLeftInput, failed.Failure?.Code);
        Assert.NotEmpty(failed.Failure!.Details);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(
            () => BspMeshBoolean.Union(box, box, cancellationToken: cancellation.Token));
    }

    private static Mesh CreateBox(Vector3 minimum, Vector3 maximum)
    {
        Vector3[] vertices =
        [
            new(minimum.X, minimum.Y, minimum.Z),
            new(maximum.X, minimum.Y, minimum.Z),
            new(maximum.X, maximum.Y, minimum.Z),
            new(minimum.X, maximum.Y, minimum.Z),
            new(minimum.X, minimum.Y, maximum.Z),
            new(maximum.X, minimum.Y, maximum.Z),
            new(maximum.X, maximum.Y, maximum.Z),
            new(minimum.X, maximum.Y, maximum.Z)
        ];
        int[] triangles =
        [
            0, 2, 1, 0, 3, 2,
            4, 5, 6, 4, 6, 7,
            0, 1, 5, 0, 5, 4,
            1, 2, 6, 1, 6, 5,
            2, 3, 7, 2, 7, 6,
            3, 0, 4, 3, 4, 7
        ];
        return BuildMesh.CompileFromData(vertices, triangles);
    }

    private static Mesh CreateCylinderAlongZ(
        Vector2 center,
        float radius,
        float minimumZ,
        float maximumZ,
        int segments)
    {
        var vertices = new List<Vector3>(segments * 2 + 2);
        for (int index = 0; index < segments; index++)
        {
            double angle = index * 2.0 * Math.PI / segments;
            float x = center.X + radius * (float)Math.Cos(angle);
            float y = center.Y + radius * (float)Math.Sin(angle);
            vertices.Add(new Vector3(x, y, minimumZ));
        }

        for (int index = 0; index < segments; index++)
        {
            Vector3 bottom = vertices[index];
            vertices.Add(new Vector3(bottom.X, bottom.Y, maximumZ));
        }

        int bottomCenter = vertices.Count;
        vertices.Add(new Vector3(center.X, center.Y, minimumZ));
        int topCenter = vertices.Count;
        vertices.Add(new Vector3(center.X, center.Y, maximumZ));

        var triangles = new List<int>(segments * 12);
        for (int index = 0; index < segments; index++)
        {
            int next = (index + 1) % segments;
            int bottom = index;
            int bottomNext = next;
            int top = index + segments;
            int topNext = next + segments;
            triangles.AddRange([bottomCenter, bottomNext, bottom]);
            triangles.AddRange([topCenter, top, topNext]);
            triangles.AddRange([bottom, bottomNext, topNext]);
            triangles.AddRange([bottom, topNext, top]);
        }

        return BuildMesh.CompileFromData(vertices, triangles);
    }

    private static Mesh Combine(params Mesh[] meshes)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (Mesh mesh in meshes)
        {
            int offset = vertices.Count;
            vertices.AddRange(mesh.Vertices);
            triangles.AddRange(mesh.Triangles.Select(index => index + offset));
        }

        return BuildMesh.CompileFromData(vertices, triangles);
    }

    private static Mesh ExplodeTriangleVertices(Mesh source)
    {
        var vertices = new List<Vector3>(source.Triangles.Count);
        var triangles = new List<int>(source.Triangles.Count);
        foreach (int sourceIndex in source.Triangles)
        {
            triangles.Add(vertices.Count);
            vertices.Add(source.Vertices[sourceIndex]);
        }

        return BuildMesh.CompileFromData(vertices, triangles);
    }

    private static Mesh ReverseAllTriangles(Mesh source)
    {
        var triangles = new List<int>(source.Triangles.Count);
        for (int offset = 0; offset < source.Triangles.Count; offset += 3)
        {
            triangles.Add(source.Triangles[offset]);
            triangles.Add(source.Triangles[offset + 2]);
            triangles.Add(source.Triangles[offset + 1]);
        }

        return BuildMesh.CompileFromData(source.Vertices, triangles);
    }
}
