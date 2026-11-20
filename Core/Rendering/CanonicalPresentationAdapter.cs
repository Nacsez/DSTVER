using System.Collections.Immutable;
using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Canonical;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Core.Rendering;

/// <summary>
/// One-way presentation adapter from validated canonical topology. It never reconstructs
/// manufacturing ownership from triangle adjacency: visible manufacturing lines come only
/// from the canonical semantic-edge collection.
/// </summary>
public sealed record CanonicalPresentationSnapshot(
    Mesh SurfaceMesh,
    ImmutableArray<Polyline3> SemanticEdgeOverlays);

public static class CanonicalPresentationAdapter
{
    public static CanonicalPresentationSnapshot Create(CanonicalSolidBuildResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        CanonicalTopology topology = result.Topology ??
            throw new ArgumentException("Canonical presentation requires topology.", nameof(result));
        if (result.Validation?.IsValid != true)
        {
            throw new ArgumentException("Invalid canonical topology cannot enter presentation.", nameof(result));
        }

        TopologyVertex[] orderedVertices = topology.Vertices
            .OrderBy(vertex => vertex.Id.Value)
            .ToArray();
        var displayIndexByVertexId = new Dictionary<VertexId, int>();
        var positions = new List<Vector3>(orderedVertices.Length);
        foreach (TopologyVertex vertex in orderedVertices)
        {
            Vector3 displayPoint = ToDisplayPoint(vertex.Position, $"vertex {vertex.Id}");
            displayIndexByVertexId.Add(vertex.Id, positions.Count);
            positions.Add(displayPoint);
        }

        var triangleIndices = new List<int>(topology.Facets.Count * 3);
        foreach (TopologyFacet facet in topology.Facets.OrderBy(facet => facet.Id.Value))
        {
            triangleIndices.Add(ResolveIndex(displayIndexByVertexId, facet.A, facet.Id));
            triangleIndices.Add(ResolveIndex(displayIndexByVertexId, facet.B, facet.Id));
            triangleIndices.Add(ResolveIndex(displayIndexByVertexId, facet.C, facet.Id));
        }

        Mesh mesh = BuildMesh.CompileFromData(positions, triangleIndices);
        ImmutableArray<Polyline3> overlays = result.SemanticEdges
            .OrderBy(edge => edge.SemanticEdgeId, StringComparer.Ordinal)
            .Select(ToOverlay)
            .ToImmutableArray();
        return new CanonicalPresentationSnapshot(mesh, overlays);
    }

    private static Polyline3 ToOverlay(CanonicalSemanticEdge edge)
    {
        if (edge.Curve is not CanonicalLine3D line)
        {
            throw new NotSupportedException(
                $"Canonical display curve '{edge.Curve.GetType().Name}' is not implemented for edge {edge.SemanticEdgeId}.");
        }

        return new Polyline3
        {
            SourceLine = edge.SourceSpans.Length == 1 && edge.SourceSpans[0].StartLine == edge.SourceSpans[0].EndLine
                ? edge.SourceSpans[0].StartLine : 0,
            Points =
            [
                ToDisplayPoint(line.Start, $"semantic edge {edge.SemanticEdgeId}"),
                ToDisplayPoint(line.End, $"semantic edge {edge.SemanticEdgeId}")
            ],
            Closed = false
        };
    }

    private static int ResolveIndex(
        IReadOnlyDictionary<VertexId, int> indices,
        VertexId vertexId,
        FacetId facetId)
    {
        if (!indices.TryGetValue(vertexId, out int index))
        {
            throw new InvalidDataException($"Facet {facetId} references missing vertex {vertexId}.");
        }

        return index;
    }

    private static Vector3 ToDisplayPoint(Point3D point, string owner)
    {
        var converted = new Vector3((float)point.X, (float)point.Y, (float)point.Z);
        if (!float.IsFinite(converted.X) || !float.IsFinite(converted.Y) || !float.IsFinite(converted.Z))
        {
            throw new InvalidDataException($"Canonical {owner} is outside the finite display-float range.");
        }

        return converted;
    }
}
