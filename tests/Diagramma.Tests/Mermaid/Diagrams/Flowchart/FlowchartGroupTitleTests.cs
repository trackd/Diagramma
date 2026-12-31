using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>Mermaid 13's <c>groupTitlePosition</c>, <c>flowchart.inheritDir</c> and <c>flowchart.subGraphTitleMargin</c>.</summary>
public sealed class FlowchartGroupTitleTests {
    private const string Group = "flowchart TD\nsubgraph S[Payments]\nA[Charge card]\nend";
    private const string Flow = "agentflow-beta TB\nflow S[\"Payments\"]\na[\"Charge card\"]\nend";

    private static (MermaidDocument Document, FlowchartPixelLayout Arranger) Arrange(string source) {
        MermaidDocument document = SceneParser.Parse(source);
        Assert.True(FlowchartPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true, out _, out _, out FlowchartPixelLayout? layout));
        return (document, layout);
    }

    /// <summary>The frame's bounds and its title's center, in the drawing.</summary>
    private static (Vector2 Min, Vector2 Max, Vector2 Title, Vector2 Text) Frame(FlowchartPixelLayout layout) {
        FlowchartPixelLayout.Box box = layout.Boxes.Single(static box => box.IsCluster);
        Vector2 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        foreach (Vector2 point in box.Outline)
            (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
        return (min, max, box.LabelCenter, box.Text.Size);
    }

    private static string Yaml(string config, string body) => "---\nconfig:\n" + config + "\n---\n" + body;

    [Theory]
    [InlineData("top-left", -1, false)]
    [InlineData("top-center", 0, false)]
    [InlineData("top-right", 1, false)]
    [InlineData("bottom-left", -1, true)]
    [InlineData("bottom-center", 0, true)]
    [InlineData("bottom-right", 1, true)]
    public void GroupTitlePosition_PlacesTheSubgraphTitle(string place, int side, bool low) {
        (MermaidDocument? document, FlowchartPixelLayout? layout) = Arrange(Yaml("  groupTitlePosition: " + place, Group));
        Assert.Empty(document.Diagnostics.ToArray());
        (Vector2 min, Vector2 max, Vector2 title, Vector2 text) = Frame(layout);
        float middle = (min.X + max.X) / 2;
        // In the middle, or the side padding (20 px) in from the side named.
        float expected = side == 0 ? middle : side < 0 ? min.X + 20 + (text.X / 2) : max.X - 20 - (text.X / 2);
        Assert.Equal(expected, title.X, 2);
        Assert.Equal(low, title.Y > (min.Y + max.Y) / 2);
        // The title stays inside its frame, clear of the node.
        Assert.InRange(title.Y - (text.Y / 2), min.Y, max.Y);
        Assert.InRange(title.Y + (text.Y / 2), min.Y, max.Y);
    }

    [Fact]
    public void GroupTitlePosition_TypeKeyThenTopLevelThenOwnValue() {
        (MermaidDocument _, FlowchartPixelLayout? typed) = Arrange(Yaml("  groupTitlePosition: top-left\n  flowchart:\n    groupTitlePosition: top-right", Group));
        (Vector2 min, Vector2 max, Vector2 title, Vector2 _) = Frame(typed);
        Assert.True(title.X > (min.X + max.X) / 2);
        // A subgraph's own `titlePosition` wins over the configuration's.
        (MermaidDocument? document, FlowchartPixelLayout? own) = Arrange(Yaml("  groupTitlePosition: top-left", Group + "\nS@{ titlePosition: bottom-center }"));
        Assert.Empty(document.Diagnostics.ToArray());
        (min, max, title, _) = Frame(own);
        Assert.Equal((min.X + max.X) / 2, title.X, 2);
        Assert.True(title.Y > (min.Y + max.Y) / 2);
    }

    [Fact]
    public void GroupTitlePosition_IgnoresAValueThatIsNotAPlaceWithAWarning() {
        (MermaidDocument? document, FlowchartPixelLayout? layout) = Arrange(Yaml("  groupTitlePosition: top-left\n  flowchart:\n    groupTitlePosition: middle", Group + "\nS@{ titlePosition: sideways }"));
        Assert.Equal(2, document.Diagnostics.ToArray().Count(static d => d.Code == DiagnosticCode.NotRendered && d.Severity == DiagnosticSeverity.Warning));
        // The next level applies: the top-level key.
        (Vector2 min, Vector2 max, Vector2 title, Vector2 _) = Frame(layout);
        Assert.True(title.X < (min.X + max.X) / 2);
        Assert.True(title.Y < (min.Y + max.Y) / 2);
    }

    [Fact]
    public void GroupTitlePosition_AgentflowTakesTopPlacesOnly() {
        (MermaidDocument? document, FlowchartPixelLayout? layout) = Arrange(Yaml("  agentflow:\n    groupTitlePosition: top-right", Flow));
        Assert.Empty(document.Diagnostics.ToArray());
        (Vector2 min, Vector2 max, Vector2 title, Vector2 _) = Frame(layout);
        Assert.True(title.X > (min.X + max.X) / 2);
        (MermaidDocument? ignored, FlowchartPixelLayout? kept) = Arrange(Yaml("  groupTitlePosition: bottom-left", Flow));
        Assert.Single(ignored.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.NotRendered);
        (min, max, title, _) = Frame(kept);
        Assert.Equal((min.X + max.X) / 2, title.X, 2);
        Assert.True(title.Y < (min.Y + max.Y) / 2);
    }

    [Fact]
    public void GroupTitlePosition_AutoTakesTheFirstTopPlaceNoRouteRunsThrough() {
        (MermaidDocument _, FlowchartPixelLayout? layout) = Arrange(Yaml("  groupTitlePosition: auto", Group));
        (Vector2 min, Vector2 max, Vector2 title, Vector2 _) = Frame(layout);
        Assert.True(title.X < (min.X + max.X) / 2);
        Assert.True(title.Y < (min.Y + max.Y) / 2);
    }

    /// <summary>A line through the title at every top place sends an <c>auto</c> title to the bottom, in a frame of the same size, and nothing is reported twice.</summary>
    [Theory]
    [InlineData("Returns that come back to the counter", true)] // fills its frame
    [InlineData("Shipping and returns", true)]
    [InlineData("Go", false)] // clear at the left
    public void GroupTitlePosition_AutoGoesToTheBottomWhenALineCrossesEveryTopPlace(string title, bool low) {
        string body = "flowchart TD\nDesk --> Take[Take it back]\nsubgraph S[" + title + "]\nTake\nend\nS@{ nothing: 1 }";
        (MermaidDocument? document, FlowchartPixelLayout? layout) = Arrange(Yaml("  groupTitlePosition: auto", body));
        (MermaidDocument? plainDocument, FlowchartPixelLayout? plain) = Arrange(body);
        (Vector2 min, Vector2 max, Vector2 center, Vector2 _) = Frame(layout);
        Assert.Equal(low, center.Y > (min.Y + max.Y) / 2);
        (Vector2 Min, Vector2 Max, Vector2 Title, Vector2 Text) before = Frame(plain);
        Assert.Equal(before.Max.Y - before.Min.Y, max.Y - min.Y, 2);
        Assert.Equal(plainDocument.Diagnostics.Length, document.Diagnostics.Length);
        Assert.NotEmpty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void TitleCrossings_SegmentsThatMissTheBoxDoNotCount() {
        Vector2 min = new(0, 0), max = new(10, 10);
        Assert.True(PixelRoutes.Meets(new(-5, 5), new(15, 5), min, max, edges: false));
        Assert.True(PixelRoutes.Meets(new(5, -5), new(5, 2), min, max, edges: false));
        Assert.False(PixelRoutes.Meets(new(-5, 15), new(15, 15), min, max, edges: false));
        Assert.False(PixelRoutes.Meets(new(11, -5), new(20, 5), min, max, edges: false));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InheritDir_NestedSubgraphTakesTheDiagramDirectionRatherThanItsParents(bool inherit) {
        const string body = "flowchart TB\nsubgraph P\ndirection LR\nsubgraph C\na --> b\nend\nend";
        (MermaidDocument? document, FlowchartPixelLayout? layout) = Arrange(Yaml("  flowchart:\n    inheritDir: " + (inherit ? "true" : "false"), body));
        Assert.Empty(document.Diagnostics.ToArray());
        int a = layout.Boxes.ToList().FindIndex(static box => box.Label == "a"), b = layout.Boxes.ToList().FindIndex(static box => box.Label == "b");
        Vector2 from = layout.Graph.Items[a].Center, to = layout.Graph.Items[b].Center;
        // Without the key C follows P (left to right); with it, the diagram (top to bottom).
        Assert.Equal(inherit, to.Y > from.Y + 1);
        Assert.Equal(!inherit, to.X > from.X + 1);
    }

    [Fact]
    public void SubGraphTitleMargin_FlowchartReadsTheTopOnly() {
        (MermaidDocument _, FlowchartPixelLayout? plain) = Arrange(Group);
        (MermaidDocument? document, FlowchartPixelLayout? spaced) = Arrange(Yaml("  flowchart:\n    subGraphTitleMargin:\n      top: 20\n      bottom: 30", Group));
        Assert.Empty(document.Diagnostics.ToArray());
        (Vector2 Min, Vector2 Max, Vector2 Title, Vector2 Text) before = Frame(plain);
        (Vector2 Min, Vector2 Max, Vector2 Title, Vector2 Text) after = Frame(spaced);
        Assert.Equal(20, after.Max.Y - after.Min.Y - (before.Max.Y - before.Min.Y), 2);
        Assert.Equal(20, after.Title.Y - after.Min.Y - (before.Title.Y - before.Min.Y), 2);
    }

    [Fact]
    public void SubGraphTitleMargin_AgentflowReadsBothSides() {
        (MermaidDocument _, FlowchartPixelLayout? plain) = Arrange(Flow);
        (MermaidDocument? document, FlowchartPixelLayout? spaced) = Arrange(Yaml("  flowchart:\n    subGraphTitleMargin:\n      top: 10\n      bottom: 20", Flow));
        Assert.Empty(document.Diagnostics.ToArray());
        (Vector2 Min, Vector2 Max, Vector2 Title, Vector2 Text) before = Frame(plain);
        (Vector2 Min, Vector2 Max, Vector2 Title, Vector2 Text) after = Frame(spaced);
        Assert.Equal(30, after.Max.Y - after.Min.Y - (before.Max.Y - before.Min.Y), 2);
        Assert.Equal(10, after.Title.Y - after.Min.Y - (before.Title.Y - before.Min.Y), 2);
    }

    [Fact]
    public void SubGraphTitleMargin_IgnoresANegativeSideWithAWarning() {
        (MermaidDocument? document, FlowchartPixelLayout _) = Arrange("%%{init: {\"flowchart\": {\"subGraphTitleMargin\": {\"top\": -4}}}}%%\n" + Group);
        Assert.Single(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.NotRendered);
    }

    /// <summary>A title that a line crosses gets a backing in the frame's colour; one without text has nothing to back, and the line is whole.</summary>
    [Theory]
    [InlineData("flowchart TD\nA --> B\nsubgraph S[\" \"]\nB\nend", 4)]
    [InlineData("agentflow-beta\nglobal\nA\nend\nflow\nA --> B\nend", 4)]
    [InlineData("flowchart TD\nA --> B\nsubgraph S[A title as wide as its frame is]\nB\nend", 5)]
    public void ACrossedTitle_IsBackedOnlyWhereItHasText(string source, int rectangles) {
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(SceneParser.Parse(source), options));
        // The canvas, two boxes and the frame, and the backing.
        Assert.Equal(rectangles, new ImageRenderer().RenderSvg(scene).Split("<rect ").Length - 1);
    }
}
