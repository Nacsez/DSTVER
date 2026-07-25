using System.Collections.Immutable;
using System.Numerics;

namespace DSTVER.Core.Geometry;

/// <summary>
/// Stable diagnostic codes emitted by <see cref="PrintableMeshTopologyValidator"/>.
/// </summary>
public static class PrintableMeshTopologyCodes
{
    public const string EmptyVertices = "PMESH001";
    public const string EmptyTriangles = "PMESH002";
    public const string IncompleteTriangle = "PMESH003";
    public const string InvalidIndex = "PMESH004";
    public const string NonFiniteVertex = "PMESH005";
    public const string DegenerateTriangle = "PMESH006";
    public const string DuplicateFace = "PMESH007";
    public const string BoundaryEdge = "PMESH008";
    public const string NonManifoldEdge = "PMESH009";
    public const string WindingConflict = "PMESH010";
    public const string DisconnectedComponents = "PMESH011";
    public const string NonPositiveVolume = "PMESH012";
    public const string IssueLimitReached = "PMESH013";
}

/// <summary>
/// Tolerance and reporting policy for coordinate-welded closed-manifold validation.
/// Defaults are expressed in millimetres and scale with the finite input bounds. This
/// structural gate does not test arbitrary triangle/triangle self-intersections or prove
/// that a downstream slicer can generate a viable toolpath.
/// </summary>
public sealed class PrintableMeshTopologyOptions
{
    public double RelativeWeldTolerance { get; init; } = 1e-7;

    public double MinimumWeldToleranceMillimetres { get; init; } = 1e-6;

    public double MinimumDegenerateAreaSquareMillimetres { get; init; } = 1e-10;

    public double RelativeVolumeTolerance { get; init; } = 1e-12;

    public double MinimumVolumeToleranceCubicMillimetres { get; init; } = 1e-9;

    public int MaximumReportedIssues { get; init; } = 256;

    internal void Validate()
    {
        if (!double.IsFinite(RelativeWeldTolerance) || RelativeWeldTolerance <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RelativeWeldTolerance),
                "Relative weld tolerance must be finite and positive.");
        }

        if (!double.IsFinite(MinimumWeldToleranceMillimetres) ||
            MinimumWeldToleranceMillimetres <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MinimumWeldToleranceMillimetres),
                "Minimum weld tolerance must be finite and positive.");
        }

        if (!double.IsFinite(MinimumDegenerateAreaSquareMillimetres) ||
            MinimumDegenerateAreaSquareMillimetres < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MinimumDegenerateAreaSquareMillimetres),
                "Minimum degenerate area must be finite and non-negative.");
        }

        if (!double.IsFinite(RelativeVolumeTolerance) || RelativeVolumeTolerance < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RelativeVolumeTolerance),
                "Relative volume tolerance must be finite and non-negative.");
        }

        if (!double.IsFinite(MinimumVolumeToleranceCubicMillimetres) ||
            MinimumVolumeToleranceCubicMillimetres < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MinimumVolumeToleranceCubicMillimetres),
                "Minimum volume tolerance must be finite and non-negative.");
        }

        if (MaximumReportedIssues < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaximumReportedIssues),
                "At least one validation issue must be reportable.");
        }
    }
}

public sealed record PrintableMeshTopologyIssue(
    string Code,
    string Message,
    int? TriangleIndex = null,
    int? VertexIndex = null);

public readonly record struct PrintableMeshBounds(Vector3 Minimum, Vector3 Maximum)
{
    public Vector3 Size => Maximum - Minimum;
}

/// <summary>
/// Immutable evidence describing whether a triangle mesh is a single, consistently
/// oriented, closed volume after coordinate welding.
/// </summary>
public sealed class PrintableMeshTopologyReport
{
    internal PrintableMeshTopologyReport(
        bool isPrintable,
        IEnumerable<PrintableMeshTopologyIssue> issues,
        double weldToleranceMillimetres,
        double degenerateAreaToleranceSquareMillimetres,
        double volumeToleranceCubicMillimetres,
        int inputVertexCount,
        int weldedVertexCount,
        int inputTriangleCount,
        int acceptedTriangleCount,
        int nonFiniteVertexCount,
        int invalidIndexCount,
        int degenerateTriangleCount,
        int duplicateFaceCount,
        int boundaryEdgeCount,
        int nonManifoldEdgeCount,
        int windingConflictCount,
        int connectedComponentCount,
        double signedVolumeCubicMillimetres,
        PrintableMeshBounds? bounds)
    {
        IsPrintable = isPrintable;
        Issues = issues.ToImmutableArray();
        WeldToleranceMillimetres = weldToleranceMillimetres;
        DegenerateAreaToleranceSquareMillimetres = degenerateAreaToleranceSquareMillimetres;
        VolumeToleranceCubicMillimetres = volumeToleranceCubicMillimetres;
        InputVertexCount = inputVertexCount;
        WeldedVertexCount = weldedVertexCount;
        InputTriangleCount = inputTriangleCount;
        AcceptedTriangleCount = acceptedTriangleCount;
        NonFiniteVertexCount = nonFiniteVertexCount;
        InvalidIndexCount = invalidIndexCount;
        DegenerateTriangleCount = degenerateTriangleCount;
        DuplicateFaceCount = duplicateFaceCount;
        BoundaryEdgeCount = boundaryEdgeCount;
        NonManifoldEdgeCount = nonManifoldEdgeCount;
        WindingConflictCount = windingConflictCount;
        ConnectedComponentCount = connectedComponentCount;
        SignedVolumeCubicMillimetres = signedVolumeCubicMillimetres;
        Bounds = bounds;
    }

    /// <summary>
    /// Legacy API name indicating that the mesh passed the implemented closed-manifold,
    /// orientation, connectivity, and positive-volume checks. It is not an end-to-end
    /// printability guarantee.
    /// </summary>
    public bool IsPrintable { get; }

    public bool PassesClosedManifoldGate => IsPrintable;

    public ImmutableArray<PrintableMeshTopologyIssue> Issues { get; }

    public double WeldToleranceMillimetres { get; }

    public double DegenerateAreaToleranceSquareMillimetres { get; }

    public double VolumeToleranceCubicMillimetres { get; }

    public int InputVertexCount { get; }

    public int WeldedVertexCount { get; }

    public int InputTriangleCount { get; }

    public int AcceptedTriangleCount { get; }

    public int NonFiniteVertexCount { get; }

    public int InvalidIndexCount { get; }

    public int DegenerateTriangleCount { get; }

    public int DuplicateFaceCount { get; }

    public int BoundaryEdgeCount { get; }

    public int NonManifoldEdgeCount { get; }

    public int WindingConflictCount { get; }

    public int ConnectedComponentCount { get; }

    public double SignedVolumeCubicMillimetres { get; }

    public double AbsoluteVolumeCubicMillimetres => Math.Abs(SignedVolumeCubicMillimetres);

    public PrintableMeshBounds? Bounds { get; }

    public string ToDiagnosticText()
    {
        string summary =
            $"ClosedManifoldGate={PassesClosedManifoldGate}; Vertices={InputVertexCount}->{WeldedVertexCount}; " +
            $"Triangles={InputTriangleCount}->{AcceptedTriangleCount}; " +
            $"BoundaryEdges={BoundaryEdgeCount}; NonManifoldEdges={NonManifoldEdgeCount}; " +
            $"WindingConflicts={WindingConflictCount}; Components={ConnectedComponentCount}; " +
            $"SignedVolumeMm3={SignedVolumeCubicMillimetres:R}; WeldToleranceMm={WeldToleranceMillimetres:R}";
        if (Issues.IsEmpty)
        {
            return summary;
        }

        return summary + Environment.NewLine +
               string.Join(
                   Environment.NewLine,
                   Issues.Select(issue => $"[{issue.Code}] {issue.Message}"));
    }
}

/// <summary>
/// Validates raw triangle meshes at the beta exchange boundary. The historical type name is
/// retained for compatibility; callers must not interpret a pass as a slicer/toolpath result.
/// Coordinates are welded before face, edge, component, winding, and volume analysis.
/// </summary>
public static class PrintableMeshTopologyValidator
{
    public static PrintableMeshTopologyReport Validate(
        Mesh mesh,
        PrintableMeshTopologyOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        options ??= new PrintableMeshTopologyOptions();
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<int> sourceIndices = mesh.Triangles.Count > 0
            ? mesh.Triangles
            : mesh.Indices;
        int inputTriangleCount = sourceIndices.Count / 3;
        var issueCollector = new IssueCollector(options.MaximumReportedIssues);

        if (mesh.Vertices.Count == 0)
        {
            issueCollector.Add(new PrintableMeshTopologyIssue(
                PrintableMeshTopologyCodes.EmptyVertices,
                "The mesh contains no vertices."));
        }

        if (sourceIndices.Count == 0)
        {
            issueCollector.Add(new PrintableMeshTopologyIssue(
                PrintableMeshTopologyCodes.EmptyTriangles,
                "The mesh contains no triangle indices."));
        }
        else if (sourceIndices.Count % 3 != 0)
        {
            issueCollector.Add(new PrintableMeshTopologyIssue(
                PrintableMeshTopologyCodes.IncompleteTriangle,
                $"The triangle index count {sourceIndices.Count} is not divisible by three."));
        }

        int completeIndexCount = sourceIndices.Count - sourceIndices.Count % 3;
        var referencedVertices = new bool[mesh.Vertices.Count];
        for (int offset = 0; offset < completeIndexCount; offset += 3)
        {
            int a = sourceIndices[offset];
            int b = sourceIndices[offset + 1];
            int c = sourceIndices[offset + 2];
            if (!IsValidIndex(a, mesh.Vertices.Count) ||
                !IsValidIndex(b, mesh.Vertices.Count) ||
                !IsValidIndex(c, mesh.Vertices.Count))
            {
                continue;
            }

            referencedVertices[a] = true;
            referencedVertices[b] = true;
            referencedVertices[c] = true;
        }

        // Only coordinates that can reach complete, index-valid triangles may influence the
        // scale-derived policy. A distant unused vertex must not enlarge the weld tolerance
        // applied to the canonical mesh that is actually serialized.
        FiniteBounds finiteBounds = CalculateFiniteBounds(
            mesh.Vertices,
            referencedVertices,
            cancellationToken);
        double diagonal = finiteBounds.HasValue ? finiteBounds.Diagonal : 0.0;
        double weldTolerance = Math.Max(
            options.MinimumWeldToleranceMillimetres,
            diagonal * options.RelativeWeldTolerance);
        double areaTolerance = Math.Max(
            options.MinimumDegenerateAreaSquareMillimetres,
            weldTolerance * weldTolerance * 0.5);
        double boundsVolume = finiteBounds.HasValue ? finiteBounds.BoundsVolume : 0.0;
        double volumeTolerance = Math.Max(
            options.MinimumVolumeToleranceCubicMillimetres,
            Math.Abs(boundsVolume) * options.RelativeVolumeTolerance);

        var welder = new CoordinateWelder(weldTolerance);
        var weldedIndexBySourceVertex = new int[mesh.Vertices.Count];
        Array.Fill(weldedIndexBySourceVertex, -1);
        int nonFiniteVertexCount = 0;
        for (int vertexIndex = 0; vertexIndex < mesh.Vertices.Count; vertexIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Vector3 point = mesh.Vertices[vertexIndex];
            if (!IsFinite(point))
            {
                nonFiniteVertexCount++;
                issueCollector.Add(new PrintableMeshTopologyIssue(
                    PrintableMeshTopologyCodes.NonFiniteVertex,
                    $"Vertex {vertexIndex} contains a non-finite coordinate.",
                    VertexIndex: vertexIndex));
                continue;
            }

            if (referencedVertices[vertexIndex])
            {
                weldedIndexBySourceVertex[vertexIndex] = welder.Add(point);
            }
        }

        int invalidIndexCount = 0;
        int degenerateTriangleCount = 0;
        int duplicateFaceCount = 0;
        var acceptedTriangles = new List<WeldedTriangle>(inputTriangleCount);
        var faceOwners = new Dictionary<FaceKey, int>();

        for (int offset = 0; offset < completeIndexCount; offset += 3)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int triangleIndex = offset / 3;
            int sourceA = sourceIndices[offset];
            int sourceB = sourceIndices[offset + 1];
            int sourceC = sourceIndices[offset + 2];
            if (!IsValidIndex(sourceA, mesh.Vertices.Count) ||
                !IsValidIndex(sourceB, mesh.Vertices.Count) ||
                !IsValidIndex(sourceC, mesh.Vertices.Count))
            {
                invalidIndexCount++;
                int invalid = !IsValidIndex(sourceA, mesh.Vertices.Count)
                    ? sourceA
                    : !IsValidIndex(sourceB, mesh.Vertices.Count)
                        ? sourceB
                        : sourceC;
                issueCollector.Add(new PrintableMeshTopologyIssue(
                    PrintableMeshTopologyCodes.InvalidIndex,
                    $"Triangle {triangleIndex} references out-of-range vertex index {invalid}.",
                    triangleIndex));
                continue;
            }

            int a = weldedIndexBySourceVertex[sourceA];
            int b = weldedIndexBySourceVertex[sourceB];
            int c = weldedIndexBySourceVertex[sourceC];
            if (a < 0 || b < 0 || c < 0)
            {
                invalidIndexCount++;
                issueCollector.Add(new PrintableMeshTopologyIssue(
                    PrintableMeshTopologyCodes.NonFiniteVertex,
                    $"Triangle {triangleIndex} references a non-finite vertex.",
                    triangleIndex));
                continue;
            }

            DoublePoint pointA = welder.Points[a];
            DoublePoint pointB = welder.Points[b];
            DoublePoint pointC = welder.Points[c];
            if (a == b || b == c || c == a ||
                TriangleArea(pointA, pointB, pointC) <= areaTolerance)
            {
                degenerateTriangleCount++;
                issueCollector.Add(new PrintableMeshTopologyIssue(
                    PrintableMeshTopologyCodes.DegenerateTriangle,
                    $"Triangle {triangleIndex} is degenerate after coordinate welding.",
                    triangleIndex));
                continue;
            }

            FaceKey face = FaceKey.Create(a, b, c);
            if (faceOwners.TryGetValue(face, out int firstTriangle))
            {
                duplicateFaceCount++;
                issueCollector.Add(new PrintableMeshTopologyIssue(
                    PrintableMeshTopologyCodes.DuplicateFace,
                    $"Triangle {triangleIndex} duplicates triangle {firstTriangle} regardless of winding.",
                    triangleIndex));
                continue;
            }

            faceOwners.Add(face, triangleIndex);
            acceptedTriangles.Add(new WeldedTriangle(a, b, c, triangleIndex));
        }

        var edgeUses = new Dictionary<EdgeKey, List<DirectedEdgeUse>>();
        for (int acceptedIndex = 0; acceptedIndex < acceptedTriangles.Count; acceptedIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WeldedTriangle triangle = acceptedTriangles[acceptedIndex];
            AddEdgeUse(edgeUses, triangle.A, triangle.B, acceptedIndex, triangle.SourceTriangleIndex);
            AddEdgeUse(edgeUses, triangle.B, triangle.C, acceptedIndex, triangle.SourceTriangleIndex);
            AddEdgeUse(edgeUses, triangle.C, triangle.A, acceptedIndex, triangle.SourceTriangleIndex);
        }

        var disjointSet = new DisjointSet(acceptedTriangles.Count);
        int boundaryEdgeCount = 0;
        int nonManifoldEdgeCount = 0;
        int windingConflictCount = 0;
        foreach ((EdgeKey edge, List<DirectedEdgeUse> uses) in edgeUses
                     .OrderBy(pair => pair.Key.A)
                     .ThenBy(pair => pair.Key.B))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (uses.Count > 1)
            {
                int first = uses[0].AcceptedTriangleIndex;
                for (int useIndex = 1; useIndex < uses.Count; useIndex++)
                {
                    disjointSet.Union(first, uses[useIndex].AcceptedTriangleIndex);
                }
            }

            if (uses.Count == 1)
            {
                boundaryEdgeCount++;
                issueCollector.Add(new PrintableMeshTopologyIssue(
                    PrintableMeshTopologyCodes.BoundaryEdge,
                    $"Welded edge ({edge.A},{edge.B}) has one incident triangle.",
                    uses[0].SourceTriangleIndex));
                continue;
            }

            if (uses.Count > 2)
            {
                nonManifoldEdgeCount++;
                issueCollector.Add(new PrintableMeshTopologyIssue(
                    PrintableMeshTopologyCodes.NonManifoldEdge,
                    $"Welded edge ({edge.A},{edge.B}) has {uses.Count} incident triangles.",
                    uses[0].SourceTriangleIndex));
                continue;
            }

            if (uses[0].Forward == uses[1].Forward)
            {
                windingConflictCount++;
                issueCollector.Add(new PrintableMeshTopologyIssue(
                    PrintableMeshTopologyCodes.WindingConflict,
                    $"The two triangles at welded edge ({edge.A},{edge.B}) traverse it in the same direction.",
                    uses[0].SourceTriangleIndex));
            }
        }

        int connectedComponentCount = disjointSet.ComponentCount;
        if (connectedComponentCount > 1)
        {
            issueCollector.Add(new PrintableMeshTopologyIssue(
                PrintableMeshTopologyCodes.DisconnectedComponents,
                $"The triangle surface contains {connectedComponentCount} disconnected components."));
        }

        double signedVolume = CalculateSignedVolume(
            acceptedTriangles,
            welder.Points,
            finiteBounds.Center,
            cancellationToken);
        if (!double.IsFinite(signedVolume) || signedVolume <= volumeTolerance)
        {
            issueCollector.Add(new PrintableMeshTopologyIssue(
                PrintableMeshTopologyCodes.NonPositiveVolume,
                $"Signed volume {signedVolume:R} mm^3 is not greater than the tolerance " +
                $"{volumeTolerance:R} mm^3."));
        }

        bool isPrintable =
            mesh.Vertices.Count > 0 &&
            sourceIndices.Count > 0 &&
            sourceIndices.Count % 3 == 0 &&
            nonFiniteVertexCount == 0 &&
            invalidIndexCount == 0 &&
            degenerateTriangleCount == 0 &&
            duplicateFaceCount == 0 &&
            acceptedTriangles.Count > 0 &&
            boundaryEdgeCount == 0 &&
            nonManifoldEdgeCount == 0 &&
            windingConflictCount == 0 &&
            connectedComponentCount == 1 &&
            double.IsFinite(signedVolume) &&
            signedVolume > volumeTolerance;

        return new PrintableMeshTopologyReport(
            isPrintable,
            issueCollector.Complete(),
            weldTolerance,
            areaTolerance,
            volumeTolerance,
            mesh.Vertices.Count,
            welder.Points.Count,
            inputTriangleCount,
            acceptedTriangles.Count,
            nonFiniteVertexCount,
            invalidIndexCount,
            degenerateTriangleCount,
            duplicateFaceCount,
            boundaryEdgeCount,
            nonManifoldEdgeCount,
            windingConflictCount,
            connectedComponentCount,
            signedVolume,
            finiteBounds.ToPublicBounds());
    }

    private static FiniteBounds CalculateFiniteBounds(
        IReadOnlyList<Vector3> points,
        IReadOnlyList<bool> referencedVertices,
        CancellationToken cancellationToken)
    {
        var bounds = new FiniteBounds();
        for (int index = 0; index < points.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!referencedVertices[index])
            {
                continue;
            }

            Vector3 point = points[index];
            if (IsFinite(point))
            {
                bounds.Include(point);
            }
        }

        return bounds;
    }

    private static bool IsFinite(Vector3 point) =>
        float.IsFinite(point.X) &&
        float.IsFinite(point.Y) &&
        float.IsFinite(point.Z);

    private static bool IsValidIndex(int index, int count) => index >= 0 && index < count;

    private static double TriangleArea(DoublePoint a, DoublePoint b, DoublePoint c)
    {
        DoublePoint ab = b - a;
        DoublePoint ac = c - a;
        return DoublePoint.Cross(ab, ac).Length * 0.5;
    }

    private static void AddEdgeUse(
        IDictionary<EdgeKey, List<DirectedEdgeUse>> usesByEdge,
        int from,
        int to,
        int acceptedTriangleIndex,
        int sourceTriangleIndex)
    {
        EdgeKey edge = EdgeKey.Create(from, to);
        if (!usesByEdge.TryGetValue(edge, out List<DirectedEdgeUse>? uses))
        {
            uses = [];
            usesByEdge.Add(edge, uses);
        }

        uses.Add(new DirectedEdgeUse(
            acceptedTriangleIndex,
            sourceTriangleIndex,
            from == edge.A));
    }

    private static double CalculateSignedVolume(
        IReadOnlyList<WeldedTriangle> triangles,
        IReadOnlyList<DoublePoint> points,
        DoublePoint reference,
        CancellationToken cancellationToken)
    {
        double volume = 0.0;
        foreach (WeldedTriangle triangle in triangles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DoublePoint a = points[triangle.A] - reference;
            DoublePoint b = points[triangle.B] - reference;
            DoublePoint c = points[triangle.C] - reference;
            volume += DoublePoint.Dot(a, DoublePoint.Cross(b, c)) / 6.0;
        }

        return volume;
    }

    private readonly record struct FaceKey(int A, int B, int C)
    {
        public static FaceKey Create(int a, int b, int c)
        {
            if (a > b)
            {
                (a, b) = (b, a);
            }

            if (b > c)
            {
                (b, c) = (c, b);
            }

            if (a > b)
            {
                (a, b) = (b, a);
            }

            return new FaceKey(a, b, c);
        }
    }

    private readonly record struct EdgeKey(int A, int B)
    {
        public static EdgeKey Create(int a, int b) =>
            a <= b ? new EdgeKey(a, b) : new EdgeKey(b, a);
    }

    private readonly record struct DirectedEdgeUse(
        int AcceptedTriangleIndex,
        int SourceTriangleIndex,
        bool Forward);

    private readonly record struct WeldedTriangle(
        int A,
        int B,
        int C,
        int SourceTriangleIndex);

    private readonly record struct GridKey(long X, long Y, long Z);

    private readonly record struct DoublePoint(double X, double Y, double Z)
    {
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

        public static DoublePoint operator -(DoublePoint left, DoublePoint right) =>
            new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);

        public static double Dot(DoublePoint left, DoublePoint right) =>
            left.X * right.X + left.Y * right.Y + left.Z * right.Z;

        public static DoublePoint Cross(DoublePoint left, DoublePoint right) =>
            new(
                left.Y * right.Z - left.Z * right.Y,
                left.Z * right.X - left.X * right.Z,
                left.X * right.Y - left.Y * right.X);

        public static double DistanceSquared(DoublePoint left, DoublePoint right)
        {
            double x = left.X - right.X;
            double y = left.Y - right.Y;
            double z = left.Z - right.Z;
            return x * x + y * y + z * z;
        }
    }

    private sealed class CoordinateWelder
    {
        private readonly double tolerance;
        private readonly double toleranceSquared;
        private readonly Dictionary<GridKey, List<int>> pointIndicesByCell = [];
        private readonly List<DoublePoint> points = [];

        public CoordinateWelder(double tolerance)
        {
            this.tolerance = tolerance;
            toleranceSquared = tolerance * tolerance;
        }

        public IReadOnlyList<DoublePoint> Points => points;

        public int Add(Vector3 point)
        {
            var candidate = new DoublePoint(point.X, point.Y, point.Z);
            GridKey cell = ToGridKey(candidate);
            int bestMatch = int.MaxValue;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            {
                GridKey neighbor = Offset(cell, dx, dy, dz);
                if (!pointIndicesByCell.TryGetValue(neighbor, out List<int>? indices))
                {
                    continue;
                }

                foreach (int index in indices)
                {
                    if (DoublePoint.DistanceSquared(points[index], candidate) <= toleranceSquared)
                    {
                        bestMatch = Math.Min(bestMatch, index);
                    }
                }
            }

            if (bestMatch != int.MaxValue)
            {
                return bestMatch;
            }

            int newIndex = points.Count;
            points.Add(candidate);
            if (!pointIndicesByCell.TryGetValue(cell, out List<int>? cellIndices))
            {
                cellIndices = [];
                pointIndicesByCell.Add(cell, cellIndices);
            }

            cellIndices.Add(newIndex);
            return newIndex;
        }

        private GridKey ToGridKey(DoublePoint point) =>
            new(ToCell(point.X), ToCell(point.Y), ToCell(point.Z));

        private long ToCell(double coordinate)
        {
            double scaled = Math.Floor(coordinate / tolerance);
            if (scaled <= long.MinValue + 2)
            {
                return long.MinValue + 2;
            }

            if (scaled >= long.MaxValue - 2)
            {
                return long.MaxValue - 2;
            }

            return (long)scaled;
        }

        private static GridKey Offset(GridKey key, int x, int y, int z) =>
            new(key.X + x, key.Y + y, key.Z + z);
    }

    private sealed class DisjointSet
    {
        private readonly int[] parent;
        private readonly byte[] rank;

        public DisjointSet(int count)
        {
            parent = Enumerable.Range(0, count).ToArray();
            rank = new byte[count];
        }

        public int ComponentCount
        {
            get
            {
                if (parent.Length == 0)
                {
                    return 0;
                }

                var roots = new HashSet<int>();
                for (int index = 0; index < parent.Length; index++)
                {
                    roots.Add(Find(index));
                }

                return roots.Count;
            }
        }

        public void Union(int left, int right)
        {
            int leftRoot = Find(left);
            int rightRoot = Find(right);
            if (leftRoot == rightRoot)
            {
                return;
            }

            if (rank[leftRoot] < rank[rightRoot])
            {
                parent[leftRoot] = rightRoot;
            }
            else if (rank[leftRoot] > rank[rightRoot])
            {
                parent[rightRoot] = leftRoot;
            }
            else
            {
                parent[rightRoot] = leftRoot;
                rank[leftRoot]++;
            }
        }

        private int Find(int index)
        {
            int root = index;
            while (parent[root] != root)
            {
                root = parent[root];
            }

            while (parent[index] != index)
            {
                int next = parent[index];
                parent[index] = root;
                index = next;
            }

            return root;
        }
    }

    private sealed class IssueCollector
    {
        private readonly int maximum;
        private readonly List<PrintableMeshTopologyIssue> issues = [];
        private int omitted;

        public IssueCollector(int maximum)
        {
            this.maximum = maximum;
        }

        public void Add(PrintableMeshTopologyIssue issue)
        {
            if (issues.Count < maximum)
            {
                issues.Add(issue);
            }
            else
            {
                omitted++;
            }
        }

        public IReadOnlyList<PrintableMeshTopologyIssue> Complete()
        {
            if (omitted > 0)
            {
                if (issues.Count == maximum)
                {
                    issues.RemoveAt(issues.Count - 1);
                }

                issues.Add(new PrintableMeshTopologyIssue(
                    PrintableMeshTopologyCodes.IssueLimitReached,
                    $"{omitted + 1} additional validation issue(s) were omitted."));
            }

            return issues;
        }
    }

    private sealed class FiniteBounds
    {
        private double minimumX = double.PositiveInfinity;
        private double minimumY = double.PositiveInfinity;
        private double minimumZ = double.PositiveInfinity;
        private double maximumX = double.NegativeInfinity;
        private double maximumY = double.NegativeInfinity;
        private double maximumZ = double.NegativeInfinity;

        public bool HasValue { get; private set; }

        public double Diagonal
        {
            get
            {
                if (!HasValue)
                {
                    return 0.0;
                }

                double x = maximumX - minimumX;
                double y = maximumY - minimumY;
                double z = maximumZ - minimumZ;
                return Math.Sqrt(x * x + y * y + z * z);
            }
        }

        public double BoundsVolume =>
            !HasValue
                ? 0.0
                : (maximumX - minimumX) *
                  (maximumY - minimumY) *
                  (maximumZ - minimumZ);

        public DoublePoint Center =>
            !HasValue
                ? default
                : new DoublePoint(
                    (minimumX + maximumX) * 0.5,
                    (minimumY + maximumY) * 0.5,
                    (minimumZ + maximumZ) * 0.5);

        public void Include(Vector3 point)
        {
            HasValue = true;
            minimumX = Math.Min(minimumX, point.X);
            minimumY = Math.Min(minimumY, point.Y);
            minimumZ = Math.Min(minimumZ, point.Z);
            maximumX = Math.Max(maximumX, point.X);
            maximumY = Math.Max(maximumY, point.Y);
            maximumZ = Math.Max(maximumZ, point.Z);
        }

        public PrintableMeshBounds? ToPublicBounds()
        {
            if (!HasValue)
            {
                return null;
            }

            return new PrintableMeshBounds(
                new Vector3((float)minimumX, (float)minimumY, (float)minimumZ),
                new Vector3((float)maximumX, (float)maximumY, (float)maximumZ));
        }
    }
}
