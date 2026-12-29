using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// Flowchart statements drawn as Mermaid 13.0.0 draws them in Edge (probed with diagram-flowchart 13.0.0 in classic, verify-10):
/// headers and directions, accessibility, links and their chains, styles and classes, subgraphs and interaction.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class FlowchartSyntaxRowTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>`flowchart` (or `graph`) and a direction: TB and TD put B under A, BT over it, LR right of it, RL left of it.</summary>
    [Theory]
    [InlineData("flowchart TB", 0, 1)]
    [InlineData("flowchart TD", 0, 1)]
    [InlineData("graph TD", 0, 1)]
    [InlineData("flowchart BT", 0, -1)]
    [InlineData("flowchart LR", 1, 0)]
    [InlineData("flowchart RL", -1, 0)]
    public void HeadersAndDirections_RunAsMermaid13Runs(string header, int x, int y) {
        PixelScene scene = Arrange(header + "\n  A --> B\n");
        Vector2 a = Center(scene, "A"), b = Center(scene, "B");
        Assert.Equal(x, MathF.Sign(MathF.Round(b.X - a.X)));
        Assert.Equal(y, MathF.Sign(MathF.Round(b.Y - a.Y)));
    }

    /// <summary>
    /// `accTitle` and `accDescr` title and describe the SVG; `&amp;` joins both ends of a link into every pair; `-.->`, `==>`,
    /// `--o`, `--x` and `&lt;--&gt;` are links of their kinds; `-- text -->` labels the link it starts.
    /// </summary>
    [Fact]
    public void AccessibilityAndLinks_AsMermaid13() {
        PixelScene scene = Arrange("graph LR\n  accTitle: Flow title\n  accDescr: A described flow\n  A & B --> C & D\n  C -.-> E\n  D ==> E\n"
            + "  E --o F\n  E --x G\n  A <--> B\n  F -- text --> G\n");
        XElement svg = Xml(scene);
        Assert.Equal("Flow title", svg.Element(Svg + "title")?.Value);
        Assert.Equal("A described flow", svg.Element(Svg + "desc")?.Value);
        ScenePart[] edges = [.. scene.Parts.Where(static part => part.Kind == ScenePartKind.Edge)];
        Assert.Equal(10, edges.Length);
        string Id(int part) => scene.Parts[part].Id;
        foreach ((string from, string to) in ((string, string)[])[("A", "C"), ("A", "D"), ("B", "C"), ("B", "D")])
            Assert.Contains(edges, edge => Id(edge.From) == from && Id(edge.To) == to);
        Assert.Contains(edges, static edge => edge.Text == "text");
        Assert.Contains(svg.Descendants(), static e => e.Attribute("stroke-dasharray") is not null);
    }

    /// <summary>
    /// `classDef` with `:::` and `class` paint their nodes, `style` one node (fill, stroke and text), `linkStyle 0` the first link;
    /// `linkStyle default interpolate` changes only the curve.
    /// </summary>
    [Fact]
    public void StylesAndClasses_PaintTheirTargets() {
        XElement svg = Draw("flowchart LR\n  classDef hot fill:#f96,stroke:#333,stroke-width:4px\n  classDef default fill:#dfd\n  A:::hot --> B\n  B --> C\n"
            + "  class C hot\n  style B fill:#bbf,stroke:#f66,color:#900\n  linkStyle 0 stroke:#ff3,stroke-width:4px\n  linkStyle default interpolate step\n");
        string[] fills = [.. svg.Descendants().Select(static e => (string?)e.Attribute("fill")).OfType<string>()];
        Assert.Equal(2, svg.Descendants(Svg + "rect").Count(static rect => (string?)rect.Attribute("fill") == "#ff9966"));
        Assert.Contains("#bbbbff", fills);
        Assert.Equal("#990000", (string?)svg.Descendants(Svg + "text").First(static text => text.Value == "B").Attribute("fill"));
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#ffff33");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#ff6666");
    }

    /// <summary>
    /// `subgraph id [title]` … `end` groups its nodes under its title, a subgraph's own `direction` turns it, a link can end at a
    /// subgraph; `click` links a node to its URL with its tooltip, `click … href … _blank` with its target, and a callback is kept,
    /// never run.
    /// </summary>
    [Fact]
    public void SubgraphsAndClicks_AsMermaid13() {
        PixelScene scene = Arrange("flowchart TB\n  subgraph one [First]\n    a1 --> a2\n  end\n  subgraph two\n    direction LR\n    b1 --> b2\n  end\n"
            + "  one --> two\n  click a1 \"https://example.com\" \"tip\"\n  click a2 href \"https://example.org\" _blank\n  click b1 callback \"cb tip\"\n");
        Assert.Contains(scene.Parts, static part => part.Kind == ScenePartKind.Group && part.Text == "First");
        Assert.Contains(scene.Parts, static part => part.Kind == ScenePartKind.Group && part.Text == "two");
        Assert.True(Center(scene, "a2").Y > Center(scene, "a1").Y);
        Assert.True(Center(scene, "b2").X > Center(scene, "b1").X);
        Assert.True(Center(scene, "b1").Y > Center(scene, "a2").Y);
        ScenePart Node(string id) => scene.Parts.First(part => part.Id == id && part.Kind == ScenePartKind.Node);
        Assert.Equal("https://example.com", Node("a1").Link?.Url);
        Assert.Equal("tip", Node("a1").Tooltip);
        Assert.Equal(("https://example.org", "_blank"), (Node("a2").Link?.Url, Node("a2").Link?.Target));
        Assert.Equal("callback", Assert.Single(Node("b1").Callbacks).Name);
    }

    /// <summary>
    /// `classDef default` styles every node but no subgraph (render/prepare.ts nodeViews: a subgraph starts from its own classes,
    /// a vertex from `default` and `node`). Fixed in verify-16: Diagramma filled the subgraph too.
    /// </summary>
    [Fact]
    public void DefaultClass_StylesNodesNotSubgraphs() {
        XElement svg = Draw("flowchart LR\n  classDef default fill:#ddffdd,stroke:#009900\n  subgraph L1\n    A --> B\n  end\n  B --> C\n");
        Assert.Equal(3, svg.Descendants(Svg + "rect").Count(static rect => (string?)rect.Attribute("fill") == "#ddffdd"));
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#ffffde");
        XElement own = Draw("flowchart LR\n  classDef default fill:#ddffdd\n  classDef box fill:#ffdddd\n  subgraph L1\n    A\n  end\n  class L1 box\n");
        Assert.Contains(own.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#ffdddd");
    }

    /// <summary>
    /// The title's baseline is titleTopMargin (25) above the drawing (shared svg/document.ts titleAt), so 60 moves the drawing
    /// 35 px further down, as 13.0.0 does; in lanes too. Fixed in verify-16: Diagramma kept the diagram padding (8) under the
    /// title's box, 21 px too close.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\n  A --> B\n")]
    [InlineData("swimlane-beta LR\nsubgraph L1\nA --> B\nend\n")]
    public void TitleTopMargin_IsBelowTheTitlesBaseline(string body) {
        float Top(string config) {
            PixelScene scene = Arrange("---\ntitle: Probe\n" + config + "---\n" + body);
            return scene.PartBounds(scene.Parts.ToList().FindIndex(static part => part.Id == "A" && part.Kind == ScenePartKind.Node)).Min.Y;
        }
        float plain = Top(""), wide = Top("config:\n  flowchart:\n    titleTopMargin: 60\n");
        Assert.Equal(35, wide - plain, 0.5f);
        Assert.True(plain > 8 + 16 + 25, plain.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// flowchart.useMaxWidth false gives the SVG its own width in place of true's CSS max-width, as 13.0.0 writes `width="787"`; the
    /// drawing is the same, in lanes too.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\n  A --> B\n")]
    [InlineData("swimlane-beta LR\nsubgraph L1\nA --> B\nend\n")]
    public void UseMaxWidth_SizesOnlyTheSvg(string body) {
        PixelScene plain = Arrange("---\nconfig:\n  flowchart:\n    useMaxWidth: true\n---\n" + body), fixedWidth = Arrange("---\nconfig:\n  flowchart:\n    useMaxWidth: false\n---\n" + body);
        Assert.True(plain.UseMaxWidth);
        Assert.False(fixedWidth.UseMaxWidth);
        Assert.Equal(plain.GetSize(), fixedWidth.GetSize());
        Assert.Contains("max-width", SvgEncoder.EncodeToString(plain, new RasterOptions()));
        Assert.DoesNotContain("max-width", SvgEncoder.EncodeToString(fixedWidth, new RasterOptions()));
    }

    private static Vector2 Center(PixelScene scene, string id) {
        (Vector2 min, Vector2 max) = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == id && part.Kind == ScenePartKind.Node));
        return (min + max) / 2;
    }
    private static PixelScene Arrange(string source) =>
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = DiagramTheme.Classic }));
    private static XElement Xml(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
    private static XElement Draw(string source) => Xml(Arrange(source));
}
