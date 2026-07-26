using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Core.Export;

internal static class DeterministicStlSerializer
{
    private const string AsciiSolidName = "DSTVER_internal_stl_millimetres_assumed";
    private const int ProgressInterval = 256;

    internal static Task WriteAsync(
        Stream destination,
        ExportFormat format,
        CanonicalTopology topology,
        IProgress<CertifiedStlExportProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(topology);

        if (!destination.CanWrite)
        {
            throw new ArgumentException("The STL destination stream must be writable.", nameof(destination));
        }

        IReadOnlyList<TopologyFacet> facets = topology.Facets
            .OrderBy(facet => facet.Id.Value)
            .ToArray();

        return format switch
        {
            ExportFormat.StlAscii => WriteAsciiAsync(
                destination,
                topology,
                facets,
                progress,
                cancellationToken),
            ExportFormat.StlBinary => WriteBinaryAsync(
                destination,
                topology,
                facets,
                progress,
                cancellationToken),
            _ => throw new ArgumentOutOfRangeException(
                nameof(format),
                format,
                "Only ASCII and binary STL formats are supported by the certified STL serializer.")
        };
    }

    private static async Task WriteAsciiAsync(
        Stream destination,
        CanonicalTopology topology,
        IReadOnlyList<TopologyFacet> facets,
        IProgress<CertifiedStlExportProgress>? progress,
        CancellationToken cancellationToken)
    {
        using var writer = new StreamWriter(
            destination,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 64 * 1024,
            leaveOpen: true)
        {
            NewLine = "\n"
        };

        ReportProgress(progress, 0, facets.Count, "Serializing deterministic ASCII STL; millimetres assumed.");
        await writer.WriteLineAsync($"solid {AsciiSolidName}".AsMemory(), cancellationToken).ConfigureAwait(false);

        for (int index = 0; index < facets.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StlFacetData facet = ResolveFacet(topology, facets[index]);
            string block =
                $"  facet normal {Format(facet.Normal.X)} {Format(facet.Normal.Y)} {Format(facet.Normal.Z)}\n" +
                "    outer loop\n" +
                $"      vertex {Format(facet.A.X)} {Format(facet.A.Y)} {Format(facet.A.Z)}\n" +
                $"      vertex {Format(facet.B.X)} {Format(facet.B.Y)} {Format(facet.B.Z)}\n" +
                $"      vertex {Format(facet.C.X)} {Format(facet.C.Y)} {Format(facet.C.Z)}\n" +
                "    endloop\n" +
                "  endfacet\n";
            await writer.WriteAsync(block.AsMemory(), cancellationToken).ConfigureAwait(false);
            ReportProgressIfDue(progress, index + 1, facets.Count);
        }

        await writer.WriteLineAsync($"endsolid {AsciiSolidName}".AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteBinaryAsync(
        Stream destination,
        CanonicalTopology topology,
        IReadOnlyList<TopologyFacet> facets,
        IProgress<CertifiedStlExportProgress>? progress,
        CancellationToken cancellationToken)
    {
        if ((ulong)facets.Count > uint.MaxValue)
        {
            throw new InvalidDataException("Binary STL cannot contain more than UInt32.MaxValue facets.");
        }

        ReportProgress(progress, 0, facets.Count, "Serializing deterministic binary STL; millimetres assumed.");

        byte[] header = Enumerable.Repeat((byte)' ', 80).ToArray();
        byte[] description = Encoding.ASCII.GetBytes(
            "DSTVER internally validated STL v1; millimetres assumed; little-endian");
        description.AsSpan(0, Math.Min(description.Length, header.Length)).CopyTo(header);
        await destination.WriteAsync(header, cancellationToken).ConfigureAwait(false);

        byte[] countBytes = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(countBytes, (uint)facets.Count);
        await destination.WriteAsync(countBytes, cancellationToken).ConfigureAwait(false);

        byte[] record = new byte[50];
        for (int index = 0; index < facets.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StlFacetData facet = ResolveFacet(topology, facets[index]);
            WritePoint(record, 0, facet.Normal);
            WritePoint(record, 12, facet.A);
            WritePoint(record, 24, facet.B);
            WritePoint(record, 36, facet.C);
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(48, 2), 0);
            await destination.WriteAsync(record, cancellationToken).ConfigureAwait(false);
            ReportProgressIfDue(progress, index + 1, facets.Count);
        }
    }

    private static StlFacetData ResolveFacet(CanonicalTopology topology, TopologyFacet facet)
    {
        if (!topology.Index.TryGetVertex(facet.A, out TopologyVertex vertexA) ||
            !topology.Index.TryGetVertex(facet.B, out TopologyVertex vertexB) ||
            !topology.Index.TryGetVertex(facet.C, out TopologyVertex vertexC))
        {
            throw new InvalidDataException($"Facet {facet.Id} references a missing vertex.");
        }

        StlFloatPoint a = ConvertPoint(vertexA.Position, facet.Id);
        StlFloatPoint b = ConvertPoint(vertexB.Position, facet.Id);
        StlFloatPoint c = ConvertPoint(vertexC.Position, facet.Id);

        double edge1X = (double)b.X - a.X;
        double edge1Y = (double)b.Y - a.Y;
        double edge1Z = (double)b.Z - a.Z;
        double edge2X = (double)c.X - a.X;
        double edge2Y = (double)c.Y - a.Y;
        double edge2Z = (double)c.Z - a.Z;
        double normalX = edge1Y * edge2Z - edge1Z * edge2Y;
        double normalY = edge1Z * edge2X - edge1X * edge2Z;
        double normalZ = edge1X * edge2Y - edge1Y * edge2X;
        double length = Math.Sqrt(normalX * normalX + normalY * normalY + normalZ * normalZ);
        if (!double.IsFinite(length) || length <= 0.0)
        {
            throw new InvalidDataException($"Facet {facet.Id} collapses after STL float conversion.");
        }

        var normal = new StlFloatPoint(
            CanonicalizeZero((float)(normalX / length)),
            CanonicalizeZero((float)(normalY / length)),
            CanonicalizeZero((float)(normalZ / length)));
        return new StlFacetData(normal, a, b, c);
    }

    private static StlFloatPoint ConvertPoint(Point3D point, FacetId facetId)
    {
        float x = CanonicalizeZero((float)point.X);
        float y = CanonicalizeZero((float)point.Y);
        float z = CanonicalizeZero((float)point.Z);
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z))
        {
            throw new InvalidDataException($"Facet {facetId} contains a coordinate outside the finite STL float range.");
        }

        return new StlFloatPoint(x, y, z);
    }

    private static float CanonicalizeZero(float value) => value == 0.0f ? 0.0f : value;

    private static string Format(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static void WritePoint(byte[] destination, int offset, StlFloatPoint point)
    {
        WriteSingle(destination.AsSpan(offset, sizeof(float)), point.X);
        WriteSingle(destination.AsSpan(offset + sizeof(float), sizeof(float)), point.Y);
        WriteSingle(destination.AsSpan(offset + sizeof(float) * 2, sizeof(float)), point.Z);
    }

    private static void WriteSingle(Span<byte> destination, float value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(destination, BitConverter.SingleToInt32Bits(value));
    }

    private static void ReportProgressIfDue(
        IProgress<CertifiedStlExportProgress>? progress,
        int completed,
        int total)
    {
        if (completed == total || completed % ProgressInterval == 0)
        {
            ReportProgress(progress, completed, total, "Serializing certified STL; millimetres assumed.");
        }
    }

    private static void ReportProgress(
        IProgress<CertifiedStlExportProgress>? progress,
        int completed,
        int total,
        string message)
    {
        progress?.Report(new CertifiedStlExportProgress(
            CertifiedStlProgressStage.Serialization,
            completed,
            total,
            message));
    }

    private readonly record struct StlFloatPoint(float X, float Y, float Z);

    private readonly record struct StlFacetData(
        StlFloatPoint Normal,
        StlFloatPoint A,
        StlFloatPoint B,
        StlFloatPoint C);
}
