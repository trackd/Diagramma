using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// Boxes stand where Mermaid 13.0.0's Brandes-Köpf placement puts them, and lines leave them where its ports and levels do
/// (core/src/layout/layered/layered.ts position, pullToHeld, alignLabels, alignPorts, straighten and pastLabels). The sizes and
/// the points are 13.0.0's, rendered in Node (lane/layered probes).
/// </summary>
public sealed class LayeredPlacementTests {
    private const string TwoFans = "flowchart TD\nR[Root box] --> A1[Alpha 1]\nR --> A2[Alpha 2]\nR --> A3[Alpha 3]\nR --> A4[Alpha 4]\nR --> A5[Alpha 5]\n"
        + "R --> A6[Alpha 6]\nA2 --> B1[Beta 1]\nA2 --> B2[Beta 2]\nA2 --> B3[Beta 3]\nA2 --> B4[Beta 4]\nA2 --> B5[Beta 5]\nA2 --> B6[Beta 6]\n";

    private const string Curves = "---\nconfig:\n  flowchart:\n    curve: basis\n---\nflowchart TD\nA --> E\nB --> E\nC --> E\nD --> F\nA --> F\nA --> G\nB --> H\nC --> A2\n";

    private const string Choice = "stateDiagram-v2\nstate c <<choice>>\nA --> c\nc --> B: if n < 0\nc --> D: if n >= 0\n";

    /// <summary>
    /// The second of two wide rows slides back under the first; two lines out of a choice share its lower tip, and the choice is
    /// 28 px across; curves of a gap two wide lines cross turn on levels.
    /// </summary>
    [Theory]
    [InlineData(TwoFans, 1457, 263, new float[] { 525, 151.2f, 541, 151.2f, 557, 151.2f, 573, 151.2f, 589, 151.2f, 605, 151.2f, 852, 48.1f, 868, 48.1f, 884, 48.1f, 900, 48.1f, 916, 48.1f, 932, 48.1f })]
    [InlineData(Choice, 338, 247, new float[] { 169, 40.1f, 169, 117.4f })]
    [InlineData(Curves, 984, 147, new float[] { 84, 48.1f, 270, 48.1f, 294, 48.1f, 318, 48.1f, 573, 48.1f, 647.5f, 48.1f, 868, 48.1f, 900, 48.1f })]
    public void Mermaid13_BoxesAndLineEnds_StandWhereItPutsThem(string source, float width, float height, float[] starts) {
        XElement svg = Svg(source);
        float[] view = [.. ((string)svg.Attribute("viewBox")!).Split(' ').Select(static v => float.Parse(v, CultureInfo.InvariantCulture))];
        Assert.Equal(width, view[2], 0.6f);
        Assert.Equal(height, view[3], 0.6f);
        List<float[]> lines = Lines(svg);
        for (int i = 0; i < starts.Length; i += 2)
            Assert.Contains(lines, line => MathF.Abs(line[0] - starts[i]) < 0.2f && MathF.Abs(line[1] - starts[i + 1]) < 0.2f);
    }

    /// <summary>13.0.0 draws A to E as M318,48.1 C318,59.2 652.7,67.4 652.7,78.6: a wide curve turns higher in the gap than the narrow ones, whose turn is at 63.3.</summary>
    [Fact]
    public void Mermaid13_AWideCurve_TurnsOnALevelOfItsOwn() {
        List<float[]> lines = Lines(Svg(Curves));
        float[] wide = Assert.Single(lines, static line => MathF.Abs(line[0] - 318) < 0.2f), narrow = Assert.Single(lines, static line => MathF.Abs(line[0] - 573) < 0.2f);
        float[] mermaidWide = [318, 59.2f, 652.7f, 67.4f, 652.7f, 78.6f], mermaidNarrow = [573, 63.3f, 496, 63.3f, 496, 78.6f];
        for (int i = 0; i < 6; i++) {
            Assert.Equal(mermaidWide[i], wide[i + 2], 0.11f);
            Assert.Equal(mermaidNarrow[i], narrow[i + 2], 0.11f);
        }
    }

    /// <summary>A class relation drawn as a curve keeps its arrowhead: the head has the end of the curve along the flow for its room.</summary>
    [Fact]
    public void ClassCurves_KeepTheirHeads() {
        const string body = "classDiagram\nA --> D\nA --> E\nB --> D\nB --> E\n";
        int heads = Heads(Svg(body));
        Assert.True(heads > 0);
        Assert.Equal(heads, Heads(Svg("---\nconfig:\n  class:\n    curve: basis\n---\n" + body)));

        static int Heads(XElement svg) => svg.Descendants().Count(static e => e.Name.LocalName is "polygon" or "polyline"
            || e.Name.LocalName == "path" && (string?)e.Attribute("fill") is not (null or "none"));
    }

    /// <summary>
    /// Two lines from either side end 16 px apart by the middle of a cylinder, which keeps its ends to 0.6 of its width; a line that
    /// can run straight to its rim does (deliberate, Layered edges).
    /// </summary>
    [Fact]
    public void Mermaid13_LinesOnACylinder_KeepToTheMiddleOfItsRim() {
        List<float[]> lines = Steps(Svg("flowchart TD\nA --> D[(Payment provider)]\nB --> D\n"));
        Assert.Contains(lines, static line => MathF.Abs(line[^2] - 177) < 0.2f && MathF.Abs(line[^1] - 84.7f) < 0.2f);
        Assert.Contains(lines, static line => MathF.Abs(line[^2] - 193) < 0.2f && MathF.Abs(line[^1] - 84.7f) < 0.2f);
    }

    [Fact]
    public void ALineStraightToACylindersRim_StaysStraight() {
        List<float[]> lines = Steps(Svg("flowchart TD\nN2(Cache)\nsubgraph G0[Group 0]\nN0[Orders]\nN1[(Users)]\nend\nsubgraph G2[Group 2]\nN3[Billing]\nend\nN0 --> N1\nN0 --> N2\nN0 --> N3\n"));
        Assert.Equal(3, lines.Count);
        Assert.Contains(lines, static line => line[^1] < 200 && line.Where(static (_, i) => i % 2 == 0).Distinct().Count() == 1);
    }

    /// <summary>The lines of a drawing with right-angled steps; a cylinder's rim, an arc, is none of them.</summary>
    private static List<float[]> Steps(XElement svg) => [.. svg.Descendants()
        .Where(static e => e.Name.LocalName == "path" && (string?)e.Attribute("fill") == "none" && !((string)e.Attribute("d")!).Contains('A'))
        .Select(static e => ((string)e.Attribute("d")!).Split(' ', ',', 'M', 'L', 'Q', 'C', 'H', 'V').Where(static v => v.Length > 0)
            .Select(static v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray())];

    private static List<float[]> Lines(XElement svg) => [.. svg.Descendants()
        .Where(static e => e.Name.LocalName == "path" && (string?)e.Attribute("fill") == "none")
        .Select(static e => ((string)e.Attribute("d")!).Split(' ', ',', 'M', 'C').Where(static v => v.Length > 0)
            .Select(static v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray())];

    private static XElement Svg(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
    }
}
