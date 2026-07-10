using System;

namespace DSTVER.Core.Geometry.Topology;

/// <summary>
/// Immutable tolerances used to validate canonical manufacturing geometry.
/// Dimensional acceptance and display tessellation are intentionally independent.
/// </summary>
public sealed class GeometryToleranceContext
{
    public const double DefaultDimensionalToleranceMillimetres = 0.05;
    public const double DefaultDisplayChordToleranceMillimetres = 0.25;

    public static GeometryToleranceContext ManufacturingDefault { get; } = new();

    public GeometryToleranceContext(
        double dimensionalToleranceMillimetres = DefaultDimensionalToleranceMillimetres,
        double displayChordToleranceMillimetres = DefaultDisplayChordToleranceMillimetres,
        double degenerateEdgeLengthMillimetres = 1e-9,
        double degenerateFacetAreaSquareMillimetres = 1e-12,
        double signedVolumeToleranceCubicMillimetres = 1e-12)
    {
        DimensionalToleranceMillimetres = RequirePositiveFinite(
            dimensionalToleranceMillimetres,
            nameof(dimensionalToleranceMillimetres));
        DisplayChordToleranceMillimetres = RequirePositiveFinite(
            displayChordToleranceMillimetres,
            nameof(displayChordToleranceMillimetres));
        DegenerateEdgeLengthMillimetres = RequirePositiveFinite(
            degenerateEdgeLengthMillimetres,
            nameof(degenerateEdgeLengthMillimetres));
        DegenerateFacetAreaSquareMillimetres = RequirePositiveFinite(
            degenerateFacetAreaSquareMillimetres,
            nameof(degenerateFacetAreaSquareMillimetres));
        SignedVolumeToleranceCubicMillimetres = RequirePositiveFinite(
            signedVolumeToleranceCubicMillimetres,
            nameof(signedVolumeToleranceCubicMillimetres));
    }

    /// <summary>Manufacturing dimension acceptance in millimetres.</summary>
    public double DimensionalToleranceMillimetres { get; }

    /// <summary>Display-only tessellation chord tolerance in millimetres.</summary>
    public double DisplayChordToleranceMillimetres { get; }

    public double DegenerateEdgeLengthMillimetres { get; }

    public double DegenerateFacetAreaSquareMillimetres { get; }

    public double SignedVolumeToleranceCubicMillimetres { get; }

    private static double RequirePositiveFinite(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Tolerance must be finite and greater than zero.");
        }

        return value;
    }
}
