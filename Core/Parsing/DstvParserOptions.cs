namespace DSTVER.Core.Parsing
{
    public enum ParserMode
    {
        Strict,
        CompatibleKnownDialects,
        PreviewBestEffort
    }

    /// <summary>
    /// Controls lexical compatibility and deterministic compound-operation grouping.
    /// Dimensional tolerances are millimetres and are deliberately independent of display tessellation.
    /// </summary>
    public sealed record DstvParserOptions
    {
        public ParserMode Mode { get; init; } = ParserMode.CompatibleKnownDialects;
        public double CompoundCenterToleranceMm { get; init; } = 0.05;
        public double NearlyCoaxialToleranceMm { get; init; } = 0.25;
        public double DimensionToleranceMm { get; init; } = 0.05;

        internal void Validate()
        {
            if (!double.IsFinite(CompoundCenterToleranceMm) || CompoundCenterToleranceMm <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(CompoundCenterToleranceMm),
                    "Compound center tolerance must be finite and positive.");
            }

            if (!double.IsFinite(NearlyCoaxialToleranceMm) ||
                NearlyCoaxialToleranceMm <= CompoundCenterToleranceMm)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(NearlyCoaxialToleranceMm),
                    "Nearly-coaxial tolerance must be finite and greater than the grouping tolerance.");
            }

            if (!double.IsFinite(DimensionToleranceMm) || DimensionToleranceMm <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(DimensionToleranceMm),
                    "Dimension tolerance must be finite and positive.");
            }
        }
    }

    public sealed record DstvDialectAttribution(
        string Name,
        bool IsCertified,
        string Interpretation,
        DSTVER.Core.Domain.SourceSpan SourceSpan);

    public static class DstvDialectNames
    {
        public const string SeparatedFabricationCode = "DSTVER-KNOWN-SEPARATED-FABRICATION-CODE-V1";
        public const string DecimalCommaPreview = "DSTVER-PREVIEW-DECIMAL-COMMA-V1";
    }
}
