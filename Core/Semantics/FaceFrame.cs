using DSTVER.Core.Domain;

namespace DSTVER.Core.Semantics
{
    public readonly record struct Vector3D(double X, double Y, double Z)
    {
        public static Vector3D operator +(Vector3D left, Vector3D right) =>
            new(left.X + right.X, left.Y + right.Y, left.Z + right.Z);

        public static Vector3D operator -(Vector3D left, Vector3D right) =>
            new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);

        public static Vector3D operator *(Vector3D value, double scale) =>
            new(value.X * scale, value.Y * scale, value.Z * scale);

        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);

        public Vector3D Normalized()
        {
            double length = Length;
            if (!double.IsFinite(length) || length <= 1e-12)
            {
                throw new InvalidOperationException("A finite, non-zero vector is required.");
            }

            return new Vector3D(X / length, Y / length, Z / length);
        }

        public static double Dot(Vector3D left, Vector3D right) =>
            left.X * right.X + left.Y * right.Y + left.Z * right.Z;

        public static Vector3D Cross(Vector3D left, Vector3D right) =>
            new(
                left.Y * right.Z - left.Z * right.Y,
                left.Z * right.X - left.X * right.Z,
                left.X * right.Y - left.Y * right.X);
    }

    public readonly record struct LocalPoint2(double U, double V)
    {
        public bool IsFinite => double.IsFinite(U) && double.IsFinite(V);
    }

    public readonly record struct LocalPoint3(double U, double V, double Depth)
    {
        public bool IsFinite => double.IsFinite(U) && double.IsFinite(V) && double.IsFinite(Depth);
    }

    public enum CoordinateReferenceKind
    {
        Absolute,
        Unresolved
    }

    /// <summary>
    /// Raw qualifiers remain attached until a normative mapping is implemented. Only an absent
    /// qualifier is currently normalized as an absolute coordinate; no producer semantics are guessed.
    /// </summary>
    public sealed record CoordinateReferenceRule(CoordinateReferenceKind Kind, string? RawQualifier)
    {
        public static CoordinateReferenceRule FromRawQualifier(string? rawQualifier)
        {
            return string.IsNullOrEmpty(rawQualifier)
                ? new CoordinateReferenceRule(CoordinateReferenceKind.Absolute, null)
                : new CoordinateReferenceRule(CoordinateReferenceKind.Unresolved, rawQualifier);
        }
    }

    public interface IMaterialRegion
    {
        bool Contains(LocalPoint2 point, double toleranceMm);
    }

    public interface ILocalThicknessProvider
    {
        bool TryGetThickness(LocalPoint2 point, out double thicknessMm);
    }

    public sealed record RectangularMaterialRegion(double MinimumU, double MaximumU, double MinimumV, double MaximumV)
        : IMaterialRegion
    {
        public bool Contains(LocalPoint2 point, double toleranceMm)
        {
            return point.IsFinite &&
                   double.IsFinite(toleranceMm) &&
                   toleranceMm >= 0 &&
                   point.U >= MinimumU - toleranceMm &&
                   point.U <= MaximumU + toleranceMm &&
                   point.V >= MinimumV - toleranceMm &&
                   point.V <= MaximumV + toleranceMm;
        }
    }

    public sealed record ConstantThicknessProvider(double ThicknessMm) : ILocalThicknessProvider
    {
        public bool TryGetThickness(LocalPoint2 point, out double thicknessMm)
        {
            thicknessMm = ThicknessMm;
            return point.IsFinite && double.IsFinite(ThicknessMm) && ThicknessMm > 0;
        }
    }

    /// <summary>
    /// Profile-specific face coordinate contract shared by semantics, geometry, measurement, and export.
    /// </summary>
    public sealed class FaceFrame
    {
        public FaceFrame(
            DstvFace face,
            char faceCode,
            Vector3D origin,
            Vector3D uAxis,
            Vector3D vAxis,
            Vector3D normal,
            IMaterialRegion materialRegion,
            ILocalThicknessProvider thicknessProvider,
            CoordinateReferenceRule coordinateReferenceRule)
        {
            if (char.ToLowerInvariant(faceCode) is not ('v' or 'o' or 'u' or 'h'))
            {
                throw new ArgumentOutOfRangeException(nameof(faceCode));
            }

            if (!origin.IsFinite)
            {
                throw new ArgumentException("Face-frame origin must be finite.", nameof(origin));
            }

            Origin = origin;
            UAxis = uAxis.Normalized();
            VAxis = vAxis.Normalized();
            Normal = normal.Normalized();
            if (Math.Abs(Vector3D.Dot(UAxis, VAxis)) > 1e-9 ||
                Math.Abs(Vector3D.Dot(UAxis, Normal)) > 1e-9 ||
                Math.Abs(Vector3D.Dot(VAxis, Normal)) > 1e-9)
            {
                throw new ArgumentException("Face-frame axes must be orthogonal.");
            }

            if (Vector3D.Dot(Vector3D.Cross(UAxis, VAxis), Normal) < 1.0 - 1e-9)
            {
                throw new ArgumentException("Face-frame axes must form a right-handed basis.");
            }

            Face = face;
            FaceCode = char.ToLowerInvariant(faceCode);
            MaterialRegion = materialRegion ?? throw new ArgumentNullException(nameof(materialRegion));
            ThicknessProvider = thicknessProvider ?? throw new ArgumentNullException(nameof(thicknessProvider));
            CoordinateReferenceRule = coordinateReferenceRule ??
                                      throw new ArgumentNullException(nameof(coordinateReferenceRule));
        }

        public DstvFace Face { get; }
        public char FaceCode { get; }
        public Vector3D Origin { get; }
        public Vector3D UAxis { get; }
        public Vector3D VAxis { get; }
        public Vector3D Normal { get; }
        public IMaterialRegion MaterialRegion { get; }
        public ILocalThicknessProvider ThicknessProvider { get; }
        public CoordinateReferenceRule CoordinateReferenceRule { get; }

        public LocalPoint2 SourceToLocal(double x, double y)
        {
            if (CoordinateReferenceRule.Kind != CoordinateReferenceKind.Absolute)
            {
                throw new NotSupportedException(
                    $"Coordinate qualifier '{CoordinateReferenceRule.RawQualifier}' is not yet implemented.");
            }

            var point = new LocalPoint2(x, y);
            if (!point.IsFinite)
            {
                throw new ArgumentOutOfRangeException(nameof(x), "Source coordinates must be finite.");
            }

            return point;
        }

        public Vector3D LocalToWorld(LocalPoint3 point)
        {
            if (!point.IsFinite)
            {
                throw new ArgumentOutOfRangeException(nameof(point));
            }

            return Origin + UAxis * point.U + VAxis * point.V + Normal * point.Depth;
        }

        public LocalPoint3 WorldToLocal(Vector3D point)
        {
            if (!point.IsFinite)
            {
                throw new ArgumentOutOfRangeException(nameof(point));
            }

            Vector3D delta = point - Origin;
            return new LocalPoint3(
                Vector3D.Dot(delta, UAxis),
                Vector3D.Dot(delta, VAxis),
                Vector3D.Dot(delta, Normal));
        }

        public bool ContainsMaterial(LocalPoint2 point, double toleranceMm) =>
            MaterialRegion.Contains(point, toleranceMm);

        public bool TryGetLocalThickness(LocalPoint2 point, out double thicknessMm) =>
            ThicknessProvider.TryGetThickness(point, out thicknessMm);
    }
}
