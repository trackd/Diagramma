using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// Ranks are balanced as Mermaid 13.0.0's <c>rank</c> balances them (core/src/layout/layered/layered.ts): up to eight passes
/// move a box toward its side with more edges, and the ports on a cluster's border count as edges. A box in a group reached
/// from outside, with one edge on inward, stays on the group's first rank beside A, as 13.0.0 draws it (lane/layered probes),
/// where it was moved down beside C.
/// </summary>
public sealed class LayeredRankTests {
    [Theory]
    [InlineData("flowchart TD\n  O --> X\n  subgraph G\n    A --> B --> C --> D\n    X --> D\n  end\n")]
    [InlineData("flowchart TD\n  subgraph G\n    A --> B --> C --> D\n    X --> D\n  end\n  G --> X\n")]
    [InlineData("stateDiagram-v2\n  O --> X\n  state G {\n    A --> B\n    B --> C\n    C --> D\n    X --> D\n  }\n")]
    public void Mermaid13_BoxReachedFromOutside_StaysOnTheFirstRank(string source) {
        XElement svg = Svg(source);
        float Y(string name) => float.Parse((string)svg.Descendants().First(e => e.Name.LocalName == "text" && e.Value == name).Attribute("y")!,
            CultureInfo.InvariantCulture);
        Assert.Equal(Y("A"), Y("X"), 0.5f);
        Assert.True(Y("X") < Y("B"));
    }

    private static XElement Svg(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
    }
}
