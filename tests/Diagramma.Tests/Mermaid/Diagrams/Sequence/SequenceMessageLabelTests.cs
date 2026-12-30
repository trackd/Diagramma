using System.Globalization;
using System.Text.RegularExpressions;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>
/// Where a message label sits over its line, against Mermaid 13.0.0's drawing of the same source (diagram-sequence
/// layout/rows.ts messageLabelY and clearOfNumber; probed with tools/mermaid-comparison). The SVG writes a label's
/// central baseline, which is 0.3465 em (4.85 px at 14 px) above its alphabetic baseline for the sans face.
/// </summary>
public sealed partial class SequenceMessageLabelTests {
    private const float Central = 0.3465f * 14;

    private static string Svg(string source) =>
        FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());

    private static float LabelY(string svg, string text) {
        Match label = Regex.Match(svg, "<text x=\"[\\d.]+\" y=\"([\\d.]+)\"[^>]*>" + Regex.Escape(text) + "<");
        Assert.True(label.Success, text);
        return float.Parse(label.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    private static float LineY(string svg) {
        Match line = MessageLinePattern().Match(svg);
        Assert.True(line.Success);
        return float.Parse(line.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    [Theory]
    // 13.0.0: "Hello Bob" baselined at 105 over its line at 114, 9 px: 14 + boxMargin 10 - lead 10 - wrapPadding/2.
    [InlineData("", 9)]
    // A larger wrapPadding lifts the baseline less, until the label's box ends on the line (13.0.0 writes y 111 over 114: 16.1 - 12.67, rounded).
    [InlineData("%%{init: {\"sequence\": {\"wrapPadding\": 20}}}%%\n", 4)]
    [InlineData("%%{init: {\"sequence\": {\"wrapPadding\": 30}}}%%\n", 3.43f)]
    // boxMargin is the gap between the text and its line.
    [InlineData("%%{init: {\"sequence\": {\"boxMargin\": 20}}}%%\n", 19)]
    public void MessageLabel_SitsWhereMermaid13BaselinesIt(string init, float baselineAbove) {
        string svg = Svg(init + "sequenceDiagram\nparticipant A\nparticipant B\nA->>B: Hello Bob");
        Assert.Equal(baselineAbove + Central, LineY(svg) - LabelY(svg, "Hello Bob"), 0.3f);
    }

    [Fact]
    public void NumberedSelfLabel_LiftsClearOfTheNumber() {
        // 13.0.0: the label over a self message's number circle (12 px, 2 px gap) is baselined 17 px above the loop's start.
        string svg = Svg("sequenceDiagram\nautonumber\nparticipant A\nparticipant B\nB->>B: self numbered");
        Match loop = LoopPattern().Match(svg);
        Assert.True(loop.Success);
        float lineY = float.Parse(loop.Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.Equal(17 + Central, lineY - LabelY(svg, "self numbered"), 0.3f);
    }

    [GeneratedRegex("<line x1=\"[\\d.]+\" y1=\"([\\d.]+)\" x2=\"[\\d.]+\" y2=\"\\1\" stroke=\"[^\"]+\" stroke-width=\"1.5\"")]
    private static partial Regex MessageLinePattern();

    [GeneratedRegex("<path d=\"M[\\d.]+,([\\d.]+) C")]
    private static partial Regex LoopPattern();
}
