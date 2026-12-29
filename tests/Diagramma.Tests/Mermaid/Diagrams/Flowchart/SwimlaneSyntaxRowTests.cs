using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// `swimlane-beta` drawn as Mermaid 13.0.0 draws it in Edge (probed with diagram-flowchart 13.0.0 in classic and default,
/// verify-16): its statements, the lanes' palette slots, the lane of loose nodes, edge label tags, step badges and embedded
/// diagrams in a lane.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class SwimlaneSyntaxRowTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>TB and TD put the next rank under, BT over, LR right of and RL left of the one before; lanes run across the ranks.</summary>
    [Theory]
    [InlineData("swimlane-beta TB", 0, 1)]
    [InlineData("swimlane-beta TD", 0, 1)]
    [InlineData("swimlane-beta BT", 0, -1)]
    [InlineData("swimlane-beta LR", 1, 0)]
    [InlineData("swimlane-beta RL", -1, 0)]
    public void HeadersAndDirections_RunAsMermaid13Runs(string header, int x, int y) {
        PixelScene scene = Arrange(header + "\nsubgraph L1\nA --> B\nend\nsubgraph L2\nC\nend\nB --> C\n");
        Vector2 a = Center(scene, "A"), b = Center(scene, "B");
        Assert.Equal(x, MathF.Sign(MathF.Round(b.X - a.X)));
        Assert.Equal(y, MathF.Sign(MathF.Round(b.Y - a.Y)));
        (Vector2 l1, Vector2 l2) = (GroupCenter(scene, "L1"), GroupCenter(scene, "L2"));
        Assert.Equal(y != 0 ? 1 : 0, MathF.Sign(MathF.Round(l2.X - l1.X)));
        Assert.Equal(x != 0 ? 1 : 0, MathF.Sign(MathF.Round(l2.Y - l1.Y)));
    }

    /// <summary>
    /// accTitle and accDescr, `&amp;` chains, link kinds and their labels, classDef (default for every node but no lane), class,
    /// style on a node and on a lane, linkStyle by index and default with interpolate, and click with a link, href and callback.
    /// </summary>
    [Fact]
    public void Statements_AsMermaid13() {
        PixelScene scene = Arrange("swimlane-beta LR\naccTitle: Lane title\naccDescr: Lane description\nclassDef hot fill:#f96,stroke:#333\n"
            + "classDef default fill:#dfd\nsubgraph L1\nA:::hot --> B\nend\nsubgraph L2\nC & D\nend\nB --> C & D\nB -. note .-> A\nclass C hot\n"
            + "style D fill:#bbf,stroke:#f66,color:#900\nstyle L2 fill:#ffe\nlinkStyle 0 stroke:#f33,stroke-width:4px\nlinkStyle default interpolate basis\n"
            + "click A \"https://example.com\" \"tip\"\nclick B href \"https://example.org\" _blank\nclick C callback\n");
        XElement svg = Xml(scene);
        Assert.Equal("Lane title", svg.Element(Svg + "title")?.Value);
        Assert.Equal("Lane description", svg.Element(Svg + "desc")?.Value);
        ScenePart[] edges = [.. scene.Parts.Where(static part => part.Kind == ScenePartKind.Edge)];
        Assert.Equal(4, edges.Length);
        Assert.Contains(edges, static edge => edge.Text == "note");
        string[] fills = [.. svg.Descendants().Select(static e => (string?)e.Attribute("fill")).OfType<string>()];
        Assert.Equal(2, svg.Descendants(Svg + "rect").Count(static rect => (string?)rect.Attribute("fill") == "#ff9966"));
        Assert.Contains("#ddffdd", fills);
        Assert.Contains("#bbbbff", fills);
        Assert.Contains("#ffffee", fills);
        // classDef default styles the nodes, not the lanes: L1 keeps its palette slot.
        Assert.Contains("#fdf4ff", fills);
        Assert.Equal("#990000", (string?)svg.Descendants(Svg + "text").First(static text => text.Value == "D").Attribute("fill"));
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#ff3333");
        ScenePart Node(string id) => scene.Parts.First(part => part.Id == id && part.Kind == ScenePartKind.Node);
        Assert.Equal("https://example.com", Node("A").Link?.Url);
        Assert.Equal("tip", Node("A").Tooltip);
        Assert.Equal(("https://example.org", "_blank"), (Node("B").Link?.Url, Node("B").Link?.Target));
        Assert.Equal("callback", Assert.Single(Node("C").Callbacks).Name);
    }

    /// <summary>
    /// A lane takes the palette slot of its subgraph's place among every subgraph, nested ones included (render/lanes.ts
    /// drawLane `order`): with a subgraph nested in L1, L2 is the third slot.
    /// </summary>
    [Fact]
    public void LaneSlots_FollowEverySubgraphsOrder() {
        XElement svg = Xml(Arrange("swimlane-beta LR\nsubgraph L1\nsubgraph inner\nA --> B\nend\nend\nsubgraph L2\nC\nend\nB --> C\n"));
        string[] fills = [.. svg.Descendants(Svg + "rect").Select(static e => (string?)e.Attribute("fill")).OfType<string>()];
        // The lanes are drawn first, then what is nested in them.
        Assert.Equal(["#fdf4ff", "#fff7ed", "#f0fdfa"], fills.Where(static fill => fill is "#fdf4ff" or "#f0fdfa" or "#fff7ed").Distinct().ToArray());
    }

    /// <summary>
    /// Nodes in no subgraph sit in a lane the engine makes, drawn as a lane with no title in the slot after every subgraph's
    /// (render/lanes.ts makeLanes), in the classic themes in the cluster colours.
    /// </summary>
    [Fact]
    public void LooseNodes_HaveALaneOfTheirOwn() {
        const string Source = "swimlane-beta LR\nsubgraph L1\nA --> B\nend\nB --> C\nC --> D\n";
        PixelScene scene = Arrange(Source);
        XElement svg = Xml(scene);
        XElement made = svg.Descendants(Svg + "rect").First(static rect => (string?)rect.Attribute("fill") == "#f0fdfa");
        float top = float.Parse((string)made.Attribute("y")!, CultureInfo.InvariantCulture), height = float.Parse((string)made.Attribute("height")!, CultureInfo.InvariantCulture);
        Assert.InRange(Center(scene, "C").Y, top, top + height);
        Assert.InRange(Center(scene, "D").Y, top, top + height);
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#fdf4ff");
        XElement classic = Xml(Arrange(Source, DiagramTheme.Classic));
        Assert.Equal(2, classic.Descendants(Svg + "rect").Count(static rect => (string?)rect.Attribute("fill") == "#ffffde"));
    }

    /// <summary>An edge label is a tag bordered in its edge's stroke, as in a flowchart (render.ts drawEdgeLabel, D626).</summary>
    [Fact]
    public void EdgeLabels_AreTags() {
        XElement svg = Xml(Arrange("swimlane-beta LR\nsubgraph L1\nA -->|yes| B\nend\nsubgraph L2\nC\nend\nB -- no --> C\nlinkStyle 1 stroke:#ff0000\n"));
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("stroke") == "#ff0000" && rect.Attribute("rx") is not null);
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("stroke") == "#1f2240" && rect.Attribute("rx") is not null);
    }

    /// <summary>With stepNumbers, each step edge in lanes shows its number in a badge (render/step.ts), as in a flowchart.</summary>
    [Fact]
    public void StepNumbers_DrawTheirBadges() {
        XElement svg = Xml(Arrange("---\nconfig:\n  flowchart:\n    stepNumbers: true\n---\nswimlane-beta TB\nsubgraph L1\nA\nB\nend\nsubgraph L2\nC\nend\n"
            + "A e1@--> B\nB e2@--> C\ne1@{ step: 1 }\ne2@{ step: 2 }\n"));
        Assert.Equal(2, svg.Descendants(Svg + "circle").Count(static circle => (string?)circle.Attribute("r") == "9"));
        Assert.Contains(svg.Descendants(Svg + "text"), static text => text.Value == "1" && (string?)text.Attribute("font-size") == "11");
        Assert.Contains(svg.Descendants(Svg + "text"), static text => text.Value == "2" && (string?)text.Attribute("font-size") == "11");
    }

    /// <summary>An embedded diagram in lanes keeps its picture's size: the lanes are not narrowed into it.</summary>
    [Fact]
    public void EmbeddedDiagram_KeepsItsFrame() {
        PixelScene scene = Arrange("swimlane-beta LR\nsubgraph L1\nA --> B\nend\nmermaid emb[\"Inner pie\"] {\npie\n\"a\": 1\n\"b\": 2\n}\nB --> emb\n");
        (Vector2 min, Vector2 max) = scene.PartBounds(scene.Parts.ToList().FindIndex(static part => part.Id == "emb" && part.Kind == ScenePartKind.Node));
        Assert.True(max.X - min.X > 300, $"frame {max - min}");
        (int width, int height) = scene.GetSize();
        Assert.True(width >= max.X && height >= max.Y, $"{width}x{height}");
    }

    /// <summary>The title is the flowchart's: 18 px and not bold (render.ts placeTitle).</summary>
    [Fact]
    public void Title_IsTheFlowchartTitle() {
        XElement svg = Xml(Arrange("---\ntitle: Lanes\n---\nswimlane-beta LR\nsubgraph L1\nA\nend\n"));
        XElement title = svg.Descendants(Svg + "text").First(static text => text.Value == "Lanes");
        Assert.Equal("18", (string?)title.Attribute("font-size"));
        Assert.Null(title.Attribute("font-weight"));
    }

    /// <summary>
    /// flowchartEdgeLabelBackground and flowchartEdgeLabelColor paint the label tags, flowchartSymbolColor inks the fork bar and
    /// the stop circle, and flowchartEmbedFrameBkg fills an embedded diagram's frame, in lanes as in a flowchart.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThemeVariables_PaintTheLanesFlowchart(bool classic) {
        XElement svg = Xml(Arrange("---\nconfig:\n  themeVariables:\n    flowchartEdgeLabelBackground: '#ffcc00'\n    flowchartEdgeLabelColor: '#aa0000'\n"
            + "    flowchartSymbolColor: '#0000cc'\n    flowchartEmbedFrameBkg: '#ffddee'\n---\nswimlane-beta LR\nsubgraph L1\nA[Work]\nend\nsubgraph L2\n"
            + "F@{ shape: fork }\nX@{ shape: fr-circ }\nend\nA -->|label| F --> X\nmermaid emb[\"Inner\"] {\nflowchart TB\nP --> Q\n}\nX --> emb\n", classic ? DiagramTheme.Classic : null));
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#ffcc00");
        Assert.Equal("#aa0000", (string?)svg.Descendants(Svg + "text").First(static text => text.Value == "label").Attribute("fill"));
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#0000cc" || (string?)e.Attribute("stroke") == "#0000cc");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#ffddee");
    }

    /// <summary>
    /// subGraphTitleMargin, inheritDir and stepDuration leave a lanes drawing as it is, in 13.0.0 (the lane engine places the
    /// titles itself, a nested subgraph without a direction runs as the diagram does either way, and stepDuration times only the
    /// animation) and in Diagramma.
    /// </summary>
    [Theory]
    [InlineData("subGraphTitleMargin:\n      top: 30\n      bottom: 30")]
    [InlineData("inheritDir: true")]
    [InlineData("stepDuration: 3")]
    public void InertKeys_LeaveTheLanes(string setting) {
        const string Body = "swimlane-beta LR\nsubgraph L1\nsubgraph inner\nA e1@--> B\nend\nend\nsubgraph L2\nC\nend\nB --> C\ne1@{ step: 1 }\n";
        string plain = SvgEncoder.EncodeToString(Arrange(Body), new RasterOptions());
        Assert.Equal(plain, SvgEncoder.EncodeToString(Arrange("---\nconfig:\n  flowchart:\n    " + setting + "\n---\n" + Body), new RasterOptions()));
    }

    private const string TwoLanes = "subgraph L1\nA\nB\nend\nsubgraph L2\nC\nD\nend\nA --> C\nC --> B\nB --> D\n",
        FarLanes = "subgraph L1\nA\nend\nsubgraph L2\nB\nend\nsubgraph L3\nC\nend\nsubgraph L4\nD\nend\nA --> C\nA --> D\nD --> C\nA --> D\n",
        ChainLanes = "subgraph L1\nA\nend\nsubgraph L2\nB\nend\nsubgraph L3\nC\nend\nsubgraph L4\nD\nend\nsubgraph L5\nE\nend\nA --> E\nE --> B\nD --> A\nC --> B\n",
        EmptyLane = "subgraph L1\nA\nend\nsubgraph L2\nend\nsubgraph L3\nC\nend\nsubgraph L4\nD\nend\nA --> D\nD --> C\nA --> D\n",
        LooseCircle = "Z\nsubgraph L1\nA\nB\nend\nsubgraph L2\nC\nend\nZ --> C\nC --> A\nA --> B\nB --> Z\n",
        CrossLanes = "ignoreCrossLaneEdges: false", AutomaticOrder = "automaticLaneOrdering: true";

    /// <summary>
    /// The lanes engine's keys (core/src/layout/swimlane pipeline.ts): the nodes on each rank and the lanes across, as 13.0.0
    /// places them. <c>ignoreCrossLaneEdges: false</c> puts the ends of an edge between lanes on different ranks, and
    /// <c>automaticLaneOrdering</c> puts linked lanes beside each other, an empty lane staying after the one written before it.
    /// <c>optimizeRanksByCrossings</c> changes nothing there either: the ranks it would lower are already the lowest.
    /// </summary>
    [Theory]
    [InlineData(TwoLanes, "", "AC BD", "L1 L2")]
    [InlineData(TwoLanes, CrossLanes, "A C B D", "L1 L2")]
    [InlineData(TwoLanes, CrossLanes + "\n    optimizeRanksByCrossings: false", "A C B D", "L1 L2")]
    [InlineData(TwoLanes, "optimizeRanksByCrossings: false", "AC BD", "L1 L2")]
    [InlineData(FarLanes, CrossLanes, "AB D C", "L1 L2 L3 L4")]
    [InlineData(FarLanes, AutomaticOrder, "ABCD", "L2 L3 L1 L4")]
    [InlineData(ChainLanes, CrossLanes, "CD A E B", "L1 L2 L3 L4 L5")]
    [InlineData(ChainLanes, AutomaticOrder, "ABCDE", "L4 L1 L5 L2 L3")]
    [InlineData(ChainLanes, CrossLanes + "\n    " + AutomaticOrder, "CD A E B", "L4 L1 L5 L2 L3")]
    [InlineData(EmptyLane, AutomaticOrder, "ACD", "L1 L2 L4 L3")]
    [InlineData(LooseCircle, CrossLanes, "Z C A B", "L1 L2")]
    public void EngineKeys_PlaceNodesAndLanesAsMermaid13(string body, string key, string ranks, string lanes) {
        string config = key.Length == 0 ? "" : "---\nconfig:\n  swimlane:\n    " + key + "\n---\n";
        foreach (string source in (string[])[config + "swimlane-beta TB\n" + body, config.Replace("  swimlane:", "  layout: swimlane\n  swimlane:", StringComparison.Ordinal) + "flowchart TB\n" + body]) {
            if (key.Length == 0 && source.StartsWith("flowchart", StringComparison.Ordinal))
                continue;
            PixelScene scene = Arrange(source);
            string[] nodes = [.. scene.Parts.Where(static part => part.Kind == ScenePartKind.Node).Select(static part => part.Id!)];
            Assert.Equal(ranks, string.Join(' ', nodes.GroupBy(id => MathF.Round(Center(scene, id).Y)).OrderBy(static rank => rank.Key).Select(static rank => string.Concat(rank.Order(StringComparer.Ordinal)))));
            string[] groups = [.. scene.Parts.Where(static part => part.Kind == ScenePartKind.Group).Select(static part => part.Id!)];
            Assert.Equal(lanes, string.Join(' ', groups.OrderBy(id => GroupCenter(scene, id).X)));
        }
    }

    /// <summary>The engine reads the same keys for another graph type that picks it, as 13.0.0 places this state diagram.</summary>
    [Theory]
    [InlineData("ignoreCrossLaneEdges: true", "ACDE B", "L1 L2 L3 L4")]
    [InlineData(CrossLanes, "AC E BD", "L1 L2 L3 L4")]
    [InlineData(AutomaticOrder, "ACDE B", "L3 L1 L4 L2")]
    public void EngineKeys_ReachOtherGraphTypes(string key, string ranks, string lanes) {
        PixelScene scene = Arrange("---\nconfig:\n  layout: swimlane\n  swimlane:\n    " + key + "\n---\nstateDiagram-v2\nstate L1 {\nA\nB\n}\nstate L2 {\nC\n}\n"
            + "state L3 {\nD\n}\nstate L4 {\nE\n}\nA --> E\nE --> B\nA --> D\nE --> D\nC --> E\n");
        string[] nodes = [.. scene.Parts.Where(static part => part.Kind == ScenePartKind.Node).Select(static part => part.Id!)];
        Assert.Equal(ranks, string.Join(' ', nodes.GroupBy(id => MathF.Round(Center(scene, id).Y)).OrderBy(static rank => rank.Key).Select(static rank => string.Concat(rank.Order(StringComparer.Ordinal)))));
        string[] groups = [.. scene.Parts.Where(static part => part.Kind == ScenePartKind.Group).Select(static part => part.Id!)];
        Assert.Equal(lanes, string.Join(' ', groups.OrderBy(id => GroupCenter(scene, id).X)));
    }

    private static Vector2 Center(PixelScene scene, string id) {
        (Vector2 min, Vector2 max) = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == id && part.Kind == ScenePartKind.Node));
        return (min + max) / 2;
    }
    private static Vector2 GroupCenter(PixelScene scene, string id) {
        (Vector2 min, Vector2 max) = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == id && part.Kind == ScenePartKind.Group));
        return (min + max) / 2;
    }
    private static PixelScene Arrange(string source, DiagramTheme? theme = null) =>
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = theme ?? DiagramTheme.Mermaid13 }));
    private static XElement Xml(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
}
