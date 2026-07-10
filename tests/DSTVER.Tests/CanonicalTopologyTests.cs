using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Tests;

public sealed class CanonicalTopologyTests
{
    [Fact]
    public void ManufacturingDefaults_KeepDimensionalAndDisplayTolerancesIndependent()
    {
        GeometryToleranceContext tolerances = GeometryToleranceContext.ManufacturingDefault;

        Assert.Equal(0.05, tolerances.DimensionalToleranceMillimetres, precision: 12);
        Assert.Equal(0.25, tolerances.DisplayChordToleranceMillimetres, precision: 12);
        Assert.NotEqual(
            tolerances.DimensionalToleranceMillimetres,
            tolerances.DisplayChordToleranceMillimetres);
    }

    [Fact]
    public void CanonicalTopology_CopiesInputsAndUsesSparseTypedIndex()
    {
        var source = new List<TopologyVertex>
        {
            new(new VertexId(42), new Point3D(1.0, 2.0, 3.0))
        };
        var topology = new CanonicalTopology(
            source,
            Array.Empty<TopologyEdge>(),
            Array.Empty<TopologyLoop>(),
            Array.Empty<TopologyFace>(),
            Array.Empty<TopologyFacet>(),
            Array.Empty<TopologyShell>(),
            Array.Empty<TopologySolid>());

        source.Clear();

        TopologyVertex indexed = Assert.Single(topology.Vertices);
        Assert.Equal(new VertexId(42), indexed.Id);
        Assert.True(topology.Index.TryGetVertex(new VertexId(42), out TopologyVertex resolved));
        Assert.Same(indexed, resolved);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<TopologyVertex>)topology.Vertices).Add(
                new TopologyVertex(new VertexId(43), new Point3D(0.0, 0.0, 0.0))));
    }

    [Fact]
    public void CanonicalTopology_RejectsDuplicateElementIdentifiers()
    {
        var duplicateVertices = new[]
        {
            new TopologyVertex(new VertexId(5), new Point3D(0.0, 0.0, 0.0)),
            new TopologyVertex(new VertexId(5), new Point3D(1.0, 0.0, 0.0))
        };

        ArgumentException exception = Assert.Throws<ArgumentException>(() => new CanonicalTopology(
            duplicateVertices,
            Array.Empty<TopologyEdge>(),
            Array.Empty<TopologyLoop>(),
            Array.Empty<TopologyFace>(),
            Array.Empty<TopologyFacet>(),
            Array.Empty<TopologyShell>(),
            Array.Empty<TopologySolid>()));

        Assert.Contains("Duplicate Vertex identifier 5", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_ClosedCuboid_ReportsBoundsVolumeAndSingleComponent()
    {
        CanonicalTopology topology = CreateCuboid(
            new Point3D(10.0, -2.0, 5.0),
            new Vector3D(2.0, 3.0, 4.0));

        TopologyValidationReport report = TopologyValidator.Validate(topology);

        Assert.True(report.IsValid, Describe(report));
        Assert.Empty(report.Issues);
        Assert.Equal(1, report.ConnectedComponentCount);
        Assert.Equal(24.0, report.SignedVolumeCubicMillimetres, precision: 10);
        AxisAlignedBounds3D bounds = Assert.IsType<AxisAlignedBounds3D>(report.Bounds);
        Assert.Equal(new Point3D(10.0, -2.0, 5.0), bounds.Minimum);
        Assert.Equal(new Point3D(12.0, 1.0, 9.0), bounds.Maximum);
        Assert.Equal(new Vector3D(2.0, 3.0, 4.0), bounds.Size);
    }

    [Fact]
    public void Validate_NonFiniteAndMissingVertices_ProducesSourceAwareIssues()
    {
        TopologyParts parts = CreateCuboidParts(default, new Vector3D(1.0, 1.0, 1.0));
        TopologyVertex originalVertex = parts.Vertices[0];
        parts.Vertices[0] = new TopologyVertex(
            originalVertex.Id,
            new Point3D(double.NaN, 0.0, 0.0),
            new TopologyProvenance("BO:line-47", "machining", 47));
        TopologyFacet originalFacet = parts.Facets[1];
        parts.Facets[1] = new TopologyFacet(
            originalFacet.Id,
            originalFacet.OwnerFaceId,
            new VertexId(999),
            originalFacet.B,
            originalFacet.C,
            new TopologyProvenance("AK:line-31", "profile", 31));

        TopologyValidationReport report = TopologyValidator.Validate(parts.ToTopology());

        Assert.False(report.IsValid);
        TopologyValidationIssue coordinateIssue = Assert.Single(report.Issues.Where(
            issue => issue.Code == TopologyValidationCodes.NonFiniteCoordinate));
        Assert.Equal("BO:line-47", coordinateIssue.Provenance?.SourceFeatureId);
        TopologyValidationIssue referenceIssue = Assert.Single(report.Issues.Where(
            issue => issue.Code == TopologyValidationCodes.InvalidReference &&
                     issue.Element == new TopologyElementReference(TopologyElementKind.Facet, originalFacet.Id.Value)));
        Assert.Equal("AK:line-31", referenceIssue.Provenance?.SourceFeatureId);
    }

    [Fact]
    public void Validate_RepeatedAndCollinearFacetVertices_AreDegenerate()
    {
        TopologyParts parts = CreateCuboidParts(default, new Vector3D(1.0, 1.0, 1.0));
        TopologyFacet original = parts.Facets[0];
        parts.Facets[0] = new TopologyFacet(
            original.Id,
            original.OwnerFaceId,
            original.A,
            original.B,
            original.B,
            original.Provenance);

        TopologyValidationReport report = TopologyValidator.Validate(parts.ToTopology());

        Assert.Contains(report.Issues, issue => issue.Code == TopologyValidationCodes.DegenerateFacet);
    }

    [Fact]
    public void Validate_CoincidentEdgeEndpoints_AreDegenerate()
    {
        TopologyParts parts = CreateCuboidParts(default, new Vector3D(1.0, 1.0, 1.0));
        TopologyEdge original = parts.Edges[0];
        parts.Edges[0] = new TopologyEdge(
            original.Id,
            original.StartVertexId,
            original.StartVertexId,
            original.Provenance);

        TopologyValidationReport report = TopologyValidator.Validate(parts.ToTopology());

        Assert.Contains(report.Issues, issue => issue.Code == TopologyValidationCodes.DegenerateEdge);
    }

    [Fact]
    public void Validate_DuplicateFacet_IsRejectedRegardlessOfWinding()
    {
        TopologyParts parts = CreateCuboidParts(default, new Vector3D(1.0, 1.0, 1.0));
        TopologyFacet original = parts.Facets[0];
        parts.Facets.Add(new TopologyFacet(
            new FacetId(1000),
            original.OwnerFaceId,
            original.C,
            original.B,
            original.A,
            original.Provenance));

        TopologyValidationReport report = TopologyValidator.Validate(parts.ToTopology());

        Assert.Contains(report.Issues, issue => issue.Code == TopologyValidationCodes.DuplicateFacet);
    }

    [Fact]
    public void Validate_OpenSurface_ReportsNonManifoldIncidence()
    {
        TopologyParts parts = CreateCuboidParts(default, new Vector3D(1.0, 1.0, 1.0));
        parts.Facets.RemoveAt(0);

        TopologyValidationReport report = TopologyValidator.Validate(parts.ToTopology());

        Assert.Contains(report.Issues, issue => issue.Code == TopologyValidationCodes.NonManifoldEdge);
    }

    [Fact]
    public void Validate_OneReversedFacet_ReportsInconsistentWinding()
    {
        TopologyParts parts = CreateCuboidParts(default, new Vector3D(1.0, 1.0, 1.0));
        TopologyFacet original = parts.Facets[0];
        parts.Facets[0] = new TopologyFacet(
            original.Id,
            original.OwnerFaceId,
            original.A,
            original.C,
            original.B,
            original.Provenance);

        TopologyValidationReport report = TopologyValidator.Validate(parts.ToTopology());

        Assert.Contains(report.Issues, issue => issue.Code == TopologyValidationCodes.InconsistentWinding);
    }

    [Fact]
    public void Validate_InwardClosedSolid_ReportsNonPositiveSignedVolume()
    {
        TopologyParts parts = CreateCuboidParts(default, new Vector3D(1.0, 1.0, 1.0));
        for (int index = 0; index < parts.Facets.Count; index++)
        {
            TopologyFacet facet = parts.Facets[index];
            parts.Facets[index] = new TopologyFacet(
                facet.Id,
                facet.OwnerFaceId,
                facet.A,
                facet.C,
                facet.B,
                facet.Provenance);
        }

        TopologyValidationReport report = TopologyValidator.Validate(parts.ToTopology());

        Assert.Equal(-1.0, report.SignedVolumeCubicMillimetres, precision: 10);
        Assert.DoesNotContain(report.Issues, issue => issue.Code == TopologyValidationCodes.InconsistentWinding);
        Assert.Contains(report.Issues, issue => issue.Code == TopologyValidationCodes.NonPositiveSignedVolume);
    }

    [Fact]
    public void Validate_TwoComponentsDeclaredAsOneShell_ReportsDisconnectedShell()
    {
        TopologyParts first = CreateCuboidParts(default, new Vector3D(1.0, 1.0, 1.0));
        TopologyParts second = CreateCuboidParts(
            new Point3D(3.0, 0.0, 0.0),
            new Vector3D(1.0, 1.0, 1.0),
            idOffset: 100);

        first.Vertices.AddRange(second.Vertices);
        first.Edges.AddRange(second.Edges);
        first.Loops.AddRange(second.Loops);
        first.Faces.AddRange(second.Faces);
        first.Facets.AddRange(second.Facets);
        first.Shells[0] = new TopologyShell(
            first.Shells[0].Id,
            first.Faces.Select(face => face.Id),
            first.Shells[0].Provenance);

        TopologyValidationReport report = TopologyValidator.Validate(first.ToTopology());

        Assert.Equal(2, report.ConnectedComponentCount);
        Assert.Contains(report.Issues, issue => issue.Code == TopologyValidationCodes.DisconnectedShell);
    }

    [Fact]
    public void Validate_CorruptTopology_IsDeterministic()
    {
        TopologyParts parts = CreateCuboidParts(default, new Vector3D(1.0, 1.0, 1.0));
        parts.Facets.RemoveAt(0);
        CanonicalTopology topology = parts.ToTopology();

        TopologyValidationReport first = TopologyValidator.Validate(topology);
        TopologyValidationReport second = TopologyValidator.Validate(topology);

        Assert.Equal(
            first.Issues.Select(issue => (issue.Code, issue.Message, issue.Element)),
            second.Issues.Select(issue => (issue.Code, issue.Message, issue.Element)));
        Assert.Equal(first.SignedVolumeCubicMillimetres, second.SignedVolumeCubicMillimetres);
        Assert.Equal(first.ConnectedComponentCount, second.ConnectedComponentCount);
    }

    private static CanonicalTopology CreateCuboid(Point3D minimum, Vector3D size) =>
        CreateCuboidParts(minimum, size).ToTopology();

    private static TopologyParts CreateCuboidParts(Point3D minimum, Vector3D size, int idOffset = 0)
    {
        Point3D[] points =
        {
            minimum,
            minimum + new Vector3D(size.X, 0.0, 0.0),
            minimum + new Vector3D(size.X, size.Y, 0.0),
            minimum + new Vector3D(0.0, size.Y, 0.0),
            minimum + new Vector3D(0.0, 0.0, size.Z),
            minimum + new Vector3D(size.X, 0.0, size.Z),
            minimum + new Vector3D(size.X, size.Y, size.Z),
            minimum + new Vector3D(0.0, size.Y, size.Z)
        };
        var provenance = new TopologyProvenance($"synthetic-box-{idOffset}", "profile");
        var vertices = points
            .Select((point, index) => new TopologyVertex(new VertexId(idOffset + index), point, provenance))
            .ToList();

        int[][] edgeVertices =
        {
            new[] { 0, 1 }, new[] { 1, 2 }, new[] { 2, 3 }, new[] { 3, 0 },
            new[] { 4, 5 }, new[] { 5, 6 }, new[] { 6, 7 }, new[] { 7, 4 },
            new[] { 0, 4 }, new[] { 1, 5 }, new[] { 2, 6 }, new[] { 3, 7 }
        };
        var edges = edgeVertices
            .Select((pair, index) => new TopologyEdge(
                new EdgeId(idOffset + index),
                new VertexId(idOffset + pair[0]),
                new VertexId(idOffset + pair[1]),
                provenance))
            .ToList();

        int[][] loopVertices =
        {
            new[] { 0, 3, 2, 1 },
            new[] { 4, 5, 6, 7 },
            new[] { 0, 1, 5, 4 },
            new[] { 1, 2, 6, 5 },
            new[] { 2, 3, 7, 6 },
            new[] { 3, 0, 4, 7 }
        };
        var loops = loopVertices
            .Select((ring, index) => new TopologyLoop(
                new LoopId(idOffset + index),
                CreateEdgeUses(ring, edges, idOffset),
                provenance))
            .ToList();
        var faces = Enumerable.Range(0, 6)
            .Select(index => new TopologyFace(
                new FaceId(idOffset + index),
                new LoopId(idOffset + index),
                provenance: provenance))
            .ToList();

        int[][] triangleVertices =
        {
            new[] { 0, 2, 1 }, new[] { 0, 3, 2 },
            new[] { 4, 5, 6 }, new[] { 4, 6, 7 },
            new[] { 0, 1, 5 }, new[] { 0, 5, 4 },
            new[] { 1, 2, 6 }, new[] { 1, 6, 5 },
            new[] { 2, 3, 7 }, new[] { 2, 7, 6 },
            new[] { 3, 0, 4 }, new[] { 3, 4, 7 }
        };
        var facets = triangleVertices
            .Select((triangle, index) => new TopologyFacet(
                new FacetId(idOffset + index),
                new FaceId(idOffset + index / 2),
                new VertexId(idOffset + triangle[0]),
                new VertexId(idOffset + triangle[1]),
                new VertexId(idOffset + triangle[2]),
                provenance))
            .ToList();
        var shells = new List<TopologyShell>
        {
            new(new ShellId(idOffset), faces.Select(face => face.Id), provenance)
        };
        var solids = new List<TopologySolid>
        {
            new(new SolidId(idOffset), shells.Select(shell => shell.Id), provenance)
        };

        return new TopologyParts(vertices, edges, loops, faces, facets, shells, solids);
    }

    private static IEnumerable<OrientedEdgeUse> CreateEdgeUses(
        IReadOnlyList<int> ring,
        IReadOnlyList<TopologyEdge> edges,
        int idOffset)
    {
        for (int index = 0; index < ring.Count; index++)
        {
            VertexId start = new(idOffset + ring[index]);
            VertexId end = new(idOffset + ring[(index + 1) % ring.Count]);
            TopologyEdge edge = Assert.Single(edges.Where(candidate =>
                (candidate.StartVertexId == start && candidate.EndVertexId == end) ||
                (candidate.StartVertexId == end && candidate.EndVertexId == start)));
            yield return new OrientedEdgeUse(edge.Id, edge.StartVertexId != start);
        }
    }

    private static string Describe(TopologyValidationReport report) =>
        string.Join(Environment.NewLine, report.Issues.Select(issue => $"{issue.Code}: {issue.Message}"));

    private sealed record TopologyParts(
        List<TopologyVertex> Vertices,
        List<TopologyEdge> Edges,
        List<TopologyLoop> Loops,
        List<TopologyFace> Faces,
        List<TopologyFacet> Facets,
        List<TopologyShell> Shells,
        List<TopologySolid> Solids)
    {
        public CanonicalTopology ToTopology() => new(
            Vertices,
            Edges,
            Loops,
            Faces,
            Facets,
            Shells,
            Solids);
    }
}
