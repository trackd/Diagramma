using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// Every layered type breaks a cycle from the boxes nothing leads into, in the order of their first edge, as Mermaid 13.0.0's
/// layered engine does (core/src/layout/layered/layered.ts orient, #1215 D717): a box written before the edge into it no
/// longer tops its cycle. 13.0.0 draws these sources with X on top, then B, C and A, one rank each (lane/layered probes).
/// </summary>
public sealed class LayeredOrientTests {
    [Theory]
    [InlineData("flowchart TD\n  C --> A\n  A --> B\n  B --> C\n  X --> B\n")]
    [InlineData("classDiagram\n  C --> A\n  A --> B\n  B --> C\n  X --> B\n")]
    [InlineData("erDiagram\n  C ||--o{ A : r\n  A ||--o{ B : s\n  B ||--o{ C : t\n  X ||--o{ B : u\n")]
    [InlineData("stateDiagram-v2\n  C --> A\n  A --> B\n  B --> C\n  X --> B\n")]
    public void Mermaid13_Cycles_AreBrokenFromTheSources(string source) {
        XElement svg = Svg(source);
        float Y(string name) => float.Parse((string)svg.Descendants().First(e => e.Name.LocalName == "text" && e.Value == name).Attribute("y")!,
            CultureInfo.InvariantCulture);
        Assert.True(Y("X") < Y("B") - 40);
        Assert.True(Y("B") < Y("C") - 40);
        Assert.True(Y("C") < Y("A") - 40);
    }

    private static XElement Svg(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
    }
}
