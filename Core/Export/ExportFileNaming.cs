using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DSTVER.Core.Parsing;

namespace DSTVER.Core.Export;

/// <summary>
/// Expands the finite, user-selectable naming masks used by export save dialogs.
/// Masks produce a basename only; each export route retains ownership of its
/// required beta disclosure suffix and file extension.
/// </summary>
public static class ExportFileNaming
{
    public const string FileNameToken = "{FILENAME}";
    public const string DateToken = "{DATE}";
    public const string TimeToken = "{TIME}";

    public const string DefaultModelMask = FileNameToken;
    public const string DefaultScreenshotMask = "DSTVER_Screenshot_{DATE}_{TIME}";

    private static readonly HashSet<string> ReservedWindowsDeviceNames = new(
        [
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        ],
        StringComparer.OrdinalIgnoreCase);

    private static readonly Regex TokenPattern = new(
        @"\{[A-Z0-9_]+\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly HeaderTokenDefinition[] HeaderTokenDefinitions =
    [
        new("{START}", "start marker", header => header.StStartFile),
        new("{COMMENT}", "comment", header => header.StCommentLine),
        new("{ORDER}", "order identification", header => header.StOrderIdentification),
        new("{DRAWING}", "drawing identification", header => header.StDrawingIdentification),
        new("{PHASE}", "phase identification", header => header.StPhaseIdentification),
        new("{PIECE}", "piece identification", header => header.StPieceIdentification),
        new("{STEEL}", "steel quality", header => header.StSteelQuality),
        new("{QUANTITY}", "quantity of pieces", header => header.StQuantityOfPieces),
        new("{PROFILE}", "profile", header => header.StProfile),
        new("{PROFILE_CODE}", "profile code", header => header.StCodeProfile),
        new("{LENGTH}", "length", header => header.StLength),
        new("{PROFILE_HEIGHT}", "profile height", header => header.StProfileHeight),
        new("{FLANGE_WIDTH}", "flange width", header => header.StFlangeWidth),
        new("{FLANGE_THICKNESS}", "flange thickness", header => header.StFlangeThickness),
        new("{WEB_THICKNESS}", "web thickness", header => header.StWebThickness),
        new("{RADIUS}", "radius", header => header.StRadius),
        new("{WEIGHT_PER_METER}", "weight per metre", header => header.StWeightByMeter),
        new("{PAINT_SURFACE_PER_METER}", "painting surface per metre", header => header.StPaintingSurfaceByMeter),
        new("{WEB_START_CUT}", "web start cut", header => header.StWebStartCut),
        new("{WEB_END_CUT}", "web end cut", header => header.StWebEndCut),
        new("{FLANGE_START_CUT}", "flange start cut", header => header.StFlangeStartCut),
        new("{FLANGE_END_CUT}", "flange end cut", header => header.StFlangeEndCut),
        new("{TEXT_1}", "piece text 1", header => header.StTextInfoOnPiece1),
        new("{TEXT_2}", "piece text 2", header => header.StTextInfoOnPiece2),
        new("{TEXT_3}", "piece text 3", header => header.StTextInfoOnPiece3),
        new("{TEXT_4}", "piece text 4", header => header.StTextInfoOnPiece4)
    ];

    private static readonly string[] HeaderTokens = HeaderTokenDefinitions
        .Select(definition => definition.Token)
        .ToArray();
    private static readonly string[] ModelMasks = CreateModelMasks();
    private static readonly string[] ScreenshotMasks = CreateScreenshotMasks();

    public static IReadOnlyList<string> ModelMaskChoices => ModelMasks;

    public static IReadOnlyList<string> ScreenshotMaskChoices => ScreenshotMasks;

    public static IReadOnlyList<string> HeaderTokenChoices => HeaderTokens;

    public static bool TryNormalizeModelMask(string? value, out string normalized) =>
        TryNormalizeMask(value, ModelMasks, out normalized);

    public static bool TryNormalizeScreenshotMask(string? value, out string normalized) =>
        TryNormalizeMask(value, ScreenshotMasks, out normalized);

    public static string ExpandMask(
        string mask,
        string? sourceFileName,
        DateTime timestamp,
        Headerizer? header = null,
        string fallbackFileName = "DSTVER")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mask);

        string sourceBaseName = GetSafeSourceBaseName(sourceFileName, fallbackFileName);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [FileNameToken] = sourceBaseName,
            [DateToken] = timestamp.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            [TimeToken] = timestamp.ToString("HHmmss", CultureInfo.InvariantCulture)
        };
        foreach (HeaderTokenDefinition definition in HeaderTokenDefinitions)
        {
            values[definition.Token] = NormalizeHeaderValue(
                header is null ? null : definition.Read(header));
        }

        // Replace tokens from the original mask in one pass. Header or source
        // text that happens to contain braces is data, not another instruction.
        string expanded = TokenPattern.Replace(
            mask,
            match => values.TryGetValue(match.Value, out string? value)
                ? value
                : match.Value);
        return SanitizeBaseName(expanded, fallbackFileName);
    }

    public static string ExpandMask(
        string mask,
        string? sourceFileName,
        DateTime timestamp,
        string fallbackFileName) =>
        ExpandMask(mask, sourceFileName, timestamp, header: null, fallbackFileName);

    public static string BuildValidatedStlFileName(
        string mask,
        string? sourceFileName,
        DateTime timestamp,
        Headerizer? header = null) =>
        ExpandMask(mask, sourceFileName, timestamp, header) + ".validated-beta.stl";

    public static string BuildFacetedStepFileName(
        string mask,
        string? sourceFileName,
        DateTime timestamp,
        Headerizer? header = null) =>
        ExpandMask(mask, sourceFileName, timestamp, header) + ".faceted-beta.step";

    private static string[] CreateModelMasks()
    {
        var masks = new List<string>
        {
            DefaultModelMask,
            "{PIECE}",
            "{DRAWING}_{PIECE}",
            "{ORDER}_{PIECE}",
            "{PROFILE}_{PIECE}",
            "{PIECE}_{PROFILE}_{LENGTH}",
            "{FILENAME}_{DATE}",
            "{DATE}_{FILENAME}",
            "{FILENAME}_{DATE}_{TIME}"
        };
        masks.AddRange(HeaderTokenDefinitions.Select(
            definition => $"{FileNameToken}_{definition.Token}"));
        return masks.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static string[] CreateScreenshotMasks()
    {
        var masks = new List<string>
        {
            DefaultScreenshotMask,
            "Screenshot_{FILENAME}_{DATE}",
            "Screenshot_{PIECE}_{DATE}",
            "Screenshot_{DRAWING}_{PIECE}",
            "{FILENAME}_{DATE}_{TIME}",
            "{DATE}_{FILENAME}_Screenshot"
        };
        masks.AddRange(HeaderTokenDefinitions.Select(
            definition => $"Screenshot_{definition.Token}_{DateToken}"));
        return masks.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static string NormalizeHeaderValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "NA" : value.Trim();

    private static bool TryNormalizeMask(
        string? value,
        IReadOnlyList<string> choices,
        out string normalized)
    {
        string candidate = value?.Trim() ?? string.Empty;
        foreach (string choice in choices)
        {
            if (candidate.Equals(choice, StringComparison.OrdinalIgnoreCase))
            {
                normalized = choice;
                return true;
            }
        }

        normalized = string.Empty;
        return false;
    }

    private static string GetSafeSourceBaseName(
        string? sourceFileName,
        string fallbackFileName)
    {
        string candidate;
        try
        {
            candidate = Path.GetFileNameWithoutExtension(sourceFileName?.Trim() ?? string.Empty);
        }
        catch (ArgumentException)
        {
            candidate = string.Empty;
        }

        return SanitizeBaseName(candidate, fallbackFileName);
    }

    private static string SanitizeBaseName(string? value, string fallbackFileName)
    {
        HashSet<char> invalidCharacters = Path.GetInvalidFileNameChars().ToHashSet();
        var builder = new StringBuilder(value?.Length ?? 0);
        foreach (char character in value ?? string.Empty)
        {
            builder.Append(
                char.IsControl(character) || invalidCharacters.Contains(character)
                    ? '_'
                    : character);
        }

        string sanitized = builder.ToString().Trim().TrimEnd('.');
        if (string.IsNullOrWhiteSpace(sanitized))
        {
            sanitized = string.IsNullOrWhiteSpace(fallbackFileName)
                ? "DSTVER"
                : fallbackFileName.Trim();
        }

        int firstPeriod = sanitized.IndexOf('.');
        string deviceStem = firstPeriod >= 0
            ? sanitized[..firstPeriod]
            : sanitized;
        if (ReservedWindowsDeviceNames.Contains(deviceStem))
        {
            sanitized = "_" + sanitized;
        }

        const int maximumBaseNameLength = 180;
        if (sanitized.Length > maximumBaseNameLength)
        {
            sanitized = sanitized[..maximumBaseNameLength].TrimEnd(' ', '.');
        }

        return string.IsNullOrWhiteSpace(sanitized) ? "DSTVER" : sanitized;
    }

    private sealed record HeaderTokenDefinition(
        string Token,
        string Description,
        Func<Headerizer, string> Read);
}
