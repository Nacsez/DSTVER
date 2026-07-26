using System.Collections.Immutable;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry.Topology;
using DSTVER.Core.Semantics;

namespace DSTVER.Core.Geometry.Canonical;

internal sealed record PlateDefinition(
    double NominalLengthMm,
    double NominalHeightMm,
    double ThicknessMm,
    double SourceMinimumX,
    double SourceMaximumX,
    double SourceMinimumY,
    double SourceMaximumY)
{
    public double SourceWidthMm => SourceMaximumX - SourceMinimumX;

    public double SourceHeightMm => SourceMaximumY - SourceMinimumY;

    public Point3D WorldMinimum => new(
        SourceMinimumX - NominalLengthMm * 0.5,
        SourceMinimumY - NominalHeightMm * 0.5,
        -ThicknessMm * 0.5);

    public Point3D WorldMaximum => new(
        SourceMaximumX - NominalLengthMm * 0.5,
        SourceMaximumY - NominalHeightMm * 0.5,
        ThicknessMm * 0.5);
}

internal sealed record RectangularBTopologyBuild(
    CanonicalTopology Topology,
    ImmutableArray<CanonicalSemanticEdge> SemanticEdges,
    ImmutableDictionary<string, ImmutableArray<string>> GeometryResultIdsByFeature);

internal static class RectangularBTopologyBuilder
{
    private static readonly string[] SideNames = ["bottom", "right", "top", "left"];

    public static RectangularBTopologyBuild Build(
        PlateDefinition plate,
        IReadOnlyDictionary<int, ContourSourceFeature>? contourOwnership = null,
        ContourSourceFeature? explicitClosure = null)
    {
        Point3D minimum = plate.WorldMinimum;
        Point3D maximum = plate.WorldMaximum;
        Point3D[] points =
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

        var stockProvenance = new TopologyProvenance("B-STOCK", "profile-stock", 10);
        var vertices = points
            .Select((point, index) => new TopologyVertex(new VertexId(index), point, stockProvenance))
            .ToArray();

        int[][] edgeVertices =
        [
            [0, 1], [1, 2], [2, 3], [3, 0],
            [4, 5], [5, 6], [6, 7], [7, 4],
            [0, 4], [1, 5], [2, 6], [3, 7]
        ];
        var edges = new TopologyEdge[edgeVertices.Length];
        var semanticEdges = ImmutableArray.CreateBuilder<CanonicalSemanticEdge>(edgeVertices.Length);
        var resultsByFeature = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        for (int index = 0; index < edgeVertices.Length; index++)
        {
            int side = index < 8 ? index % 4 : -1;
            ContourSourceFeature? owner = side >= 0 && contourOwnership is not null &&
                                                  contourOwnership.TryGetValue(side, out ContourSourceFeature? found)
                ? found
                : null;
            string featureId = owner?.FeatureId ?? "B-STOCK";
            string semanticId = SemanticEdgeId(index);
            var provenance = new TopologyProvenance(
                featureId,
                owner is null ? "profile-boundary" : "outer-contour-boundary",
                owner?.SourceRow.LineNumber ?? 10);
            int startIndex = edgeVertices[index][0];
            int endIndex = edgeVertices[index][1];
            edges[index] = new TopologyEdge(
                new EdgeId(index),
                new VertexId(startIndex),
                new VertexId(endIndex),
                provenance);
            ImmutableArray<SourceSpan> sourceSpans = owner is null
                ? [new SourceSpan(10, 1, 15, 1)]
                : [owner.SourceRow.Span];
            semanticEdges.Add(new CanonicalSemanticEdge(
                semanticId,
                new EdgeId(index),
                featureId,
                sourceSpans,
                CanonicalSemanticEdgeCategory.ProfileBoundary,
                new CanonicalLine3D(points[startIndex], points[endIndex]),
                provenance));
            if (owner is not null)
            {
                AddResult(resultsByFeature, owner.FeatureId, semanticId);
            }
        }

        int[][] loopVertices =
        [
            [0, 3, 2, 1],
            [4, 5, 6, 7],
            [0, 1, 5, 4],
            [1, 2, 6, 5],
            [2, 3, 7, 6],
            [3, 0, 4, 7]
        ];
        TopologyProvenance[] faceProvenance =
        [
            new("B-FACE-h", "profile-face-behind", 10),
            new("B-FACE-v", "profile-face-front", 10),
            new("B-FACE-u", "profile-face-bottom", 10),
            new("B-FACE-end", "profile-face-end", 10),
            new("B-FACE-o", "profile-face-top", 10),
            new("B-FACE-start", "profile-face-start", 10)
        ];
        if (contourOwnership is not null)
        {
            for (int side = 0; side < 4; side++)
            {
                if (!contourOwnership.TryGetValue(side, out ContourSourceFeature? owner))
                {
                    continue;
                }

                faceProvenance[side + 2] = new TopologyProvenance(
                    owner.FeatureId,
                    "outer-contour-side-face",
                    owner.SourceRow.LineNumber);
                AddResult(resultsByFeature, owner.FeatureId, $"face:B.side.{SideNames[side]}");
            }
        }

        var loops = loopVertices
            .Select((ring, index) => new TopologyLoop(
                new LoopId(index),
                CreateEdgeUses(ring, edges),
                faceProvenance[index]))
            .ToArray();
        var faces = Enumerable.Range(0, 6)
            .Select(index => new TopologyFace(
                new FaceId(index),
                new LoopId(index),
                provenance: faceProvenance[index]))
            .ToArray();

        int[][] triangleVertices =
        [
            [0, 2, 1], [0, 3, 2],
            [4, 5, 6], [4, 6, 7],
            [0, 1, 5], [0, 5, 4],
            [1, 2, 6], [1, 6, 5],
            [2, 3, 7], [2, 7, 6],
            [3, 0, 4], [3, 4, 7]
        ];
        var facets = triangleVertices
            .Select((triangle, index) => new TopologyFacet(
                new FacetId(index),
                new FaceId(index / 2),
                new VertexId(triangle[0]),
                new VertexId(triangle[1]),
                new VertexId(triangle[2]),
                faceProvenance[index / 2]))
            .ToArray();
        TopologyFace[] faceArray = faces;
        var shell = new TopologyShell(
            new ShellId(0),
            faceArray.Select(face => face.Id),
            stockProvenance);
        var solid = new TopologySolid(new SolidId(0), [shell.Id], stockProvenance);
        var topology = new CanonicalTopology(vertices, edges, loops, faces, facets, [shell], [solid]);

        if (explicitClosure is not null)
        {
            AddResult(resultsByFeature, explicitClosure.FeatureId, "loop:B.outer.front");
            AddResult(resultsByFeature, explicitClosure.FeatureId, "loop:B.outer.behind");
        }

        ImmutableDictionary<string, ImmutableArray<string>> immutableResults = resultsByFeature
            .ToImmutableDictionary(
                pair => pair.Key,
                pair => pair.Value.Distinct(StringComparer.Ordinal).ToImmutableArray(),
                StringComparer.Ordinal);
        return new RectangularBTopologyBuild(topology, semanticEdges.ToImmutable(), immutableResults);
    }

    private static IEnumerable<OrientedEdgeUse> CreateEdgeUses(
        IReadOnlyList<int> ring,
        IReadOnlyList<TopologyEdge> edges)
    {
        for (int index = 0; index < ring.Count; index++)
        {
            VertexId start = new(ring[index]);
            VertexId end = new(ring[(index + 1) % ring.Count]);
            TopologyEdge edge = edges.Single(candidate =>
                (candidate.StartVertexId == start && candidate.EndVertexId == end) ||
                (candidate.StartVertexId == end && candidate.EndVertexId == start));
            yield return new OrientedEdgeUse(edge.Id, edge.StartVertexId != start);
        }
    }

    private static string SemanticEdgeId(int index)
    {
        if (index < 4)
        {
            return $"B.profile.h.{SideNames[index]}";
        }

        if (index < 8)
        {
            return $"B.profile.v.{SideNames[index - 4]}";
        }

        return index switch
        {
            8 => "B.profile.depth.minimum-x-minimum-y",
            9 => "B.profile.depth.maximum-x-minimum-y",
            10 => "B.profile.depth.maximum-x-maximum-y",
            _ => "B.profile.depth.minimum-x-maximum-y"
        };
    }

    private static void AddResult(
        IDictionary<string, List<string>> resultsByFeature,
        string featureId,
        string resultId)
    {
        if (!resultsByFeature.TryGetValue(featureId, out List<string>? results))
        {
            results = [];
            resultsByFeature.Add(featureId, results);
        }

        results.Add(resultId);
    }
}
