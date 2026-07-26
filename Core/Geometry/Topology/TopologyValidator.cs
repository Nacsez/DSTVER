using System;
using System.Collections.Generic;
using System.Linq;

namespace DSTVER.Core.Geometry.Topology;

/// <summary>
/// Deterministic fail-closed validation for canonical indexed triangle topology.
/// Semantic edges/loops are validated independently from triangulation diagonals.
/// </summary>
public static class TopologyValidator
{
    public static TopologyValidationReport Validate(
        CanonicalTopology topology,
        GeometryToleranceContext? tolerances = null)
    {
        ArgumentNullException.ThrowIfNull(topology);

        GeometryToleranceContext context = tolerances ?? GeometryToleranceContext.ManufacturingDefault;
        var issues = new List<TopologyValidationIssue>();

        if (topology.Vertices.Count == 0 || topology.Facets.Count == 0)
        {
            issues.Add(new TopologyValidationIssue(
                TopologyValidationCodes.EmptyTopology,
                TopologyValidationSeverity.Error,
                "Canonical topology must contain at least one vertex and one facet."));
        }

        AxisAlignedBounds3D? bounds = ValidateVerticesAndCalculateBounds(topology, issues);
        ValidateEdges(topology, context, issues);
        ValidateLoops(topology, issues);

        OwnershipMaps ownership = ValidateOwnership(topology, issues);
        SurfaceAnalysis surface = ValidateFacets(topology, context, issues);
        int componentCount = CalculateComponentCount(surface.Facets, surface.Adjacency);
        ValidateShellConnectivity(topology, surface, issues);

        double signedVolume = CalculateSignedVolume(topology, surface.Facets, bounds);
        ValidateSolidVolumes(topology, surface.Facets, ownership, context, issues);

        return new TopologyValidationReport(
            issues,
            context,
            bounds,
            signedVolume,
            componentCount);
    }

    private static AxisAlignedBounds3D? ValidateVerticesAndCalculateBounds(
        CanonicalTopology topology,
        ICollection<TopologyValidationIssue> issues)
    {
        double minX = double.PositiveInfinity;
        double minY = double.PositiveInfinity;
        double minZ = double.PositiveInfinity;
        double maxX = double.NegativeInfinity;
        double maxY = double.NegativeInfinity;
        double maxZ = double.NegativeInfinity;
        bool foundFinite = false;

        foreach (TopologyVertex vertex in topology.Vertices)
        {
            Point3D point = vertex.Position;
            if (!point.IsFinite)
            {
                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.NonFiniteCoordinate,
                    TopologyValidationSeverity.Error,
                    $"Vertex {vertex.Id} contains a non-finite coordinate.",
                    Reference(vertex.Id),
                    vertex.Provenance));
                continue;
            }

            foundFinite = true;
            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            minZ = Math.Min(minZ, point.Z);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
            maxZ = Math.Max(maxZ, point.Z);
        }

        return foundFinite
            ? new AxisAlignedBounds3D(new Point3D(minX, minY, minZ), new Point3D(maxX, maxY, maxZ))
            : null;
    }

    private static void ValidateEdges(
        CanonicalTopology topology,
        GeometryToleranceContext tolerances,
        ICollection<TopologyValidationIssue> issues)
    {
        double minimumLengthSquared =
            tolerances.DegenerateEdgeLengthMillimetres * tolerances.DegenerateEdgeLengthMillimetres;

        foreach (TopologyEdge edge in topology.Edges)
        {
            bool hasStart = topology.Index.TryGetVertex(edge.StartVertexId, out TopologyVertex start);
            bool hasEnd = topology.Index.TryGetVertex(edge.EndVertexId, out TopologyVertex end);

            if (!hasStart)
            {
                AddInvalidReference(issues, edge.Id, edge.StartVertexId, edge.Provenance);
            }

            if (!hasEnd)
            {
                AddInvalidReference(issues, edge.Id, edge.EndVertexId, edge.Provenance);
            }

            if (!hasStart || !hasEnd)
            {
                continue;
            }

            Vector3D delta = end.Position - start.Position;
            if (edge.StartVertexId == edge.EndVertexId ||
                (delta.IsFinite && delta.LengthSquared <= minimumLengthSquared))
            {
                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.DegenerateEdge,
                    TopologyValidationSeverity.Error,
                    $"Edge {edge.Id} has coincident endpoints {edge.StartVertexId} and {edge.EndVertexId}.",
                    Reference(edge.Id),
                    edge.Provenance));
            }
        }
    }

    private static void ValidateLoops(
        CanonicalTopology topology,
        ICollection<TopologyValidationIssue> issues)
    {
        foreach (TopologyLoop loop in topology.Loops)
        {
            if (loop.EdgeUses.Count < 3 || loop.EdgeUses.Select(use => use.EdgeId).Distinct().Count() < 3)
            {
                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.DegenerateLoop,
                    TopologyValidationSeverity.Error,
                    $"Loop {loop.Id} must contain at least three distinct edge uses; actual use count is {loop.EdgeUses.Count}.",
                    Reference(loop.Id),
                    loop.Provenance));
            }

            var orientedEdges = new List<(VertexId Start, VertexId End)>();
            foreach (OrientedEdgeUse use in loop.EdgeUses)
            {
                if (!topology.Index.TryGetEdge(use.EdgeId, out TopologyEdge edge))
                {
                    issues.Add(new TopologyValidationIssue(
                        TopologyValidationCodes.InvalidReference,
                        TopologyValidationSeverity.Error,
                        $"Loop {loop.Id} references missing edge {use.EdgeId}.",
                        Reference(loop.Id),
                        loop.Provenance));
                    continue;
                }

                orientedEdges.Add(use.IsReversed
                    ? (edge.EndVertexId, edge.StartVertexId)
                    : (edge.StartVertexId, edge.EndVertexId));
            }

            if (orientedEdges.Count != loop.EdgeUses.Count || orientedEdges.Count == 0)
            {
                continue;
            }

            for (int index = 0; index < orientedEdges.Count; index++)
            {
                (VertexId _, VertexId end) = orientedEdges[index];
                (VertexId start, VertexId _) = orientedEdges[(index + 1) % orientedEdges.Count];
                if (end == start)
                {
                    continue;
                }

                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.DegenerateLoop,
                    TopologyValidationSeverity.Error,
                    $"Loop {loop.Id} is not closed and ordered at edge-use position {index} ({end} does not meet {start}).",
                    Reference(loop.Id),
                    loop.Provenance));
                break;
            }
        }
    }

    private static OwnershipMaps ValidateOwnership(
        CanonicalTopology topology,
        ICollection<TopologyValidationIssue> issues)
    {
        var vertexUseCounts = topology.Vertices.ToDictionary(vertex => vertex.Id, _ => 0);
        foreach (TopologyEdge edge in topology.Edges)
        {
            if (vertexUseCounts.ContainsKey(edge.StartVertexId))
            {
                vertexUseCounts[edge.StartVertexId]++;
            }

            if (vertexUseCounts.ContainsKey(edge.EndVertexId))
            {
                vertexUseCounts[edge.EndVertexId]++;
            }
        }

        foreach (TopologyFacet facet in topology.Facets)
        {
            if (vertexUseCounts.ContainsKey(facet.A))
            {
                vertexUseCounts[facet.A]++;
            }

            if (vertexUseCounts.ContainsKey(facet.B))
            {
                vertexUseCounts[facet.B]++;
            }

            if (vertexUseCounts.ContainsKey(facet.C))
            {
                vertexUseCounts[facet.C]++;
            }
        }

        foreach ((VertexId vertexId, int count) in vertexUseCounts)
        {
            if (count == 0 && topology.Index.TryGetVertex(vertexId, out TopologyVertex vertex))
            {
                AddInvalidOwnership(
                    issues,
                    Reference(vertexId),
                    vertex.Provenance,
                    $"Vertex {vertexId} is not owned by any edge or facet.");
            }
        }

        var edgeUseCounts = topology.Edges.ToDictionary(edge => edge.Id, _ => 0);
        foreach (TopologyLoop loop in topology.Loops)
        {
            foreach (OrientedEdgeUse use in loop.EdgeUses)
            {
                if (edgeUseCounts.ContainsKey(use.EdgeId))
                {
                    edgeUseCounts[use.EdgeId]++;
                }
            }
        }

        foreach ((EdgeId edgeId, int count) in edgeUseCounts)
        {
            if (count == 0 && topology.Index.TryGetEdge(edgeId, out TopologyEdge edge))
            {
                AddInvalidOwnership(
                    issues,
                    Reference(edgeId),
                    edge.Provenance,
                    $"Edge {edgeId} is not owned by any boundary loop.");
            }
        }

        var loopOwnerCounts = topology.Loops.ToDictionary(loop => loop.Id, _ => 0);
        foreach (TopologyFace face in topology.Faces)
        {
            RecordLoopOwner(topology, face, face.OuterLoopId, loopOwnerCounts, issues);
            foreach (LoopId innerLoopId in face.InnerLoopIds)
            {
                RecordLoopOwner(topology, face, innerLoopId, loopOwnerCounts, issues);
            }
        }

        foreach ((LoopId loopId, int count) in loopOwnerCounts)
        {
            if (count != 1 && topology.Index.TryGetLoop(loopId, out TopologyLoop loop))
            {
                AddInvalidOwnership(
                    issues,
                    Reference(loopId),
                    loop.Provenance,
                    $"Loop {loopId} must be owned by exactly one face; actual owner count is {count}.");
            }
        }

        var faceOwnerCounts = topology.Faces.ToDictionary(face => face.Id, _ => 0);
        var faceToShell = new Dictionary<FaceId, ShellId>();
        foreach (TopologyShell shell in topology.Shells)
        {
            if (shell.FaceIds.Count == 0)
            {
                AddInvalidOwnership(
                    issues,
                    Reference(shell.Id),
                    shell.Provenance,
                    $"Shell {shell.Id} does not own any faces.");
            }

            foreach (FaceId faceId in shell.FaceIds)
            {
                if (!topology.Index.TryGetFace(faceId, out _))
                {
                    issues.Add(new TopologyValidationIssue(
                        TopologyValidationCodes.InvalidReference,
                        TopologyValidationSeverity.Error,
                        $"Shell {shell.Id} references missing face {faceId}.",
                        Reference(shell.Id),
                        shell.Provenance));
                    continue;
                }

                faceOwnerCounts[faceId]++;
                faceToShell.TryAdd(faceId, shell.Id);
            }
        }

        foreach ((FaceId faceId, int count) in faceOwnerCounts)
        {
            if (count != 1 && topology.Index.TryGetFace(faceId, out TopologyFace face))
            {
                AddInvalidOwnership(
                    issues,
                    Reference(faceId),
                    face.Provenance,
                    $"Face {faceId} must be owned by exactly one shell; actual owner count is {count}.");
            }
        }

        var shellOwnerCounts = topology.Shells.ToDictionary(shell => shell.Id, _ => 0);
        var shellToSolid = new Dictionary<ShellId, SolidId>();
        foreach (TopologySolid solid in topology.Solids)
        {
            if (solid.ShellIds.Count == 0)
            {
                AddInvalidOwnership(
                    issues,
                    Reference(solid.Id),
                    solid.Provenance,
                    $"Solid {solid.Id} does not own any shells.");
            }

            foreach (ShellId shellId in solid.ShellIds)
            {
                if (!topology.Index.TryGetShell(shellId, out _))
                {
                    issues.Add(new TopologyValidationIssue(
                        TopologyValidationCodes.InvalidReference,
                        TopologyValidationSeverity.Error,
                        $"Solid {solid.Id} references missing shell {shellId}.",
                        Reference(solid.Id),
                        solid.Provenance));
                    continue;
                }

                shellOwnerCounts[shellId]++;
                shellToSolid.TryAdd(shellId, solid.Id);
            }
        }

        foreach ((ShellId shellId, int count) in shellOwnerCounts)
        {
            if (count != 1 && topology.Index.TryGetShell(shellId, out TopologyShell shell))
            {
                AddInvalidOwnership(
                    issues,
                    Reference(shellId),
                    shell.Provenance,
                    $"Shell {shellId} must be owned by exactly one solid; actual owner count is {count}.");
            }
        }

        var facetCountByFace = topology.Faces.ToDictionary(face => face.Id, _ => 0);
        foreach (TopologyFacet facet in topology.Facets)
        {
            if (!topology.Index.TryGetFace(facet.OwnerFaceId, out _))
            {
                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.InvalidReference,
                    TopologyValidationSeverity.Error,
                    $"Facet {facet.Id} references missing owner face {facet.OwnerFaceId}.",
                    Reference(facet.Id),
                    facet.Provenance));
                continue;
            }

            facetCountByFace[facet.OwnerFaceId]++;
        }

        foreach ((FaceId faceId, int count) in facetCountByFace)
        {
            if (count == 0 && topology.Index.TryGetFace(faceId, out TopologyFace face))
            {
                AddInvalidOwnership(
                    issues,
                    Reference(faceId),
                    face.Provenance,
                    $"Face {faceId} does not own any triangulation facets.");
            }
        }

        return new OwnershipMaps(faceToShell, shellToSolid);
    }

    private static SurfaceAnalysis ValidateFacets(
        CanonicalTopology topology,
        GeometryToleranceContext tolerances,
        ICollection<TopologyValidationIssue> issues)
    {
        var acceptedFacets = new List<TopologyFacet>();
        var firstByVertexSet = new Dictionary<FacetVertexSet, FacetId>();
        var incidenceByEdge = new Dictionary<FacetEdge, List<DirectedEdgeIncidence>>();

        foreach (TopologyFacet facet in topology.Facets)
        {
            bool hasA = TryGetFacetVertex(topology, facet, facet.A, issues, out TopologyVertex a);
            bool hasB = TryGetFacetVertex(topology, facet, facet.B, issues, out TopologyVertex b);
            bool hasC = TryGetFacetVertex(topology, facet, facet.C, issues, out TopologyVertex c);
            if (!hasA || !hasB || !hasC)
            {
                continue;
            }

            bool repeatedVertex = facet.A == facet.B || facet.B == facet.C || facet.C == facet.A;
            Vector3D cross = Vector3D.Cross(b.Position - a.Position, c.Position - a.Position);
            double area = cross.Length * 0.5;
            if (repeatedVertex || (double.IsFinite(area) && area <= tolerances.DegenerateFacetAreaSquareMillimetres))
            {
                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.DegenerateFacet,
                    TopologyValidationSeverity.Error,
                    $"Facet {facet.Id} has repeated or collinear vertices ({facet.A}, {facet.B}, {facet.C}).",
                    Reference(facet.Id),
                    facet.Provenance));
                continue;
            }

            if (!a.Position.IsFinite || !b.Position.IsFinite || !c.Position.IsFinite || !double.IsFinite(area))
            {
                continue;
            }

            FacetVertexSet vertexSet = FacetVertexSet.Create(facet.A, facet.B, facet.C);
            if (firstByVertexSet.TryGetValue(vertexSet, out FacetId firstFacetId))
            {
                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.DuplicateFacet,
                    TopologyValidationSeverity.Error,
                    $"Facet {facet.Id} duplicates facet {firstFacetId} using the same three vertices.",
                    Reference(facet.Id),
                    facet.Provenance));
            }
            else
            {
                firstByVertexSet.Add(vertexSet, facet.Id);
            }

            acceptedFacets.Add(facet);
            AddIncidence(incidenceByEdge, facet, facet.A, facet.B);
            AddIncidence(incidenceByEdge, facet, facet.B, facet.C);
            AddIncidence(incidenceByEdge, facet, facet.C, facet.A);
        }

        var adjacency = acceptedFacets.ToDictionary(facet => facet.Id, _ => new HashSet<FacetId>());
        foreach ((FacetEdge edge, List<DirectedEdgeIncidence> incidences) in incidenceByEdge
                     .OrderBy(pair => pair.Key.Low.Value)
                     .ThenBy(pair => pair.Key.High.Value))
        {
            for (int left = 0; left < incidences.Count; left++)
            {
                for (int right = left + 1; right < incidences.Count; right++)
                {
                    adjacency[incidences[left].FacetId].Add(incidences[right].FacetId);
                    adjacency[incidences[right].FacetId].Add(incidences[left].FacetId);
                }
            }

            if (incidences.Count != 2)
            {
                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.NonManifoldEdge,
                    TopologyValidationSeverity.Error,
                    $"Triangulation edge {edge.Low}-{edge.High} has incidence {incidences.Count}; a closed manifold requires exactly two facets."));
                continue;
            }

            DirectedEdgeIncidence first = incidences[0];
            DirectedEdgeIncidence second = incidences[1];
            if (first.From == second.From && first.To == second.To)
            {
                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.InconsistentWinding,
                    TopologyValidationSeverity.Error,
                    $"Facets {first.FacetId} and {second.FacetId} traverse shared edge {edge.Low}-{edge.High} in the same direction.",
                    Reference(second.FacetId)));
            }
        }

        return new SurfaceAnalysis(acceptedFacets, adjacency);
    }

    private static void ValidateShellConnectivity(
        CanonicalTopology topology,
        SurfaceAnalysis surface,
        ICollection<TopologyValidationIssue> issues)
    {
        foreach (TopologyShell shell in topology.Shells)
        {
            var shellFaceIds = shell.FaceIds.ToHashSet();
            var shellFacetIds = surface.Facets
                .Where(facet => shellFaceIds.Contains(facet.OwnerFaceId))
                .Select(facet => facet.Id)
                .ToHashSet();

            int components = CalculateComponentCount(shellFacetIds, surface.Adjacency);
            if (components > 1)
            {
                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.DisconnectedShell,
                    TopologyValidationSeverity.Error,
                    $"Shell {shell.Id} contains {components} disconnected triangulated components.",
                    Reference(shell.Id),
                    shell.Provenance));
            }
        }
    }

    private static double CalculateSignedVolume(
        CanonicalTopology topology,
        IEnumerable<TopologyFacet> facets,
        AxisAlignedBounds3D? bounds)
    {
        Point3D origin = bounds?.Minimum ?? new Point3D(0.0, 0.0, 0.0);
        double volume = 0.0;
        foreach (TopologyFacet facet in facets)
        {
            if (!TryGetFiniteFacetPoints(topology, facet, out Point3D a, out Point3D b, out Point3D c))
            {
                continue;
            }

            Vector3D relativeA = a - origin;
            Vector3D relativeB = b - origin;
            Vector3D relativeC = c - origin;
            volume += Vector3D.Dot(relativeA, Vector3D.Cross(relativeB, relativeC)) / 6.0;
        }

        return volume;
    }

    private static void ValidateSolidVolumes(
        CanonicalTopology topology,
        IReadOnlyCollection<TopologyFacet> facets,
        OwnershipMaps ownership,
        GeometryToleranceContext tolerances,
        ICollection<TopologyValidationIssue> issues)
    {
        foreach (TopologySolid solid in topology.Solids)
        {
            var solidFaceIds = ownership.FaceToShell
                .Where(pair => ownership.ShellToSolid.TryGetValue(pair.Value, out SolidId solidId) && solidId == solid.Id)
                .Select(pair => pair.Key)
                .ToHashSet();
            List<TopologyFacet> solidFacets = facets
                .Where(facet => solidFaceIds.Contains(facet.OwnerFaceId))
                .ToList();

            double signedVolume = CalculateSignedVolume(topology, solidFacets, bounds: null);
            if (solidFacets.Count > 0 &&
                (!double.IsFinite(signedVolume) || signedVolume <= tolerances.SignedVolumeToleranceCubicMillimetres))
            {
                issues.Add(new TopologyValidationIssue(
                    TopologyValidationCodes.NonPositiveSignedVolume,
                    TopologyValidationSeverity.Error,
                    $"Solid {solid.Id} has non-positive signed volume {signedVolume:R} mm^3.",
                    Reference(solid.Id),
                    solid.Provenance));
            }
        }
    }

    private static bool TryGetFacetVertex(
        CanonicalTopology topology,
        TopologyFacet facet,
        VertexId vertexId,
        ICollection<TopologyValidationIssue> issues,
        out TopologyVertex vertex)
    {
        if (topology.Index.TryGetVertex(vertexId, out vertex!))
        {
            return true;
        }

        issues.Add(new TopologyValidationIssue(
            TopologyValidationCodes.InvalidReference,
            TopologyValidationSeverity.Error,
            $"Facet {facet.Id} references missing vertex {vertexId}.",
            Reference(facet.Id),
            facet.Provenance));
        return false;
    }

    private static bool TryGetFiniteFacetPoints(
        CanonicalTopology topology,
        TopologyFacet facet,
        out Point3D a,
        out Point3D b,
        out Point3D c)
    {
        bool foundA = topology.Index.TryGetVertex(facet.A, out TopologyVertex vertexA);
        bool foundB = topology.Index.TryGetVertex(facet.B, out TopologyVertex vertexB);
        bool foundC = topology.Index.TryGetVertex(facet.C, out TopologyVertex vertexC);

        a = foundA ? vertexA.Position : default;
        b = foundB ? vertexB.Position : default;
        c = foundC ? vertexC.Position : default;
        return foundA && foundB && foundC && a.IsFinite && b.IsFinite && c.IsFinite;
    }

    private static void RecordLoopOwner(
        CanonicalTopology topology,
        TopologyFace face,
        LoopId loopId,
        IDictionary<LoopId, int> ownerCounts,
        ICollection<TopologyValidationIssue> issues)
    {
        if (!topology.Index.TryGetLoop(loopId, out _))
        {
            issues.Add(new TopologyValidationIssue(
                TopologyValidationCodes.InvalidReference,
                TopologyValidationSeverity.Error,
                $"Face {face.Id} references missing loop {loopId}.",
                Reference(face.Id),
                face.Provenance));
            return;
        }

        ownerCounts[loopId]++;
    }

    private static void AddIncidence(
        IDictionary<FacetEdge, List<DirectedEdgeIncidence>> incidenceByEdge,
        TopologyFacet facet,
        VertexId from,
        VertexId to)
    {
        FacetEdge key = FacetEdge.Create(from, to);
        if (!incidenceByEdge.TryGetValue(key, out List<DirectedEdgeIncidence>? incidences))
        {
            incidences = new List<DirectedEdgeIncidence>();
            incidenceByEdge.Add(key, incidences);
        }

        incidences.Add(new DirectedEdgeIncidence(facet.Id, from, to));
    }

    private static int CalculateComponentCount(
        IReadOnlyCollection<TopologyFacet> facets,
        IReadOnlyDictionary<FacetId, HashSet<FacetId>> adjacency) =>
        CalculateComponentCount(facets.Select(facet => facet.Id).ToHashSet(), adjacency);

    private static int CalculateComponentCount(
        IReadOnlySet<FacetId> facetIds,
        IReadOnlyDictionary<FacetId, HashSet<FacetId>> adjacency)
    {
        var remaining = facetIds.ToHashSet();
        int componentCount = 0;
        while (remaining.Count > 0)
        {
            FacetId seed = remaining.Min();
            remaining.Remove(seed);
            componentCount++;

            var pending = new Stack<FacetId>();
            pending.Push(seed);
            while (pending.Count > 0)
            {
                FacetId current = pending.Pop();
                if (!adjacency.TryGetValue(current, out HashSet<FacetId>? neighbours))
                {
                    continue;
                }

                foreach (FacetId neighbour in neighbours.OrderBy(id => id.Value))
                {
                    if (facetIds.Contains(neighbour) && remaining.Remove(neighbour))
                    {
                        pending.Push(neighbour);
                    }
                }
            }
        }

        return componentCount;
    }

    private static void AddInvalidReference(
        ICollection<TopologyValidationIssue> issues,
        EdgeId edgeId,
        VertexId vertexId,
        TopologyProvenance provenance)
    {
        issues.Add(new TopologyValidationIssue(
            TopologyValidationCodes.InvalidReference,
            TopologyValidationSeverity.Error,
            $"Edge {edgeId} references missing vertex {vertexId}.",
            Reference(edgeId),
            provenance));
    }

    private static void AddInvalidOwnership(
        ICollection<TopologyValidationIssue> issues,
        TopologyElementReference element,
        TopologyProvenance provenance,
        string message)
    {
        issues.Add(new TopologyValidationIssue(
            TopologyValidationCodes.InvalidOwnership,
            TopologyValidationSeverity.Error,
            message,
            element,
            provenance));
    }

    private static TopologyElementReference Reference(VertexId id) =>
        new(TopologyElementKind.Vertex, id.Value);

    private static TopologyElementReference Reference(EdgeId id) =>
        new(TopologyElementKind.Edge, id.Value);

    private static TopologyElementReference Reference(LoopId id) =>
        new(TopologyElementKind.Loop, id.Value);

    private static TopologyElementReference Reference(FaceId id) =>
        new(TopologyElementKind.Face, id.Value);

    private static TopologyElementReference Reference(FacetId id) =>
        new(TopologyElementKind.Facet, id.Value);

    private static TopologyElementReference Reference(ShellId id) =>
        new(TopologyElementKind.Shell, id.Value);

    private static TopologyElementReference Reference(SolidId id) =>
        new(TopologyElementKind.Solid, id.Value);

    private readonly record struct FacetEdge(VertexId Low, VertexId High)
    {
        public static FacetEdge Create(VertexId first, VertexId second) =>
            first.Value <= second.Value ? new FacetEdge(first, second) : new FacetEdge(second, first);
    }

    private readonly record struct FacetVertexSet(VertexId Low, VertexId Middle, VertexId High)
    {
        public static FacetVertexSet Create(VertexId first, VertexId second, VertexId third)
        {
            int[] values = { first.Value, second.Value, third.Value };
            Array.Sort(values);
            return new FacetVertexSet(new VertexId(values[0]), new VertexId(values[1]), new VertexId(values[2]));
        }
    }

    private readonly record struct DirectedEdgeIncidence(FacetId FacetId, VertexId From, VertexId To);

    private sealed record OwnershipMaps(
        IReadOnlyDictionary<FaceId, ShellId> FaceToShell,
        IReadOnlyDictionary<ShellId, SolidId> ShellToSolid);

    private sealed record SurfaceAnalysis(
        IReadOnlyList<TopologyFacet> Facets,
        IReadOnlyDictionary<FacetId, HashSet<FacetId>> Adjacency);
}
