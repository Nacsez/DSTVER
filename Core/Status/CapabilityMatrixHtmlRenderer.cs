using System.Net;
using System.Text;

namespace DSTVER.Core.Status;

/// <summary>
/// Produces the help-system capability table from the same immutable policy used by
/// status and export eligibility. This prevents static documentation from claiming a
/// capability that the application does not expose.
/// </summary>
public static class CapabilityMatrixHtmlRenderer
{
    public static string Render(CapabilityRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        var html = new StringBuilder(96 * 1024);
        html.AppendLine("<div class=\"kb-callout kb-callout-warning\">");
        html.AppendLine("<strong>Reading the capability table</strong>");
        html.AppendLine("<p>These entries describe internal canonical feature coverage. The public STL and faceted STEP commands use the processed display mesh. Their preflight checks topology and their report lists partial and omitted operations.</p>");
        html.AppendLine("</div>");

        foreach (string profileCode in registry.KnownProfileCodes)
        {
            CapabilityCell[] profileCells = registry.Cells
                .Where(cell => string.Equals(cell.Key.ProfileCode, profileCode, StringComparison.Ordinal))
                .ToArray();

            html.Append("<h3>Profile ")
                .Append(Encode(profileCode))
                .AppendLine("</h3>");
            html.AppendLine("<div class=\"kb-table-wrap\">");
            html.AppendLine("<table class=\"kb-table\">");
            html.AppendLine("<thead><tr><th>Face</th><th>Feature</th><th>Display</th><th>Measurement</th><th>STL</th><th>STEP</th></tr></thead>");
            html.AppendLine("<tbody>");

            foreach (IGrouping<(Core.Domain.DstvFace Face, CapabilityFeature Feature), CapabilityCell> row in profileCells
                .GroupBy(cell => (cell.Key.Face, cell.Key.Feature))
                .OrderBy(group => group.Key.Face)
                .ThenBy(group => group.Key.Feature))
            {
                html.Append("<tr data-profile=\"")
                    .Append(Encode(profileCode))
                    .Append("\" data-face=\"")
                    .Append(Encode(row.Key.Face.ToString()))
                    .Append("\" data-feature=\"")
                    .Append(Encode(row.Key.Feature.ToString()))
                    .Append("\"><td>")
                    .Append(Encode(FaceLabel(row.Key.Face)))
                    .Append("</td><td>")
                    .Append(Encode(FeatureLabel(row.Key.Feature)))
                    .Append("</td>");

                Dictionary<CapabilityConsumer, CapabilityCell> byConsumer = row.ToDictionary(
                    cell => cell.Key.Consumer);
                foreach (CapabilityConsumer consumer in Enum.GetValues<CapabilityConsumer>())
                {
                    if (byConsumer.TryGetValue(consumer, out CapabilityCell? cell))
                    {
                        AppendCell(html, cell);
                    }
                    else
                    {
                        html.Append("<td class=\"kb-capability-missing\">Unregistered</td>");
                    }
                }

                html.AppendLine("</tr>");
            }

            html.AppendLine("</tbody></table></div>");
        }

        return html.ToString();
    }

    private static void AppendCell(StringBuilder html, CapabilityCell cell)
    {
        string key = string.Join(
            "|",
            cell.Key.ProfileCode,
            cell.Key.Face,
            cell.Key.Feature,
            cell.Key.Consumer);
        string stateClass = cell.State switch
        {
            CapabilityState.Certified => "kb-capability-certified",
            CapabilityState.PreviewOnly => "kb-capability-preview",
            CapabilityState.UnsupportedByStandard => "kb-capability-unsupported",
            CapabilityState.NotYetImplemented => "kb-capability-pending",
            _ => "kb-capability-missing"
        };

        html.Append("<td class=\"")
            .Append(stateClass)
            .Append("\" data-key=\"")
            .Append(Encode(key))
            .Append("\" data-diagnostic=\"")
            .Append(Encode(cell.DiagnosticCode))
            .Append("\" title=\"")
            .Append(Encode($"{cell.DiagnosticCode}: {cell.Message}"))
            .Append("\">")
            .Append(Encode(StateLabel(cell.State)))
            .Append("</td>");
    }

    private static string FaceLabel(Core.Domain.DstvFace face) => face switch
    {
        Core.Domain.DstvFace.Front => "Front (v)",
        Core.Domain.DstvFace.Top => "Top (o)",
        Core.Domain.DstvFace.Bottom => "Bottom (u)",
        Core.Domain.DstvFace.Behind => "Behind (h)",
        _ => face.ToString()
    };

    private static string FeatureLabel(CapabilityFeature feature) => feature switch
    {
        CapabilityFeature.ProfileGeometry => "Profile geometry",
        CapabilityFeature.OuterContour => "Outer contour (AK)",
        CapabilityFeature.InnerContour => "Inner contour (IK)",
        CapabilityFeature.Hole => "Hole (BO)",
        CapabilityFeature.Cut => "Cut (SC)",
        CapabilityFeature.Marking => "Marking (SI)",
        CapabilityFeature.ContourMarking => "Contour marking",
        CapabilityFeature.EdgePreparation => "Edge preparation",
        _ => feature.ToString()
    };

    private static string StateLabel(CapabilityState state) => state switch
    {
        CapabilityState.Certified => "Certified",
        CapabilityState.PreviewOnly => "Preview only",
        CapabilityState.UnsupportedByStandard => "Unsupported",
        CapabilityState.NotYetImplemented => "Not implemented",
        _ => state.ToString()
    };

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
