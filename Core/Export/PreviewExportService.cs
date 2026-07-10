using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Core.Export;

/// <summary>
/// Writes an immutable copy of display geometry as an explicitly approximate reference file.
/// This service is deliberately separate from certified export and always marks its output as
/// unsuitable for manufacturing. Line overlays are not part of <see cref="Mesh"/> and are
/// therefore reported as excluded.
/// </summary>
public sealed class PreviewExportService
{
    private readonly Func<Stream, PreviewExportRequest, PreviewMeshSnapshot, CancellationToken, Task>?
        writerOverride;

    public PreviewExportService()
    {
    }

    internal PreviewExportService(
        Func<Stream, PreviewExportRequest, PreviewMeshSnapshot, CancellationToken, Task> writerOverride)
    {
        this.writerOverride = writerOverride ?? throw new ArgumentNullException(nameof(writerOverride));
    }

    public async Task<PreviewExportReport> ExportAsync(
        PreviewExportRequest request,
        Mesh displayMesh,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(displayMesh);

        PreviewMeshCapture capture = PreviewMeshCapture.TryCreate(
            displayMesh,
            request.Fidelity,
            request.SemanticCompleteness);
        if (capture.Snapshot is null)
        {
            return new PreviewExportReport(
                PreviewExportOutcome.Blocked,
                request,
                capture.Issues,
                capture.VertexCount,
                capture.TriangleCount);
        }

        PreviewMeshSnapshot snapshot = capture.Snapshot;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            AtomicDestinationResult destination = await AtomicExportDestination.WriteAsync(
                    request.DestinationPath,
                    async (stream, token) =>
                    {
                        if (writerOverride is not null)
                        {
                            await writerOverride(stream, request, snapshot, token).ConfigureAwait(false);
                            return;
                        }

                        switch (request.Format)
                        {
                            case PreviewExportFormat.StlAsciiPreview:
                                await WriteStlAsync(stream, request, snapshot, token).ConfigureAwait(false);
                                break;
                            case PreviewExportFormat.StepWireExperimental:
                                await WriteStepAsync(stream, request, snapshot, token).ConfigureAwait(false);
                                break;
                            default:
                                throw new InvalidOperationException(
                                    $"Unknown preview export format '{request.Format}'.");
                        }
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            return new PreviewExportReport(
                PreviewExportOutcome.Succeeded,
                request,
                [],
                snapshot.Vertices.Length,
                snapshot.Indices.Length / 3,
                snapshot.GeometrySha256,
                destination.ByteCount,
                destination.Sha256);
        }
        catch (OperationCanceledException)
        {
            return new PreviewExportReport(
                PreviewExportOutcome.Cancelled,
                request,
                [new PreviewExportIssue(
                    PreviewExportCodes.Cancelled,
                    "Preview export was cancelled; any prior destination was preserved.")],
                snapshot.Vertices.Length,
                snapshot.Indices.Length / 3,
                snapshot.GeometrySha256);
        }
        catch (Exception exception)
        {
            return new PreviewExportReport(
                PreviewExportOutcome.Failed,
                request,
                [new PreviewExportIssue(
                    PreviewExportCodes.WriteFailed,
                    $"Preview export failed before atomic commit: {exception.Message}")],
                snapshot.Vertices.Length,
                snapshot.Indices.Length / 3,
                snapshot.GeometrySha256);
        }
    }

    private static async Task WriteStlAsync(
        Stream destination,
        PreviewExportRequest request,
        PreviewMeshSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        using var writer = CreateAsciiWriter(destination);
        string solidName = string.Join(
            '_',
            "DSTVER",
            "APPROXIMATE",
            "PREVIEW",
            "NOT",
            "FOR",
            "MANUFACTURING",
            $"fidelity-{request.Fidelity}",
            $"omitted-operations-{request.OmittedOperations.Length}",
            "millimetres-assumed",
            "overlays-excluded",
            $"source-{request.SourceSha256}",
            $"geometry-{snapshot.GeometrySha256}");

        await WriteLineAsync(writer, $"solid {solidName}", cancellationToken).ConfigureAwait(false);
        for (int offset = 0; offset < snapshot.Indices.Length; offset += 3)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Vector3 first = snapshot.Vertices[snapshot.Indices[offset]];
            Vector3 second = snapshot.Vertices[snapshot.Indices[offset + 1]];
            Vector3 third = snapshot.Vertices[snapshot.Indices[offset + 2]];
            (double normalX, double normalY, double normalZ) = CalculateUnitNormal(first, second, third);

            await WriteLineAsync(
                    writer,
                    $"  facet normal {R(normalX)} {R(normalY)} {R(normalZ)}",
                    cancellationToken)
                .ConfigureAwait(false);
            await WriteLineAsync(writer, "    outer loop", cancellationToken).ConfigureAwait(false);
            await WriteVertexAsync(writer, first, cancellationToken).ConfigureAwait(false);
            await WriteVertexAsync(writer, second, cancellationToken).ConfigureAwait(false);
            await WriteVertexAsync(writer, third, cancellationToken).ConfigureAwait(false);
            await WriteLineAsync(writer, "    endloop", cancellationToken).ConfigureAwait(false);
            await WriteLineAsync(writer, "  endfacet", cancellationToken).ConfigureAwait(false);
        }

        await WriteLineAsync(writer, $"endsolid {solidName}", cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteStepAsync(
        Stream destination,
        PreviewExportRequest request,
        PreviewMeshSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        using var writer = CreateAsciiWriter(destination);
        string modelName = StepString(NormalizeAsciiLabel(request.ModelName));
        string safety = StepString(PreviewExportRequest.NotForManufacturingStatement);
        string fidelity = request.Fidelity.ToString();

        await WriteLineAsync(writer, "ISO-10303-21;", cancellationToken).ConfigureAwait(false);
        await WriteLineAsync(writer, "HEADER;", cancellationToken).ConfigureAwait(false);
        await WriteLineAsync(
                writer,
                $"FILE_DESCRIPTION(('{safety}','WIRE ONLY','Fidelity={fidelity}'," +
                $"'OmittedOperations={request.OmittedOperations.Length}','OverlaysExcluded=true'," +
                $"'Units=millimetres','SourceSHA256={request.SourceSha256}'," +
                $"'GeometrySHA256={snapshot.GeometrySha256}'),'2;1');",
                cancellationToken)
            .ConfigureAwait(false);
        await WriteLineAsync(
                writer,
                $"FILE_NAME('{modelName}.experimental-wire.step','1970-01-01T00:00:00'," +
                "('DSTVER'),('DSTVER'),'DSTVER deterministic preview wire exporter'," +
                "'DSTVER','NOT FOR MANUFACTURING');",
                cancellationToken)
            .ConfigureAwait(false);
        await WriteLineAsync(writer, "FILE_SCHEMA(('CONFIG_CONTROL_DESIGN'));", cancellationToken)
            .ConfigureAwait(false);
        await WriteLineAsync(writer, "ENDSEC;", cancellationToken).ConfigureAwait(false);
        await WriteLineAsync(writer, "DATA;", cancellationToken).ConfigureAwait(false);

        var entities = new StepEntityBuilder();
        int applicationContext = entities.Add(
            "APPLICATION_CONTEXT('configuration controlled 3d designs of mechanical parts and assemblies')");
        entities.Add(
            $"APPLICATION_PROTOCOL_DEFINITION('international standard','config_control_design',1994,#{applicationContext})");
        int productContext = entities.Add($"PRODUCT_CONTEXT('',#{applicationContext},'mechanical')");
        int product = entities.Add(
            $"PRODUCT('DSTVER-PREVIEW-{request.SourceSha256[..12]}','{modelName}'," +
            $"'{safety}; WIRE ONLY; Fidelity={fidelity}; OmittedOperations={request.OmittedOperations.Length}'," +
            $"(#{productContext}))");
        int formation = entities.Add(
            $"PRODUCT_DEFINITION_FORMATION_WITH_SPECIFIED_SOURCE('','',#{product},.NOT_KNOWN.)");
        int definitionContext = entities.Add(
            $"PRODUCT_DEFINITION_CONTEXT('part definition',#{applicationContext},'design')");
        int productDefinition = entities.Add(
            $"PRODUCT_DEFINITION('design','{safety}',#{formation},#{definitionContext})");
        int productShape = entities.Add(
            $"PRODUCT_DEFINITION_SHAPE('','WIRE ONLY - NOT FOR MANUFACTURING',#{productDefinition})");

        int lengthUnit = entities.Add("(LENGTH_UNIT()NAMED_UNIT(*)SI_UNIT(.MILLI.,.METRE.))");
        int planeAngleUnit = entities.Add("(NAMED_UNIT(*)PLANE_ANGLE_UNIT()SI_UNIT($,.RADIAN.))");
        int solidAngleUnit = entities.Add("(NAMED_UNIT(*)SI_UNIT($,.STERADIAN.)SOLID_ANGLE_UNIT())");
        int uncertainty = entities.Add(
            $"UNCERTAINTY_MEASURE_WITH_UNIT(LENGTH_MEASURE(1.E-6),#{lengthUnit}," +
            "'distance_accuracy_value','preview wire coordinate uncertainty')");
        int representationContext = entities.Add(
            $"(GEOMETRIC_REPRESENTATION_CONTEXT(3)" +
            $"GLOBAL_UNCERTAINTY_ASSIGNED_CONTEXT((#{uncertainty}))" +
            $"GLOBAL_UNIT_ASSIGNED_CONTEXT((#{lengthUnit},#{planeAngleUnit},#{solidAngleUnit}))" +
            "REPRESENTATION_CONTEXT('DSTVER preview wire context','3D millimetre context'))");

        var pointIds = new int[snapshot.Vertices.Length];
        for (int index = 0; index < snapshot.Vertices.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Vector3 point = snapshot.Vertices[index];
            pointIds[index] = entities.Add(
                $"CARTESIAN_POINT('',({R(point.X)},{R(point.Y)},{R(point.Z)}))");
        }

        var polylineIds = new int[snapshot.Indices.Length / 3];
        for (int triangle = 0; triangle < polylineIds.Length; triangle++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int offset = triangle * 3;
            int first = pointIds[snapshot.Indices[offset]];
            int second = pointIds[snapshot.Indices[offset + 1]];
            int third = pointIds[snapshot.Indices[offset + 2]];
            polylineIds[triangle] = entities.Add(
                $"POLYLINE('',(#{first},#{second},#{third},#{first}))");
        }

        string curveReferences = string.Join(',', polylineIds.Select(id => $"#{id}"));
        int curveSet = entities.Add(
            $"GEOMETRIC_CURVE_SET('APPROXIMATE PREVIEW TRIANGLE WIRES - NOT FOR MANUFACTURING'," +
            $"({curveReferences}))");
        int representation = entities.Add(
            $"GEOMETRICALLY_BOUNDED_WIREFRAME_SHAPE_REPRESENTATION(" +
            $"'APPROXIMATE PREVIEW WIRE ONLY - NOT FOR MANUFACTURING',(#{curveSet})," +
            $"#{representationContext})");
        entities.Add($"SHAPE_DEFINITION_REPRESENTATION(#{productShape},#{representation})");

        foreach (string entity in entities.Lines)
        {
            await WriteLineAsync(writer, entity, cancellationToken).ConfigureAwait(false);
        }

        await WriteLineAsync(writer, "ENDSEC;", cancellationToken).ConfigureAwait(false);
        await WriteLineAsync(writer, "END-ISO-10303-21;", cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static StreamWriter CreateAsciiWriter(Stream destination)
    {
        return new StreamWriter(
            destination,
            Encoding.ASCII,
            bufferSize: 64 * 1024,
            leaveOpen: true)
        {
            NewLine = "\n"
        };
    }

    private static async Task WriteVertexAsync(
        TextWriter writer,
        Vector3 vertex,
        CancellationToken cancellationToken)
    {
        await WriteLineAsync(
                writer,
                $"      vertex {R(vertex.X)} {R(vertex.Y)} {R(vertex.Z)}",
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task WriteLineAsync(
        TextWriter writer,
        string line,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await writer.WriteLineAsync(line.AsMemory(), cancellationToken).ConfigureAwait(false);
    }

    private static (double X, double Y, double Z) CalculateUnitNormal(
        Vector3 first,
        Vector3 second,
        Vector3 third)
    {
        double edge1X = second.X - first.X;
        double edge1Y = second.Y - first.Y;
        double edge1Z = second.Z - first.Z;
        double edge2X = third.X - first.X;
        double edge2Y = third.Y - first.Y;
        double edge2Z = third.Z - first.Z;
        double crossX = edge1Y * edge2Z - edge1Z * edge2Y;
        double crossY = edge1Z * edge2X - edge1X * edge2Z;
        double crossZ = edge1X * edge2Y - edge1Y * edge2X;
        double length = Math.Sqrt(crossX * crossX + crossY * crossY + crossZ * crossZ);
        return (crossX / length, crossY / length, crossZ / length);
    }

    private static string NormalizeAsciiLabel(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (char character in value)
        {
            builder.Append(character is >= ' ' and <= '~' ? character : '_');
        }

        return builder.ToString();
    }

    private static string StepString(string value) => value.Replace("'", "''", StringComparison.Ordinal);

    private static string R(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string R(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    internal sealed record PreviewMeshSnapshot(
        ImmutableArray<Vector3> Vertices,
        ImmutableArray<int> Indices,
        string GeometrySha256);

    private sealed record PreviewMeshCapture(
        PreviewMeshSnapshot? Snapshot,
        ImmutableArray<PreviewExportIssue> Issues,
        int VertexCount,
        int TriangleCount)
    {
        public static PreviewMeshCapture TryCreate(
            Mesh mesh,
            GeometryFidelity fidelity,
            SemanticCompleteness semanticCompleteness)
        {
            var issues = ImmutableArray.CreateBuilder<PreviewExportIssue>();
            // Capture the mutable presentation boundary once, then validate and serialize only
            // these copies so a later renderer mutation cannot change an approved export.
            ImmutableArray<Vector3> vertices = mesh.Vertices.ToImmutableArray();
            ImmutableArray<int> indices = (mesh.Triangles.Count > 0
                ? mesh.Triangles
                : mesh.Indices).ToImmutableArray();
            int vertexCount = vertices.Length;
            int triangleCount = indices.Length / 3;

            if (fidelity is GeometryFidelity.Unsupported or GeometryFidelity.Failed)
            {
                issues.Add(new PreviewExportIssue(
                    PreviewExportCodes.FidelityUnavailable,
                    $"Geometry fidelity '{fidelity}' does not identify a usable display preview."));
            }

            if (semanticCompleteness == SemanticCompleteness.Invalid)
            {
                issues.Add(new PreviewExportIssue(
                    PreviewExportCodes.SemanticsInvalid,
                    "Invalid source semantics cannot produce a preview export, even when display stock is available."));
            }

            if (vertexCount == 0)
            {
                issues.Add(new PreviewExportIssue(
                    PreviewExportCodes.EmptyMesh,
                    "The display mesh contains no vertices."));
            }

            if (indices.Length == 0)
            {
                issues.Add(new PreviewExportIssue(
                    PreviewExportCodes.EmptyTriangles,
                    "The display mesh contains no triangle indices."));
            }
            else if (indices.Length % 3 != 0)
            {
                issues.Add(new PreviewExportIssue(
                    PreviewExportCodes.IncompleteTriangle,
                    $"The display mesh index count {indices.Length} is not divisible by three."));
            }

            for (int vertexIndex = 0; vertexIndex < vertices.Length; vertexIndex++)
            {
                Vector3 vertex = vertices[vertexIndex];
                if (!float.IsFinite(vertex.X) || !float.IsFinite(vertex.Y) || !float.IsFinite(vertex.Z))
                {
                    issues.Add(new PreviewExportIssue(
                        PreviewExportCodes.NonFiniteVertex,
                        $"Vertex {vertexIndex} contains a non-finite coordinate.",
                        vertexIndex: vertexIndex));
                }
            }

            if (issues.Count == 0)
            {
                for (int offset = 0; offset < indices.Length; offset += 3)
                {
                    int triangleIndex = offset / 3;
                    int first = indices[offset];
                    int second = indices[offset + 1];
                    int third = indices[offset + 2];
                    bool hasInvalidIndex = first < 0 || first >= vertexCount ||
                                           second < 0 || second >= vertexCount ||
                                           third < 0 || third >= vertexCount;
                    if (hasInvalidIndex)
                    {
                        int invalid = first < 0 || first >= vertexCount
                            ? first
                            : second < 0 || second >= vertexCount
                                ? second
                                : third;
                        issues.Add(new PreviewExportIssue(
                            PreviewExportCodes.InvalidIndex,
                            $"Triangle {triangleIndex} references out-of-range vertex index {invalid}.",
                            triangleIndex));
                        continue;
                    }

                    if (IsDegenerate(
                            vertices[first],
                            vertices[second],
                            vertices[third]))
                    {
                        issues.Add(new PreviewExportIssue(
                            PreviewExportCodes.DegenerateTriangle,
                            $"Triangle {triangleIndex} has area at or below " +
                            $"{GeometryToleranceContext.ManufacturingDefault.DegenerateFacetAreaSquareMillimetres:R} mm^2.",
                            triangleIndex));
                    }
                }
            }

            if (issues.Count > 0)
            {
                return new PreviewMeshCapture(null, issues.ToImmutable(), vertexCount, triangleCount);
            }

            string geometrySha256 = ComputeGeometrySha256(vertices, indices);
            return new PreviewMeshCapture(
                new PreviewMeshSnapshot(vertices, indices, geometrySha256),
                [],
                vertices.Length,
                indices.Length / 3);
        }

        private static bool IsDegenerate(Vector3 first, Vector3 second, Vector3 third)
        {
            double edge1X = second.X - first.X;
            double edge1Y = second.Y - first.Y;
            double edge1Z = second.Z - first.Z;
            double edge2X = third.X - first.X;
            double edge2Y = third.Y - first.Y;
            double edge2Z = third.Z - first.Z;
            double crossX = edge1Y * edge2Z - edge1Z * edge2Y;
            double crossY = edge1Z * edge2X - edge1X * edge2Z;
            double crossZ = edge1X * edge2Y - edge1Y * edge2X;
            double twiceArea = Math.Sqrt(crossX * crossX + crossY * crossY + crossZ * crossZ);
            double area = twiceArea * 0.5;
            return !double.IsFinite(area) ||
                   area <= GeometryToleranceContext.ManufacturingDefault.DegenerateFacetAreaSquareMillimetres;
        }

        private static string ComputeGeometrySha256(
            ImmutableArray<Vector3> vertices,
            ImmutableArray<int> indices)
        {
            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            Span<byte> buffer = stackalloc byte[4];

            AppendInt32(hash, vertices.Length, buffer);
            foreach (Vector3 vertex in vertices)
            {
                AppendInt32(hash, BitConverter.SingleToInt32Bits(vertex.X), buffer);
                AppendInt32(hash, BitConverter.SingleToInt32Bits(vertex.Y), buffer);
                AppendInt32(hash, BitConverter.SingleToInt32Bits(vertex.Z), buffer);
            }

            AppendInt32(hash, indices.Length, buffer);
            foreach (int index in indices)
            {
                AppendInt32(hash, index, buffer);
            }

            return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        }

        private static void AppendInt32(IncrementalHash hash, int value, Span<byte> buffer)
        {
            BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
            hash.AppendData(buffer);
        }
    }

    private sealed class StepEntityBuilder
    {
        private readonly List<string> lines = [];

        public IReadOnlyList<string> Lines => lines;

        public int Add(string entity)
        {
            int id = lines.Count + 1;
            lines.Add($"#{id}={entity};");
            return id;
        }
    }
}
