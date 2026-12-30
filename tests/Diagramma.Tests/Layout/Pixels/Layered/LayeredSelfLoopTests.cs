using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// Self-loops in every layered type take room as Mermaid 13.0.0's layered layout reserves it (core/src/layout/layered/index.ts
/// reserveLoop and selfLoop): a box takes each loop's room only on the side it is drawn on, every other loop on the far side,
/// past those already there; a cluster takes it on both sides. The widths are 13.0.0's, rendered in Node (lane/layered probes).
/// </summary>
public sealed class LayeredSelfLoopTests {
    [Theory]
    [InlineData("flowchart TD\n  A[Start] --> B[Work]\n  B --> B\n  B -->|again| B\n  B --> C[End]\n", 277)]
    [InlineData("flowchart LR\n  A --> B\n  B -->|retry| B\n  B --> C\n", 572)]
    [InlineData("flowchart TD\n  A --> B & C\n  B --> B\n  C --> C\n  B --> D\n  C --> D\n", 422)]
    [InlineData("stateDiagram-v2\n  [*] --> Idle\n  Idle --> Idle : tick\n  Idle --> Busy\n  Busy --> Busy\n  Busy --> Busy : more\n  Busy --> [*]\n", 301)]
    [InlineData("stateDiagram-v2\n  state Outer {\n    A --> B\n    B --> B : self\n  }\n  Outer --> Outer : wrap\n  [*] --> Outer\n", 419)]
    [InlineData("classDiagram\n  class Node\n  Node --> Node : next\n  Node <|-- Leaf\n", 150)]
    [InlineData("erDiagram\n  PERSON ||--o{ PERSON : manages\n  PERSON ||--|| PERSON : mentors\n  PERSON ||--o{ CAR : drives\n", 377)]
    public void Mermaid13_SelfLoops_TakeTheRoomOfTheirSide(string source, float width) {
        XElement svg = Svg(source);
        float[] view = [.. ((string)svg.Attribute("viewBox")!).Split(' ').Select(static v => float.Parse(v, CultureInfo.InvariantCulture))];
        Assert.Equal(width, view[2], 0.5f);
    }

    /// <summary>The second loop of a box goes on its far side, its label beyond it (13.0.0's selfLoop: the nth loop takes the far side when n is odd).</summary>
    [Fact]
    public void Mermaid13_SecondLoop_GoesOnTheFarSide() {
        XElement svg = Svg("stateDiagram-v2\n  Busy --> Busy : near\n  Busy --> Busy : far\n");
        float X(string text) => float.Parse((string)svg.Descendants().First(e => e.Name.LocalName == "text" && e.Value == text).Attribute("x")!,
            CultureInfo.InvariantCulture);
        Assert.True(X("near") > X("Busy"));
        Assert.True(X("far") < X("Busy"));
    }

    /// <summary>
    /// The loops' corners are 13.0.0's: its paths for this source are M223.9,80 L244.9,80 … 249.9,91 … L237.4,96 (Idle, near
    /// side), M223.9,162 … 249.9 … 178 (Busy, near) and M87.9,162 L66.9,162 … 61.9 … L74.4,178 (Busy, far): the side's
    /// quarter, 26 px out, rounded by 5.
    /// </summary>
    [Fact]
    public void Mermaid13_LoopCorners_AreMermaids() {
        XElement svg = Svg("stateDiagram-v2\n  [*] --> Idle\n  Idle --> Idle : tick\n  Idle --> Busy\n  Busy --> Busy\n  Busy --> Busy : more\n  Busy --> [*]\n");
        List<float[]> paths = [.. svg.Descendants().Where(static e => e.Name.LocalName == "path")
            .Select(static e => ((string)e.Attribute("d")!).Split(' ', ',', 'M', 'C').Where(static v => v.Length > 0)
                .Select(static v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray())];
        // Start, outer side and end of each loop.
        (float X0, float Y0, float Outer, float Y1)[] loops = [(223.9f, 80, 249.9f, 96), (223.9f, 162, 249.9f, 178), (87.9f, 162, 61.9f, 178)];
        foreach ((float x0, float y0, float outer, float y1) in loops) {
            float[] path = Assert.Single(paths, p => MathF.Abs(p[0] - x0) < 0.2f && MathF.Abs(p[1] - y0) < 0.2f);
            Assert.Contains(path.Where(static (_, i) => i % 2 == 0), x => MathF.Abs(x - outer) < 0.2f);
            Assert.Equal(y1, path[^1], 0.2f);
        }
    }

    private static XElement Svg(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
    }
}
