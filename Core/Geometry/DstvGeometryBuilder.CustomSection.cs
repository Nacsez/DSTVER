using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;

namespace DSTVER.Core.Geometry;

public static partial class DstvGeometryBuilder
{
    private static List<List<Vector2>> SectionRings(DstvPartModel part, int segments)
    {
        var h = part.Header;
        float w = h.NbFlangeWidth, height = h.NbProfileHeight;
        if (!(w > 0 && height > 0 && h.NbLength > 0)) throw new InvalidDataException("Positive cross-section dimensions are required.");
        if (h.StCodeProfile.Equals("C", StringComparison.OrdinalIgnoreCase))
        {
            // A lipped C needs a return length. The standard header has no return field.
            // Accept the common H x W x return x t designation when its dimensions agree.
            var match = Regex.Match(h.StProfile.Trim(), @"^C\s*(?<h>[\d.,]+)\s*[*x×]\s*(?<w>[\d.,]+)\s*[*x×]\s*(?<lip>[\d.,]+)\s*[*x×]\s*(?<t>[\d.,]+)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            float Dim(string field) => float.TryParse(match.Groups[field].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out float value) ? value : float.NaN;
            float lip = Dim("lip"), t = h.NbFlangeThickness, web = h.NbWebThickness;
            if (!match.Success || !(Math.Abs(Dim("h") - height) < .05f && Math.Abs(Dim("w") - w) < .05f &&
                Math.Abs(Dim("t") - t) < .05f && lip > t && 2 * lip < height && t > 0 && web > 0 && web + t < w && 2 * t < height))
                throw new InvalidDataException("The lipped C section needs a matching C height x width x return x thickness designation or an explicit SO/PR section.");
            float l = -w / 2, r = w / 2, b = -height / 2, top = height / 2;
            // The web runs the full height at the heel (DSTV Z=0). The
            // two flanges project towards increasing section Z and turn back into the opening.
            return [[new(r,b), new(r,top), new(l,top), new(l,top-lip), new(l+t,top-lip), new(l+t,top-t),
                new(r-web,top-t), new(r-web,b+t), new(l+t,b+t), new(l+t,b+lip), new(l,b+lip), new(l,b)]];
        }
        if (part.Warnings.Any(x => x.Code == "PR-INVALID") || part.ProfileSections.Count(x => x.Code == "+") != 1)
            throw new InvalidDataException("SO requires one complete exterior PR section and closed interior rings for any voids.");
        var rings = new List<List<Vector2>>();
        foreach (var block in part.ProfileSections.OrderBy(x => x.Code == "+" ? 0 : 1))
        {
            var notes = new List<DstvParseWarning>();
            var points = ExpandRawContour("PR", block.Points, segments, notes)
                .Select(p => new Vector2(p.Y - w / 2, p.X - height / 2)).ToList();
            if (notes.Count != 0 || points.Count < 3 || HasRingSelfIntersection(points) || Math.Abs(SignedArea(points)) <= 1e-6)
                throw new InvalidDataException($"Invalid PR section at line {block.StartLine}.");
            if (rings.Count > 0 && !points.All(p => IsPointInPolygonInclusive(p, rings[0])))
                throw new InvalidDataException($"PR void at line {block.StartLine} is outside the external section.");
            rings.Add(points);
        }
        return rings;
    }

    // In local q/depth coordinates the observer looks down decreasing depth.
    private static (float Q, float D) WallCoordinates(Vector2 p, DstvFace face) => face switch
    {
        DstvFace.Front => (p.Y, p.X),
        DstvFace.Behind => (p.Y, -p.X),
        DstvFace.Top => (p.X, p.Y),
        DstvFace.Bottom => (p.X, -p.Y),
        _ => throw new InvalidDataException("A standard face is required for a section contour.")
    };

    private static (float Stop, float Front) WallDepth(List<List<Vector2>> section, DstvFace face, float qMin, float qMax)
    {
        var rings = section.Select(r => r.Select(p => WallCoordinates(p, face)).ToArray()).ToArray();
        float lo = rings.Min(r => r.Min(p => p.Q)), hi = rings.Max(r => r.Max(p => p.Q));
        float min = Math.Max(lo, qMin), max = Math.Min(hi, qMax);
        if (min >= max) throw new InvalidDataException("The footprint misses the section.");
        var breaks = rings.SelectMany(r => r.Select(p => p.Q)).Where(q => q > min && q < max).Append(min).Append(max).Distinct().Order().ToArray();
        float back = rings.Min(r => r.Min(p => p.D));
        float nearestExit = float.PositiveInfinity, nextEntry = float.NegativeInfinity;
        for (int i = 1; i < breaks.Length; i++)
        {
            foreach (var fraction in new[] { .001f, .999f })
            {
                float q = breaks[i - 1] + fraction * (breaks[i] - breaks[i - 1]);
                var hits = new List<float>();
                foreach (var ring in rings)
                    for (int j = 0; j < ring.Length; j++)
                    {
                        var a = ring[j]; var b = ring[(j + 1) % ring.Length];
                        if ((a.Q > q) == (b.Q > q)) continue;
                        hits.Add(a.D + (b.D - a.D) * (q - a.Q) / (b.Q - a.Q));
                    }
                hits.Sort();
                if (hits.Count < 4) continue;
                nearestExit = Math.Min(nearestExit, hits[^2]);
                nextEntry = Math.Max(nextEntry, hits[^3]);
            }
        }
        if (nearestExit <= nextEntry + .0001f)
            throw new InvalidDataException("The contour crosses multiple walls with overlapping depth ranges.");
        return (float.IsPositiveInfinity(nearestExit) ? back : nearestExit,
            rings.Max(r => r.Max(p => p.D)));
    }

    private static (float Min, float Max)? SectionOpeningSpan(string profile, DstvContourBlock block, int arcSegments)
    {
        if (profile != "SO" || block.Code != "IK" || block.Points.Count == 0 ||
            block.Points.Any(p => p.BevelPrimaryAngleDeg != 0 || p.BevelSecondaryAngleDeg != 0)) return null;
        float min = (float)block.Points.Min(p => p.Y), max = (float)block.Points.Max(p => p.Y);
        for (int i = 1; i < block.Points.Count; i++)
        {
            var a = block.Points[i - 1];
            var b = block.Points[i];
            if (Math.Abs(a.Radius) <= 1e-6 || !TryBuildArcSegment(new((float)a.X, (float)a.Y), new((float)b.X, (float)b.Y),
                a.RadiusInCoordinatePlane, arcSegments, out var arc) || arc is null) continue;
            min = Math.Min(min, arc.Min(p => p.Y));
            max = Math.Max(max, arc.Max(p => p.Y));
        }
        return (min, max);
    }

    internal static PlanarContourFrame? TryCustomSectionFrame(DstvPartModel part, DstvFace face, int arcSegments, (float Min, float Max)? span)
    {
        try { return SectionFrame(part.Header, SectionRings(part, arcSegments), face, span); }
        catch (InvalidDataException) { return null; }
    }

    private static PlanarContourFrame? SectionFrame(Headerizer header, List<List<Vector2>> rings, DstvFace face, (float Min, float Max)? span)
    {
        if (face == DstvFace.Unknown) return null;
        bool vertical = face is DstvFace.Front or DstvFace.Behind;
        float h = header.NbProfileHeight / 2, w = header.NbFlangeWidth / 2;
        if (header.StCodeProfile.Equals("C", StringComparison.OrdinalIgnoreCase))
        {
            if (vertical) return new(true, w - header.NbWebThickness, w, -h, 1);
            return face == DstvFace.Top
                ? new(false, h - header.NbFlangeThickness, h, w, -1)
                : new(false, -h, -h + header.NbFlangeThickness, w, -1);
        }
        float half = vertical ? h : w;
        var (stop, front) = WallDepth(rings, face, span?.Min - half ?? float.MinValue, span?.Max - half ?? float.MaxValue);
        bool positive = face is DstvFace.Front or DstvFace.Top;
        return new PlanarContourFrame(vertical, positive ? stop : -front, positive ? front : -stop,
            vertical ? -h : -w, 1);
    }

    private static Mesh BuildCustomSectionStock(DstvPartModel part, GeometryBuildOptions options, out List<List<Vector2>> rings)
    {
        rings = SectionRings(part, options.ArcSegments);
        float halfLength = part.Header.NbLength / 2;
        var stock = UnifiedProfileMeshBuilder.BuildPlanarRegion(rings[0], rings.Skip(1), -halfLength, halfLength,
            UnifiedProfileMeshBuilder.ExtrusionMapping.CrossSectionXyAlongZ);
        if (!PrintableMeshTopologyValidator.Validate(stock, cancellationToken: options.CancellationToken).IsPrintable)
            throw new InvalidDataException("The custom stock cross-section did not produce a closed solid.");
        return stock;
    }

    private static Mesh BuildSectionContours(DstvPartModel part, GeometryBuildOptions options, List<DstvParseWarning> warnings,
        out Mesh nominal, out Mesh featureEdges, out HashSet<int> applied)
    {
        var stock = BuildCustomSectionStock(part, options, out var rings);
        var h = part.Header;
        if (part.OuterBorders.Count + part.InnerBorders.Count + part.Holes.Count == 0 &&
            h.NbWebStartCut == 0 && h.NbWebEndCut == 0 && h.NbFlangeStartCut == 0 && h.NbFlangeEndCut == 0)
        {
            nominal = featureEdges = stock;
            applied = part.ProfileSections.SelectMany(b => b.Points).Select(p => p.LineNumber).ToHashSet();
            return stock;
        }
        var frames = new Dictionary<(DstvFace, (float, float)?), PlanarContourFrame?>();
        PlanarContourFrame? Frame(DstvFace face, (float Min, float Max)? span)
        {
            if (frames.TryGetValue((face, span), out var existing)) return existing;
            return frames[(face, span)] = SectionFrame(part.Header, rings, face, span);
        }

        var solid = BuildPlanarProfileContours(part, options, warnings, out nominal, out featureEdges, out applied, stock,
            sectionFrame: face => Frame(face, null), openingFrame: (face, min, max) => Frame(face, (min, max)));
        applied.UnionWith(part.ProfileSections.SelectMany(b => b.Points.Select(p => p.LineNumber)));
        return solid;
    }
}
