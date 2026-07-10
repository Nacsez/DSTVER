namespace DSTVER.Core.Domain
{
    /// <summary>
    /// One-based, end-exclusive source coordinates. A zero-length span is a valid point location.
    /// </summary>
    public sealed record SourceSpan
    {
        public SourceSpan(int startLine, int startColumn, int endLine, int endColumn)
        {
            if (startLine < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(startLine));
            }

            if (startColumn < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(startColumn));
            }

            if (endLine < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(endLine));
            }

            if (endColumn < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(endColumn));
            }

            if (endLine < startLine || (endLine == startLine && endColumn < startColumn))
            {
                throw new ArgumentException("The end of a source span cannot precede its start.");
            }

            StartLine = startLine;
            StartColumn = startColumn;
            EndLine = endLine;
            EndColumn = endColumn;
        }

        public int StartLine { get; }
        public int StartColumn { get; }
        public int EndLine { get; }
        public int EndColumn { get; }
        public bool IsSingleLine => StartLine == EndLine;

        public static SourceSpan AtLine(int lineNumber)
        {
            return new SourceSpan(lineNumber, 1, lineNumber, 1);
        }
    }

    public enum DiagnosticSeverity
    {
        Information,
        Warning,
        BlockingError
    }

    public enum DiagnosticStage
    {
        Source,
        Parsing,
        SemanticNormalization,
        Geometry,
        Rendering,
        Validation,
        Export
    }

    /// <summary>
    /// A persistent, source-linked manufacturing diagnostic. Consequence and remediation are
    /// mandatory so callers can explain why certification changed and what the user can do next.
    /// </summary>
    public sealed record Diagnostic
    {
        public Diagnostic(
            string code,
            DiagnosticSeverity severity,
            DiagnosticStage stage,
            string message,
            string consequence,
            string remediation,
            SourceSpan? sourceSpan = null,
            string? featureId = null,
            string? rawValue = null,
            string? normalizedValue = null)
        {
            Code = RequireText(code, nameof(code));
            Severity = severity;
            Stage = stage;
            Message = RequireText(message, nameof(message));
            Consequence = RequireText(consequence, nameof(consequence));
            Remediation = RequireText(remediation, nameof(remediation));
            SourceSpan = sourceSpan;
            FeatureId = NormalizeOptional(featureId);
            RawValue = rawValue;
            NormalizedValue = normalizedValue;
        }

        public string Code { get; }
        public DiagnosticSeverity Severity { get; }
        public DiagnosticStage Stage { get; }
        public string Message { get; }
        public SourceSpan? SourceSpan { get; }
        public string? FeatureId { get; }
        public string? RawValue { get; }
        public string? NormalizedValue { get; }
        public string Consequence { get; }
        public string Remediation { get; }
        public bool IsBlocking => Severity == DiagnosticSeverity.BlockingError;

        private static string RequireText(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("A non-empty value is required.", parameterName);
            }

            return value.Trim();
        }

        private static string? NormalizeOptional(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
