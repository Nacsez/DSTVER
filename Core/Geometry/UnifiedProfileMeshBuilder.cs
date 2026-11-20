using System.Numerics;
using DSTVER.Core.Parsing;
using LibTessDotNet;

namespace DSTVER.Core.Geometry;

/// <summary>
/// Builds one coherent nominal profile shell from a two-dimensional section region.
/// This is the release-preview replacement for <c>ProfileRender</c>'s overlapping
/// flange/web display primitives. Manufacturing feature application remains a separate
/// operation and must pass the validator's bounded closed-manifold gate before export.
/// </summary>
internal static class UnifiedProfileMeshBuilder
{
    internal enum ExtrusionMapping
    {
        /// <summary>Section coordinates are world X/Y and extrusion is world Z.</summary>
        CrossSectionXyAlongZ,

        /// <summary>Section coordinates are longitudinal Z/vertical Y and extrusion is world X.</summary>
        LongitudinalZyAlongX,

        /// <summary>Section coordinates are longitudinal Z/transverse X and extrusion is world Y.</summary>
        LongitudinalZxAlongY
    }

    public static Mesh BuildNominal(Headerizer header, int curveSegments)
    {
        ArgumentNullException.ThrowIfNull(header);
        int segments = Math.Clamp(curveSegments, 12, 256);
        float length = RequirePositive(header.NbLength, "profile length");
        float height = RequirePositive(header.NbProfileHeight, "profile height");
        float width = header.NbFlangeWidth > 0
            ? header.NbFlangeWidth
            : height;
        float flangeThickness = ResolvePositiveThickness(
            header.NbFlangeThickness,
            header.NbWebThickness,
            Math.Min(width, height) * 0.1f);
        float webThickness = ResolvePositiveThickness(
            header.NbWebThickness,
            header.NbFlangeThickness,
            flangeThickness);

        return RoundProfileDesignation.Resolve(header) switch
        {
            "B" => BuildPlate(
                length,
                height,
                flangeThickness),
            "I" => BuildISection(
                length,
                height,
                RequirePositive(width, "flange width"),
                flangeThickness,
                webThickness,
                Math.Max(0f, header.NbRadius),
                segments),
            "L" => BuildLSection(
                length,
                height,
                RequirePositive(width, "leg width"),
                flangeThickness,
                webThickness,
                header.NbRadius,
                segments),
            "U" => BuildUSection(
                length,
                height,
                RequirePositive(width, "channel width"),
                flangeThickness,
                webThickness,
                header.NbRadius,
                segments),
            "T" => BuildTSection(
                length,
                height,
                RequirePositive(width, "flange width"),
                flangeThickness,
                webThickness),
            "M" => BuildRectangularTube(
                length,
                height,
                RequirePositive(width, "tube width"),
                flangeThickness,
                webThickness),
            "RO" => BuildRoundTube(length, height,
                RequirePositive(header.NbFlangeThickness > 0 ? header.NbFlangeThickness : header.NbWebThickness, "tube wall thickness"),
                segments),
            "RU" => BuildRoundBar(length, height, segments),
            _ => new Mesh()
        };
    }

    private static Mesh BuildPlate(float length, float height, float thickness)
    {
        float halfLength = length * 0.5f;
        float halfHeight = height * 0.5f;
        return BuildPlanarRegion(
            [
                new Vector2(-halfLength, -halfHeight),
                new Vector2(halfLength, -halfHeight),
                new Vector2(halfLength, halfHeight),
                new Vector2(-halfLength, halfHeight)
            ],
            holes: null,
            -thickness * 0.5f,
            thickness * 0.5f,
            ExtrusionMapping.CrossSectionXyAlongZ);
    }

    public static Mesh BuildPlanarRegion(
        IReadOnlyList<Vector2> outer,
        IEnumerable<IReadOnlyList<Vector2>>? holes,
        float minimumAxis,
        float maximumAxis,
        ExtrusionMapping mapping)
    {
        ArgumentNullException.ThrowIfNull(outer);
        if (!float.IsFinite(minimumAxis) ||
            !float.IsFinite(maximumAxis) ||
            maximumAxis - minimumAxis <= 1e-5f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumAxis),
                "Extrusion axis bounds must be finite and have positive separation.");
        }

        List<Vector2> normalizedOuter = NormalizeRing(outer, clockwise: false);
        if (normalizedOuter.Count < 3)
        {
            throw new ArgumentException("An extrusion outer ring requires at least three unique points.", nameof(outer));
        }

        var normalizedHoles = (holes ?? [])
            .Select(hole => NormalizeRing(hole, clockwise: true))
            .Where(hole => hole.Count >= 3)
            .ToList();

        var tess = new Tess();
        AddContour(tess, normalizedOuter);
        foreach (List<Vector2> hole in normalizedHoles)
        {
            AddContour(tess, hole);
        }

        tess.Tessellate(WindingRule.NonZero, ElementType.Polygons, 3);
        if (tess.ElementCount == 0)
        {
            throw new InvalidDataException("Profile section tessellation produced no material triangles.");
        }

        var mesh = new Mesh();
        Vector3 axis = AxisVector(mapping);
        for (int element = 0; element < tess.Elements.Length; element += 3)
        {
            int ia = tess.Elements[element];
            int ib = tess.Elements[element + 1];
            int ic = tess.Elements[element + 2];
            if (ia < 0 || ib < 0 || ic < 0)
            {
                continue;
            }

            Vector2 a = ToVector2(tess.Vertices[ia]);
            Vector2 b = ToVector2(tess.Vertices[ib]);
            Vector2 c = ToVector2(tess.Vertices[ic]);
            AddOrientedTriangle(
                mesh,
                Compose(mapping, a, maximumAxis),
                Compose(mapping, b, maximumAxis),
                Compose(mapping, c, maximumAxis),
                axis);
            AddOrientedTriangle(
                mesh,
                Compose(mapping, a, minimumAxis),
                Compose(mapping, b, minimumAxis),
                Compose(mapping, c, minimumAxis),
                -axis);
        }

        AddRingWalls(mesh, normalizedOuter, minimumAxis, maximumAxis, mapping);
        foreach (List<Vector2> hole in normalizedHoles)
        {
            AddRingWalls(mesh, hole, minimumAxis, maximumAxis, mapping);
        }

        EnsurePositiveSignedVolume(mesh);
        return mesh;
    }

    /// <summary>
    /// Builds a closed, linearly lofted cutter or stock region between two corresponding
    /// rings. This is used for tapered/countersunk feature cutters; both rings must contain
    /// the same number of vertices in corresponding order.
    /// </summary>
    public static Mesh BuildLoftedRegion(
        IReadOnlyList<Vector2> minimumRing,
        IReadOnlyList<Vector2> maximumRing,
        float minimumAxis,
        float maximumAxis,
        ExtrusionMapping mapping)
    {
        ArgumentNullException.ThrowIfNull(minimumRing);
        ArgumentNullException.ThrowIfNull(maximumRing);
        if (!float.IsFinite(minimumAxis) ||
            !float.IsFinite(maximumAxis) ||
            maximumAxis - minimumAxis <= 1e-5f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumAxis),
                "Loft axis bounds must be finite and have positive separation.");
        }

        List<Vector2> minimum = NormalizeRing(minimumRing, clockwise: false);
        List<Vector2> maximum = NormalizeRing(maximumRing, clockwise: false);
        if (minimum.Count < 3 || maximum.Count != minimum.Count)
        {
            throw new ArgumentException(
                "Loft rings require the same number of at least three corresponding points.");
        }

        var mesh = new Mesh();
        Vector3 axis = AxisVector(mapping);
        AddCap(mesh, minimum, minimumAxis, mapping, -axis);
        AddCap(mesh, maximum, maximumAxis, mapping, axis);

        (Vector3 basisU, Vector3 basisV) = PlaneBasis(mapping);
        for (int index = 0; index < minimum.Count; index++)
        {
            int next = (index + 1) % minimum.Count;
            Vector2 averageA = (minimum[index] + maximum[index]) * 0.5f;
            Vector2 averageB = (minimum[next] + maximum[next]) * 0.5f;
            Vector2 edge = averageB - averageA;
            Vector3 outward = basisU * edge.Y - basisV * edge.X;
            if (outward.LengthSquared() <= 1e-12f)
            {
                continue;
            }

            outward = Vector3.Normalize(outward);
            Vector3 aMinimum = Compose(mapping, minimum[index], minimumAxis);
            Vector3 bMinimum = Compose(mapping, minimum[next], minimumAxis);
            Vector3 bMaximum = Compose(mapping, maximum[next], maximumAxis);
            Vector3 aMaximum = Compose(mapping, maximum[index], maximumAxis);
            AddOrientedTriangle(mesh, aMinimum, bMinimum, bMaximum, outward);
            AddOrientedTriangle(mesh, aMinimum, bMaximum, aMaximum, outward);
        }

        EnsurePositiveSignedVolume(mesh);
        return mesh;
    }

    private static Mesh BuildISection(
        float length,
        float height,
        float width,
        float flangeThickness,
        float webThickness,
        float rootRadius,
        int curveSegments)
    {
        ValidateSectionThicknesses(height, width, flangeThickness, webThickness, "I");
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float halfWeb = webThickness * 0.5f;
        float bottomFlangeTop = -halfHeight + flangeThickness;
        float topFlangeBottom = halfHeight - flangeThickness;
        float maximumRadius = MathF.Min(
            MathF.Max(0f, halfWidth - halfWeb),
            MathF.Max(0f, (topFlangeBottom - bottomFlangeTop) * 0.5f));
        float radius = Math.Clamp(rootRadius, 0f, maximumRadius);
        int quarterSegments = Math.Max(2, curveSegments / 4);

        var ring = new List<Vector2>
        {
            new(-halfWidth, -halfHeight),
            new(halfWidth, -halfHeight),
            new(halfWidth, bottomFlangeTop)
        };

        if (radius > 1e-5f)
        {
            ring.Add(new Vector2(halfWeb + radius, bottomFlangeTop));
            AddArc(
                ring,
                new Vector2(halfWeb + radius, bottomFlangeTop + radius),
                radius,
                -MathF.PI * 0.5f,
                -MathF.PI,
                quarterSegments);
            ring.Add(new Vector2(halfWeb, topFlangeBottom - radius));
            AddArc(
                ring,
                new Vector2(halfWeb + radius, topFlangeBottom - radius),
                radius,
                MathF.PI,
                MathF.PI * 0.5f,
                quarterSegments);
        }
        else
        {
            ring.Add(new Vector2(halfWeb, bottomFlangeTop));
            ring.Add(new Vector2(halfWeb, topFlangeBottom));
        }

        ring.Add(new Vector2(halfWidth, topFlangeBottom));
        ring.Add(new Vector2(halfWidth, halfHeight));
        ring.Add(new Vector2(-halfWidth, halfHeight));
        ring.Add(new Vector2(-halfWidth, topFlangeBottom));

        if (radius > 1e-5f)
        {
            ring.Add(new Vector2(-halfWeb - radius, topFlangeBottom));
            AddArc(
                ring,
                new Vector2(-halfWeb - radius, topFlangeBottom - radius),
                radius,
                MathF.PI * 0.5f,
                0f,
                quarterSegments);
            ring.Add(new Vector2(-halfWeb, bottomFlangeTop + radius));
            AddArc(
                ring,
                new Vector2(-halfWeb - radius, bottomFlangeTop + radius),
                radius,
                0f,
                -MathF.PI * 0.5f,
                quarterSegments);
        }
        else
        {
            ring.Add(new Vector2(-halfWeb, topFlangeBottom));
            ring.Add(new Vector2(-halfWeb, bottomFlangeTop));
        }

        ring.Add(new Vector2(-halfWidth, bottomFlangeTop));
        return BuildPlanarRegion(
            ring,
            null,
            -length * 0.5f,
            length * 0.5f,
            ExtrusionMapping.CrossSectionXyAlongZ);
    }

    private static Mesh BuildLSection(
        float length,
        float height,
        float width,
        float thickness,
        float webThickness,
        float rootRadius,
        int segments)
    {
        if (thickness <= 0 || thickness >= Math.Min(height, width))
        {
            throw new ArgumentOutOfRangeException(nameof(thickness), "L-section thickness must fit both legs.");
        }

        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        List<Vector2> ring =
        [
            new(-halfWidth, -halfHeight),
            new(halfWidth, -halfHeight),
            new(halfWidth, halfHeight),
            new(halfWidth - webThickness, halfHeight)
        ];
        float radius = Math.Clamp(rootRadius, 0, Math.Max(0, Math.Min(width - webThickness, height - thickness)));
        float insideX = halfWidth - webThickness;
        float insideY = -halfHeight + thickness;
        ring.Add(new(insideX, insideY + radius));
        if (radius > 1e-5f)
            AddArc(ring, new(insideX - radius, insideY + radius), radius, 0, -MathF.PI / 2, Math.Max(2, segments / 4));
        ring.Add(new(-halfWidth, insideY));
        return BuildPlanarRegion(
            ring,
            null,
            -length * 0.5f,
            length * 0.5f,
            ExtrusionMapping.CrossSectionXyAlongZ);
    }

    private static Mesh BuildUSection(
        float length,
        float height,
        float width,
        float flangeThickness,
        float webThickness,
        float rootRadius,
        int segments)
    {
        if (flangeThickness <= 0 ||
            webThickness <= 0 ||
            flangeThickness * 2 >= height ||
            webThickness >= width)
        {
            throw new ArgumentOutOfRangeException(
                nameof(flangeThickness),
                "U-section web/flange thicknesses must fit the section dimensions.");
        }

        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float insideX = halfWidth - webThickness;
        float top = halfHeight - flangeThickness;
        float bottom = -top;
        float radius = Math.Clamp(rootRadius, 0, Math.Min(width - webThickness, top));
        List<Vector2> ring =
        [
            new(-halfWidth, -halfHeight),
            new(halfWidth, -halfHeight),
            new(halfWidth, halfHeight),
            new(-halfWidth, halfHeight),
            new(-halfWidth, top),
            new(insideX - radius, top)
        ];
        if (radius > 1e-5f)
            AddArc(ring, new(insideX - radius, top - radius), radius, MathF.PI / 2, 0, Math.Max(2, segments / 4));
        ring.Add(new(insideX, bottom + radius));
        if (radius > 1e-5f)
            AddArc(ring, new(insideX - radius, bottom + radius), radius, 0, -MathF.PI / 2, Math.Max(2, segments / 4));
        ring.Add(new(-halfWidth, bottom));
        return BuildPlanarRegion(
            ring,
            null,
            -length * 0.5f,
            length * 0.5f,
            ExtrusionMapping.CrossSectionXyAlongZ);
    }

    private static Mesh BuildTSection(
        float length,
        float height,
        float width,
        float flangeThickness,
        float webThickness)
    {
        ValidateSectionThicknesses(height, width, flangeThickness, webThickness, "T");
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float halfWeb = webThickness * 0.5f;
        float flangeBottom = halfHeight - flangeThickness;
        List<Vector2> ring =
        [
            new(-halfWeb, -halfHeight),
            new(halfWeb, -halfHeight),
            new(halfWeb, flangeBottom),
            new(halfWidth, flangeBottom),
            new(halfWidth, halfHeight),
            new(-halfWidth, halfHeight),
            new(-halfWidth, flangeBottom),
            new(-halfWeb, flangeBottom)
        ];
        return BuildPlanarRegion(
            ring,
            null,
            -length * 0.5f,
            length * 0.5f,
            ExtrusionMapping.CrossSectionXyAlongZ);
    }

    private static Mesh BuildRectangularTube(
        float length,
        float height,
        float width,
        float flangeThickness,
        float webThickness)
    {
        if (flangeThickness <= 0 ||
            webThickness <= 0 ||
            flangeThickness * 2 >= height ||
            webThickness * 2 >= width)
        {
            throw new ArgumentOutOfRangeException(
                nameof(flangeThickness),
                "Rectangular-tube wall thicknesses must leave a positive inner opening.");
        }

        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        List<Vector2> outer =
        [
            new(-halfWidth, -halfHeight),
            new(halfWidth, -halfHeight),
            new(halfWidth, halfHeight),
            new(-halfWidth, halfHeight)
        ];
        List<Vector2> inner =
        [
            new(-halfWidth + webThickness, -halfHeight + flangeThickness),
            new(-halfWidth + webThickness, halfHeight - flangeThickness),
            new(halfWidth - webThickness, halfHeight - flangeThickness),
            new(halfWidth - webThickness, -halfHeight + flangeThickness)
        ];
        return BuildPlanarRegion(
            outer,
            [inner],
            -length * 0.5f,
            length * 0.5f,
            ExtrusionMapping.CrossSectionXyAlongZ);
    }

    private static Mesh BuildRoundTube(
        float length,
        float diameter,
        float wallThickness,
        int segments)
    {
        float outerRadius = RequirePositive(diameter, "tube diameter") * 0.5f;
        float innerRadius = outerRadius - wallThickness;
        if (innerRadius <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(wallThickness),
                "Round-tube wall thickness must leave a positive inner opening.");
        }

        List<Vector2> outer = BuildCircle(outerRadius, segments, clockwise: false);
        List<Vector2> inner = BuildCircle(innerRadius, segments, clockwise: true);
        return BuildPlanarRegion(
            outer,
            [inner],
            -length * 0.5f,
            length * 0.5f,
            ExtrusionMapping.CrossSectionXyAlongZ);
    }

    private static Mesh BuildRoundBar(float length, float diameter, int segments)
    {
        float radius = RequirePositive(diameter, "bar diameter") * 0.5f;
        return BuildPlanarRegion(
            BuildCircle(radius, segments, clockwise: false),
            null,
            -length * 0.5f,
            length * 0.5f,
            ExtrusionMapping.CrossSectionXyAlongZ);
    }

    private static void AddRingWalls(
        Mesh mesh,
        IReadOnlyList<Vector2> ring,
        float minimumAxis,
        float maximumAxis,
        ExtrusionMapping mapping)
    {
        (Vector3 basisU, Vector3 basisV) = PlaneBasis(mapping);
        for (int index = 0; index < ring.Count; index++)
        {
            Vector2 a = ring[index];
            Vector2 b = ring[(index + 1) % ring.Count];
            Vector2 edge = b - a;
            Vector3 outward = basisU * edge.Y - basisV * edge.X;
            if (outward.LengthSquared() <= 1e-12f)
            {
                continue;
            }

            outward = Vector3.Normalize(outward);
            Vector3 aMinimum = Compose(mapping, a, minimumAxis);
            Vector3 bMinimum = Compose(mapping, b, minimumAxis);
            Vector3 bMaximum = Compose(mapping, b, maximumAxis);
            Vector3 aMaximum = Compose(mapping, a, maximumAxis);
            AddOrientedTriangle(mesh, aMinimum, bMinimum, bMaximum, outward);
            AddOrientedTriangle(mesh, aMinimum, bMaximum, aMaximum, outward);
        }
    }

    private static void AddCap(
        Mesh mesh,
        IReadOnlyList<Vector2> ring,
        float axisCoordinate,
        ExtrusionMapping mapping,
        Vector3 desiredNormal)
    {
        var tess = new Tess();
        AddContour(tess, ring);
        tess.Tessellate(WindingRule.NonZero, ElementType.Polygons, 3);
        for (int element = 0; element < tess.Elements.Length; element += 3)
        {
            int ia = tess.Elements[element];
            int ib = tess.Elements[element + 1];
            int ic = tess.Elements[element + 2];
            if (ia < 0 || ib < 0 || ic < 0)
            {
                continue;
            }

            AddOrientedTriangle(
                mesh,
                Compose(mapping, ToVector2(tess.Vertices[ia]), axisCoordinate),
                Compose(mapping, ToVector2(tess.Vertices[ib]), axisCoordinate),
                Compose(mapping, ToVector2(tess.Vertices[ic]), axisCoordinate),
                desiredNormal);
        }
    }

    private static void AddOrientedTriangle(
        Mesh mesh,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 desiredNormal)
    {
        Vector3 normal = Vector3.Cross(b - a, c - a);
        if (normal.LengthSquared() <= 1e-12f)
        {
            return;
        }

        if (Vector3.Dot(normal, desiredNormal) < 0)
        {
            (b, c) = (c, b);
        }

        int offset = mesh.Vertices.Count;
        mesh.Vertices.Add(a);
        mesh.Vertices.Add(b);
        mesh.Vertices.Add(c);
        mesh.Indices.Add(offset);
        mesh.Indices.Add(offset + 1);
        mesh.Indices.Add(offset + 2);
        mesh.Triangles.Add(offset);
        mesh.Triangles.Add(offset + 1);
        mesh.Triangles.Add(offset + 2);
    }

    private static Vector3 Compose(
        ExtrusionMapping mapping,
        Vector2 point,
        float axisCoordinate)
    {
        return mapping switch
        {
            ExtrusionMapping.CrossSectionXyAlongZ =>
                new Vector3(point.X, point.Y, axisCoordinate),
            ExtrusionMapping.LongitudinalZyAlongX =>
                new Vector3(axisCoordinate, point.Y, point.X),
            ExtrusionMapping.LongitudinalZxAlongY =>
                new Vector3(point.Y, axisCoordinate, point.X),
            _ => throw new ArgumentOutOfRangeException(nameof(mapping), mapping, "Unknown extrusion mapping.")
        };
    }

    private static Vector3 AxisVector(ExtrusionMapping mapping)
    {
        return mapping switch
        {
            ExtrusionMapping.CrossSectionXyAlongZ => Vector3.UnitZ,
            ExtrusionMapping.LongitudinalZyAlongX => Vector3.UnitX,
            ExtrusionMapping.LongitudinalZxAlongY => Vector3.UnitY,
            _ => throw new ArgumentOutOfRangeException(nameof(mapping), mapping, "Unknown extrusion mapping.")
        };
    }

    private static (Vector3 U, Vector3 V) PlaneBasis(ExtrusionMapping mapping)
    {
        return mapping switch
        {
            ExtrusionMapping.CrossSectionXyAlongZ => (Vector3.UnitX, Vector3.UnitY),
            ExtrusionMapping.LongitudinalZyAlongX => (Vector3.UnitZ, Vector3.UnitY),
            ExtrusionMapping.LongitudinalZxAlongY => (Vector3.UnitZ, Vector3.UnitX),
            _ => throw new ArgumentOutOfRangeException(nameof(mapping), mapping, "Unknown extrusion mapping.")
        };
    }

    private static void AddContour(Tess tess, IReadOnlyList<Vector2> ring)
    {
        var vertices = new ContourVertex[ring.Count];
        for (int index = 0; index < ring.Count; index++)
        {
            vertices[index].Position = new Vec3(ring[index].X, ring[index].Y, 0);
        }

        tess.AddContour(vertices, ContourOrientation.Original);
    }

    private static Vector2 ToVector2(ContourVertex vertex) =>
        new(vertex.Position.X, vertex.Position.Y);

    private static List<Vector2> NormalizeRing(
        IReadOnlyList<Vector2> source,
        bool clockwise)
    {
        var ring = new List<Vector2>(source.Count);
        foreach (Vector2 point in source)
        {
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
            {
                throw new InvalidDataException("Profile section contains a non-finite coordinate.");
            }

            if (ring.Count == 0 || Vector2.DistanceSquared(ring[^1], point) > 1e-10f)
            {
                ring.Add(point);
            }
        }

        if (ring.Count > 1 && Vector2.DistanceSquared(ring[0], ring[^1]) <= 1e-10f)
        {
            ring.RemoveAt(ring.Count - 1);
        }

        double area = SignedArea(ring);
        if ((clockwise && area > 0) || (!clockwise && area < 0))
        {
            ring.Reverse();
        }

        return ring;
    }

    private static double SignedArea(IReadOnlyList<Vector2> ring)
    {
        double area = 0;
        for (int index = 0; index < ring.Count; index++)
        {
            Vector2 current = ring[index];
            Vector2 next = ring[(index + 1) % ring.Count];
            area += (double)current.X * next.Y - (double)next.X * current.Y;
        }

        return area * 0.5;
    }

    private static List<Vector2> BuildCircle(float radius, int segments, bool clockwise)
    {
        var ring = new List<Vector2>(segments);
        for (int index = 0; index < segments; index++)
        {
            float angle = 2f * MathF.PI * index / segments;
            ring.Add(new Vector2(radius * MathF.Cos(angle), radius * MathF.Sin(angle)));
        }

        if (clockwise)
        {
            ring.Reverse();
        }

        return ring;
    }

    private static void AddArc(
        ICollection<Vector2> ring,
        Vector2 center,
        float radius,
        float startAngle,
        float endAngle,
        int segments)
    {
        for (int index = 1; index <= segments; index++)
        {
            float t = index / (float)segments;
            float angle = startAngle + (endAngle - startAngle) * t;
            ring.Add(center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius);
        }
    }

    private static void EnsurePositiveSignedVolume(Mesh mesh)
    {
        double volume = 0;
        for (int offset = 0; offset + 2 < mesh.Triangles.Count; offset += 3)
        {
            Vector3 a = mesh.Vertices[mesh.Triangles[offset]];
            Vector3 b = mesh.Vertices[mesh.Triangles[offset + 1]];
            Vector3 c = mesh.Vertices[mesh.Triangles[offset + 2]];
            volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6d;
        }

        if (volume >= 0)
        {
            return;
        }

        for (int offset = 0; offset + 2 < mesh.Triangles.Count; offset += 3)
        {
            (mesh.Triangles[offset + 1], mesh.Triangles[offset + 2]) =
                (mesh.Triangles[offset + 2], mesh.Triangles[offset + 1]);
            (mesh.Indices[offset + 1], mesh.Indices[offset + 2]) =
                (mesh.Indices[offset + 2], mesh.Indices[offset + 1]);
        }
    }

    private static void ValidateSectionThicknesses(
        float height,
        float width,
        float flangeThickness,
        float webThickness,
        string profileCode)
    {
        if (flangeThickness <= 0 ||
            webThickness <= 0 ||
            flangeThickness * 2 >= height ||
            webThickness >= width)
        {
            throw new ArgumentOutOfRangeException(
                nameof(flangeThickness),
                $"{profileCode}-section thicknesses must fit the section dimensions.");
        }
    }

    private static float RequirePositive(float value, string name)
    {
        if (!float.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(name, $"{name} must be finite and positive.");
        }

        return value;
    }

    private static float ResolvePositiveThickness(float preferred, float alternate, float fallback)
    {
        float value = preferred > 0
            ? preferred
            : alternate > 0
                ? alternate
                : fallback;
        return RequirePositive(value, "profile thickness");
    }
}
