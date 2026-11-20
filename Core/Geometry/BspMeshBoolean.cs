using System.Collections.Immutable;
using System.Numerics;

namespace DSTVER.Core.Geometry;

public enum MeshBooleanOperation
{
    Union,
    Subtract,
    Intersect
}

public static class MeshBooleanFailureCodes
{
    public const string InvalidLeftInput = "MBOOL001";
    public const string InvalidRightInput = "MBOOL002";
    public const string EmptyResult = "MBOOL003";
    public const string InvalidResult = "MBOOL004";
    public const string ComplexityLimit = "MBOOL005";
    public const string NumericalFailure = "MBOOL006";
}

/// <summary>
/// Deterministic BSP and output-cleanup policy. Distances are millimetres.
/// </summary>
public sealed class MeshBooleanOptions
{
    public double RelativeEpsilon { get; init; } = 1e-7;

    public double MinimumEpsilonMillimetres { get; init; } = 1e-6;

    public int MaximumBspDepth { get; init; } = 1024;

    public int MaximumGeneratedPolygons { get; init; } = 2_000_000;

    public int MaximumFailureDetails { get; init; } = 32;

    /// <summary>
    /// Upper bound for all planar numerical caps, expressed as
    /// epsilon × mesh-diagonal × this factor. The deliberately small default keeps
    /// repair below ordinary BO/IK feature areas.
    /// </summary>
    public double MaximumPlanarRepairAreaFactor { get; init; } = 20.0;

    internal void Validate()
    {
        if (!double.IsFinite(RelativeEpsilon) || RelativeEpsilon <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RelativeEpsilon),
                "Relative epsilon must be finite and positive.");
        }

        if (!double.IsFinite(MinimumEpsilonMillimetres) || MinimumEpsilonMillimetres <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MinimumEpsilonMillimetres),
                "Minimum epsilon must be finite and positive.");
        }

        if (MaximumBspDepth < 8)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaximumBspDepth),
                "Maximum BSP depth must be at least eight.");
        }

        if (MaximumGeneratedPolygons < 32)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaximumGeneratedPolygons),
                "Maximum generated polygon count must be at least 32.");
        }

        if (MaximumFailureDetails < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaximumFailureDetails),
                "At least one structured failure detail must be retained.");
        }

        if (!double.IsFinite(MaximumPlanarRepairAreaFactor) ||
            MaximumPlanarRepairAreaFactor <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaximumPlanarRepairAreaFactor),
                "The planar repair area factor must be finite and positive.");
        }
    }
}

public sealed record MeshBooleanFailure
{
    public MeshBooleanFailure(string code, string message, IEnumerable<string>? details = null)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("A boolean failure code is required.", nameof(code));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A boolean failure message is required.", nameof(message));
        }

        Code = code;
        Message = message;
        Details = (details ?? []).ToImmutableArray();
    }

    public string Code { get; }

    public string Message { get; }

    public ImmutableArray<string> Details { get; }

    public override string ToString() =>
        Details.IsEmpty
            ? $"[{Code}] {Message}"
            : $"[{Code}] {Message}{Environment.NewLine}" +
              string.Join(Environment.NewLine, Details);
}

public sealed class MeshBooleanResult
{
    private MeshBooleanResult(
        MeshBooleanOperation operation,
        Mesh? mesh,
        MeshBooleanFailure? failure,
        double epsilonMillimetres,
        PrintableMeshTopologyReport? leftInputValidation,
        PrintableMeshTopologyReport? rightInputValidation,
        PrintableMeshTopologyReport? outputValidation,
        IEnumerable<string>? cleanupNotes = null)
    {
        Operation = operation;
        Mesh = mesh;
        Failure = failure;
        EpsilonMillimetres = epsilonMillimetres;
        LeftInputValidation = leftInputValidation;
        RightInputValidation = rightInputValidation;
        OutputValidation = outputValidation;
        CleanupNotes = (cleanupNotes ?? []).ToImmutableArray();
    }

    public MeshBooleanOperation Operation { get; }

    public bool Succeeded => Mesh is not null && Failure is null;

    public Mesh? Mesh { get; }

    public MeshBooleanFailure? Failure { get; }

    public double EpsilonMillimetres { get; }

    public PrintableMeshTopologyReport? LeftInputValidation { get; }

    public PrintableMeshTopologyReport? RightInputValidation { get; }

    public PrintableMeshTopologyReport? OutputValidation { get; }

    /// <summary>
    /// Deterministic numerical-cleanup actions applied before the output passed topology
    /// validation. An empty collection means no repair beyond standard welding occurred.
    /// </summary>
    public ImmutableArray<string> CleanupNotes { get; }

    internal static MeshBooleanResult Success(
        MeshBooleanOperation operation,
        Mesh mesh,
        double epsilonMillimetres,
        PrintableMeshTopologyReport leftInputValidation,
        PrintableMeshTopologyReport rightInputValidation,
        PrintableMeshTopologyReport outputValidation,
        IEnumerable<string>? cleanupNotes = null) =>
        new(
            operation,
            mesh,
            null,
            epsilonMillimetres,
            leftInputValidation,
            rightInputValidation,
            outputValidation,
            cleanupNotes);

    internal static MeshBooleanResult Failed(
        MeshBooleanOperation operation,
        MeshBooleanFailure failure,
        double epsilonMillimetres,
        PrintableMeshTopologyReport? leftInputValidation = null,
        PrintableMeshTopologyReport? rightInputValidation = null,
        PrintableMeshTopologyReport? outputValidation = null) =>
        new(
            operation,
            null,
            failure,
            epsilonMillimetres,
            leftInputValidation,
            rightInputValidation,
            outputValidation);
}

/// <summary>
/// Closed-volume polygonal boolean based on the classic deterministic BSP clipping
/// algorithm. Inputs and output are checked as coordinate-welded closed manifolds by the
/// bounded topology gate; this does not claim end-to-end printability.
/// This is a mesh boolean, not an analytic CAD-kernel operation.
/// </summary>
public static class BspMeshBoolean
{
    // A tessellated planar patch may merge collinear boundary segments. Reuse
    // the boolean mesher's edge conformance before accepting the patched shell.
    internal static Mesh? TryConformEdges(Mesh source, CancellationToken token)
    {
        var options = new MeshBooleanOptions();
        var context = new OperationContext(options, ResolveEpsilon(source,source,options),token);
        try
        {
            var mesh = BuildCleanMesh(ConvertToPolygons(source,context),context);
            return PrintableMeshTopologyValidator.Validate(mesh,cancellationToken:token).IsPrintable ? mesh : null;
        }
        catch (MeshBooleanInternalException) { return null; }
    }

    public static MeshBooleanResult Union(
        Mesh left,
        Mesh right,
        MeshBooleanOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Execute(MeshBooleanOperation.Union, left, right, options, cancellationToken);

    public static MeshBooleanResult Subtract(
        Mesh left,
        Mesh right,
        MeshBooleanOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Execute(MeshBooleanOperation.Subtract, left, right, options, cancellationToken);

    public static MeshBooleanResult Intersect(
        Mesh left,
        Mesh right,
        MeshBooleanOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Execute(MeshBooleanOperation.Intersect, left, right, options, cancellationToken);

    public static MeshBooleanResult Execute(
        MeshBooleanOperation operation,
        Mesh left,
        Mesh right,
        MeshBooleanOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        options ??= new MeshBooleanOptions();
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();

        double epsilon = ResolveEpsilon(left, right, options);
        PrintableMeshTopologyOptions validationOptions = CreateValidationOptions(epsilon);

        PreparedInput leftInput = PrepareInput(
            left,
            "left",
            MeshBooleanFailureCodes.InvalidLeftInput,
            validationOptions,
            options,
            cancellationToken);
        if (leftInput.Failure is not null)
        {
            return MeshBooleanResult.Failed(
                operation,
                leftInput.Failure,
                epsilon,
                leftInput.Validation);
        }

        PreparedInput rightInput = PrepareInput(
            right,
            "right",
            MeshBooleanFailureCodes.InvalidRightInput,
            validationOptions,
            options,
            cancellationToken);
        if (rightInput.Failure is not null)
        {
            return MeshBooleanResult.Failed(
                operation,
                rightInput.Failure,
                epsilon,
                leftInput.Validation,
                rightInput.Validation);
        }

        var context = new OperationContext(options, epsilon, cancellationToken);
        try
        {
            List<CsgPolygon> leftPolygons = ConvertToPolygons(leftInput.Mesh!, context);
            List<CsgPolygon> rightPolygons = ConvertToPolygons(rightInput.Mesh!, context);
            if (leftPolygons.Count == 0 || rightPolygons.Count == 0)
            {
                return MeshBooleanResult.Failed(
                    operation,
                    new MeshBooleanFailure(
                        MeshBooleanFailureCodes.NumericalFailure,
                        "A validated input produced no usable BSP polygons."),
                    epsilon,
                    leftInput.Validation,
                    rightInput.Validation);
            }

            var leftNode = new BspNode(leftPolygons, context, 0);
            var rightNode = new BspNode(rightPolygons, context, 0);
            switch (operation)
            {
                case MeshBooleanOperation.Union:
                    ExecuteUnion(leftNode, rightNode, context);
                    break;
                case MeshBooleanOperation.Subtract:
                    ExecuteSubtract(leftNode, rightNode, context);
                    break;
                case MeshBooleanOperation.Intersect:
                    ExecuteIntersect(leftNode, rightNode, context);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation), operation, null);
            }

            List<CsgPolygon> resultPolygons = leftNode.AllPolygons(context);
            if (resultPolygons.Count == 0)
            {
                return MeshBooleanResult.Failed(
                    operation,
                    new MeshBooleanFailure(
                        MeshBooleanFailureCodes.EmptyResult,
                        $"{operation} removed all polygonal volume."),
                    epsilon,
                    leftInput.Validation,
                    rightInput.Validation);
            }

            Mesh resultMesh = BuildCleanMesh(resultPolygons, context);
            if (resultMesh.Triangles.Count == 0)
            {
                return MeshBooleanResult.Failed(
                    operation,
                    new MeshBooleanFailure(
                        MeshBooleanFailureCodes.EmptyResult,
                        $"{operation} produced no non-degenerate output triangles."),
                    epsilon,
                    leftInput.Validation,
                    rightInput.Validation);
            }

            NormalizePositiveWinding(resultMesh, epsilon, cancellationToken);
            PrintableMeshTopologyReport outputValidation =
                PrintableMeshTopologyValidator.Validate(
                    resultMesh,
                    validationOptions,
                    cancellationToken);
            ImmutableArray<string> cleanupNotes = ImmutableArray<string>.Empty;
            if (!outputValidation.IsPrintable &&
                CanAttemptPlanarBoundaryRepair(outputValidation))
            {
                bool repaired = TryCloseSmallPlanarBoundaryLoops(
                    resultMesh,
                    context,
                    out Mesh? repairedMesh,
                    out ImmutableArray<string> repairNotes);
                cleanupNotes = repairNotes;
                if (repaired)
                {
                    PrintableMeshTopologyReport repairedValidation =
                        PrintableMeshTopologyValidator.Validate(
                            repairedMesh!,
                            validationOptions,
                            cancellationToken);
                    if (repairedValidation.IsPrintable)
                    {
                        resultMesh = repairedMesh!;
                        outputValidation = repairedValidation;
                    }
                    else if (TryCollapseSingleTinyBoundarySliver(
                                 repairedMesh!,
                                 context,
                                 validationOptions,
                                 out Mesh? collapsedMesh,
                                 out PrintableMeshTopologyReport? collapsedValidation,
                                 out string? collapseNote))
                    {
                        resultMesh = collapsedMesh!;
                        outputValidation = collapsedValidation!;
                        cleanupNotes = cleanupNotes.Add(collapseNote!);
                    }
                    else
                    {
                        cleanupNotes = cleanupNotes.Add(
                            "Planar boundary caps were generated but the repaired mesh " +
                            $"still failed topology validation: {repairedValidation.ToDiagnosticText()}");
                    }
                }
            }

            if (outputValidation.IsPrintable)
            {
                Mesh qualityMesh = ImproveCoplanarTriangleQuality(
                    resultMesh,
                    epsilon,
                    cancellationToken,
                    out int flippedEdges);
                if (flippedEdges > 0)
                {
                    PrintableMeshTopologyReport qualityValidation =
                        PrintableMeshTopologyValidator.Validate(
                            qualityMesh,
                            validationOptions,
                            cancellationToken);
                    if (qualityValidation.IsPrintable)
                    {
                        resultMesh = qualityMesh;
                        outputValidation = qualityValidation;
                        cleanupNotes = cleanupNotes.Add(
                            $"Flipped {flippedEdges} coplanar triangulation diagonal(s) " +
                            "to remove sub-tolerance sliver facets without changing the surface.");
                    }
                }
            }

            if (!outputValidation.IsPrintable)
            {
                return MeshBooleanResult.Failed(
                    operation,
                    new MeshBooleanFailure(
                        MeshBooleanFailureCodes.InvalidResult,
                        $"{operation} did not produce one closed, consistently oriented manifold volume.",
                        ValidationDetails(
                                outputValidation,
                                Math.Min(8, options.MaximumFailureDetails))
                            .Concat(cleanupNotes)
                            .Concat(DescribeBoundaryComponents(resultMesh))
                            .Take(options.MaximumFailureDetails)),
                    epsilon,
                    leftInput.Validation,
                    rightInput.Validation,
                    outputValidation);
            }

            return MeshBooleanResult.Success(
                operation,
                resultMesh,
                epsilon,
                leftInput.Validation!,
                rightInput.Validation!,
                outputValidation,
                cleanupNotes);
        }
        catch (MeshBooleanInternalException exception)
        {
            return MeshBooleanResult.Failed(
                operation,
                new MeshBooleanFailure(exception.Code, exception.Message, exception.Details),
                epsilon,
                leftInput.Validation,
                rightInput.Validation);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return MeshBooleanResult.Failed(
                operation,
                new MeshBooleanFailure(
                    MeshBooleanFailureCodes.NumericalFailure,
                    $"{operation} failed during BSP construction or mesh cleanup.",
                    [$"{exception.GetType().Name}: {exception.Message}"]),
                epsilon,
                leftInput.Validation,
                rightInput.Validation);
        }
    }

    private static PreparedInput PrepareInput(
        Mesh source,
        string label,
        string failureCode,
        PrintableMeshTopologyOptions validationOptions,
        MeshBooleanOptions booleanOptions,
        CancellationToken cancellationToken)
    {
        PrintableMeshTopologyReport validation =
            PrintableMeshTopologyValidator.Validate(source, validationOptions, cancellationToken);
        if (validation.IsPrintable)
        {
            return new PreparedInput(source, validation, null);
        }

        bool canNormalize =
            validation.SignedVolumeCubicMillimetres < -validation.VolumeToleranceCubicMillimetres &&
            validation.NonFiniteVertexCount == 0 &&
            validation.InvalidIndexCount == 0 &&
            validation.DegenerateTriangleCount == 0 &&
            validation.DuplicateFaceCount == 0 &&
            validation.BoundaryEdgeCount == 0 &&
            validation.NonManifoldEdgeCount == 0 &&
            validation.WindingConflictCount == 0 &&
            validation.ConnectedComponentCount == 1 &&
            validation.Issues.All(issue =>
                issue.Code == PrintableMeshTopologyCodes.NonPositiveVolume);
        if (canNormalize)
        {
            Mesh normalized = CloneWithReversedTriangles(source, cancellationToken);
            PrintableMeshTopologyReport normalizedValidation =
                PrintableMeshTopologyValidator.Validate(
                    normalized,
                    validationOptions,
                    cancellationToken);
            if (normalizedValidation.IsPrintable)
            {
                return new PreparedInput(normalized, normalizedValidation, null);
            }

            validation = normalizedValidation;
        }

        return new PreparedInput(
            null,
            validation,
            new MeshBooleanFailure(
                failureCode,
                $"The {label} mesh did not pass the closed-manifold input gate.",
                ValidationDetails(validation, booleanOptions.MaximumFailureDetails)));
    }

    private static Mesh CloneWithReversedTriangles(
        Mesh source,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<int> sourceIndices = source.Triangles.Count > 0
            ? source.Triangles
            : source.Indices;
        var reversed = new List<int>(sourceIndices.Count);
        for (int offset = 0; offset + 2 < sourceIndices.Count; offset += 3)
        {
            cancellationToken.ThrowIfCancellationRequested();
            reversed.Add(sourceIndices[offset]);
            reversed.Add(sourceIndices[offset + 2]);
            reversed.Add(sourceIndices[offset + 1]);
        }

        return BuildMesh.CompileFromData(source.Vertices, reversed);
    }

    private static IEnumerable<string> ValidationDetails(
        PrintableMeshTopologyReport report,
        int maximum)
    {
        yield return
            $"BoundaryEdges={report.BoundaryEdgeCount}; " +
            $"NonManifoldEdges={report.NonManifoldEdgeCount}; " +
            $"WindingConflicts={report.WindingConflictCount}; " +
            $"Components={report.ConnectedComponentCount}; " +
            $"SignedVolumeMm3={report.SignedVolumeCubicMillimetres:R}";
        foreach (PrintableMeshTopologyIssue issue in report.Issues.Take(Math.Max(0, maximum - 1)))
        {
            yield return $"[{issue.Code}] {issue.Message}";
        }
    }

    private static IEnumerable<string> DescribeBoundaryComponents(Mesh mesh)
    {
        var edgeCounts = new Dictionary<(int A, int B), int>();
        var trianglesByEdge = new Dictionary<(int A, int B), List<int>>();
        for (int offset = 0; offset + 2 < mesh.Triangles.Count; offset += 3)
        {
            int triangleIndex = offset / 3;
            int a = mesh.Triangles[offset];
            int b = mesh.Triangles[offset + 1];
            int c = mesh.Triangles[offset + 2];
            AddEdge(a, b, triangleIndex);
            AddEdge(b, c, triangleIndex);
            AddEdge(c, a, triangleIndex);
        }

        List<(int A, int B)> boundary = edgeCounts
            .Where(pair => pair.Value == 1)
            .Select(pair => pair.Key)
            .ToList();
        if (boundary.Count == 0)
        {
            yield break;
        }

        var adjacency = new Dictionary<int, List<int>>();
        foreach ((int a, int b) in boundary)
        {
            AddNeighbor(a, b);
            AddNeighbor(b, a);
        }

        var remaining = new HashSet<int>(adjacency.Keys);
        int componentIndex = 0;
        while (remaining.Count > 0 && componentIndex < 16)
        {
            int seed = remaining.Min();
            var queue = new Queue<int>();
            var vertices = new List<int>();
            queue.Enqueue(seed);
            remaining.Remove(seed);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                vertices.Add(current);
                foreach (int neighbor in adjacency[current])
                {
                    if (remaining.Remove(neighbor))
                    {
                        queue.Enqueue(neighbor);
                    }
                }
            }

            Vector3 minimum = mesh.Vertices[vertices[0]];
            Vector3 maximum = minimum;
            foreach (int vertex in vertices)
            {
                minimum = Vector3.Min(minimum, mesh.Vertices[vertex]);
                maximum = Vector3.Max(maximum, mesh.Vertices[vertex]);
            }

            int edgeCount = boundary.Count(edge =>
                vertices.Contains(edge.A) && vertices.Contains(edge.B));
            int incidentTriangleCount = boundary
                .Where(edge => vertices.Contains(edge.A) && vertices.Contains(edge.B))
                .SelectMany(edge => trianglesByEdge[edge])
                .Distinct()
                .Count();
            string degrees = string.Join(
                ",",
                vertices
                    .GroupBy(vertex => adjacency[vertex].Count)
                    .OrderBy(group => group.Key)
                    .Select(group => $"{group.Key}x{group.Count()}"));
            yield return
                $"BoundaryComponent[{componentIndex}] Vertices={vertices.Count}; Edges={edgeCount}; " +
                $"IncidentTriangles={incidentTriangleCount}; Degrees={degrees}; " +
                $"Min=({minimum.X:R},{minimum.Y:R},{minimum.Z:R}); " +
                $"Max=({maximum.X:R},{maximum.Y:R},{maximum.Z:R}).";
            componentIndex++;
        }

        void AddEdge(int first, int second, int triangleIndex)
        {
            (int A, int B) key = first <= second
                ? (first, second)
                : (second, first);
            edgeCounts[key] = edgeCounts.TryGetValue(key, out int count)
                ? count + 1
                : 1;
            if (!trianglesByEdge.TryGetValue(key, out List<int>? triangles))
            {
                triangles = [];
                trianglesByEdge.Add(key, triangles);
            }

            triangles.Add(triangleIndex);
        }

        void AddNeighbor(int first, int second)
        {
            if (!adjacency.TryGetValue(first, out List<int>? neighbors))
            {
                neighbors = [];
                adjacency.Add(first, neighbors);
            }

            neighbors.Add(second);
        }
    }

    private static PrintableMeshTopologyOptions CreateValidationOptions(double epsilon) =>
        new()
        {
            RelativeWeldTolerance = 1e-12,
            MinimumWeldToleranceMillimetres = epsilon,
            MinimumDegenerateAreaSquareMillimetres =
                Math.Max(1e-12, epsilon * epsilon * 1e-3),
            RelativeVolumeTolerance = 1e-12,
            MinimumVolumeToleranceCubicMillimetres = epsilon * epsilon * epsilon,
            MaximumReportedIssues = 256
        };

    private static double ResolveEpsilon(
        Mesh left,
        Mesh right,
        MeshBooleanOptions options)
    {
        DoubleBounds bounds = default;
        IncludeMeshBounds(ref bounds, left);
        IncludeMeshBounds(ref bounds, right);
        return Math.Max(
            options.MinimumEpsilonMillimetres,
            bounds.Diagonal * options.RelativeEpsilon);
    }

    private static void IncludeMeshBounds(ref DoubleBounds bounds, Mesh mesh)
    {
        foreach (Vector3 point in mesh.Vertices)
        {
            if (float.IsFinite(point.X) &&
                float.IsFinite(point.Y) &&
                float.IsFinite(point.Z))
            {
                bounds.Include(new CsgVector(point.X, point.Y, point.Z));
            }
        }
    }

    private static List<CsgPolygon> ConvertToPolygons(
        Mesh mesh,
        OperationContext context)
    {
        IReadOnlyList<int> indices = mesh.Triangles.Count > 0
            ? mesh.Triangles
            : mesh.Indices;
        var polygons = new List<CsgPolygon>(indices.Count / 3);
        for (int offset = 0; offset + 2 < indices.Count; offset += 3)
        {
            context.Checkpoint();
            var vertices = new List<CsgVector>(3)
            {
                ToCsg(mesh.Vertices[indices[offset]]),
                ToCsg(mesh.Vertices[indices[offset + 1]]),
                ToCsg(mesh.Vertices[indices[offset + 2]])
            };
            RotateToDeterministicStart(vertices);
            CsgPolygon? polygon = CsgPolygon.TryCreate(vertices, context);
            if (polygon is not null)
            {
                polygons.Add(polygon);
            }
        }

        polygons.Sort(CsgPolygonComparer.Instance);
        return polygons;
    }

    private static CsgVector ToCsg(Vector3 point) => new(point.X, point.Y, point.Z);

    private static void RotateToDeterministicStart(List<CsgVector> vertices)
    {
        int minimum = 0;
        for (int index = 1; index < vertices.Count; index++)
        {
            if (CsgVectorComparer.Instance.Compare(vertices[index], vertices[minimum]) < 0)
            {
                minimum = index;
            }
        }

        if (minimum == 0)
        {
            return;
        }

        CsgVector[] copy = vertices.ToArray();
        for (int index = 0; index < copy.Length; index++)
        {
            vertices[index] = copy[(minimum + index) % copy.Length];
        }
    }

    private static void ExecuteUnion(
        BspNode left,
        BspNode right,
        OperationContext context)
    {
        left.ClipTo(right, context);
        right.ClipTo(left, context);
        right.Invert(context);
        right.ClipTo(left, context);
        right.Invert(context);
        left.Build(right.AllPolygons(context), context, 0);
    }

    private static void ExecuteSubtract(
        BspNode left,
        BspNode right,
        OperationContext context)
    {
        left.Invert(context);
        left.ClipTo(right, context);
        right.ClipTo(left, context);
        right.Invert(context);
        right.ClipTo(left, context);
        right.Invert(context);
        left.Build(right.AllPolygons(context), context, 0);
        left.Invert(context);
    }

    private static void ExecuteIntersect(
        BspNode left,
        BspNode right,
        OperationContext context)
    {
        left.Invert(context);
        right.ClipTo(left, context);
        right.Invert(context);
        left.ClipTo(right, context);
        right.ClipTo(left, context);
        left.Build(right.AllPolygons(context), context, 0);
        left.Invert(context);
    }

    private static bool CanAttemptPlanarBoundaryRepair(
        PrintableMeshTopologyReport report) =>
        report.BoundaryEdgeCount > 0 &&
        report.BoundaryEdgeCount <= 2_048 &&
        report.NonFiniteVertexCount == 0 &&
        report.InvalidIndexCount == 0 &&
        report.DegenerateTriangleCount == 0 &&
        report.DuplicateFaceCount == 0 &&
        report.NonManifoldEdgeCount == 0 &&
        report.WindingConflictCount == 0 &&
        report.ConnectedComponentCount == 1 &&
        report.SignedVolumeCubicMillimetres > report.VolumeToleranceCubicMillimetres &&
        report.Issues.All(issue =>
            issue.Code == PrintableMeshTopologyCodes.BoundaryEdge);

    /// <summary>
    /// Closes only small, planar numerical sliver loops left by coplanar BSP edge
    /// conformance. The repair is deliberately bounded by edge count and total cap area,
    /// and its result must still pass the full closed-manifold topology validator.
    /// </summary>
    private static bool TryCloseSmallPlanarBoundaryLoops(
        Mesh source,
        OperationContext context,
        out Mesh? repaired,
        out ImmutableArray<string> notes)
    {
        repaired = null;
        notes = ImmutableArray<string>.Empty;
        var edges = new Dictionary<(int A, int B), List<(int From, int To)>>();
        for (int offset = 0; offset + 2 < source.Triangles.Count; offset += 3)
        {
            context.Checkpoint();
            int a = source.Triangles[offset];
            int b = source.Triangles[offset + 1];
            int c = source.Triangles[offset + 2];
            AddEdge(a, b);
            AddEdge(b, c);
            AddEdge(c, a);
        }

        List<(int Start, int End)> boundary = edges
            .Where(pair => pair.Value.Count == 1)
            .Select(pair =>
            {
                (int from, int to) = pair.Value[0];
                // Reverse the existing incident-triangle edge so the cap has the opposite
                // traversal and therefore consistent manifold winding.
                return (Start: to, End: from);
            })
            .OrderBy(edge => edge.Start)
            .ThenBy(edge => edge.End)
            .ToList();
        if (boundary.Count == 0 || boundary.Count > 2_048)
        {
            notes =
            [
                $"Planar boundary repair rejected boundary edge count {boundary.Count}."
            ];
            return false;
        }

        var outgoing = new Dictionary<int, List<int>>();
        var incomingCount = new Dictionary<int, int>();
        for (int edgeIndex = 0; edgeIndex < boundary.Count; edgeIndex++)
        {
            (int start, int end) = boundary[edgeIndex];
            if (!outgoing.TryGetValue(start, out List<int>? edgeIndices))
            {
                edgeIndices = [];
                outgoing.Add(start, edgeIndices);
            }

            edgeIndices.Add(edgeIndex);
            incomingCount[end] = incomingCount.TryGetValue(end, out int count)
                ? count + 1
                : 1;
        }

        if (outgoing.Any(pair => pair.Value.Count != 1) ||
            outgoing.Keys.Any(vertex =>
                !incomingCount.TryGetValue(vertex, out int count) || count != 1) ||
            incomingCount.Keys.Any(vertex => !outgoing.ContainsKey(vertex)))
        {
            notes =
            [
                "Planar boundary repair rejected a boundary graph that was not a set " +
                "of consistently oriented simple loops."
            ];
            return false;
        }

        var points = source.Vertices
            .Select(point => new CsgVector(point.X, point.Y, point.Z))
            .ToArray();
        var capTriangles = new List<IndexTriangle>();
        var visited = new bool[boundary.Count];
        int loopCount = 0;
        double totalCapArea = 0;
        double boundsDiagonal = ResolveMeshDiagonal(source);
        double maximumTotalCapArea = Math.Max(
            context.Epsilon * context.Epsilon * 16.0,
            context.Epsilon *
            Math.Max(1.0, boundsDiagonal) *
            context.Options.MaximumPlanarRepairAreaFactor);
        double planarTolerance = context.Epsilon * 8.0;
        var repairTriangulationContext = new OperationContext(
            context.Options,
            Math.Max(1e-12, context.Epsilon * context.Epsilon * 0.25),
            context.CancellationToken);

        for (int seed = 0; seed < boundary.Count; seed++)
        {
            if (visited[seed])
            {
                continue;
            }

            var loop = new List<int>();
            int edgeIndex = seed;
            int startVertex = boundary[seed].Start;
            int guard = 0;
            while (!visited[edgeIndex] && guard++ <= boundary.Count)
            {
                context.Checkpoint();
                visited[edgeIndex] = true;
                (int start, int end) = boundary[edgeIndex];
                loop.Add(start);
                if (end == startVertex)
                {
                    break;
                }

                edgeIndex = outgoing[end][0];
            }

            if (guard > boundary.Count ||
                loop.Count < 3 ||
                boundary[edgeIndex].End != startVertex)
            {
                notes =
                [
                    $"Planar boundary repair could not close loop {loopCount} " +
                    $"(vertices={loop.Count}, guard={guard})."
                ];
                return false;
            }

            CsgVector loopNormal = CalculateLoopNormal(loop, points);
            double normalLength = loopNormal.Length;
            double loopArea = normalLength * 0.5;
            if (!double.IsFinite(loopArea) ||
                loopArea <= context.Epsilon * context.Epsilon * 0.5)
            {
                notes =
                [
                    $"Planar boundary repair rejected loop {loopCount} area " +
                    $"{loopArea:R} mm^2 at epsilon {context.Epsilon:R} mm."
                ];
                return false;
            }

            CsgVector unitNormal = loopNormal.Normalized();
            CsgVector origin = points[loop[0]];
            foreach (int vertex in loop)
            {
                double distance = Math.Abs(
                    CsgVector.Dot(points[vertex] - origin, unitNormal));
                if (!double.IsFinite(distance) || distance > planarTolerance)
                {
                    notes =
                    [
                        $"Planar boundary repair rejected loop {loopCount}: point-to-plane " +
                        $"distance {distance:R} mm exceeded {planarTolerance:R} mm."
                    ];
                    return false;
                }
            }

            totalCapArea += loopArea;
            if (totalCapArea > maximumTotalCapArea)
            {
                notes =
                [
                    $"Planar boundary repair cap area {totalCapArea:R} mm^2 exceeded " +
                    $"the bounded maximum {maximumTotalCapArea:R} mm^2."
                ];
                return false;
            }

            int priorTriangleCount = capTriangles.Count;
            TriangulateConvexLoop(
                loop,
                points,
                capTriangles,
                repairTriangulationContext);
            if (capTriangles.Count == priorTriangleCount)
            {
                notes =
                [
                    $"Planar boundary repair could not triangulate loop {loopCount}."
                ];
                return false;
            }

            loopCount++;
        }

        if (visited.Any(value => !value) || loopCount == 0)
        {
            notes =
            [
                $"Planar boundary repair left unvisited edges or found no loops " +
                $"(loops={loopCount})."
            ];
            return false;
        }

        List<int> indices = new(source.Triangles.Count + capTriangles.Count * 3);
        indices.AddRange(source.Triangles);
        foreach (IndexTriangle triangle in capTriangles)
        {
            indices.Add(triangle.A);
            indices.Add(triangle.B);
            indices.Add(triangle.C);
        }

        repaired = BuildMesh.CompileFromData(source.Vertices, indices);
        notes =
        [
            $"Closed {loopCount} planar numerical boundary loop(s) with " +
            $"{capTriangles.Count} cap triangle(s); total cap area " +
            $"{totalCapArea:R} mm^2 (bounded maximum {maximumTotalCapArea:R} mm^2)."
        ];
        return true;

        void AddEdge(int from, int to)
        {
            (int A, int B) key = from <= to
                ? (from, to)
                : (to, from);
            if (!edges.TryGetValue(key, out List<(int From, int To)>? values))
            {
                values = [];
                edges.Add(key, values);
            }

            values.Add((from, to));
        }
    }

    private static bool TryCollapseSingleTinyBoundarySliver(
        Mesh source,
        OperationContext context,
        PrintableMeshTopologyOptions validationOptions,
        out Mesh? collapsed,
        out PrintableMeshTopologyReport? validation,
        out string? note)
    {
        collapsed = null;
        validation = null;
        note = null;
        double validationAreaTolerance = context.Epsilon * context.Epsilon * 0.5;
        var retainedTriangles = new List<IndexTriangle>();
        for (int offset = 0; offset + 2 < source.Triangles.Count; offset += 3)
        {
            int a = source.Triangles[offset];
            int b = source.Triangles[offset + 1];
            int c = source.Triangles[offset + 2];
            var pa = new CsgVector(
                source.Vertices[a].X,
                source.Vertices[a].Y,
                source.Vertices[a].Z);
            var pb = new CsgVector(
                source.Vertices[b].X,
                source.Vertices[b].Y,
                source.Vertices[b].Z);
            var pc = new CsgVector(
                source.Vertices[c].X,
                source.Vertices[c].Y,
                source.Vertices[c].Z);
            if (a != b &&
                b != c &&
                c != a &&
                TriangleArea(pa, pb, pc) > validationAreaTolerance)
            {
                retainedTriangles.Add(new IndexTriangle(a, b, c));
            }
        }

        var edgeCounts = new Dictionary<(int A, int B), int>();
        foreach (IndexTriangle triangle in retainedTriangles)
        {
            CountEdge(triangle.A, triangle.B);
            CountEdge(triangle.B, triangle.C);
            CountEdge(triangle.C, triangle.A);
        }

        List<(int A, int B)> boundary = edgeCounts
            .Where(pair => pair.Value == 1)
            .Select(pair => pair.Key)
            .ToList();
        int[] vertices = boundary
            .SelectMany(edge => new[] { edge.A, edge.B })
            .Distinct()
            .ToArray();
        if (boundary.Count != 3 || vertices.Length != 3)
        {
            return false;
        }

        double loopArea = TriangleArea(
            ToCsg(vertices[0]),
            ToCsg(vertices[1]),
            ToCsg(vertices[2]));
        if (loopArea > validationAreaTolerance * 1.05)
        {
            return false;
        }

        List<(int Source, int Target, double Distance)> collapseCandidates = boundary
            .SelectMany(edge =>
            {
                double distance = (ToCsg(edge.A) - ToCsg(edge.B)).Length;
                return new[]
                {
                    (Source: edge.A, Target: edge.B, Distance: distance),
                    (Source: edge.B, Target: edge.A, Distance: distance)
                };
            })
            .Where(candidate =>
                candidate.Distance <= context.Epsilon * 32.0)
            .OrderBy(candidate => candidate.Distance)
            .ThenBy(candidate => candidate.Source)
            .ThenBy(candidate => candidate.Target)
            .ToList();

        foreach ((int sourceVertex, int targetVertex, double distance) in collapseCandidates)
        {
            context.Checkpoint();
            var candidateTriangles = new List<IndexTriangle>(retainedTriangles.Count);
            foreach (IndexTriangle triangle in retainedTriangles)
            {
                int a = triangle.A == sourceVertex ? targetVertex : triangle.A;
                int b = triangle.B == sourceVertex ? targetVertex : triangle.B;
                int c = triangle.C == sourceVertex ? targetVertex : triangle.C;
                if (a == b || b == c || c == a)
                {
                    continue;
                }

                if (TriangleArea(ToCsg(a), ToCsg(b), ToCsg(c)) <=
                    validationAreaTolerance)
                {
                    continue;
                }

                candidateTriangles.Add(new IndexTriangle(a, b, c));
            }

            candidateTriangles = RemoveDegenerateAndDuplicateFloatTriangles(
                candidateTriangles,
                source.Vertices,
                context);
            Mesh candidateMesh = BuildMesh.CompileFromData(
                source.Vertices,
                candidateTriangles.SelectMany(triangle =>
                    new[] { triangle.A, triangle.B, triangle.C }));
            PrintableMeshTopologyReport candidateValidation =
                PrintableMeshTopologyValidator.Validate(
                    candidateMesh,
                    validationOptions,
                    context.CancellationToken);
            if (!candidateValidation.IsPrintable)
            {
                continue;
            }

            collapsed = candidateMesh;
            validation = candidateValidation;
            note =
                $"Collapsed one sub-tolerance boundary sliver by {distance:R} mm " +
                $"after planar cap cleanup (area {loopArea:R} mm^2).";
            return true;
        }

        return false;

        void CountEdge(int first, int second)
        {
            (int A, int B) key = first <= second
                ? (first, second)
                : (second, first);
            edgeCounts[key] = edgeCounts.TryGetValue(key, out int count)
                ? count + 1
                : 1;
        }

        CsgVector ToCsg(int vertex)
        {
            Vector3 point = source.Vertices[vertex];
            return new CsgVector(point.X, point.Y, point.Z);
        }
    }

    private static double ResolveMeshDiagonal(Mesh mesh)
    {
        if (mesh.Vertices.Count == 0)
        {
            return 0;
        }

        Vector3 minimum = mesh.Vertices[0];
        Vector3 maximum = minimum;
        foreach (Vector3 point in mesh.Vertices)
        {
            minimum = Vector3.Min(minimum, point);
            maximum = Vector3.Max(maximum, point);
        }

        return (maximum - minimum).Length();
    }

    private static Mesh ImproveCoplanarTriangleQuality(
        Mesh source,
        double epsilon,
        CancellationToken cancellationToken,
        out int flippedEdges)
    {
        var triangles = new List<IndexTriangle>(source.Triangles.Count / 3);
        for (int offset = 0; offset + 2 < source.Triangles.Count; offset += 3)
        {
            triangles.Add(new IndexTriangle(
                source.Triangles[offset],
                source.Triangles[offset + 1],
                source.Triangles[offset + 2]));
        }

        flippedEdges = 0;
        double targetAltitude = epsilon * 4.0;
        for (int pass = 0; pass < 8; pass++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var usesByEdge =
                new Dictionary<(int A, int B), List<TriangleEdgeUse>>();
            for (int triangleIndex = 0;
                 triangleIndex < triangles.Count;
                 triangleIndex++)
            {
                IndexTriangle triangle = triangles[triangleIndex];
                AddUse(triangle.A, triangle.B, triangle.C, triangleIndex);
                AddUse(triangle.B, triangle.C, triangle.A, triangleIndex);
                AddUse(triangle.C, triangle.A, triangle.B, triangleIndex);
            }

            var candidates = new List<DiagonalFlipCandidate>();
            foreach (KeyValuePair<(int A, int B), List<TriangleEdgeUse>> pair in
                     usesByEdge)
            {
                List<TriangleEdgeUse> uses = pair.Value;
                if (uses.Count != 2)
                {
                    continue;
                }

                TriangleEdgeUse first = uses[0];
                TriangleEdgeUse second = uses[1];
                if (first.From != second.To || first.To != second.From)
                {
                    continue;
                }

                int u = first.From;
                int v = first.To;
                int a = first.Opposite;
                int b = second.Opposite;
                if (a == b || a == u || a == v || b == u || b == v)
                {
                    continue;
                }

                (int A, int B) proposedEdge = a <= b ? (a, b) : (b, a);
                if (usesByEdge.ContainsKey(proposedEdge))
                {
                    continue;
                }

                Vector3 pu = source.Vertices[u];
                Vector3 pv = source.Vertices[v];
                Vector3 pa = source.Vertices[a];
                Vector3 pb = source.Vertices[b];
                CsgVector csgU = ToCsgVector(pu);
                CsgVector csgV = ToCsgVector(pv);
                CsgVector csgA = ToCsgVector(pa);
                CsgVector csgB = ToCsgVector(pb);
                CsgVector firstNormal = CsgVector.Cross(
                    csgV - csgU,
                    csgA - csgU);
                CsgVector secondNormal = CsgVector.Cross(
                    csgU - csgV,
                    csgB - csgV);
                double firstNormalLength = firstNormal.Length;
                double secondNormalLength = secondNormal.Length;
                if (firstNormalLength <= 0 || secondNormalLength <= 0)
                {
                    continue;
                }

                double normalAlignment =
                    CsgVector.Dot(firstNormal, secondNormal) /
                    (firstNormalLength * secondNormalLength);
                if (normalAlignment < 0.999999)
                {
                    continue;
                }

                CsgVector unitNormal = firstNormal.Normalized();
                double planeDistance = Math.Abs(
                    CsgVector.Dot(csgB - csgU, unitNormal));
                if (planeDistance > epsilon * 2.0)
                {
                    continue;
                }

                var replacementFirst = new IndexTriangle(a, u, b);
                var replacementSecond = new IndexTriangle(a, b, v);
                CsgVector replacementFirstNormal = CsgVector.Cross(
                    ToCsgVector(source.Vertices[replacementFirst.B]) -
                    ToCsgVector(source.Vertices[replacementFirst.A]),
                    ToCsgVector(source.Vertices[replacementFirst.C]) -
                    ToCsgVector(source.Vertices[replacementFirst.A]));
                CsgVector replacementSecondNormal = CsgVector.Cross(
                    ToCsgVector(source.Vertices[replacementSecond.B]) -
                    ToCsgVector(source.Vertices[replacementSecond.A]),
                    ToCsgVector(source.Vertices[replacementSecond.C]) -
                    ToCsgVector(source.Vertices[replacementSecond.A]));
                if (CsgVector.Dot(replacementFirstNormal, firstNormal) <= 0 ||
                    CsgVector.Dot(replacementSecondNormal, firstNormal) <= 0)
                {
                    continue;
                }

                double oldQuality = Math.Min(
                    TriangleMinimumAltitude(
                        source.Vertices[first.From],
                        source.Vertices[first.To],
                        source.Vertices[first.Opposite]),
                    TriangleMinimumAltitude(
                        source.Vertices[second.From],
                        source.Vertices[second.To],
                        source.Vertices[second.Opposite]));
                if (oldQuality >= targetAltitude)
                {
                    continue;
                }

                double newQuality = Math.Min(
                    TriangleMinimumAltitude(
                        source.Vertices[replacementFirst.A],
                        source.Vertices[replacementFirst.B],
                        source.Vertices[replacementFirst.C]),
                    TriangleMinimumAltitude(
                        source.Vertices[replacementSecond.A],
                        source.Vertices[replacementSecond.B],
                        source.Vertices[replacementSecond.C]));
                if (!double.IsFinite(newQuality) ||
                    newQuality <= oldQuality * 1.25)
                {
                    continue;
                }

                candidates.Add(new DiagonalFlipCandidate(
                    first.TriangleIndex,
                    second.TriangleIndex,
                    replacementFirst,
                    replacementSecond,
                    oldQuality,
                    newQuality));
            }

            if (candidates.Count == 0)
            {
                break;
            }

            var usedTriangles = new HashSet<int>();
            int passFlips = 0;
            foreach (DiagonalFlipCandidate candidate in candidates
                         .OrderBy(item => item.OldQuality)
                         .ThenByDescending(item => item.NewQuality)
                         .ThenBy(item => item.FirstTriangle)
                         .ThenBy(item => item.SecondTriangle))
            {
                if (!usedTriangles.Add(candidate.FirstTriangle) ||
                    !usedTriangles.Add(candidate.SecondTriangle))
                {
                    continue;
                }

                triangles[candidate.FirstTriangle] = candidate.FirstReplacement;
                triangles[candidate.SecondTriangle] = candidate.SecondReplacement;
                passFlips++;
            }

            flippedEdges += passFlips;
            if (passFlips == 0)
            {
                break;
            }

            void AddUse(int from, int to, int opposite, int triangleIndex)
            {
                (int A, int B) key = from <= to
                    ? (from, to)
                    : (to, from);
                if (!usesByEdge.TryGetValue(
                        key,
                        out List<TriangleEdgeUse>? values))
                {
                    values = [];
                    usesByEdge.Add(key, values);
                }

                values.Add(new TriangleEdgeUse(
                    from,
                    to,
                    opposite,
                    triangleIndex));
            }
        }

        if (flippedEdges == 0)
        {
            return source;
        }

        SortTriangles(triangles);
        return BuildMesh.CompileFromData(
            source.Vertices,
            triangles.SelectMany(triangle =>
                new[] { triangle.A, triangle.B, triangle.C }));
    }

    private static double TriangleMinimumAltitude(
        Vector3 a,
        Vector3 b,
        Vector3 c)
    {
        CsgVector ca = ToCsgVector(a);
        CsgVector cb = ToCsgVector(b);
        CsgVector cc = ToCsgVector(c);
        double doubleArea = CsgVector.Cross(cb - ca, cc - ca).Length;
        double maximumEdge = Math.Max(
            (cb - ca).Length,
            Math.Max((cc - cb).Length, (ca - cc).Length));
        return maximumEdge > 0
            ? doubleArea / maximumEdge
            : 0;
    }

    private static CsgVector ToCsgVector(Vector3 point) =>
        new(point.X, point.Y, point.Z);

    private static Mesh BuildCleanMesh(
        IReadOnlyList<CsgPolygon> polygons,
        OperationContext context)
    {
        var welder = new OutputWelder(context.Epsilon);
        var polygonLoops = new List<List<int>>(polygons.Count);
        foreach (CsgPolygon polygon in polygons.OrderBy(item => item, CsgPolygonComparer.Instance))
        {
            context.Checkpoint();
            var loop = new List<int>(polygon.Vertices.Count);
            foreach (CsgVector vertex in polygon.Vertices)
            {
                int index = welder.Add(vertex);
                if (loop.Count == 0 || loop[^1] != index)
                {
                    loop.Add(index);
                }
            }

            if (loop.Count > 1 && loop[0] == loop[^1])
            {
                loop.RemoveAt(loop.Count - 1);
            }

            if (loop.Distinct().Count() >= 3)
            {
                polygonLoops.Add(loop);
            }
        }

        ConformPolygonEdges(polygonLoops, welder.Points, context);
        var rawTriangles = new List<IndexTriangle>();
        foreach (List<int> loop in polygonLoops)
        {
            context.Checkpoint();
            TriangulateConvexLoop(loop, welder.Points, rawTriangles, context);
        }

        List<IndexTriangle> cleanedTriangles =
            RemoveDegenerateAndDuplicateTriangles(rawTriangles, welder.Points, context);
        var floatVertices = new List<Vector3>(welder.Points.Count);
        var exactFloatIndex = new Dictionary<Vector3, int>();
        var remap = new int[welder.Points.Count];
        for (int index = 0; index < welder.Points.Count; index++)
        {
            context.Checkpoint();
            CsgVector point = welder.Points[index];
            var converted = new Vector3((float)point.X, (float)point.Y, (float)point.Z);
            if (!float.IsFinite(converted.X) ||
                !float.IsFinite(converted.Y) ||
                !float.IsFinite(converted.Z))
            {
                throw new MeshBooleanInternalException(
                    MeshBooleanFailureCodes.NumericalFailure,
                    "A BSP output vertex is outside the finite System.Numerics.Vector3 range.");
            }

            if (!exactFloatIndex.TryGetValue(converted, out int floatIndex))
            {
                floatIndex = floatVertices.Count;
                exactFloatIndex.Add(converted, floatIndex);
                floatVertices.Add(converted);
            }

            remap[index] = floatIndex;
        }

        var floatTriangles = cleanedTriangles
            .Select(triangle => new IndexTriangle(
                remap[triangle.A],
                remap[triangle.B],
                remap[triangle.C]))
            .Where(triangle =>
                triangle.A != triangle.B &&
                triangle.B != triangle.C &&
                triangle.C != triangle.A)
            .ToList();
        floatTriangles = RemoveDegenerateAndDuplicateFloatTriangles(
            floatTriangles,
            floatVertices,
            context);
        floatTriangles = ConformFloatTriangleEdges(
            floatTriangles,
            floatVertices,
            context);
        SortTriangles(floatTriangles);

        return BuildMesh.CompileFromData(
            floatVertices,
            floatTriangles.SelectMany(triangle => new[] { triangle.A, triangle.B, triangle.C }));
    }

    private static List<IndexTriangle> ConformFloatTriangleEdges(
        IReadOnlyList<IndexTriangle> triangles,
        IReadOnlyList<Vector3> points,
        OperationContext context)
    {
        if (triangles.Count == 0 || points.Count == 0)
        {
            return [];
        }

        var csgPoints = points
            .Select(point => new CsgVector(point.X, point.Y, point.Z))
            .ToArray();
        IList<List<int>> loops = triangles
            .Select(triangle => new List<int> { triangle.A, triangle.B, triangle.C })
            .ToList();
        ConformPolygonEdges(loops, csgPoints, context);

        var conformed = new List<IndexTriangle>(triangles.Count);
        foreach (List<int> loop in loops)
        {
            context.Checkpoint();
            TriangulateConvexLoop(loop, csgPoints, conformed, context);
        }

        return RemoveDegenerateAndDuplicateTriangles(
            conformed,
            csgPoints,
            context);
    }

    private static void ConformPolygonEdges(
        IList<List<int>> loops,
        IReadOnlyList<CsgVector> points,
        OperationContext context)
    {
        double epsilonSquared = context.Epsilon * context.Epsilon;
        for (int loopIndex = 0; loopIndex < loops.Count; loopIndex++)
        {
            context.Checkpoint();
            List<int> loop = loops[loopIndex];
            var conformed = new List<int>(loop.Count);
            for (int edgeIndex = 0; edgeIndex < loop.Count; edgeIndex++)
            {
                context.Checkpoint();
                int startIndex = loop[edgeIndex];
                int endIndex = loop[(edgeIndex + 1) % loop.Count];
                CsgVector start = points[startIndex];
                CsgVector end = points[endIndex];
                CsgVector direction = end - start;
                double lengthSquared = direction.LengthSquared;
                conformed.Add(startIndex);
                if (lengthSquared <= epsilonSquared)
                {
                    continue;
                }

                var interior = new List<(double Parameter, int Index)>();
                for (int candidateIndex = 0; candidateIndex < points.Count; candidateIndex++)
                {
                    if ((candidateIndex & 255) == 0)
                    {
                        context.Checkpoint();
                    }

                    if (candidateIndex == startIndex || candidateIndex == endIndex)
                    {
                        continue;
                    }

                    CsgVector candidate = points[candidateIndex];
                    double parameter = CsgVector.Dot(candidate - start, direction) / lengthSquared;
                    double endAllowance = context.Epsilon / Math.Sqrt(lengthSquared);
                    if (parameter <= endAllowance || parameter >= 1.0 - endAllowance)
                    {
                        continue;
                    }

                    CsgVector projection = start + direction * parameter;
                    if ((candidate - projection).LengthSquared <= epsilonSquared)
                    {
                        interior.Add((parameter, candidateIndex));
                    }
                }

                foreach ((double _, int index) in interior
                             .OrderBy(item => item.Parameter)
                             .ThenBy(item => item.Index))
                {
                    if (conformed[^1] != index)
                    {
                        conformed.Add(index);
                    }
                }
            }

            loops[loopIndex] = RemoveAdjacentDuplicates(conformed);
        }
    }

    private static List<int> RemoveAdjacentDuplicates(IReadOnlyList<int> loop)
    {
        var result = new List<int>(loop.Count);
        foreach (int index in loop)
        {
            if (result.Count == 0 || result[^1] != index)
            {
                result.Add(index);
            }
        }

        if (result.Count > 1 && result[0] == result[^1])
        {
            result.RemoveAt(result.Count - 1);
        }

        return result;
    }

    private static void TriangulateConvexLoop(
        IReadOnlyList<int> sourceLoop,
        IReadOnlyList<CsgVector> points,
        ICollection<IndexTriangle> destination,
        OperationContext context)
    {
        var loop = RemoveAdjacentDuplicates(sourceLoop);
        if (loop.Count < 3)
        {
            return;
        }

        // Conforming all coplanar polygon boundaries can expose a repeated vertex when a
        // zero-area spur and a valid convex cycle share the same welded point. Split that
        // walk into its simple cycles before ear clipping. Treating the full repeated walk
        // as one polygon leaves no legal ear and used to reject otherwise closed unions.
        var firstPositionByVertex = new Dictionary<int, int>();
        for (int index = 0; index < loop.Count; index++)
        {
            int vertex = loop[index];
            if (!firstPositionByVertex.TryGetValue(vertex, out int firstPosition))
            {
                firstPositionByVertex.Add(vertex, index);
                continue;
            }

            var firstCycle = new List<int>();
            for (int cycleIndex = firstPosition; cycleIndex < index; cycleIndex++)
            {
                firstCycle.Add(loop[cycleIndex]);
            }

            var secondCycle = new List<int>();
            for (int cycleIndex = index; cycleIndex < loop.Count; cycleIndex++)
            {
                secondCycle.Add(loop[cycleIndex]);
            }
            for (int cycleIndex = 0; cycleIndex < firstPosition; cycleIndex++)
            {
                secondCycle.Add(loop[cycleIndex]);
            }

            // A repeated walk is a zero-area conformance spur attached at the repeated
            // vertex, not a second material boundary. The simple remainder is retained;
            // the closed spur is discarded to avoid introducing an isolated surface.
            IReadOnlyList<int> retainedCycle =
                Math.Abs(ProjectedArea(firstCycle, points, CalculateLoopNormal(firstCycle, points))) <=
                Math.Abs(ProjectedArea(secondCycle, points, CalculateLoopNormal(secondCycle, points)))
                    ? firstCycle
                    : secondCycle;
            TriangulateConvexLoop(retainedCycle, points, destination, context);
            return;
        }

        CsgVector normal = CalculateLoopNormal(loop, points);
        double areaTolerance = Math.Max(
            1e-18,
            context.Epsilon * context.Epsilon * 1e-3);
        if (normal.LengthSquared <= 4.0 * areaTolerance * areaTolerance)
        {
            return;
        }

        normal = normal.Normalized();
        while (loop.Count > 3)
        {
            context.Checkpoint();
            CsgVector workingNormal = CalculateLoopNormal(loop, points);
            if (workingNormal.LengthSquared <=
                4.0 * areaTolerance * areaTolerance)
            {
                return;
            }

            workingNormal = workingNormal.Normalized();
            int selected = -1;
            double selectedTurn = double.NegativeInfinity;
            IndexTriangle selectedTriangle = default;
            for (int index = 0; index < loop.Count; index++)
            {
                int previous = loop[(index - 1 + loop.Count) % loop.Count];
                int current = loop[index];
                int next = loop[(index + 1) % loop.Count];
                double turn = CsgVector.Dot(
                    CsgVector.Cross(points[current] - points[previous], points[next] - points[current]),
                    workingNormal);
                if (turn <= areaTolerance)
                {
                    continue;
                }

                bool containsAnotherVertex = false;
                for (int candidatePosition = 0;
                     candidatePosition < loop.Count;
                     candidatePosition++)
                {
                    int candidate = loop[candidatePosition];
                    if (candidate == previous ||
                        candidate == current ||
                        candidate == next)
                    {
                        continue;
                    }

                    if (IsPointInsideOrOnOrientedTriangle(
                            points[candidate],
                            points[previous],
                            points[current],
                            points[next],
                            workingNormal,
                            areaTolerance))
                    {
                        containsAnotherVertex = true;
                        break;
                    }
                }

                if (containsAnotherVertex)
                {
                    continue;
                }

                var remainder = new List<int>(loop);
                remainder.RemoveAt(index);
                if (Math.Abs(ProjectedArea(remainder, points, workingNormal)) <= areaTolerance)
                {
                    continue;
                }

                if (turn > selectedTurn)
                {
                    selected = index;
                    selectedTurn = turn;
                    selectedTriangle = new IndexTriangle(previous, current, next);
                }
            }

            if (selected < 0)
            {
                double remainingArea = Math.Abs(
                    ProjectedArea(loop, points, workingNormal));
                if (remainingArea <=
                    Math.Max(areaTolerance, context.Epsilon * context.Epsilon * 10.0))
                {
                    return;
                }

                string turnSummary = string.Join(
                    ", ",
                    Enumerable.Range(0, loop.Count).Select(index =>
                    {
                        int previous = loop[(index - 1 + loop.Count) % loop.Count];
                        int current = loop[index];
                        int next = loop[(index + 1) % loop.Count];
                        double turn = CsgVector.Dot(
                            CsgVector.Cross(
                                points[current] - points[previous],
                                points[next] - points[current]),
                            workingNormal);
                        return $"{current}:{turn:R}";
                    }));
                throw new MeshBooleanInternalException(
                    MeshBooleanFailureCodes.NumericalFailure,
                    "A BSP output polygon could not be triangulated without losing a conformed edge.",
                    [
                        $"RemainingVertices={loop.Count}; ProjectedArea={ProjectedArea(loop, points, workingNormal):R}; " +
                        $"AreaTolerance={areaTolerance:R}.",
                        $"Turns={turnSummary}"
                    ]);
            }

            destination.Add(selectedTriangle);
            loop.RemoveAt(selected);
        }

        if (loop.Count == 3 &&
            TriangleArea(points[loop[0]], points[loop[1]], points[loop[2]]) > areaTolerance)
        {
            destination.Add(new IndexTriangle(loop[0], loop[1], loop[2]));
        }
    }

    private static bool IsPointInsideOrOnOrientedTriangle(
        CsgVector point,
        CsgVector a,
        CsgVector b,
        CsgVector c,
        CsgVector normal,
        double tolerance)
    {
        double ab = CsgVector.Dot(CsgVector.Cross(b - a, point - a), normal);
        double bc = CsgVector.Dot(CsgVector.Cross(c - b, point - b), normal);
        double ca = CsgVector.Dot(CsgVector.Cross(a - c, point - c), normal);
        return ab >= -tolerance &&
               bc >= -tolerance &&
               ca >= -tolerance;
    }

    private static CsgVector CalculateLoopNormal(
        IReadOnlyList<int> loop,
        IReadOnlyList<CsgVector> points)
    {
        CsgVector normal = default;
        for (int index = 0; index < loop.Count; index++)
        {
            CsgVector current = points[loop[index]];
            CsgVector next = points[loop[(index + 1) % loop.Count]];
            normal = new CsgVector(
                normal.X + (current.Y - next.Y) * (current.Z + next.Z),
                normal.Y + (current.Z - next.Z) * (current.X + next.X),
                normal.Z + (current.X - next.X) * (current.Y + next.Y));
        }

        return normal;
    }

    private static double ProjectedArea(
        IReadOnlyList<int> loop,
        IReadOnlyList<CsgVector> points,
        CsgVector normal) =>
        CsgVector.Dot(CalculateLoopNormal(loop, points), normal) * 0.5;

    private static List<IndexTriangle> RemoveDegenerateAndDuplicateTriangles(
        IEnumerable<IndexTriangle> source,
        IReadOnlyList<CsgVector> points,
        OperationContext context)
    {
        double areaTolerance = Math.Max(
            1e-18,
            context.Epsilon * context.Epsilon * 1e-3);
        var groups = new Dictionary<IndexFaceKey, List<IndexTriangle>>();
        foreach (IndexTriangle triangle in source)
        {
            context.Checkpoint();
            if (triangle.A == triangle.B ||
                triangle.B == triangle.C ||
                triangle.C == triangle.A ||
                TriangleArea(points[triangle.A], points[triangle.B], points[triangle.C]) <= areaTolerance)
            {
                continue;
            }

            IndexFaceKey key = IndexFaceKey.Create(triangle.A, triangle.B, triangle.C);
            if (!groups.TryGetValue(key, out List<IndexTriangle>? triangles))
            {
                triangles = [];
                groups.Add(key, triangles);
            }

            triangles.Add(triangle);
        }

        var result = new List<IndexTriangle>();
        foreach ((IndexFaceKey _, List<IndexTriangle> triangles) in groups
                     .OrderBy(pair => pair.Key.A)
                     .ThenBy(pair => pair.Key.B)
                     .ThenBy(pair => pair.Key.C))
        {
            List<IndexTriangle> positive = triangles
                .Where(triangle => OrientationParity(triangle) > 0)
                .ToList();
            List<IndexTriangle> negative = triangles
                .Where(triangle => OrientationParity(triangle) < 0)
                .ToList();
            if (positive.Count > negative.Count)
            {
                result.Add(positive[0]);
            }
            else if (negative.Count > positive.Count)
            {
                result.Add(negative[0]);
            }
        }

        return result;
    }

    private static List<IndexTriangle> RemoveDegenerateAndDuplicateFloatTriangles(
        IEnumerable<IndexTriangle> source,
        IReadOnlyList<Vector3> points,
        OperationContext context)
    {
        var csgPoints = points
            .Select(point => new CsgVector(point.X, point.Y, point.Z))
            .ToArray();
        return RemoveDegenerateAndDuplicateTriangles(source, csgPoints, context);
    }

    private static int OrientationParity(IndexTriangle triangle)
    {
        int inversions = 0;
        if (triangle.A > triangle.B) inversions++;
        if (triangle.A > triangle.C) inversions++;
        if (triangle.B > triangle.C) inversions++;
        return inversions % 2 == 0 ? 1 : -1;
    }

    private static double TriangleArea(CsgVector a, CsgVector b, CsgVector c) =>
        CsgVector.Cross(b - a, c - a).Length * 0.5;

    private static void NormalizePositiveWinding(
        Mesh mesh,
        double epsilon,
        CancellationToken cancellationToken)
    {
        double signedVolume = CalculateSignedVolume(mesh, cancellationToken);
        if (!double.IsFinite(signedVolume) ||
            Math.Abs(signedVolume) <= epsilon * epsilon * epsilon)
        {
            throw new MeshBooleanInternalException(
                MeshBooleanFailureCodes.InvalidResult,
                $"Boolean output signed volume {signedVolume:R} mm^3 is non-finite or near zero.");
        }

        if (signedVolume > 0)
        {
            return;
        }

        for (int offset = 0; offset + 2 < mesh.Triangles.Count; offset += 3)
        {
            cancellationToken.ThrowIfCancellationRequested();
            (mesh.Triangles[offset + 1], mesh.Triangles[offset + 2]) =
                (mesh.Triangles[offset + 2], mesh.Triangles[offset + 1]);
            (mesh.Indices[offset + 1], mesh.Indices[offset + 2]) =
                (mesh.Indices[offset + 2], mesh.Indices[offset + 1]);
        }
    }

    private static double CalculateSignedVolume(
        Mesh mesh,
        CancellationToken cancellationToken)
    {
        if (mesh.Vertices.Count == 0)
        {
            return 0.0;
        }

        Vector3 minimum = mesh.Vertices[0];
        Vector3 maximum = mesh.Vertices[0];
        foreach (Vector3 point in mesh.Vertices)
        {
            minimum = Vector3.Min(minimum, point);
            maximum = Vector3.Max(maximum, point);
        }

        Vector3 reference = (minimum + maximum) * 0.5f;
        double volume = 0.0;
        for (int offset = 0; offset + 2 < mesh.Triangles.Count; offset += 3)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Vector3 af = mesh.Vertices[mesh.Triangles[offset]] - reference;
            Vector3 bf = mesh.Vertices[mesh.Triangles[offset + 1]] - reference;
            Vector3 cf = mesh.Vertices[mesh.Triangles[offset + 2]] - reference;
            var a = new CsgVector(af.X, af.Y, af.Z);
            var b = new CsgVector(bf.X, bf.Y, bf.Z);
            var c = new CsgVector(cf.X, cf.Y, cf.Z);
            volume += CsgVector.Dot(a, CsgVector.Cross(b, c)) / 6.0;
        }

        return volume;
    }

    private static void SortTriangles(List<IndexTriangle> triangles)
    {
        triangles.Sort((left, right) =>
        {
            IndexFaceKey leftKey = IndexFaceKey.Create(left.A, left.B, left.C);
            IndexFaceKey rightKey = IndexFaceKey.Create(right.A, right.B, right.C);
            int result = leftKey.A.CompareTo(rightKey.A);
            if (result != 0) return result;
            result = leftKey.B.CompareTo(rightKey.B);
            if (result != 0) return result;
            result = leftKey.C.CompareTo(rightKey.C);
            if (result != 0) return result;
            return OrientationParity(left).CompareTo(OrientationParity(right));
        });
    }

    private readonly record struct PreparedInput(
        Mesh? Mesh,
        PrintableMeshTopologyReport? Validation,
        MeshBooleanFailure? Failure);

    private readonly record struct IndexTriangle(int A, int B, int C);

    private readonly record struct TriangleEdgeUse(
        int From,
        int To,
        int Opposite,
        int TriangleIndex);

    private readonly record struct DiagonalFlipCandidate(
        int FirstTriangle,
        int SecondTriangle,
        IndexTriangle FirstReplacement,
        IndexTriangle SecondReplacement,
        double OldQuality,
        double NewQuality);

    private readonly record struct IndexFaceKey(int A, int B, int C)
    {
        public static IndexFaceKey Create(int a, int b, int c)
        {
            if (a > b) (a, b) = (b, a);
            if (b > c) (b, c) = (c, b);
            if (a > b) (a, b) = (b, a);
            return new IndexFaceKey(a, b, c);
        }
    }

    private readonly record struct GridKey(long X, long Y, long Z);

    private struct DoubleBounds
    {
        private double minimumX;
        private double minimumY;
        private double minimumZ;
        private double maximumX;
        private double maximumY;
        private double maximumZ;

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

        public void Include(CsgVector point)
        {
            if (!HasValue)
            {
                minimumX = maximumX = point.X;
                minimumY = maximumY = point.Y;
                minimumZ = maximumZ = point.Z;
                HasValue = true;
                return;
            }

            minimumX = Math.Min(minimumX, point.X);
            minimumY = Math.Min(minimumY, point.Y);
            minimumZ = Math.Min(minimumZ, point.Z);
            maximumX = Math.Max(maximumX, point.X);
            maximumY = Math.Max(maximumY, point.Y);
            maximumZ = Math.Max(maximumZ, point.Z);
        }
    }

    private readonly record struct CsgVector(double X, double Y, double Z)
    {
        public double LengthSquared => X * X + Y * Y + Z * Z;

        public double Length => Math.Sqrt(LengthSquared);

        public CsgVector Normalized()
        {
            double length = Length;
            return new CsgVector(X / length, Y / length, Z / length);
        }

        public static CsgVector operator +(CsgVector left, CsgVector right) =>
            new(left.X + right.X, left.Y + right.Y, left.Z + right.Z);

        public static CsgVector operator -(CsgVector left, CsgVector right) =>
            new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);

        public static CsgVector operator -(CsgVector value) =>
            new(-value.X, -value.Y, -value.Z);

        public static CsgVector operator *(CsgVector value, double scale) =>
            new(value.X * scale, value.Y * scale, value.Z * scale);

        public static double Dot(CsgVector left, CsgVector right) =>
            left.X * right.X + left.Y * right.Y + left.Z * right.Z;

        public static CsgVector Cross(CsgVector left, CsgVector right) =>
            new(
                left.Y * right.Z - left.Z * right.Y,
                left.Z * right.X - left.X * right.Z,
                left.X * right.Y - left.Y * right.X);
    }

    private sealed class CsgVectorComparer : IComparer<CsgVector>
    {
        public static CsgVectorComparer Instance { get; } = new();

        public int Compare(CsgVector left, CsgVector right)
        {
            int result = left.X.CompareTo(right.X);
            if (result != 0) return result;
            result = left.Y.CompareTo(right.Y);
            return result != 0 ? result : left.Z.CompareTo(right.Z);
        }
    }

    private sealed class CsgPlane
    {
        public CsgPlane(CsgVector normal, double distance)
        {
            Normal = normal;
            Distance = distance;
        }

        public CsgVector Normal { get; private set; }

        public double Distance { get; private set; }

        public CsgPlane Clone() => new(Normal, Distance);

        public void Flip()
        {
            Normal = -Normal;
            Distance = -Distance;
        }

        public void SplitPolygon(
            CsgPolygon polygon,
            ICollection<CsgPolygon> coplanarFront,
            ICollection<CsgPolygon> coplanarBack,
            ICollection<CsgPolygon> front,
            ICollection<CsgPolygon> back,
            OperationContext context)
        {
            const int Coplanar = 0;
            const int Front = 1;
            const int Back = 2;
            const int Spanning = 3;

            int polygonType = Coplanar;
            var types = new int[polygon.Vertices.Count];
            for (int index = 0; index < polygon.Vertices.Count; index++)
            {
                context.Checkpoint();
                double distance = CsgVector.Dot(Normal, polygon.Vertices[index]) - Distance;
                int type = distance < -context.Epsilon
                    ? Back
                    : distance > context.Epsilon
                        ? Front
                        : Coplanar;
                polygonType |= type;
                types[index] = type;
            }

            switch (polygonType)
            {
                case Coplanar:
                    if (CsgVector.Dot(Normal, polygon.Plane.Normal) >= 0)
                    {
                        coplanarFront.Add(polygon);
                    }
                    else
                    {
                        coplanarBack.Add(polygon);
                    }
                    break;
                case Front:
                    front.Add(polygon);
                    break;
                case Back:
                    back.Add(polygon);
                    break;
                case Spanning:
                    var frontVertices = new List<CsgVector>(polygon.Vertices.Count + 1);
                    var backVertices = new List<CsgVector>(polygon.Vertices.Count + 1);
                    for (int index = 0; index < polygon.Vertices.Count; index++)
                    {
                        context.Checkpoint();
                        int next = (index + 1) % polygon.Vertices.Count;
                        int currentType = types[index];
                        int nextType = types[next];
                        CsgVector current = polygon.Vertices[index];
                        CsgVector nextVertex = polygon.Vertices[next];
                        if (currentType != Back)
                        {
                            frontVertices.Add(current);
                        }

                        if (currentType != Front)
                        {
                            backVertices.Add(current);
                        }

                        if ((currentType | nextType) != Spanning)
                        {
                            continue;
                        }

                        CsgVector direction = nextVertex - current;
                        double denominator = CsgVector.Dot(Normal, direction);
                        if (Math.Abs(denominator) <= context.Epsilon * 1e-3)
                        {
                            continue;
                        }

                        double parameter =
                            (Distance - CsgVector.Dot(Normal, current)) / denominator;
                        parameter = Math.Clamp(parameter, 0.0, 1.0);
                        CsgVector intersection = current + direction * parameter;
                        frontVertices.Add(intersection);
                        backVertices.Add(intersection);
                    }

                    CsgPolygon? frontPolygon = CsgPolygon.TryCreate(frontVertices, context);
                    CsgPolygon? backPolygon = CsgPolygon.TryCreate(backVertices, context);
                    if (frontPolygon is not null)
                    {
                        front.Add(frontPolygon);
                    }

                    if (backPolygon is not null)
                    {
                        back.Add(backPolygon);
                    }
                    break;
            }
        }
    }

    private sealed class CsgPolygon
    {
        private CsgPolygon(List<CsgVector> vertices, CsgPlane plane)
        {
            Vertices = vertices;
            Plane = plane;
        }

        public List<CsgVector> Vertices { get; }

        public CsgPlane Plane { get; private set; }

        public static CsgPolygon? TryCreate(
            IEnumerable<CsgVector> sourceVertices,
            OperationContext context)
        {
            List<CsgVector> vertices = CleanVertices(sourceVertices, context.Epsilon);
            if (vertices.Count < 3)
            {
                return null;
            }

            CsgPlane? plane = TryCreatePlane(vertices, context.Epsilon);
            if (plane is null)
            {
                return null;
            }

            context.RegisterPolygon();
            return new CsgPolygon(vertices, plane);
        }

        public void Flip()
        {
            Vertices.Reverse();
            Plane.Flip();
        }

        private static List<CsgVector> CleanVertices(
            IEnumerable<CsgVector> source,
            double epsilon)
        {
            double epsilonSquared = epsilon * epsilon;
            var vertices = new List<CsgVector>();
            foreach (CsgVector vertex in source)
            {
                if (vertices.Count == 0 ||
                    (vertices[^1] - vertex).LengthSquared > epsilonSquared)
                {
                    vertices.Add(vertex);
                }
            }

            if (vertices.Count > 1 &&
                (vertices[0] - vertices[^1]).LengthSquared <= epsilonSquared)
            {
                vertices.RemoveAt(vertices.Count - 1);
            }

            return vertices;
        }

        private static CsgPlane? TryCreatePlane(
            IReadOnlyList<CsgVector> vertices,
            double epsilon)
        {
            for (int first = 0; first < vertices.Count - 2; first++)
            for (int second = first + 1; second < vertices.Count - 1; second++)
            for (int third = second + 1; third < vertices.Count; third++)
            {
                CsgVector normal = CsgVector.Cross(
                    vertices[second] - vertices[first],
                    vertices[third] - vertices[first]);
                if (normal.LengthSquared <= epsilon * epsilon)
                {
                    continue;
                }

                normal = normal.Normalized();
                return new CsgPlane(normal, CsgVector.Dot(normal, vertices[first]));
            }

            return null;
        }
    }

    private sealed class CsgPolygonComparer : IComparer<CsgPolygon>
    {
        public static CsgPolygonComparer Instance { get; } = new();

        public int Compare(CsgPolygon? left, CsgPolygon? right)
        {
            if (ReferenceEquals(left, right)) return 0;
            if (left is null) return -1;
            if (right is null) return 1;
            int result = CsgVectorComparer.Instance.Compare(left.Plane.Normal, right.Plane.Normal);
            if (result != 0) return result;
            result = left.Plane.Distance.CompareTo(right.Plane.Distance);
            if (result != 0) return result;
            result = left.Vertices.Count.CompareTo(right.Vertices.Count);
            if (result != 0) return result;
            for (int index = 0; index < left.Vertices.Count; index++)
            {
                result = CsgVectorComparer.Instance.Compare(
                    left.Vertices[index],
                    right.Vertices[index]);
                if (result != 0) return result;
            }

            return 0;
        }
    }

    private sealed class BspNode
    {
        private CsgPlane? plane;
        private List<CsgPolygon> polygons = [];
        private BspNode? front;
        private BspNode? back;

        public BspNode(
            IEnumerable<CsgPolygon> source,
            OperationContext context,
            int depth)
        {
            Build(source, context, depth);
        }

        private BspNode()
        {
        }

        public void Invert(OperationContext context)
        {
            context.Checkpoint();
            foreach (CsgPolygon polygon in polygons)
            {
                polygon.Flip();
            }

            plane?.Flip();
            front?.Invert(context);
            back?.Invert(context);
            (front, back) = (back, front);
        }

        public List<CsgPolygon> ClipPolygons(
            IEnumerable<CsgPolygon> source,
            OperationContext context)
        {
            context.Checkpoint();
            if (plane is null)
            {
                return source.ToList();
            }

            var frontPolygons = new List<CsgPolygon>();
            var backPolygons = new List<CsgPolygon>();
            foreach (CsgPolygon polygon in source)
            {
                plane.SplitPolygon(
                    polygon,
                    frontPolygons,
                    backPolygons,
                    frontPolygons,
                    backPolygons,
                    context);
            }

            if (front is not null)
            {
                frontPolygons = front.ClipPolygons(frontPolygons, context);
            }

            backPolygons = back is not null
                ? back.ClipPolygons(backPolygons, context)
                : [];
            frontPolygons.AddRange(backPolygons);
            return frontPolygons;
        }

        public void ClipTo(BspNode other, OperationContext context)
        {
            context.Checkpoint();
            polygons = other.ClipPolygons(polygons, context);
            front?.ClipTo(other, context);
            back?.ClipTo(other, context);
        }

        public List<CsgPolygon> AllPolygons(OperationContext context)
        {
            context.Checkpoint();
            var result = new List<CsgPolygon>(polygons);
            if (front is not null)
            {
                result.AddRange(front.AllPolygons(context));
            }

            if (back is not null)
            {
                result.AddRange(back.AllPolygons(context));
            }

            return result;
        }

        public void Build(
            IEnumerable<CsgPolygon> source,
            OperationContext context,
            int depth)
        {
            context.Checkpoint();
            if (depth > context.Options.MaximumBspDepth)
            {
                throw new MeshBooleanInternalException(
                    MeshBooleanFailureCodes.ComplexityLimit,
                    $"BSP depth exceeded {context.Options.MaximumBspDepth}.",
                    ["Reduce input complexity or increase the explicit MeshBooleanOptions limit."]);
            }

            List<CsgPolygon> sourceList = source
                .OrderBy(item => item, CsgPolygonComparer.Instance)
                .ToList();
            if (sourceList.Count == 0)
            {
                return;
            }

            plane ??= sourceList[0].Plane.Clone();
            var frontPolygons = new List<CsgPolygon>();
            var backPolygons = new List<CsgPolygon>();
            foreach (CsgPolygon polygon in sourceList)
            {
                plane.SplitPolygon(
                    polygon,
                    polygons,
                    polygons,
                    frontPolygons,
                    backPolygons,
                    context);
            }

            if (frontPolygons.Count > 0)
            {
                front ??= new BspNode();
                front.Build(frontPolygons, context, depth + 1);
            }

            if (backPolygons.Count > 0)
            {
                back ??= new BspNode();
                back.Build(backPolygons, context, depth + 1);
            }
        }
    }

    private sealed class OutputWelder
    {
        private readonly double epsilon;
        private readonly double epsilonSquared;
        private readonly Dictionary<GridKey, List<int>> indicesByCell = [];
        private readonly List<CsgVector> points = [];

        public OutputWelder(double epsilon)
        {
            this.epsilon = epsilon;
            epsilonSquared = epsilon * epsilon;
        }

        public IReadOnlyList<CsgVector> Points => points;

        public int Add(CsgVector point)
        {
            GridKey cell = Cell(point);
            int best = int.MaxValue;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                var neighbor = new GridKey(cell.X + x, cell.Y + y, cell.Z + z);
                if (!indicesByCell.TryGetValue(neighbor, out List<int>? candidates))
                {
                    continue;
                }

                foreach (int index in candidates)
                {
                    if ((points[index] - point).LengthSquared <= epsilonSquared)
                    {
                        best = Math.Min(best, index);
                    }
                }
            }

            if (best != int.MaxValue)
            {
                return best;
            }

            int result = points.Count;
            points.Add(point);
            if (!indicesByCell.TryGetValue(cell, out List<int>? indices))
            {
                indices = [];
                indicesByCell.Add(cell, indices);
            }

            indices.Add(result);
            return result;
        }

        private GridKey Cell(CsgVector point) =>
            new(ToCell(point.X), ToCell(point.Y), ToCell(point.Z));

        private long ToCell(double value)
        {
            double scaled = Math.Floor(value / epsilon);
            if (scaled <= long.MinValue + 2) return long.MinValue + 2;
            if (scaled >= long.MaxValue - 2) return long.MaxValue - 2;
            return (long)scaled;
        }
    }

    private sealed class OperationContext
    {
        private int checkpointCount;
        private int polygonCount;

        public OperationContext(
            MeshBooleanOptions options,
            double epsilon,
            CancellationToken cancellationToken)
        {
            Options = options;
            Epsilon = epsilon;
            CancellationToken = cancellationToken;
        }

        public MeshBooleanOptions Options { get; }

        public double Epsilon { get; }

        public CancellationToken CancellationToken { get; }

        public void Checkpoint()
        {
            checkpointCount++;
            if ((checkpointCount & 255) == 0)
            {
                CancellationToken.ThrowIfCancellationRequested();
            }
        }

        public void RegisterPolygon()
        {
            polygonCount++;
            if (polygonCount > Options.MaximumGeneratedPolygons)
            {
                throw new MeshBooleanInternalException(
                    MeshBooleanFailureCodes.ComplexityLimit,
                    $"Generated polygon count exceeded {Options.MaximumGeneratedPolygons}.",
                    ["The operation was stopped before unbounded BSP expansion."]);
            }
        }
    }

    private sealed class MeshBooleanInternalException : Exception
    {
        public MeshBooleanInternalException(
            string code,
            string message,
            IEnumerable<string>? details = null)
            : base(message)
        {
            Code = code;
            Details = (details ?? []).ToImmutableArray();
        }

        public string Code { get; }

        public ImmutableArray<string> Details { get; }
    }
}
