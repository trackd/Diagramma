using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// A rank that holds only a group's border ports keeps Mermaid 13.0.0's portSep, 20 px, from the group's boxes
/// (core/src/layout/layered/layered.ts portOnly; units.ts portSep). The sizes are 13.0.0's, rendered in Node (lane/layered
/// probes); Diagramma drew each 20 or 40 px short on the ports' side.
/// </summary>
public sealed class LayeredPortRankTests {
    [Theory]
    [InlineData("flowchart TD\n  O --> X\n  subgraph G\n    A --> B --> C --> D\n    X --> D\n  end\n", 488)]
    [InlineData("erDiagram\nsubgraph G1\n  A\nend\nsubgraph G2\n  B\nend\nA }|--|| B : \"relates to\"\n", 380)]
    public void Mermaid13_PortRank_KeepsPortSep(string source, float height) =>
        Assert.Equal(height, View(Svg(source))[3], 1.5f);

    /// <summary>
    /// 13.0.0's use-case frames pad 20 (groupPad) and keep portSep on a side an edge crosses: 240 px for a 160 px use case
    /// entered and left sideways, 220 for one only entered (a frame padded 30 on every side stood in for that room before).
    /// </summary>
    [Fact]
    public void Mermaid13_UsecaseFrames_KeepPortSepOnTheirCrossedSides() {
        XElement svg = Svg("usecase-beta\ndirection LR\nactor Customer\nsystemBoundary Catalogue\n  Browse(\"Browse catalogue\")\nend\n"
            + "systemBoundary Payment\n  Checkout(\"Checkout\")\nend\nCustomer --> Browse\nBrowse --> Checkout\n");
        float[] widths = [.. svg.Descendants().Where(static e => e.Name.LocalName == "rect" && Number(e, "height") is > 100 and < 200)
            .Select(static e => Number(e, "width")).Distinct().Order()];
        Assert.Equal([220f, 240f], widths);
    }

    private static float Number(XElement element, string name) =>
        float.TryParse((string?)element.Attribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : float.NaN;

    private static float[] View(XElement svg) =>
        [.. ((string)svg.Attribute("viewBox")!).Split(' ').Select(static v => float.Parse(v, CultureInfo.InvariantCulture))];

    private static XElement Svg(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
    }
}
