using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Core.Geometry.Canonical;

public sealed record CanonicalBuildCacheKey
{
    public CanonicalBuildCacheKey(
        string sourceSha256,
        string semanticModelVersion,
        string geometryAlgorithmVersion,
        string optionsFingerprint)
    {
        SourceSha256 = RequireSha256(sourceSha256, nameof(sourceSha256));
        SemanticModelVersion = RequireText(semanticModelVersion, nameof(semanticModelVersion));
        GeometryAlgorithmVersion = RequireText(geometryAlgorithmVersion, nameof(geometryAlgorithmVersion));
        OptionsFingerprint = RequireSha256(optionsFingerprint, nameof(optionsFingerprint));
        StableKeySha256 = HashText(string.Join(
            "\n",
            SourceSha256,
            SemanticModelVersion,
            GeometryAlgorithmVersion,
            OptionsFingerprint));
    }

    public string SourceSha256 { get; }

    public string SemanticModelVersion { get; }

    public string GeometryAlgorithmVersion { get; }

    public string OptionsFingerprint { get; }

    public string StableKeySha256 { get; }

    public static CanonicalBuildCacheKey Create(
        string sourceSha256,
        string semanticModelVersion,
        string geometryAlgorithmVersion,
        CanonicalBuildOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new CanonicalBuildCacheKey(
            sourceSha256,
            semanticModelVersion,
            geometryAlgorithmVersion,
            ComputeOptionsFingerprint(options));
    }

    public static string ComputeOptionsFingerprint(CanonicalBuildOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        GeometryToleranceContext tolerance = options.Tolerances;
        string normalized = string.Join(
            "|",
            $"curveSegments={options.MinimumCurveSegments.ToString(CultureInfo.InvariantCulture)}",
            $"dimension={R(tolerance.DimensionalToleranceMillimetres)}",
            $"displayChord={R(tolerance.DisplayChordToleranceMillimetres)}",
            $"edge={R(tolerance.DegenerateEdgeLengthMillimetres)}",
            $"facetArea={R(tolerance.DegenerateFacetAreaSquareMillimetres)}",
            $"volume={R(tolerance.SignedVolumeToleranceCubicMillimetres)}");
        return HashText(normalized);
    }

    internal static string HashText(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    internal static string RequireSha256(string? value, string parameterName)
    {
        if (value is not { Length: 64 } || !value.All(Uri.IsHexDigit))
        {
            throw new ArgumentException("A 64-character SHA-256 hexadecimal value is required.", parameterName);
        }

        return value.ToLowerInvariant();
    }

    private static string RequireText(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A stable identity value is required.", parameterName);
        }

        return value.Trim();
    }

    private static string R(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}

public sealed record CanonicalGeometryIdentity
{
    public CanonicalGeometryIdentity(CanonicalBuildCacheKey cacheKey, string? geometrySha256)
    {
        CacheKey = cacheKey ?? throw new ArgumentNullException(nameof(cacheKey));
        GeometrySha256 = geometrySha256 is null
            ? null
            : CanonicalBuildCacheKey.RequireSha256(geometrySha256, nameof(geometrySha256));
    }

    public CanonicalBuildCacheKey CacheKey { get; }

    public string? GeometrySha256 { get; }
}

internal static class CanonicalGeometryHasher
{
    public static string Compute(
        CanonicalTopology topology,
        IEnumerable<CanonicalSemanticEdge> semanticEdges)
    {
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(semanticEdges);
        var builder = new StringBuilder();

        foreach (TopologyVertex vertex in topology.Vertices.OrderBy(vertex => vertex.Id.Value))
        {
            Append(builder, "V", vertex.Id.Value, vertex.Position.X, vertex.Position.Y, vertex.Position.Z, vertex.Provenance);
        }

        foreach (TopologyEdge edge in topology.Edges.OrderBy(edge => edge.Id.Value))
        {
            Append(builder, "E", edge.Id.Value, edge.StartVertexId.Value, edge.EndVertexId.Value, edge.Provenance);
        }

        foreach (TopologyLoop loop in topology.Loops.OrderBy(loop => loop.Id.Value))
        {
            builder.Append("L|").Append(loop.Id.Value).Append('|');
            foreach (OrientedEdgeUse use in loop.EdgeUses)
            {
                builder.Append(use.EdgeId.Value).Append(':').Append(use.IsReversed ? '1' : '0').Append(',');
            }

            AppendProvenance(builder, loop.Provenance);
        }

        foreach (TopologyFace face in topology.Faces.OrderBy(face => face.Id.Value))
        {
            builder.Append("F|").Append(face.Id.Value).Append('|').Append(face.OuterLoopId.Value).Append('|');
            foreach (LoopId loopId in face.InnerLoopIds)
            {
                builder.Append(loopId.Value).Append(',');
            }

            AppendProvenance(builder, face.Provenance);
        }

        foreach (TopologyFacet facet in topology.Facets.OrderBy(facet => facet.Id.Value))
        {
            Append(
                builder,
                "T",
                facet.Id.Value,
                facet.OwnerFaceId.Value,
                facet.A.Value,
                facet.B.Value,
                facet.C.Value,
                facet.Provenance);
        }

        foreach (TopologyShell shell in topology.Shells.OrderBy(shell => shell.Id.Value))
        {
            builder.Append("H|").Append(shell.Id.Value).Append('|');
            foreach (FaceId faceId in shell.FaceIds)
            {
                builder.Append(faceId.Value).Append(',');
            }

            AppendProvenance(builder, shell.Provenance);
        }

        foreach (TopologySolid solid in topology.Solids.OrderBy(solid => solid.Id.Value))
        {
            builder.Append("S|").Append(solid.Id.Value).Append('|');
            foreach (ShellId shellId in solid.ShellIds)
            {
                builder.Append(shellId.Value).Append(',');
            }

            AppendProvenance(builder, solid.Provenance);
        }

        foreach (CanonicalSemanticEdge edge in semanticEdges.OrderBy(edge => edge.SemanticEdgeId, StringComparer.Ordinal))
        {
            builder.Append("SE|")
                .Append(edge.SemanticEdgeId).Append('|')
                .Append(edge.TopologyEdgeId.Value).Append('|')
                .Append(edge.FeatureId).Append('|')
                .Append((int)edge.Category).Append('|');
            if (edge.Curve is CanonicalLine3D line)
            {
                builder.Append(R(line.Start.X)).Append(',').Append(R(line.Start.Y)).Append(',').Append(R(line.Start.Z))
                    .Append('|')
                    .Append(R(line.End.X)).Append(',').Append(R(line.End.Y)).Append(',').Append(R(line.End.Z));
            }

            AppendProvenance(builder, edge.Provenance);
        }

        return CanonicalBuildCacheKey.HashText(builder.ToString());
    }

    private static void Append(
        StringBuilder builder,
        string kind,
        int id,
        double x,
        double y,
        double z,
        TopologyProvenance provenance)
    {
        builder.Append(kind).Append('|').Append(id).Append('|')
            .Append(R(x)).Append('|').Append(R(y)).Append('|').Append(R(z));
        AppendProvenance(builder, provenance);
    }

    private static void Append(
        StringBuilder builder,
        string kind,
        int id,
        int first,
        int second,
        TopologyProvenance provenance)
    {
        builder.Append(kind).Append('|').Append(id).Append('|').Append(first).Append('|').Append(second);
        AppendProvenance(builder, provenance);
    }

    private static void Append(
        StringBuilder builder,
        string kind,
        int id,
        int owner,
        int a,
        int b,
        int c,
        TopologyProvenance provenance)
    {
        builder.Append(kind).Append('|').Append(id).Append('|').Append(owner).Append('|')
            .Append(a).Append('|').Append(b).Append('|').Append(c);
        AppendProvenance(builder, provenance);
    }

    private static void AppendProvenance(StringBuilder builder, TopologyProvenance provenance)
    {
        builder.Append('|')
            .Append(provenance.SourceFeatureId ?? string.Empty).Append('|')
            .Append(provenance.SemanticRole).Append('|')
            .Append(provenance.SourceLine?.ToString(CultureInfo.InvariantCulture) ?? string.Empty)
            .Append('\n');
    }

    private static string R(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
