using DSTVER.Core.Status;

namespace DSTVER.Tests;

public sealed class CapabilityMatrixHtmlRendererTests
{
    [Fact]
    public void Render_ContainsEveryRegistryCellExactlyOnce()
    {
        CapabilityRegistry registry = CapabilityRegistry.InitialBetaPolicy;

        string html = CapabilityMatrixHtmlRenderer.Render(registry);

        foreach (CapabilityCell cell in registry.Cells)
        {
            string key = string.Join(
                "|",
                cell.Key.ProfileCode,
                cell.Key.Face,
                cell.Key.Feature,
                cell.Key.Consumer);
            Assert.Equal(1, CountOccurrences(html, $"data-key=\"{key}\""));
        }
    }

    [Fact]
    public void Render_UsesCurrentFailClosedPolicyWithoutStaticCertificationClaims()
    {
        string html = CapabilityMatrixHtmlRenderer.Render(CapabilityRegistry.InitialBetaPolicy);

        Assert.DoesNotContain(">Certified</td>", html, StringComparison.Ordinal);
        Assert.Contains("data-diagnostic=\"DSTV-CAP-NOT-YET-IMPLEMENTED\"", html, StringComparison.Ordinal);
        Assert.Contains("data-diagnostic=\"DSTV-CAP-PREVIEW-ONLY\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("DSTV-CAP-ROUND-MAPPING-UNRESOLVED", html, StringComparison.Ordinal);
        Assert.Contains("public STL and faceted STEP commands use the processed display mesh", html, StringComparison.Ordinal);
    }

    private static int CountOccurrences(string source, string value)
    {
        int count = 0;
        int offset = 0;
        while ((offset = source.IndexOf(value, offset, StringComparison.Ordinal)) >= 0)
        {
            count++;
            offset += value.Length;
        }

        return count;
    }
}
