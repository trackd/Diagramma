using System.Text.RegularExpressions;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>
/// <c>par_over</c> against Mermaid 13.0.0's drawing of the same source (probed with tools/mermaid-comparison): a <c>par</c> frame
/// (diagram-sequence layout/rows.ts TAB), its sections captioned in brackets, 650 px wide as in 13.0.0 (650 × 399 there).
/// </summary>
public sealed partial class SequenceParOverTests {
    [Fact]
    public void ParOver_IsDrawnAsAParFrameAtMermaid13sSize() {
        const string source = "sequenceDiagram\n    par_over Alice to Bob\n        Alice->>Bob: Hello\n    and Alice to John\n"
            + "        Alice->>John: Hi\n    end";
        string svg = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());
        Assert.Contains(">par<", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(">par_over<", svg, StringComparison.Ordinal);
        Assert.Contains(">[Alice to Bob]<", svg, StringComparison.Ordinal);
        Assert.Contains(">[Alice to John]<", svg, StringComparison.Ordinal);
        Match box = ViewBoxPattern().Match(svg);
        Assert.Equal("650", box.Groups[1].Value);
        Assert.InRange(float.Parse(box.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), 399, 400);
    }

    [GeneratedRegex("viewBox=\"[-\\d.]+ [-\\d.]+ ([\\d.]+) ([\\d.]+)\"")]
    private static partial Regex ViewBoxPattern();
}
