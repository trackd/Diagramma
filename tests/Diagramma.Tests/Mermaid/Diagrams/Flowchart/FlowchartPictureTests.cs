using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>What the drawings beside Mermaid 13.0.0's showed: palette order, classes every node has and a turned title's runs.</summary>
public sealed class FlowchartPictureTests {
    private static FlowchartPixelLayout Arrange(string source) {
        MermaidDocument document = SceneParser.Parse(source);
        Assert.True(FlowchartPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true, out _, out _, out var layout));
        return layout;
    }

    /// <summary>Slots go to a subgraph before those in it and to siblings in the order of their ends, whatever order the source opens them in.</summary>
    [Theory]
    [InlineData("subgraph O\nA\nend\nsubgraph B\nc\nend\nsubgraph A\na\nB\nend", "O A B")] // each put in the next
    [InlineData("subgraph O\nsubgraph A\na\nend\nsubgraph B\nb\nend\nend\nsubgraph C\nc\nend", "O A B C")]
    [InlineData("subgraph A\na\nend\nsubgraph B\nb\nend\nsubgraph A\nx\nend", "A B")] // opened again
    [InlineData("subgraph B\nb\nend\nsubgraph C\nc\nend\nsubgraph O\nC\nend", "B O C")]
    public void PaletteSlots_FollowTheNestingInClosingOrder(string body, string order) {
        FlowchartPixelLayout layout = Arrange("flowchart TB\n" + body);
        int slot = 0;
        foreach (string id in order.Split(' ')) {
            SceneStyle expected = DiagramTheme.Default.ClusterSlot(slot++, default, out _);
            Assert.Equal(expected.Stroke.Paint, layout.Boxes.Single(box => box.IsCluster && box.Label == id).Stroke);
        }
    }

    [Fact]
    public void PaletteSlots_OfLanesCountTheSubgraphsInThem() {
        FlowchartPixelLayout layout = Arrange("swimlane-beta LR\nsubgraph One\nsubgraph In\na\nend\nend\nsubgraph Two\nb\nend\na --> b");
        Assert.Equal(DiagramTheme.Default.ClusterSlot(2, default, out _).Stroke.Paint, layout.Boxes.Single(static box => box.Label == "Two").Stroke);
    }

    [Theory]
    [InlineData("classDef node fill:#123456", 0x123456, 0x123456)]
    [InlineData("classDef default fill:#654321\nclassDef node fill:#123456", 0x123456, 0x123456)]
    [InlineData("classDef node fill:#123456\nclassDef own fill:#abcdef\nclass A own", 0xabcdef, 0x123456)]
    public void ClassNamedNode_CountsForEveryNode(string classes, int first, int second) {
        FlowchartPixelLayout layout = Arrange("flowchart TD\nsubgraph S\nA --> B\nend\n" + classes);
        Assert.Equal(first, layout.Boxes.Single(static box => box.Label == "A").Fill);
        Assert.Equal(second, layout.Boxes.Single(static box => box.Label == "B").Fill);
        Assert.NotEqual(0x123456, layout.Boxes.Single(static box => box.IsCluster).Fill);
    }

    /// <summary>A fork bar lies across the flow it is in: that of the innermost subgraph with a direction, else the chart's.</summary>
    [Theory]
    [InlineData("LR", "", false)]
    [InlineData("TB", "", true)]
    [InlineData("LR", "direction TB", true)]
    [InlineData("TB", "direction RL", false)]
    [InlineData("LR", "direction BT\nsubgraph In", true)]
    public void ForkBar_LiesAcrossItsOwnFlow(string chart, string inside, bool level) {
        FlowchartPixelLayout layout = Arrange($"flowchart {chart}\nsubgraph S\n{inside}\na --> f@{{ shape: fork }} --> b\nend{(inside.Contains("subgraph", StringComparison.Ordinal) ? "\nend" : "")}");
        var outline = layout.Boxes.Single(static box => box.Shape == Diagramma.Rendering.ShapeKind.ForkState).Outline;
        Assert.Equal(level, outline.Max(static p => p.X) - outline.Min(static p => p.X) > outline.Max(static p => p.Y) - outline.Min(static p => p.Y));
    }

    [Fact]
    public void LaneTitle_TurnedKeepsItsBoldAndItalicRuns() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("swimlane-beta LR\nsubgraph s [\"`*Slow* **bold** lane`\"]\nA\nend", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] texts = [.. XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(static x => x.Name.LocalName == "text" && x.Attribute("transform") is not null)];
        Assert.Equal("Slow bold lane", string.Concat(texts.OrderByDescending(static x => (float)x.Attribute("y")!).Select(static x => x.Value)));
        Assert.Contains(texts, static x => x.Value.Trim() == "bold" && x.ToString().Contains("bold\"", StringComparison.Ordinal));
        Assert.Contains(texts, static x => x.Value.Trim() == "Slow" && x.ToString().Contains("italic", StringComparison.Ordinal));
        Assert.All(texts, static x => Assert.StartsWith("rotate(-90", (string)x.Attribute("transform")!, StringComparison.Ordinal));
    }
}
