using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Core.Export;

/// <summary>
/// Strict reader independent from the STL serializer. It parses the completed temporary
/// file twice to calculate bounds and translation-stable signed volume without retaining
/// all triangles in memory.
/// </summary>
public static class StlReadBackValidator
{
    private const int ProgressInterval = 256;

    public static async Task<StlReadBackValidationReport> ValidateAsync(
        string filePath,
        ExportFormat format,
        CanonicalTopology sourceTopology,
        GeometryToleranceContext tolerances,
        IProgress<CertifiedStlExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("An STL file path is required.", nameof(filePath));
        }

        ArgumentNullException.ThrowIfNull(sourceTopology);
        ArgumentNullException.ThrowIfNull(tolerances);
        if (format is not (ExportFormat.StlAscii or ExportFormat.StlBinary))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, "Read-back supports only STL formats.");
        }

        string canonicalPath = Path.GetFullPath(filePath);
        StlGeometryMetrics expected = CalculateSourceMetrics(sourceTopology);
        double volumeTolerance = CalculateVolumeTolerance(expected.Bounds, tolerances);
        var issues = new List<StlReadBackIssue>();
        StlGeometryMetrics actual;

        progress?.Report(new CertifiedStlExportProgress(
            CertifiedStlProgressStage.ReadBackValidation,
            0,
            expected.TriangleCount,
            "Reading STL output independently; millimetres assumed."));

        try
        {
            var boundsAccumulator = new BoundsAccumulator();
            await ReadPassAsync(
                    canonicalPath,
                    format,
                    triangle =>
                    {
                        boundsAccumulator.Add(triangle);
                        if (boundsAccumulator.TriangleCount % ProgressInterval == 0)
                        {
                            long completed = Math.Min(
                                boundsAccumulator.TriangleCount,
                                expected.TriangleCount);
                            progress?.Report(new CertifiedStlExportProgress(
                                CertifiedStlProgressStage.ReadBackValidation,
                                completed,
                                expected.TriangleCount,
                                "Reading STL triangles independently; millimetres assumed."));
                        }
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            AxisAlignedBounds3D? actualBounds = boundsAccumulator.CreateBounds();
            var volumeAccumulator = new VolumeAccumulator(actualBounds?.Minimum ?? default);
            await ReadPassAsync(
                    canonicalPath,
                    format,
                    volumeAccumulator.Add,
                    cancellationToken)
                .ConfigureAwait(false);

            actual = new StlGeometryMetrics(
                boundsAccumulator.TriangleCount,
                actualBounds,
                volumeAccumulator.SignedVolume,
                Math.Abs(volumeAccumulator.SignedVolume));
        }
        catch (Exception exception) when (
            exception is InvalidDataException or DecoderFallbackException or FormatException or OverflowException)
        {
            actual = new StlGeometryMetrics(0, null, 0.0, 0.0);
            issues.Add(new StlReadBackIssue(
                CertifiedStlExportCodes.InvalidStl,
                $"Independent STL read-back failed: {exception.Message}"));
            return new StlReadBackValidationReport(
                format,
                expected,
                actual,
                tolerances.DimensionalToleranceMillimetres,
                volumeTolerance,
                issues);
        }

        CompareMetrics(expected, actual, tolerances.DimensionalToleranceMillimetres, volumeTolerance, issues);
        progress?.Report(new CertifiedStlExportProgress(
            CertifiedStlProgressStage.ReadBackValidation,
            expected.TriangleCount,
            expected.TriangleCount,
            "Independent STL bounds and volume comparison completed; millimetres assumed."));

        return new StlReadBackValidationReport(
            format,
            expected,
            actual,
            tolerances.DimensionalToleranceMillimetres,
            volumeTolerance,
            issues);
    }

    private static async Task ReadPassAsync(
        string filePath,
        ExportFormat format,
        Action<ReadTriangle> onTriangle,
        CancellationToken cancellationToken)
    {
        if (format == ExportFormat.StlAscii)
        {
            await ReadAsciiPassAsync(filePath, onTriangle, cancellationToken).ConfigureAwait(false);
            return;
        }

        await ReadBinaryPassAsync(filePath, onTriangle, cancellationToken).ConfigureAwait(false);
    }

    private static async Task ReadAsciiPassAsync(
        string filePath,
        Action<ReadTriangle> onTriangle,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(
            stream,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 64 * 1024,
            leaveOpen: false);

        string header = await ReadRequiredLineAsync(reader, cancellationToken).ConfigureAwait(false);
        if (!header.TrimStart().StartsWith("solid ", StringComparison.Ordinal))
        {
            throw new InvalidDataException("ASCII STL must start with a solid declaration.");
        }

        bool foundEnd = false;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }

            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (trimmed.StartsWith("endsolid", StringComparison.Ordinal))
            {
                foundEnd = true;
                break;
            }

            ParseVectorLine(trimmed, "facet normal", expectedTokenCount: 5);
            RequireExact(
                await ReadRequiredLineAsync(reader, cancellationToken).ConfigureAwait(false),
                "outer loop");
            ReadPoint a = ParseVectorLine(
                await ReadRequiredLineAsync(reader, cancellationToken).ConfigureAwait(false),
                "vertex",
                expectedTokenCount: 4);
            ReadPoint b = ParseVectorLine(
                await ReadRequiredLineAsync(reader, cancellationToken).ConfigureAwait(false),
                "vertex",
                expectedTokenCount: 4);
            ReadPoint c = ParseVectorLine(
                await ReadRequiredLineAsync(reader, cancellationToken).ConfigureAwait(false),
                "vertex",
                expectedTokenCount: 4);
            RequireExact(
                await ReadRequiredLineAsync(reader, cancellationToken).ConfigureAwait(false),
                "endloop");
            RequireExact(
                await ReadRequiredLineAsync(reader, cancellationToken).ConfigureAwait(false),
                "endfacet");
            onTriangle(new ReadTriangle(a, b, c));
        }

        if (!foundEnd)
        {
            throw new InvalidDataException("ASCII STL is missing its endsolid declaration.");
        }

        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is string trailingLine)
        {
            if (!string.IsNullOrWhiteSpace(trailingLine))
            {
                throw new InvalidDataException("ASCII STL contains data after endsolid.");
            }
        }
    }

    private static async Task ReadBinaryPassAsync(
        string filePath,
        Action<ReadTriangle> onTriangle,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (stream.Length < 84)
        {
            throw new InvalidDataException("Binary STL is shorter than its 84-byte header.");
        }

        byte[] header = new byte[84];
        await stream.ReadExactlyAsync(header, cancellationToken).ConfigureAwait(false);
        uint triangleCount = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(80, 4));
        long expectedLength = checked(84L + triangleCount * 50L);
        if (stream.Length != expectedLength)
        {
            throw new InvalidDataException(
                $"Binary STL length {stream.Length} does not match declared triangle count {triangleCount}.");
        }

        byte[] record = new byte[50];
        for (uint index = 0; index < triangleCount; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await stream.ReadExactlyAsync(record, cancellationToken).ConfigureAwait(false);
            ReadPoint normal = ReadPointFromBinary(record, 0);
            if (!normal.IsFinite)
            {
                throw new InvalidDataException($"Binary STL facet {index} has a non-finite normal.");
            }

            ReadPoint a = ReadPointFromBinary(record, 12);
            ReadPoint b = ReadPointFromBinary(record, 24);
            ReadPoint c = ReadPointFromBinary(record, 36);
            if (!a.IsFinite || !b.IsFinite || !c.IsFinite)
            {
                throw new InvalidDataException($"Binary STL facet {index} has a non-finite vertex.");
            }

            onTriangle(new ReadTriangle(a, b, c));
        }
    }

    private static async Task<string> ReadRequiredLineAsync(
        StreamReader reader,
        CancellationToken cancellationToken)
    {
        return await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) ??
               throw new InvalidDataException("ASCII STL ended unexpectedly.");
    }

    private static void RequireExact(string line, string expected)
    {
        if (!string.Equals(line.Trim(), expected, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"ASCII STL expected '{expected}' but found '{line.Trim()}'.");
        }
    }

    private static ReadPoint ParseVectorLine(string line, string prefix, int expectedTokenCount)
    {
        string[] tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string[] prefixTokens = prefix.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length != expectedTokenCount ||
            tokens.Length < prefixTokens.Length + 3 ||
            !prefixTokens.Select((token, index) => string.Equals(tokens[index], token, StringComparison.Ordinal)).All(match => match))
        {
            throw new InvalidDataException($"ASCII STL contains an invalid '{prefix}' record: {line}");
        }

        int coordinateIndex = prefixTokens.Length;
        var point = new ReadPoint(
            ParseFiniteSingle(tokens[coordinateIndex]),
            ParseFiniteSingle(tokens[coordinateIndex + 1]),
            ParseFiniteSingle(tokens[coordinateIndex + 2]));
        if (!point.IsFinite)
        {
            throw new InvalidDataException($"ASCII STL contains a non-finite '{prefix}' record.");
        }

        return point;
    }

    private static double ParseFiniteSingle(string token)
    {
        if (!float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ||
            !float.IsFinite(value))
        {
            throw new InvalidDataException($"Invalid finite STL float value: {token}");
        }

        return value;
    }

    private static ReadPoint ReadPointFromBinary(byte[] source, int offset) =>
        new(
            ReadSingle(source.AsSpan(offset, 4)),
            ReadSingle(source.AsSpan(offset + 4, 4)),
            ReadSingle(source.AsSpan(offset + 8, 4)));

    private static float ReadSingle(ReadOnlySpan<byte> source) =>
        BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(source));

    private static StlGeometryMetrics CalculateSourceMetrics(CanonicalTopology topology)
    {
        IReadOnlyList<TopologyFacet> facets = topology.Facets
            .OrderBy(facet => facet.Id.Value)
            .ToArray();
        var bounds = new BoundsAccumulator();
        foreach (TopologyFacet facet in facets)
        {
            bounds.Add(ResolveSourceTriangle(topology, facet));
        }

        AxisAlignedBounds3D? sourceBounds = bounds.CreateBounds();
        var volume = new VolumeAccumulator(sourceBounds?.Minimum ?? default);
        foreach (TopologyFacet facet in facets)
        {
            volume.Add(ResolveSourceTriangle(topology, facet));
        }

        return new StlGeometryMetrics(
            facets.Count,
            sourceBounds,
            volume.SignedVolume,
            Math.Abs(volume.SignedVolume));
    }

    private static ReadTriangle ResolveSourceTriangle(CanonicalTopology topology, TopologyFacet facet)
    {
        if (!topology.Index.TryGetVertex(facet.A, out TopologyVertex a) ||
            !topology.Index.TryGetVertex(facet.B, out TopologyVertex b) ||
            !topology.Index.TryGetVertex(facet.C, out TopologyVertex c))
        {
            throw new InvalidDataException($"Source facet {facet.Id} references a missing vertex.");
        }

        return new ReadTriangle(ToReadPoint(a.Position), ToReadPoint(b.Position), ToReadPoint(c.Position));
    }

    private static ReadPoint ToReadPoint(Point3D point) => new(point.X, point.Y, point.Z);

    private static double CalculateVolumeTolerance(
        AxisAlignedBounds3D? bounds,
        GeometryToleranceContext tolerances)
    {
        if (bounds is null)
        {
            return tolerances.SignedVolumeToleranceCubicMillimetres;
        }

        Vector3D size = bounds.Value.Size;
        double x = Math.Abs(size.X);
        double y = Math.Abs(size.Y);
        double z = Math.Abs(size.Z);
        double surfaceArea = 2.0 * (x * y + x * z + y * z);
        double dimensional = tolerances.DimensionalToleranceMillimetres;
        double quantizationAllowance = surfaceArea * dimensional + 8.0 * dimensional * dimensional * dimensional;
        return Math.Max(tolerances.SignedVolumeToleranceCubicMillimetres, quantizationAllowance);
    }

    private static void CompareMetrics(
        StlGeometryMetrics expected,
        StlGeometryMetrics actual,
        double boundsTolerance,
        double volumeTolerance,
        ICollection<StlReadBackIssue> issues)
    {
        if (actual.TriangleCount != expected.TriangleCount)
        {
            issues.Add(new StlReadBackIssue(
                CertifiedStlExportCodes.TriangleCountMismatch,
                $"Triangle count changed from {expected.TriangleCount} to {actual.TriangleCount}."));
        }

        if (expected.Bounds is not AxisAlignedBounds3D expectedBounds ||
            actual.Bounds is not AxisAlignedBounds3D actualBounds)
        {
            issues.Add(new StlReadBackIssue(
                CertifiedStlExportCodes.BoundsMismatch,
                "Expected and read-back bounds must both be available."));
        }
        else
        {
            if (!PointsWithinTolerance(expectedBounds.Minimum, actualBounds.Minimum, boundsTolerance) ||
                !PointsWithinTolerance(expectedBounds.Maximum, actualBounds.Maximum, boundsTolerance))
            {
                issues.Add(new StlReadBackIssue(
                    CertifiedStlExportCodes.BoundsMismatch,
                    $"Read-back bounds differ from source bounds by more than {boundsTolerance:R} mm."));
            }

            Vector3D expectedSize = expectedBounds.Size;
            Vector3D actualSize = actualBounds.Size;
            if (!VectorsWithinTolerance(expectedSize, actualSize, boundsTolerance))
            {
                issues.Add(new StlReadBackIssue(
                    CertifiedStlExportCodes.DimensionsMismatch,
                    $"Read-back dimensions differ from source dimensions by more than {boundsTolerance:R} mm."));
            }
        }

        if (Math.Abs(expected.SignedVolumeCubicMillimetres - actual.SignedVolumeCubicMillimetres) > volumeTolerance)
        {
            issues.Add(new StlReadBackIssue(
                CertifiedStlExportCodes.SignedVolumeMismatch,
                $"Signed volume changed from {expected.SignedVolumeCubicMillimetres:R} to " +
                $"{actual.SignedVolumeCubicMillimetres:R} mm^3 (tolerance {volumeTolerance:R} mm^3)."));
        }

        if (Math.Abs(expected.AbsoluteVolumeCubicMillimetres - actual.AbsoluteVolumeCubicMillimetres) > volumeTolerance)
        {
            issues.Add(new StlReadBackIssue(
                CertifiedStlExportCodes.AbsoluteVolumeMismatch,
                $"Absolute volume changed from {expected.AbsoluteVolumeCubicMillimetres:R} to " +
                $"{actual.AbsoluteVolumeCubicMillimetres:R} mm^3 (tolerance {volumeTolerance:R} mm^3)."));
        }
    }

    private static bool PointsWithinTolerance(Point3D expected, Point3D actual, double tolerance) =>
        Math.Abs(expected.X - actual.X) <= tolerance &&
        Math.Abs(expected.Y - actual.Y) <= tolerance &&
        Math.Abs(expected.Z - actual.Z) <= tolerance;

    private static bool VectorsWithinTolerance(Vector3D expected, Vector3D actual, double tolerance) =>
        Math.Abs(expected.X - actual.X) <= tolerance &&
        Math.Abs(expected.Y - actual.Y) <= tolerance &&
        Math.Abs(expected.Z - actual.Z) <= tolerance;

    private readonly record struct ReadPoint(double X, double Y, double Z)
    {
        public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);
    }

    private readonly record struct ReadTriangle(ReadPoint A, ReadPoint B, ReadPoint C);

    private sealed class BoundsAccumulator
    {
        private double minX = double.PositiveInfinity;
        private double minY = double.PositiveInfinity;
        private double minZ = double.PositiveInfinity;
        private double maxX = double.NegativeInfinity;
        private double maxY = double.NegativeInfinity;
        private double maxZ = double.NegativeInfinity;

        public long TriangleCount { get; private set; }

        public void Add(ReadTriangle triangle)
        {
            Add(triangle.A);
            Add(triangle.B);
            Add(triangle.C);
            TriangleCount++;
        }

        public AxisAlignedBounds3D? CreateBounds() =>
            TriangleCount == 0
                ? null
                : new AxisAlignedBounds3D(
                    new Point3D(minX, minY, minZ),
                    new Point3D(maxX, maxY, maxZ));

        private void Add(ReadPoint point)
        {
            if (!point.IsFinite)
            {
                throw new InvalidDataException("STL bounds contain a non-finite point.");
            }

            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            minZ = Math.Min(minZ, point.Z);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
            maxZ = Math.Max(maxZ, point.Z);
        }
    }

    private sealed class VolumeAccumulator
    {
        private readonly ReadPoint origin;
        private double compensation;
        private double sum;

        public VolumeAccumulator(Point3D origin)
            : this(new ReadPoint(origin.X, origin.Y, origin.Z))
        {
        }

        private VolumeAccumulator(ReadPoint origin)
        {
            this.origin = origin;
        }

        public double SignedVolume => sum;

        public void Add(ReadTriangle triangle)
        {
            double ax = triangle.A.X - origin.X;
            double ay = triangle.A.Y - origin.Y;
            double az = triangle.A.Z - origin.Z;
            double bx = triangle.B.X - origin.X;
            double by = triangle.B.Y - origin.Y;
            double bz = triangle.B.Z - origin.Z;
            double cx = triangle.C.X - origin.X;
            double cy = triangle.C.Y - origin.Y;
            double cz = triangle.C.Z - origin.Z;
            double crossX = by * cz - bz * cy;
            double crossY = bz * cx - bx * cz;
            double crossZ = bx * cy - by * cx;
            double term = (ax * crossX + ay * crossY + az * crossZ) / 6.0;

            double corrected = term - compensation;
            double next = sum + corrected;
            compensation = (next - sum) - corrected;
            sum = next;
        }
    }
}
