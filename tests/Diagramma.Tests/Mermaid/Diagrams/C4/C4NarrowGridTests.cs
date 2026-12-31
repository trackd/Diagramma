using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4NarrowGridTests {
    private const string Nodes = "Person(user, \"Customer\")\nSystem(web, \"Web application\")\nSystem(api, \"API service\")\nSystemDb(db, \"Database\")";
    private const string Body = "C4Context\n" + Nodes + "\nRel(user, web, \"Uses\")\nRel(web, api, \"Calls\")\nRel(api, db, \"Reads\")";
    private const string Nested = "C4Container\nSystem_Boundary(front, \"Frontend\") {\nContainer(web, \"Web\", \"HTML\")\nContainer(admin, \"Admin\", \"HTML\")\n}\nSystem_Boundary(back, \"Backend\") {\nContainer(api, \"API\", \"C#\")\nContainerDb(db, \"Database\", \"SQL\")\n}\nRel(web, api, \"Calls\")\nRel(api, db, \"Reads\")";

    [Theory]
    [InlineData(false, "\n")]
    [InlineData(true, "\n")]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\r\n")]
    public void DefaultGridRows_KeepFourShapesInARowWhateverTheHint(bool modern, string newline) {
        // Mermaid 13 always fills c4ShapeInRow (4) shapes a row (diagram-c4 layout/grid.ts) and scales the drawing to the page.
        string source = Grid(Body).Replace("\n", newline, StringComparison.Ordinal);
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 300);
        Assert.Equal(Svg(baseline.Scene), Svg(actual.Scene));
        for (int i = 1; i < actual.Graph.Boxes.Count; i++) {
            Assert.True(actual.Graph.Graph.Items[i].Left > actual.Graph.Graph.Items[i - 1].Right);
            Assert.True(actual.Graph.Graph.Items[i].Top < actual.Graph.Graph.Items[i - 1].Bottom);
        }
        AssertNoNodeOverlap(actual.Scene);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedBoundaries_KeepTwoInARowWithTheirContentsContained(bool modern) {
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(Grid(Nested), modern, null);
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(Grid(Nested), modern, 300);
        Assert.Equal(Svg(baseline.Scene), Svg(actual.Scene));
        LayeredGraph.Item front = actual.Graph.Graph.Items[Index(actual.Graph, "front")];
        LayeredGraph.Item back = actual.Graph.Graph.Items[Index(actual.Graph, "back")];
        Assert.True(back.Left > front.Right);
        Assert.Equal(front.Top, back.Top, 0.01f);
        for (int i = 0; i < actual.Graph.Graph.Items.Length; i++) {
            LayeredGraph.Item item = actual.Graph.Graph.Items[i];
            if (item.Parent < 0)
                continue;
            LayeredGraph.Item parent = actual.Graph.Graph.Items[item.Parent];
            Assert.InRange(item.Left, parent.Left - 0.01f, parent.Right);
            Assert.InRange(item.Right, parent.Left, parent.Right + 0.01f);
            Assert.InRange(item.Top, parent.Top - 0.01f, parent.Bottom);
            Assert.InRange(item.Bottom, parent.Top, parent.Bottom + 0.01f);
        }
        AssertNoNodeOverlap(actual.Scene);
        for (int i = 0; i < actual.Graph.Graph.Edges.Length; i++) {
            LayeredGraph.Edge edge = actual.Graph.Graph.Edges[i];
            Vector2[] route = actual.Graph.Drawn[i].Route;
            for (int node = 0; node < actual.Graph.Graph.Items.Length; node++) {
                LayeredGraph.Item item = actual.Graph.Graph.Items[node];
                if (item.Kind != LayeredGraph.ItemKind.Node || node == edge.From || node == edge.To)
                    continue;
                for (int segment = 1; segment < route.Length; segment++) {
                    Vector2 a = route[segment - 1], b = route[segment];
                    Assert.True(MathF.Max(a.X, b.X) <= item.Left || MathF.Min(a.X, b.X) >= item.Right
                        || MathF.Max(a.Y, b.Y) <= item.Top || MathF.Min(a.Y, b.Y) >= item.Bottom,
                        "A relationship crosses an unrelated node.");
                }
            }
        }
    }

    [Theory]
    [InlineData(false, "macro")]
    [InlineData(true, "macro")]
    [InlineData(false, "config")]
    [InlineData(true, "config")]
    public void ExplicitRowCounts_RetainTheirOriginalPlacement(bool modern, string form) {
        string source = form == "macro" ? Grid(Body + "\nUpdateLayoutConfig(2, 1)")
            : "%%{init:{'c4':{'c4ShapeInRow':2,'c4BoundaryInRow':1}}}%%\n" + Body;
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 100);
        Assert.Equal(Svg(baseline.Scene), Svg(actual.Scene));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void PartialRowSettings_ChangeOnlyTheAuthoredCategory(bool modern, bool shapesAuthored) {
        string setting = shapesAuthored ? "$c4ShapeInRow=\"1\"" : "$c4BoundaryInRow=\"1\"";
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(Grid(Nested + "\nUpdateLayoutConfig(" + setting + ")"), modern, 300);
        LayeredGraph.Item a = actual.Graph.Graph.Items[Index(actual.Graph, "front")];
        LayeredGraph.Item b = actual.Graph.Graph.Items[Index(actual.Graph, "back")];
        LayeredGraph.Item first = actual.Graph.Graph.Items[Index(actual.Graph, "web")];
        LayeredGraph.Item second = actual.Graph.Graph.Items[Index(actual.Graph, "admin")];
        if (shapesAuthored) {
            Assert.True(second.Top > first.Bottom);
            Assert.True(b.Left > a.Right);
        }
        else {
            Assert.True(b.Top > a.Bottom);
            Assert.True(second.Left > first.Right);
            Assert.Equal(first.Y, second.Y);
        }
        AssertNoNodeOverlap(actual.Scene);
    }

    [Theory]
    [InlineData(false, -75)]
    [InlineData(true, -75)]
    [InlineData(false, 75)]
    [InlineData(true, 75)]
    public void AuthoredRowIndent_MovesTheSecondRowIn(bool modern, int indent) {
        string source = "%%{init:{'c4':{'nextLinePaddingX':" + indent + "}}}%%\n" + Body.Replace("\nRel(", "\nSystem(fifth, \"Fifth\")\nRel(", StringComparison.Ordinal);
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 300);
        LayeredGraph.Item first = actual.Graph.Graph.Items[0];
        LayeredGraph.Item fifth = actual.Graph.Graph.Items[Index(actual.Graph, "fifth")];
        Assert.InRange(fifth.Left - first.Left, indent - 0.01f, indent + 0.01f);
        Assert.True(fifth.Top > first.Bottom);
        AssertNoNodeOverlap(actual.Scene);
    }

    [Theory]
    [InlineData(false, "LR")]
    [InlineData(true, "LR")]
    [InlineData(false, "RL")]
    [InlineData(true, "RL")]
    public void HorizontalDirections_RetainTheirOriginalArrangement(bool modern, string direction) {
        string source = Grid("C4Context\ndirection " + direction + "\n" + Nodes);
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 100);
        Assert.Equal(Svg(baseline.Scene), Svg(actual.Scene));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredShapeMargin_IsTheBoundaryPadding(bool modern) {
        string source = "%%{init:{'c4':{'c4ShapeMargin':60}}}%%\n" + Nested;
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 300);
        LayeredGraph.Item parent = actual.Graph.Graph.Items[Index(actual.Graph, "front")];
        LayeredGraph.Item child = actual.Graph.Graph.Items[Index(actual.Graph, "web")];
        LayeredGraph.Item admin = actual.Graph.Graph.Items[Index(actual.Graph, "admin")];
        Assert.InRange(child.Left - parent.Left, 59.99f, 60.01f);
        Assert.True(admin.Left > child.Right);
        AssertNoNodeOverlap(actual.Scene);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactDefaultGaps_KeepRelationshipLabelsOutsideNodes(bool modern) {
        string source = Grid("C4Context\nSystem(a, \"First\")\nSystem(b, \"Second\")\nRel(a, b, \"Sends a carefully described request to the next service\")");
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 300);
        LayeredGraph.Edge edge = actual.Graph.Graph.Edges[0];
        Vector2 half = new(edge.LabelWidth / 2, edge.LabelHeight / 2);
        foreach (LayeredGraph.Item item in actual.Graph.Graph.Items) {
            Assert.True(edge.Label.X + half.X <= item.Left || edge.Label.X - half.X >= item.Right
                || edge.Label.Y + half.Y <= item.Top || edge.Label.Y - half.Y >= item.Bottom);
        }
        Assert.True(edge.LabelHeight > 0);
        AssertNoNodeOverlap(actual.Scene);
    }

    [Theory]
    [InlineData(false, "Rel_R")]
    [InlineData(true, "Rel_R")]
    [InlineData(false, "Rel_L")]
    [InlineData(true, "Rel_L")]
    [InlineData(false, "Rel_U")]
    [InlineData(true, "Rel_U")]
    [InlineData(false, "Rel_D")]
    [InlineData(true, "Rel_D")]
    public void DirectionalRelationships_RetainTheirAuthoredLayout(bool modern, string relation) {
        string source = Grid("C4Context\n" + Nodes + "\n" + relation + "(user, web, \"Uses\")");
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 100);
        Assert.Equal(Svg(baseline.Scene), Svg(actual.Scene));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GenerousBudget_KeepsTheOriginalGridDrawing(bool modern) {
        foreach (string source in new[] { Body, Nested }) {
            (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(Grid(source), modern, null);
            (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(Grid(source), modern, 10000);
            Assert.Equal(Svg(baseline.Scene), Svg(actual.Scene));
        }
    }

    [Fact]
    public void ClassicTheme_TakesTheSameGridAsMermaid13() {
        // The theme picks colours and fonts; the rows are Mermaid 13's under every theme.
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) classic = Render(Body, false, 100);
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) modern = Render(Body, true, 100);
        for (int i = 1; i < classic.Graph.Boxes.Count; i++) {
            Assert.True(classic.Graph.Graph.Items[i].Left > classic.Graph.Graph.Items[i - 1].Right);
            Assert.True(modern.Graph.Graph.Items[i].Left > modern.Graph.Graph.Items[i - 1].Right);
        }
        Assert.Equal(modern.Scene.Parts.Count, classic.Scene.Parts.Count);
        AssertNoNodeOverlap(classic.Scene);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TinyHints_KeepAllDataAndAllowIntrinsicOverflow(bool modern) {
        (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(Grid(Body), modern, 0.5f);
        Assert.True(actual.Size.X > 0.5f);
        Assert.Equal(4, actual.Graph.Boxes.Count);
        Assert.Equal(3, actual.Scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        AssertNoNodeOverlap(actual.Scene);
    }

    [Fact]
    public void GenerousHint_DoesNotAddGridArrangementAllocations() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        var original = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelLayoutOptions hinted = original with { Width = 10000 };
        PixelScene? last = OrNull.Arrange(document, original);
        long baseline = Allocations.Measure(() => last = OrNull.Arrange(document, original));
        long actual = Allocations.Measure(() => last = OrNull.Arrange(document, hinted));
        Assert.Equal(baseline, actual);
        Assert.Equal(7, last!.Parts.Count);
    }

    private static string Grid(string source) => "%%{init:{'c4':{'diagramMarginX':50}}}%%\n" + source;
    private static int Index(PixelGraph graph, string id) => Enumerable.Range(0, graph.Boxes.Count).Single(i => graph.Boxes[i].Id == id);
    private static string Svg(PixelScene scene) => SvgEncoder.EncodeToString(scene, new RasterOptions());
    private static (string Value, float Size, string Family, LabelDecoration Decoration)[] Labels(PixelSceneBuilder builder) =>
        builder.Labels.Select(label => (label.Value, label.FontSize, label.FontFamily, label.Decoration)).ToArray();

    private static (PixelGraph Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) Render(string source, bool modern, float? width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = width,
        });
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, options, ref title));
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, title, keep: true);
        PixelScene scene = builder.Build(size.X, size.Y, theme: options.Theme);
        Assert.Empty(document.Diagnostics.ToArray());
        return (graph, scene, builder, size);
    }

    private static void AssertNoNodeOverlap(PixelScene scene) {
        int[] nodes = Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Node).ToArray();
        for (int i = 0; i < nodes.Length; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(nodes[i]);
            Assert.Equal(nodes[i], scene.HitTest((min + max) / 2, 0));
            for (int j = i + 1; j < nodes.Length; j++) {
                (Vector2 otherMin, Vector2 otherMax) = scene.PartBounds(nodes[j]);
                Assert.True(max.X <= otherMin.X || otherMax.X <= min.X || max.Y <= otherMin.Y || otherMax.Y <= min.Y);
            }
        }
    }
}
