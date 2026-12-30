using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// An edge that passes a rank of boxes has its label in that rank, beside the boxes, where it takes no height of its own, as
/// Mermaid 13.0.0's layered layout places it (core/src/layout/layered/layered.ts, labelRank). 13.0.0 draws these sources
/// 236, 212 and 344 px tall with the label level with B (lane/layered probes); Diagramma drew them 25 to 36 px taller, the
/// label in a rank of its own.
/// </summary>
public sealed class LayeredLabelRankTests {
    [Theory]
    [InlineData("flowchart TD\n  A --> B --> C\n  A -->|skip| C\n", 236)]
    [InlineData("stateDiagram-v2\n  A --> B\n  B --> C\n  A --> C : skip\n", 212)]
    [InlineData("classDiagram\n  A --> B\n  B --> C\n  A --> C : skip\n", 344)]
    public void Mermaid13_LabelPastARank_SitsBesideItsBoxes(string source, float height) {
        XElement svg = Svg(source);
        float[] view = [.. ((string)svg.Attribute("viewBox")!).Split(' ').Select(static v => float.Parse(v, CultureInfo.InvariantCulture))];
        Assert.Equal(height, view[3], 1.5f);
        float Y(string text) => float.Parse((string)svg.Descendants().Last(e => e.Name.LocalName == "text" && e.Value == text).Attribute("y")!,
            CultureInfo.InvariantCulture);
        Assert.Equal(Y("B"), Y("skip"), 24f);
    }

    private static XElement Svg(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
    }
}
