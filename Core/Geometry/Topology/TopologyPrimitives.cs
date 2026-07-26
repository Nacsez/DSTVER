using System;

namespace DSTVER.Core.Geometry.Topology;

/// <summary>
/// Stable identifier for a canonical-topology vertex. Identifiers may be sparse;
/// consumers must resolve them through <see cref="TopologyIndex"/>.
/// </summary>
public readonly record struct VertexId(int Value) : IComparable<VertexId>
{
    public bool IsValid => Value >= 0;

    public int CompareTo(VertexId other) => Value.CompareTo(other.Value);

    public override string ToString() => $"V{Value}";
}

/// <summary>Stable identifier for a semantic/topological edge.</summary>
public readonly record struct EdgeId(int Value) : IComparable<EdgeId>
{
    public bool IsValid => Value >= 0;

    public int CompareTo(EdgeId other) => Value.CompareTo(other.Value);

    public override string ToString() => $"E{Value}";
}

/// <summary>Stable identifier for an oriented boundary loop.</summary>
public readonly record struct LoopId(int Value) : IComparable<LoopId>
{
    public bool IsValid => Value >= 0;

    public int CompareTo(LoopId other) => Value.CompareTo(other.Value);

    public override string ToString() => $"L{Value}";
}

/// <summary>Stable identifier for a canonical face.</summary>
public readonly record struct FaceId(int Value) : IComparable<FaceId>
{
    public bool IsValid => Value >= 0;

    public int CompareTo(FaceId other) => Value.CompareTo(other.Value);

    public override string ToString() => $"F{Value}";
}

/// <summary>Stable identifier for a triangulation facet owned by a face.</summary>
public readonly record struct FacetId(int Value) : IComparable<FacetId>
{
    public bool IsValid => Value >= 0;

    public int CompareTo(FacetId other) => Value.CompareTo(other.Value);

    public override string ToString() => $"T{Value}";
}

/// <summary>Stable identifier for a connected oriented shell.</summary>
public readonly record struct ShellId(int Value) : IComparable<ShellId>
{
    public bool IsValid => Value >= 0;

    public int CompareTo(ShellId other) => Value.CompareTo(other.Value);

    public override string ToString() => $"H{Value}";
}

/// <summary>Stable identifier for a canonical solid.</summary>
public readonly record struct SolidId(int Value) : IComparable<SolidId>
{
    public bool IsValid => Value >= 0;

    public int CompareTo(SolidId other) => Value.CompareTo(other.Value);

    public override string ToString() => $"S{Value}";
}

/// <summary>A double-precision point in the canonical model's millimetre coordinate space.</summary>
public readonly record struct Point3D(double X, double Y, double Z)
{
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);

    public static Vector3D operator -(Point3D left, Point3D right) =>
        new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);

    public static Point3D operator +(Point3D point, Vector3D vector) =>
        new(point.X + vector.X, point.Y + vector.Y, point.Z + vector.Z);
}

/// <summary>A double-precision vector used for canonical geometry calculations.</summary>
public readonly record struct Vector3D(double X, double Y, double Z)
{
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);

    public double LengthSquared => X * X + Y * Y + Z * Z;

    public double Length => Math.Sqrt(LengthSquared);

    public static Vector3D Cross(Vector3D left, Vector3D right) =>
        new(
            left.Y * right.Z - left.Z * right.Y,
            left.Z * right.X - left.X * right.Z,
            left.X * right.Y - left.Y * right.X);

    public static double Dot(Vector3D left, Vector3D right) =>
        left.X * right.X + left.Y * right.Y + left.Z * right.Z;
}

/// <summary>Finite axis-aligned bounds calculated from canonical vertices.</summary>
public readonly record struct AxisAlignedBounds3D(Point3D Minimum, Point3D Maximum)
{
    public Vector3D Size => Maximum - Minimum;

    public bool IsFinite => Minimum.IsFinite && Maximum.IsFinite;
}

/// <summary>
/// Source and semantic ownership retained on generated topology. The source feature
/// identifier deliberately remains an isolated string contract until the lossless
/// source model supplies its own strongly typed identifier.
/// </summary>
public sealed record TopologyProvenance(
    string? SourceFeatureId,
    string SemanticRole,
    int? SourceLine = null)
{
    public static TopologyProvenance Generated { get; } = new(null, "generated");
}

/// <summary>Identifies an element when reporting a validation problem.</summary>
public readonly record struct TopologyElementReference(TopologyElementKind Kind, int Id)
{
    public override string ToString() => $"{Kind}:{Id}";
}

public enum TopologyElementKind
{
    Vertex,
    Edge,
    Loop,
    Face,
    Facet,
    Shell,
    Solid
}
