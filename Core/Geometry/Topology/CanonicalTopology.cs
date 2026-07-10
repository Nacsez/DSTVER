using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace DSTVER.Core.Geometry.Topology;

public sealed record TopologyVertex
{
    public TopologyVertex(VertexId id, Point3D position, TopologyProvenance? provenance = null)
    {
        Id = id;
        Position = position;
        Provenance = provenance ?? TopologyProvenance.Generated;
    }

    public VertexId Id { get; }

    public Point3D Position { get; }

    public TopologyProvenance Provenance { get; }
}

public sealed record TopologyEdge
{
    public TopologyEdge(
        EdgeId id,
        VertexId startVertexId,
        VertexId endVertexId,
        TopologyProvenance? provenance = null)
    {
        Id = id;
        StartVertexId = startVertexId;
        EndVertexId = endVertexId;
        Provenance = provenance ?? TopologyProvenance.Generated;
    }

    public EdgeId Id { get; }

    public VertexId StartVertexId { get; }

    public VertexId EndVertexId { get; }

    public TopologyProvenance Provenance { get; }
}

/// <summary>An edge reference carrying its direction in a particular loop.</summary>
public readonly record struct OrientedEdgeUse(EdgeId EdgeId, bool IsReversed = false);

public sealed class TopologyLoop
{
    private readonly ReadOnlyCollection<OrientedEdgeUse> edgeUses;

    public TopologyLoop(
        LoopId id,
        IEnumerable<OrientedEdgeUse> edgeUses,
        TopologyProvenance? provenance = null)
    {
        ArgumentNullException.ThrowIfNull(edgeUses);

        Id = id;
        this.edgeUses = Array.AsReadOnly(edgeUses.ToArray());
        Provenance = provenance ?? TopologyProvenance.Generated;
    }

    public LoopId Id { get; }

    public IReadOnlyList<OrientedEdgeUse> EdgeUses => edgeUses;

    public TopologyProvenance Provenance { get; }
}

/// <summary>
/// A deterministic triangulation facet. It is owned by exactly one canonical face;
/// the face remains the semantic surface while facets support validation and display.
/// </summary>
public sealed record TopologyFacet
{
    public TopologyFacet(
        FacetId id,
        FaceId ownerFaceId,
        VertexId a,
        VertexId b,
        VertexId c,
        TopologyProvenance? provenance = null)
    {
        Id = id;
        OwnerFaceId = ownerFaceId;
        A = a;
        B = b;
        C = c;
        Provenance = provenance ?? TopologyProvenance.Generated;
    }

    public FacetId Id { get; }

    public FaceId OwnerFaceId { get; }

    public VertexId A { get; }

    public VertexId B { get; }

    public VertexId C { get; }

    public TopologyProvenance Provenance { get; }
}

public sealed class TopologyFace
{
    private readonly ReadOnlyCollection<LoopId> innerLoopIds;

    public TopologyFace(
        FaceId id,
        LoopId outerLoopId,
        IEnumerable<LoopId>? innerLoopIds = null,
        TopologyProvenance? provenance = null)
    {
        Id = id;
        OuterLoopId = outerLoopId;
        this.innerLoopIds = Array.AsReadOnly((innerLoopIds ?? Array.Empty<LoopId>()).ToArray());
        Provenance = provenance ?? TopologyProvenance.Generated;
    }

    public FaceId Id { get; }

    public LoopId OuterLoopId { get; }

    public IReadOnlyList<LoopId> InnerLoopIds => innerLoopIds;

    public TopologyProvenance Provenance { get; }
}

public sealed class TopologyShell
{
    private readonly ReadOnlyCollection<FaceId> faceIds;

    public TopologyShell(
        ShellId id,
        IEnumerable<FaceId> faceIds,
        TopologyProvenance? provenance = null)
    {
        ArgumentNullException.ThrowIfNull(faceIds);

        Id = id;
        this.faceIds = Array.AsReadOnly(faceIds.ToArray());
        Provenance = provenance ?? TopologyProvenance.Generated;
    }

    public ShellId Id { get; }

    public IReadOnlyList<FaceId> FaceIds => faceIds;

    public TopologyProvenance Provenance { get; }
}

public sealed class TopologySolid
{
    private readonly ReadOnlyCollection<ShellId> shellIds;

    public TopologySolid(
        SolidId id,
        IEnumerable<ShellId> shellIds,
        TopologyProvenance? provenance = null)
    {
        ArgumentNullException.ThrowIfNull(shellIds);

        Id = id;
        this.shellIds = Array.AsReadOnly(shellIds.ToArray());
        Provenance = provenance ?? TopologyProvenance.Generated;
    }

    public SolidId Id { get; }

    public IReadOnlyList<ShellId> ShellIds => shellIds;

    public TopologyProvenance Provenance { get; }
}

/// <summary>
/// Immutable double-precision canonical topology. All references are stable typed
/// identifiers resolved by the single <see cref="Index"/> authority.
/// </summary>
public sealed class CanonicalTopology
{
    public CanonicalTopology(
        IEnumerable<TopologyVertex> vertices,
        IEnumerable<TopologyEdge> edges,
        IEnumerable<TopologyLoop> loops,
        IEnumerable<TopologyFace> faces,
        IEnumerable<TopologyFacet> facets,
        IEnumerable<TopologyShell> shells,
        IEnumerable<TopologySolid> solids)
    {
        Vertices = Copy(vertices, nameof(vertices));
        Edges = Copy(edges, nameof(edges));
        Loops = Copy(loops, nameof(loops));
        Faces = Copy(faces, nameof(faces));
        Facets = Copy(facets, nameof(facets));
        Shells = Copy(shells, nameof(shells));
        Solids = Copy(solids, nameof(solids));
        Index = new TopologyIndex(this);
    }

    public IReadOnlyList<TopologyVertex> Vertices { get; }

    public IReadOnlyList<TopologyEdge> Edges { get; }

    public IReadOnlyList<TopologyLoop> Loops { get; }

    public IReadOnlyList<TopologyFace> Faces { get; }

    public IReadOnlyList<TopologyFacet> Facets { get; }

    public IReadOnlyList<TopologyShell> Shells { get; }

    public IReadOnlyList<TopologySolid> Solids { get; }

    public TopologyIndex Index { get; }

    private static IReadOnlyList<T> Copy<T>(IEnumerable<T> values, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(values, parameterName);
        return Array.AsReadOnly(values.ToArray());
    }
}

/// <summary>
/// The only identifier-to-element index for a <see cref="CanonicalTopology"/>.
/// Duplicate or negative element identifiers are rejected at the construction boundary.
/// References to absent identifiers remain representable so validation can fail closed.
/// </summary>
public sealed class TopologyIndex
{
    private readonly IReadOnlyDictionary<VertexId, TopologyVertex> vertices;
    private readonly IReadOnlyDictionary<EdgeId, TopologyEdge> edges;
    private readonly IReadOnlyDictionary<LoopId, TopologyLoop> loops;
    private readonly IReadOnlyDictionary<FaceId, TopologyFace> faces;
    private readonly IReadOnlyDictionary<FacetId, TopologyFacet> facets;
    private readonly IReadOnlyDictionary<ShellId, TopologyShell> shells;
    private readonly IReadOnlyDictionary<SolidId, TopologySolid> solids;

    internal TopologyIndex(CanonicalTopology topology)
    {
        vertices = Build(topology.Vertices, vertex => vertex.Id, id => id.Value, TopologyElementKind.Vertex);
        edges = Build(topology.Edges, edge => edge.Id, id => id.Value, TopologyElementKind.Edge);
        loops = Build(topology.Loops, loop => loop.Id, id => id.Value, TopologyElementKind.Loop);
        faces = Build(topology.Faces, face => face.Id, id => id.Value, TopologyElementKind.Face);
        facets = Build(topology.Facets, facet => facet.Id, id => id.Value, TopologyElementKind.Facet);
        shells = Build(topology.Shells, shell => shell.Id, id => id.Value, TopologyElementKind.Shell);
        solids = Build(topology.Solids, solid => solid.Id, id => id.Value, TopologyElementKind.Solid);
    }

    public bool TryGetVertex(VertexId id, out TopologyVertex vertex) => vertices.TryGetValue(id, out vertex!);

    public bool TryGetEdge(EdgeId id, out TopologyEdge edge) => edges.TryGetValue(id, out edge!);

    public bool TryGetLoop(LoopId id, out TopologyLoop loop) => loops.TryGetValue(id, out loop!);

    public bool TryGetFace(FaceId id, out TopologyFace face) => faces.TryGetValue(id, out face!);

    public bool TryGetFacet(FacetId id, out TopologyFacet facet) => facets.TryGetValue(id, out facet!);

    public bool TryGetShell(ShellId id, out TopologyShell shell) => shells.TryGetValue(id, out shell!);

    public bool TryGetSolid(SolidId id, out TopologySolid solid) => solids.TryGetValue(id, out solid!);

    private static IReadOnlyDictionary<TId, TElement> Build<TElement, TId>(
        IEnumerable<TElement> elements,
        Func<TElement, TId> idSelector,
        Func<TId, int> valueSelector,
        TopologyElementKind kind)
        where TId : notnull
    {
        var result = new Dictionary<TId, TElement>();
        foreach (TElement element in elements)
        {
            TId id = idSelector(element);
            int value = valueSelector(id);
            if (value < 0)
            {
                throw new ArgumentException($"{kind} identifier {value} must be non-negative.", nameof(elements));
            }

            if (!result.TryAdd(id, element))
            {
                throw new ArgumentException($"Duplicate {kind} identifier {value}.", nameof(elements));
            }
        }

        return new ReadOnlyDictionary<TId, TElement>(result);
    }
}
