using System.Collections.Immutable;
using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;

namespace DSTVER.Core.Geometry;

/// <summary>
/// Recovers unambiguous through-BO geometry on nominal planar profile walls when a
/// richer AK/IK feature build cannot pass the closed-manifold gate. Holes are
/// tessellated as face-region inner rings in the coherent nominal wall surfaces;
/// no sampled footprint deletion or relaxed topology tolerance is used.
/// </summary>
internal static class ValidatedProfileThroughHoleBuilder
{
    private const float Epsilon = 1e-5f;
    private const float ThroughToleranceMillimetres = 0.05f;

    internal sealed record RecoveryResult(
        Mesh SolidMesh,
        ImmutableHashSet<int> AppliedHoleLines,
        ImmutableArray<string> ConstructionNotes,
        PrintableMeshTopologyReport TopologyReport);

    public static bool TryBuild(
        DstvPartModel part,
        int arcSegments,
        CancellationToken cancellationToken,
        out RecoveryResult? recovery,
        out string failure)
    {
        ArgumentNullException.ThrowIfNull(part);
        cancellationToken.ThrowIfCancellationRequested();
        recovery = null;
        failure = string.Empty;

        try
        {
            var context = new BuildContext(
                part,
                Math.Clamp(arcSegments, 12, 256),
                cancellationToken);
            Mesh? mesh = (part.Header.StCodeProfile?.Trim().ToUpperInvariant()) switch
            {
                "I" => BuildISection(context),
                "L" => BuildAngle(context),
                "U" => BuildChannel(context),
                "M" => BuildRectangularTube(context),
                _ => null
            };

            if (mesh is null)
            {
                failure =
                    $"Profile '{part.Header.StCodeProfile}' has no nominal-wall through-BO recovery builder.";
                return false;
            }

            if (context.AppliedHoleLines.Count == 0)
            {
                failure = "No BO row could be bound to an unambiguous through-hole wall region.";
                return false;
            }

            PrintableMeshTopologyReport report = PrintableMeshTopologyValidator.Validate(
                mesh,
                cancellationToken: cancellationToken);
            if (!report.IsPrintable)
            {
                failure =
                    "Nominal-wall through-BO recovery failed topology validation. " +
                    report.ToDiagnosticText();
                return false;
            }

            recovery = new RecoveryResult(
                mesh,
                context.AppliedHoleLines.ToImmutableHashSet(),
                context.ConstructionNotes.ToImmutableArray(),
                report);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            failure = $"{exception.GetType().Name}: {exception.Message}";
            return false;
        }
    }

    private static Mesh BuildISection(BuildContext context)
    {
        RecordUnsupportedHoleFaces(
            context,
            [DstvFace.Front, DstvFace.Behind]);
        Headerizer header = context.Part.Header;
        float length = RequirePositive(header.NbLength, "I-section length");
        float height = RequirePositive(header.NbProfileHeight, "I-section height");
        float width = RequirePositive(header.NbFlangeWidth, "I-section flange width");
        float webThickness = RequirePositive(header.NbWebThickness, "I-section web thickness");
        float flangeThickness = RequirePositive(header.NbFlangeThickness, "I-section flange thickness");
        if (webThickness >= width || flangeThickness * 2f >= height)
        {
            throw new InvalidDataException("I-section thicknesses do not fit the stated section dimensions.");
        }

        float halfHeight = height * 0.5f;
        float halfWidth = width * 0.5f;
        float halfWeb = webThickness * 0.5f;
        float bottomFlangeTop = -halfHeight + flangeThickness;
        float topFlangeBottom = halfHeight - flangeThickness;
        float maximumRadius = MathF.Min(
            MathF.Max(0f, halfWidth - halfWeb),
            MathF.Max(0f, (topFlangeBottom - bottomFlangeTop) * 0.5f));
        float rootRadius = Math.Clamp(header.NbRadius, 0f, maximumRadius);
        float webMinimumY = bottomFlangeTop + rootRadius;
        float webMaximumY = topFlangeBottom - rootRadius;

        Mesh stock = UnifiedProfileMeshBuilder.BuildNominal(
            header,
            context.ArcSegments);
        ApplyThroughWallPatch(
            context,
            stock,
            [DstvFace.Front, DstvFace.Behind],
            length,
            height,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX,
            firstPlane: halfWeb,
            firstNormalSign: 1,
            firstMinimumTransverse: webMinimumY,
            firstMaximumTransverse: webMaximumY,
            secondPlane: -halfWeb,
            secondNormalSign: -1,
            secondMinimumTransverse: webMinimumY,
            secondMaximumTransverse: webMaximumY,
            materialThickness: webThickness,
            description: "I-section web");
        return stock;
    }

    private static Mesh BuildAngle(BuildContext context)
    {
        RecordUnsupportedHoleFaces(
            context,
            [DstvFace.Front, DstvFace.Bottom]);
        Headerizer header = context.Part.Header;
        float length = RequirePositive(header.NbLength, "angle length");
        float height = RequirePositive(header.NbProfileHeight, "angle height");
        float width = RequirePositive(header.NbFlangeWidth, "angle width");
        float thickness = RequirePositive(
            header.NbFlangeThickness > 0
                ? header.NbFlangeThickness
                : header.NbWebThickness,
            "angle thickness");
        if (thickness >= MathF.Min(height, width))
        {
            throw new InvalidDataException("Angle thickness does not fit the stated leg dimensions.");
        }

        float halfHeight = height * 0.5f;
        float halfWidth = width * 0.5f;
        float insideVerticalPlane = halfWidth - thickness;
        float insideHorizontalPlane = -halfHeight + thickness;
        Mesh stock = UnifiedProfileMeshBuilder.BuildNominal(
            header,
            context.ArcSegments);

        // DSTV front (v) addresses the vertical leg. The inside face begins above
        // the horizontal leg, so only the shared material domain is eligible for
        // an unambiguous paired-surface through opening.
        ApplyThroughWallPatch(
            context,
            stock,
            [DstvFace.Front],
            length,
            height,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX,
            firstPlane: halfWidth,
            firstNormalSign: 1,
            firstMinimumTransverse: -halfHeight,
            firstMaximumTransverse: halfHeight,
            secondPlane: insideVerticalPlane,
            secondNormalSign: -1,
            secondMinimumTransverse: insideHorizontalPlane,
            secondMaximumTransverse: halfHeight,
            materialThickness: thickness,
            description: "angle vertical leg");

        // DSTV bottom (u) addresses the horizontal leg. Its inside face stops at
        // the vertical leg for the same paired-domain reason.
        ApplyThroughWallPatch(
            context,
            stock,
            [DstvFace.Bottom],
            length,
            width,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY,
            firstPlane: -halfHeight,
            firstNormalSign: -1,
            firstMinimumTransverse: -halfWidth,
            firstMaximumTransverse: halfWidth,
            secondPlane: insideHorizontalPlane,
            secondNormalSign: 1,
            secondMinimumTransverse: -halfWidth,
            secondMaximumTransverse: insideVerticalPlane,
            materialThickness: thickness,
            description: "angle horizontal leg");
        return stock;
    }

    private static Mesh BuildChannel(BuildContext context)
    {
        RecordUnsupportedHoleFaces(
            context,
            [DstvFace.Front, DstvFace.Behind, DstvFace.Bottom]);
        Headerizer header = context.Part.Header;
        float length = RequirePositive(header.NbLength, "channel length");
        float height = RequirePositive(header.NbProfileHeight, "channel height");
        float width = RequirePositive(header.NbFlangeWidth, "channel width");
        float webThickness = RequirePositive(header.NbWebThickness, "channel web thickness");
        float flangeThickness = RequirePositive(header.NbFlangeThickness, "channel flange thickness");
        if (flangeThickness * 2f >= width || webThickness >= height)
        {
            throw new InvalidDataException("Channel thicknesses do not fit the stated section dimensions.");
        }

        float halfHeight = height * 0.5f;
        float halfWidth = width * 0.5f;
        float innerBottomY = -halfHeight + webThickness;
        Mesh stock = UnifiedProfileMeshBuilder.BuildNominal(
            header,
            context.ArcSegments);
        ApplyThroughWallPatch(
            context,
            stock,
            [DstvFace.Front],
            length,
            height,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX,
            firstPlane: halfWidth,
            firstNormalSign: 1,
            firstMinimumTransverse: -halfHeight,
            firstMaximumTransverse: halfHeight,
            secondPlane: halfWidth - flangeThickness,
            secondNormalSign: -1,
            secondMinimumTransverse: innerBottomY,
            secondMaximumTransverse: halfHeight,
            materialThickness: flangeThickness,
            description: "channel front flange");
        ApplyThroughWallPatch(
            context,
            stock,
            [DstvFace.Behind],
            length,
            height,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX,
            firstPlane: -halfWidth,
            firstNormalSign: -1,
            firstMinimumTransverse: -halfHeight,
            firstMaximumTransverse: halfHeight,
            secondPlane: -halfWidth + flangeThickness,
            secondNormalSign: 1,
            secondMinimumTransverse: innerBottomY,
            secondMaximumTransverse: halfHeight,
            materialThickness: flangeThickness,
            description: "channel behind flange");
        ApplyThroughWallPatch(
            context,
            stock,
            [DstvFace.Bottom],
            length,
            width,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY,
            firstPlane: -halfHeight,
            firstNormalSign: -1,
            firstMinimumTransverse: -halfWidth,
            firstMaximumTransverse: halfWidth,
            secondPlane: innerBottomY,
            secondNormalSign: 1,
            secondMinimumTransverse: -halfWidth + flangeThickness,
            secondMaximumTransverse: halfWidth - flangeThickness,
            materialThickness: webThickness,
            description: "channel web");
        return stock;
    }

    private static Mesh BuildRectangularTube(BuildContext context)
    {
        RecordUnsupportedHoleFaces(
            context,
            [DstvFace.Front, DstvFace.Behind, DstvFace.Top, DstvFace.Bottom]);
        Headerizer header = context.Part.Header;
        float length = RequirePositive(header.NbLength, "tube length");
        float height = RequirePositive(header.NbProfileHeight, "tube height");
        float width = RequirePositive(header.NbFlangeWidth, "tube width");
        float webThickness = RequirePositive(header.NbWebThickness, "tube side-wall thickness");
        float flangeThickness = RequirePositive(header.NbFlangeThickness, "tube top/bottom-wall thickness");
        if (webThickness * 2f >= width || flangeThickness * 2f >= height)
        {
            throw new InvalidDataException("Tube wall thicknesses do not leave a positive inner opening.");
        }

        float halfHeight = height * 0.5f;
        float halfWidth = width * 0.5f;
        float innerTopY = halfHeight - flangeThickness;
        float innerBottomY = -halfHeight + flangeThickness;
        float innerFrontX = halfWidth - webThickness;
        float innerBehindX = -halfWidth + webThickness;
        Mesh stock = UnifiedProfileMeshBuilder.BuildNominal(
            header,
            context.ArcSegments);
        ApplyThroughWallPatch(
            context,
            stock,
            [DstvFace.Front],
            length,
            height,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX,
            halfWidth,
            1,
            -halfHeight,
            halfHeight,
            innerFrontX,
            -1,
            innerBottomY,
            innerTopY,
            webThickness,
            "tube front wall");
        ApplyThroughWallPatch(
            context,
            stock,
            [DstvFace.Behind],
            length,
            height,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX,
            -halfWidth,
            -1,
            -halfHeight,
            halfHeight,
            innerBehindX,
            1,
            innerBottomY,
            innerTopY,
            webThickness,
            "tube behind wall");
        ApplyThroughWallPatch(
            context,
            stock,
            [DstvFace.Top],
            length,
            width,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY,
            halfHeight,
            1,
            -halfWidth,
            halfWidth,
            innerTopY,
            -1,
            innerBehindX,
            innerFrontX,
            flangeThickness,
            "tube top wall");
        ApplyThroughWallPatch(
            context,
            stock,
            [DstvFace.Bottom],
            length,
            width,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY,
            -halfHeight,
            -1,
            -halfWidth,
            halfWidth,
            innerBottomY,
            1,
            innerBehindX,
            innerFrontX,
            flangeThickness,
            "tube bottom wall");
        return stock;
    }

    private static void ApplyThroughWallPatch(
        BuildContext context,
        Mesh stock,
        IReadOnlyCollection<DstvFace> faces,
        float sourceWidth,
        float sourceHeight,
        UnifiedProfileMeshBuilder.ExtrusionMapping mapping,
        float firstPlane,
        int firstNormalSign,
        float firstMinimumTransverse,
        float firstMaximumTransverse,
        float secondPlane,
        int secondNormalSign,
        float secondMinimumTransverse,
        float secondMaximumTransverse,
        float materialThickness,
        string description)
    {
        List<DstvHoleOperation> candidates = context.Part.Holes
            .Where(hole => faces.Contains(hole.Face))
            .ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        float halfLength = sourceWidth * 0.5f;
        float commonMinimumTransverse = Math.Max(
            firstMinimumTransverse,
            secondMinimumTransverse);
        float commonMaximumTransverse = Math.Min(
            firstMaximumTransverse,
            secondMaximumTransverse);
        var featureRings = new List<IReadOnlyList<Vector2>>();
        var applied = new List<DstvHoleOperation>();
        foreach (DstvHoleOperation hole in candidates)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (!TryCreateThroughFeatureRing(
                    hole,
                    sourceWidth,
                    sourceHeight,
                    materialThickness,
                    context.ArcSegments,
                    out List<Vector2>? ring,
                    out string rejectedReason) ||
                ring is null)
            {
                context.ConstructionNotes.Add(
                    $"BO line {hole.LineNumber} on {hole.Face} was not recovered: {rejectedReason}");
                continue;
            }

            const float boundaryTolerance = 0.001f;
            bool isInsideFace = commonMaximumTransverse > commonMinimumTransverse &&
                ring.All(point =>
                    point.X > -halfLength + boundaryTolerance &&
                    point.X < halfLength - boundaryTolerance &&
                    point.Y > commonMinimumTransverse + boundaryTolerance &&
                    point.Y < commonMaximumTransverse - boundaryTolerance);
            if (!isInsideFace)
            {
                context.ConstructionNotes.Add(
                    $"BO line {hole.LineNumber} on {hole.Face} was not recovered because " +
                    "its complete footprint is not inside one unambiguous nominal wall domain.");
                continue;
            }

            int conflictingIndex = featureRings.FindIndex(existing =>
                RingsConflict(existing, ring, boundaryTolerance));
            if (conflictingIndex >= 0)
            {
                context.ConstructionNotes.Add(
                    $"BO line {hole.LineNumber} on {hole.Face} was not recovered because " +
                    $"its footprint overlaps or touches recovered BO line " +
                    $"{applied[conflictingIndex].LineNumber} on the same nominal wall.");
                continue;
            }

            featureRings.Add(ring);
            applied.Add(hole);
        }

        if (featureRings.Count == 0)
        {
            return;
        }

        ReplacePlanarPatch(
            stock,
            sourceWidth,
            firstMinimumTransverse,
            firstMaximumTransverse,
            firstPlane,
            firstNormalSign,
            featureRings,
            mapping);
        ReplacePlanarPatch(
            stock,
            sourceWidth,
            secondMinimumTransverse,
            secondMaximumTransverse,
            secondPlane,
            secondNormalSign,
            featureRings,
            mapping);
        foreach (IReadOnlyList<Vector2> ring in featureRings)
        {
            AppendReversedLoftWalls(
                stock,
                ring,
                firstPlane,
                secondPlane,
                mapping);
        }

        foreach (DstvHoleOperation hole in applied)
        {
            if (hole.LineNumber > 0)
            {
                context.AppliedHoleLines.Add(hole.LineNumber);
            }
        }

        context.ConstructionNotes.Add(
            $"{description}: integrated {applied.Count} through-BO opening(s) " +
            "into paired nominal wall surfaces before topology validation.");
    }

    private static void RecordUnsupportedHoleFaces(
        BuildContext context,
        IReadOnlyCollection<DstvFace> supportedFaces)
    {
        foreach (DstvHoleOperation hole in context.Part.Holes.Where(hole =>
                     !supportedFaces.Contains(hole.Face)))
        {
            context.ConstructionNotes.Add(
                $"BO line {hole.LineNumber} on {hole.Face} was not recovered because " +
                "this profile recovery path has no verified nominal-wall mapping for that face.");
        }
    }

    private static bool RingsConflict(
        IReadOnlyList<Vector2> first,
        IReadOnlyList<Vector2> second,
        float tolerance)
    {
        if (first.Count < 3 || second.Count < 3)
        {
            return true;
        }

        float firstMinimumX = first.Min(point => point.X);
        float firstMaximumX = first.Max(point => point.X);
        float firstMinimumY = first.Min(point => point.Y);
        float firstMaximumY = first.Max(point => point.Y);
        float secondMinimumX = second.Min(point => point.X);
        float secondMaximumX = second.Max(point => point.X);
        float secondMinimumY = second.Min(point => point.Y);
        float secondMaximumY = second.Max(point => point.Y);
        bool separated =
            firstMaximumX < secondMinimumX - tolerance ||
            secondMaximumX < firstMinimumX - tolerance ||
            firstMaximumY < secondMinimumY - tolerance ||
            secondMaximumY < firstMinimumY - tolerance;
        if (separated)
        {
            return false;
        }

        float toleranceSquared = tolerance * tolerance;
        for (int firstIndex = 0; firstIndex < first.Count; firstIndex++)
        {
            Vector2 firstA = first[firstIndex];
            Vector2 firstB = first[(firstIndex + 1) % first.Count];
            for (int secondIndex = 0; secondIndex < second.Count; secondIndex++)
            {
                Vector2 secondA = second[secondIndex];
                Vector2 secondB = second[(secondIndex + 1) % second.Count];
                if (SegmentsProperlyIntersect(firstA, firstB, secondA, secondB) ||
                    DistanceSquaredToSegment(firstA, secondA, secondB) <= toleranceSquared ||
                    DistanceSquaredToSegment(firstB, secondA, secondB) <= toleranceSquared ||
                    DistanceSquaredToSegment(secondA, firstA, firstB) <= toleranceSquared ||
                    DistanceSquaredToSegment(secondB, firstA, firstB) <= toleranceSquared)
                {
                    return true;
                }
            }
        }

        return IsPointInsideRing(first[0], second) ||
            IsPointInsideRing(second[0], first);
    }

    private static bool SegmentsProperlyIntersect(
        Vector2 firstA,
        Vector2 firstB,
        Vector2 secondA,
        Vector2 secondB)
    {
        float firstSideA = Cross(firstB - firstA, secondA - firstA);
        float firstSideB = Cross(firstB - firstA, secondB - firstA);
        float secondSideA = Cross(secondB - secondA, firstA - secondA);
        float secondSideB = Cross(secondB - secondA, firstB - secondA);
        return firstSideA * firstSideB < 0f &&
            secondSideA * secondSideB < 0f;
    }

    private static float DistanceSquaredToSegment(
        Vector2 point,
        Vector2 start,
        Vector2 end)
    {
        Vector2 edge = end - start;
        float lengthSquared = edge.LengthSquared();
        if (lengthSquared <= Epsilon * Epsilon)
        {
            return Vector2.DistanceSquared(point, start);
        }

        float position = Math.Clamp(
            Vector2.Dot(point - start, edge) / lengthSquared,
            0f,
            1f);
        return Vector2.DistanceSquared(point, start + edge * position);
    }

    private static bool IsPointInsideRing(
        Vector2 point,
        IReadOnlyList<Vector2> ring)
    {
        bool inside = false;
        for (int index = 0, previous = ring.Count - 1;
             index < ring.Count;
             previous = index++)
        {
            Vector2 currentPoint = ring[index];
            Vector2 previousPoint = ring[previous];
            bool crosses = (currentPoint.Y > point.Y) !=
                (previousPoint.Y > point.Y);
            if (!crosses)
            {
                continue;
            }

            float crossingX =
                (previousPoint.X - currentPoint.X) *
                (point.Y - currentPoint.Y) /
                (previousPoint.Y - currentPoint.Y) +
                currentPoint.X;
            if (point.X < crossingX)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static float Cross(Vector2 first, Vector2 second) =>
        first.X * second.Y - first.Y * second.X;

    private static void ReplacePlanarPatch(
        Mesh stock,
        float sourceWidth,
        float minimumTransverse,
        float maximumTransverse,
        float plane,
        int normalSign,
        IReadOnlyList<IReadOnlyList<Vector2>> featureRings,
        UnifiedProfileMeshBuilder.ExtrusionMapping mapping)
    {
        float halfLength = sourceWidth * 0.5f;
        List<Vector2> outer =
        [
            new(-halfLength, minimumTransverse),
            new(halfLength, minimumTransverse),
            new(halfLength, maximumTransverse),
            new(-halfLength, maximumTransverse)
        ];

        int removedTriangles = RemovePlanarPatchTriangles(
            stock,
            outer,
            plane,
            mapping);
        if (removedTriangles == 0)
        {
            throw new InvalidDataException(
                $"No nominal wall triangles matched the {plane:R} mm replacement plane.");
        }

        Mesh capSource = UnifiedProfileMeshBuilder.BuildPlanarRegion(
            outer,
            featureRings,
            0f,
            1f,
            mapping);
        float sourcePlane = normalSign > 0 ? 1f : 0f;
        for (int offset = 0; offset + 2 < capSource.Triangles.Count; offset += 3)
        {
            Vector3 a = capSource.Vertices[capSource.Triangles[offset]];
            Vector3 b = capSource.Vertices[capSource.Triangles[offset + 1]];
            Vector3 c = capSource.Vertices[capSource.Triangles[offset + 2]];
            if (!IsOnPlane(a, sourcePlane, mapping) ||
                !IsOnPlane(b, sourcePlane, mapping) ||
                !IsOnPlane(c, sourcePlane, mapping))
            {
                continue;
            }

            AppendTriangle(
                stock,
                SetAxisCoordinate(a, plane, mapping),
                SetAxisCoordinate(b, plane, mapping),
                SetAxisCoordinate(c, plane, mapping));
        }
    }

    private static int RemovePlanarPatchTriangles(
        Mesh mesh,
        IReadOnlyList<Vector2> outer,
        float plane,
        UnifiedProfileMeshBuilder.ExtrusionMapping mapping)
    {
        float minimumLongitudinal = outer.Min(point => point.X) - 0.001f;
        float maximumLongitudinal = outer.Max(point => point.X) + 0.001f;
        float minimumTransverse = outer.Min(point => point.Y) - 0.001f;
        float maximumTransverse = outer.Max(point => point.Y) + 0.001f;
        var kept = new List<int>(mesh.Triangles.Count);
        int removed = 0;
        for (int offset = 0; offset + 2 < mesh.Triangles.Count; offset += 3)
        {
            int ia = mesh.Triangles[offset];
            int ib = mesh.Triangles[offset + 1];
            int ic = mesh.Triangles[offset + 2];
            Vector3 a = mesh.Vertices[ia];
            Vector3 b = mesh.Vertices[ib];
            Vector3 c = mesh.Vertices[ic];
            bool matchesPlane = IsOnPlane(a, plane, mapping) &&
                IsOnPlane(b, plane, mapping) &&
                IsOnPlane(c, plane, mapping);
            bool matchesBounds = matchesPlane &&
                IsInsidePatch(a) &&
                IsInsidePatch(b) &&
                IsInsidePatch(c);
            if (matchesBounds)
            {
                removed++;
                continue;
            }

            kept.Add(ia);
            kept.Add(ib);
            kept.Add(ic);
        }

        mesh.Indices = new List<int>(kept);
        mesh.Triangles.Clear();
        mesh.Triangles.AddRange(kept);
        return removed;

        bool IsInsidePatch(Vector3 point)
        {
            Vector2 projected = GetPlanarCoordinates(point, mapping);
            return projected.X >= minimumLongitudinal &&
                projected.X <= maximumLongitudinal &&
                projected.Y >= minimumTransverse &&
                projected.Y <= maximumTransverse;
        }
    }

    private static void AppendReversedLoftWalls(
        Mesh stock,
        IReadOnlyList<Vector2> ring,
        float firstPlane,
        float secondPlane,
        UnifiedProfileMeshBuilder.ExtrusionMapping mapping)
    {
        float minimumPlane = Math.Min(firstPlane, secondPlane);
        float maximumPlane = Math.Max(firstPlane, secondPlane);
        Mesh loft = UnifiedProfileMeshBuilder.BuildLoftedRegion(
            ring,
            ring,
            minimumPlane,
            maximumPlane,
            mapping);
        for (int offset = 0; offset + 2 < loft.Triangles.Count; offset += 3)
        {
            Vector3 a = loft.Vertices[loft.Triangles[offset]];
            Vector3 b = loft.Vertices[loft.Triangles[offset + 1]];
            Vector3 c = loft.Vertices[loft.Triangles[offset + 2]];
            bool minimumCap = IsOnPlane(a, minimumPlane, mapping) &&
                IsOnPlane(b, minimumPlane, mapping) &&
                IsOnPlane(c, minimumPlane, mapping);
            bool maximumCap = IsOnPlane(a, maximumPlane, mapping) &&
                IsOnPlane(b, maximumPlane, mapping) &&
                IsOnPlane(c, maximumPlane, mapping);
            if (minimumCap || maximumCap)
            {
                continue;
            }

            // A cutter loft points away from its own volume. A physical hole wall
            // belongs to the remaining stock and therefore needs the opposite winding.
            AppendTriangle(stock, a, c, b);
        }
    }

    private static bool IsOnPlane(
        Vector3 point,
        float plane,
        UnifiedProfileMeshBuilder.ExtrusionMapping mapping) =>
        Math.Abs(GetAxisCoordinate(point, mapping) - plane) <= 0.0005f;

    private static float GetAxisCoordinate(
        Vector3 point,
        UnifiedProfileMeshBuilder.ExtrusionMapping mapping) =>
        mapping switch
        {
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX => point.X,
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY => point.Y,
            _ => point.Z
        };

    private static Vector2 GetPlanarCoordinates(
        Vector3 point,
        UnifiedProfileMeshBuilder.ExtrusionMapping mapping) =>
        mapping switch
        {
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX =>
                new Vector2(point.Z, point.Y),
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY =>
                new Vector2(point.Z, point.X),
            _ => new Vector2(point.X, point.Y)
        };

    private static Vector3 SetAxisCoordinate(
        Vector3 point,
        float plane,
        UnifiedProfileMeshBuilder.ExtrusionMapping mapping) =>
        mapping switch
        {
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZyAlongX =>
                new Vector3(plane, point.Y, point.Z),
            UnifiedProfileMeshBuilder.ExtrusionMapping.LongitudinalZxAlongY =>
                new Vector3(point.X, plane, point.Z),
            _ => new Vector3(point.X, point.Y, plane)
        };

    private static void AppendTriangle(Mesh mesh, Vector3 a, Vector3 b, Vector3 c)
    {
        int first = mesh.Vertices.Count;
        mesh.Vertices.Add(a);
        mesh.Vertices.Add(b);
        mesh.Vertices.Add(c);
        mesh.Indices.Add(first);
        mesh.Indices.Add(first + 1);
        mesh.Indices.Add(first + 2);
        mesh.Triangles.Add(first);
        mesh.Triangles.Add(first + 1);
        mesh.Triangles.Add(first + 2);
    }

    private static bool TryCreateThroughFeatureRing(
        DstvHoleOperation hole,
        float sourceWidth,
        float sourceHeight,
        float materialThickness,
        int arcSegments,
        out List<Vector2>? ring,
        out string failure)
    {
        ring = null;
        failure = string.Empty;
        if (!double.IsFinite(hole.X) ||
            !double.IsFinite(hole.Y) ||
            !double.IsFinite(hole.Diameter) ||
            hole.Diameter <= Epsilon)
        {
            failure = "the coordinates or diameter are non-finite/non-positive";
            return false;
        }

        if (!double.IsFinite(hole.Depth))
        {
            failure = "the declared depth is non-finite";
            return false;
        }

        if (hole.Depth < 0d)
        {
            failure = "the declared depth is negative";
            return false;
        }

        if (hole.SlotLength is double slotLength &&
            (!double.IsFinite(slotLength) || slotLength <= Epsilon))
        {
            failure = "the declared slot length is non-finite/non-positive";
            return false;
        }

        if (hole.SlotWidth is double slotWidth &&
            (!double.IsFinite(slotWidth) || slotWidth < 0d))
        {
            failure = "the declared slot width is non-finite/negative";
            return false;
        }

        if (hole.Angle is double angle && !double.IsFinite(angle))
        {
            failure = "the declared slot angle is non-finite";
            return false;
        }

        bool isThrough = hole.Depth <= ThroughToleranceMillimetres ||
            hole.Depth >= materialThickness - ThroughToleranceMillimetres;
        if (!isThrough)
        {
            failure =
                $"the declared {hole.Depth:R} mm depth is blind for a " +
                $"{materialThickness:R} mm wall";
            return false;
        }

        if (hole.IsCountersink)
        {
            failure = "countersink geometry requires the richer feature path";
            return false;
        }

        float centerX = (float)hole.X - sourceWidth * 0.5f;
        float centerY = (float)hole.Y - sourceHeight * 0.5f;
        ring = hole.SlotLength.HasValue
            ? BuildSlotRing(
                centerX,
                centerY,
                (float)hole.Diameter,
                (float)hole.SlotLength.Value,
                (float)(hole.SlotWidth ?? 0d),
                (float)(hole.Angle ?? 0d),
                arcSegments)
            : BuildCircleRing(
                centerX,
                centerY,
                (float)hole.Diameter * 0.5f,
                Math.Max(16, arcSegments),
                ResolveDeterministicRingPhase(hole.LineNumber, Math.Max(16, arcSegments)));
        return true;
    }

    private static List<Vector2> BuildCircleRing(
        float centerX,
        float centerY,
        float radius,
        int segments,
        float phaseRadians)
    {
        var ring = new List<Vector2>(segments);
        for (int index = 0; index < segments; index++)
        {
            float angle = phaseRadians + index * MathF.Tau / segments;
            ring.Add(new Vector2(
                centerX + MathF.Cos(angle) * radius,
                centerY + MathF.Sin(angle) * radius));
        }

        return ring;
    }

    private static float ResolveDeterministicRingPhase(int sourceLine, int segments)
    {
        // Multiple equal, axis-aligned circles can otherwise present LibTess with long
        // runs of exactly collinear bridge candidates. A sub-segment source-stable phase
        // preserves the declared radius while avoiding those ambiguous triangulation ties.
        int stableBucket = Math.Abs(sourceLine % 17);
        return stableBucket * MathF.Tau / (segments * 17f);
    }

    private static List<Vector2> BuildSlotRing(
        float centerX,
        float centerY,
        float diameter,
        float slotLength,
        float slotWidth,
        float angleDegrees,
        int segments)
    {
        float minor = slotWidth > Epsilon ? slotWidth : diameter;
        minor = Math.Max(diameter, minor);
        float major = slotLength > Epsilon ? slotLength : minor;
        major = Math.Max(major, minor);
        float radius = minor * 0.5f;
        float straightHalf = (major - minor) * 0.5f;
        int arcSegments = Math.Max(6, segments / 2);
        var local = new List<Vector2>((arcSegments + 1) * 2);
        for (int index = 0; index <= arcSegments; index++)
        {
            float angle = -MathF.PI * 0.5f + index * MathF.PI / arcSegments;
            local.Add(new Vector2(
                straightHalf + MathF.Cos(angle) * radius,
                MathF.Sin(angle) * radius));
        }

        for (int index = 0; index <= arcSegments; index++)
        {
            float angle = MathF.PI * 0.5f + index * MathF.PI / arcSegments;
            local.Add(new Vector2(
                -straightHalf + MathF.Cos(angle) * radius,
                MathF.Sin(angle) * radius));
        }

        float rotation = angleDegrees * MathF.PI / 180f;
        float cosine = MathF.Cos(rotation);
        float sine = MathF.Sin(rotation);
        return local.Select(point => new Vector2(
            centerX + point.X * cosine - point.Y * sine,
            centerY + point.X * sine + point.Y * cosine)).ToList();
    }

    private static float RequirePositive(float value, string name)
    {
        if (!float.IsFinite(value) || value <= Epsilon)
        {
            throw new InvalidDataException($"{name} must be finite and positive.");
        }

        return value;
    }

    private sealed class BuildContext
    {
        public BuildContext(
            DstvPartModel part,
            int arcSegments,
            CancellationToken cancellationToken)
        {
            Part = part;
            ArcSegments = arcSegments;
            CancellationToken = cancellationToken;
        }

        public DstvPartModel Part { get; }

        public int ArcSegments { get; }

        public CancellationToken CancellationToken { get; }

        public HashSet<int> AppliedHoleLines { get; } = [];

        public List<string> ConstructionNotes { get; } = [];
    }
}
