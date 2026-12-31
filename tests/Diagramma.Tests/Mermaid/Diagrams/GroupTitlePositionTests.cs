using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams;

/// <summary>
/// Mermaid 13's <c>groupTitlePosition</c> for class namespaces, ER groups and state composites (diagram-class, diagram-er and
/// diagram-state layout/prepare.ts): the type's key, then the top-level one; state takes top places only.
/// </summary>
public sealed class GroupTitlePositionTests {
    // A title well inside its frame: with Arimo's bold advances the frame round "Charge" is barely wider than "Payments".
    private const string Class = "classDiagram\nnamespace Pay {\nclass Charge\n}";
    private const string Er = "erDiagram\nsubgraph G [Payments]\nCHARGE\nend";
    private const string State = "stateDiagram-v2\nstate Payments {\nCharge\n}";

    private static string Yaml(string config, string body) => "---\nconfig:\n" + config + "\n---\n" + body;

    private static (MermaidDocument Document, PixelGraph Graph) Arrange(string source, GraphEngine engine = GraphEngine.Default) {
        MermaidDocument document = SceneParser.Parse(source);
        var options = new LayoutSettings { Theme = DiagramTheme.Default, Engine = engine };
        PixelGraph? graph = source.Contains("classDiagram", StringComparison.Ordinal) ? ClassLayout.Arrange(document, options)
            : source.Contains("erDiagram", StringComparison.Ordinal) ? EntityLayout.Arrange(document, options)
            : StateLayout.Arrange(document, options);
        Assert.NotNull(graph);
        graph.Draw(new PixelSceneBuilder(), null, keep: true);
        return (document, graph);
    }

    /// <summary>The titled frame's bounds and its title's center and size.</summary>
    private static (Vector2 Min, Vector2 Max, Vector2 Title, Vector2 Text) Frame(PixelGraph graph) {
        PixelGraph.Box box = graph.Boxes.Single(static box => box.IsCluster && box.Label.Length > 0);
        Vector2 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        foreach (Vector2 point in box.Outline)
            (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
        return (min, max, box.LabelCenter, box.Text.Size);
    }

    [Theory]
    [InlineData(Class, "class", "top-left", -1, false)]
    [InlineData(Class, "class", "top-right", 1, false)]
    [InlineData(Class, "class", "bottom-center", 0, true)]
    [InlineData(Class, "class", "bottom-right", 1, true)]
    [InlineData(Er, "er", "top-left", -1, false)]
    [InlineData(Er, "er", "bottom-left", -1, true)]
    [InlineData(Er, "er", "bottom-center", 0, true)]
    [InlineData(State, "state", "top-left", -1, false)]
    [InlineData(State, "state", "top-center", 0, false)]
    [InlineData(State, "state", "top-right", 1, false)]
    public void TypeKey_PlacesTheTitle(string body, string section, string place, int side, bool low) {
        (MermaidDocument? document, PixelGraph? graph) = Arrange(Yaml("  " + section + ":\n    groupTitlePosition: " + place, body));
        Assert.Empty(document.Diagnostics.ToArray());
        (Vector2 min, Vector2 max, Vector2 title, Vector2 text) = Frame(graph);
        float middle = (min.X + max.X) / 2;
        if (side == 0)
            Assert.Equal(middle, title.X, 1);
        else
            Assert.True(side < 0 ? title.X < middle - 1 : title.X > middle + 1, $"{title.X} against {middle}");
        Assert.Equal(low, title.Y > (min.Y + max.Y) / 2);
        Assert.InRange(title.Y - (text.Y / 2), min.Y, max.Y);
        Assert.InRange(title.Y + (text.Y / 2), min.Y, max.Y);
        Assert.InRange(title.X - (text.X / 2), min.X, max.X);
        Assert.InRange(title.X + (text.X / 2), min.X, max.X);
    }

    // 13.0.0 core/src/layout/compass/compass.ts groupBox: 10 px in from the frame's left and 6 px under its top, in every type.
    [Theory]
    [InlineData(Class)]
    [InlineData(Er)]
    [InlineData(State)]
    public void Compass_PutsTheTitleAtTheLeft(string body) {
        (MermaidDocument _, PixelGraph? graph) = Arrange(body, GraphEngine.Compass);
        (Vector2 min, Vector2 _, Vector2 title, Vector2 text) = Frame(graph);
        Assert.Equal(10, title.X - (text.X / 2) - min.X, 0.01f);
        Assert.Equal(6, title.Y - (text.Y / 2) - min.Y, 0.01f);
    }

    [Fact]
    public void Compass_PutsTheTitlePastALineThatComesDownThere() {
        (MermaidDocument _, PixelGraph? graph) = Arrange("classDiagram\nnamespace Pay {\nclass C\nclass ALongerNameOfAClass\n}\nclass Up\nUp --> C", GraphEngine.Compass);
        (Vector2 min, Vector2 max, Vector2 title, Vector2 text) = Frame(graph);
        float line = graph.Graph.Route(0)[^1].X + (min.X - (graph.Graph.Items[0].X - (graph.Graph.Items[0].Width / 2)));
        Assert.InRange(line, min.X, min.X + 10 + text.X + 6);
        Assert.Equal(6, title.X - (text.X / 2) - line, 0.01f);
        Assert.True(title.X + (text.X / 2) <= max.X - 4);
    }

    /// <summary>The layered layout keeps a group's links to its own members off the title it centres; compass has its title at the left, and its own lines.</summary>
    [Theory]
    [InlineData("stateDiagram-v2\nstate Payments {\nCharge --> Done\n}\nPayments --> Charge\nDone --> Payments")]
    [InlineData("erDiagram\nsubgraph G [Pay]\nCHARGE ||--o{ DONE : x\nend\nG ||--o{ CHARGE : y\nDONE ||--o{ G : z")]
    public void Compass_KeepsTheTitleOfAGroupWithLinksToItsOwnMembers(string body) {
        (MermaidDocument _, PixelGraph? graph) = Arrange(body, GraphEngine.Compass);
        (Vector2 min, Vector2 _, Vector2 title, Vector2 text) = Frame(graph);
        Assert.Equal(10, title.X - (text.X / 2) - min.X, 0.01f);
        Assert.Equal(6, title.Y - (text.Y / 2) - min.Y, 0.01f);
        LayeredGraph.Item item = graph.Graph.Items[graph.Boxes.ToList().FindIndex(static box => box.IsCluster)];
        Vector2 shift = min - new Vector2(item.X - (item.Width / 2), item.Top), low = title - (text / 2) - shift, high = title + (text / 2) - shift;
        for (int edge = 0; edge < 3; edge++) {
            ReadOnlySpan<Vector2> route = graph.Graph.Route(edge);
            for (int p = 1; p < route.Length; p++) {
                (Vector2 from, Vector2 to) = (Vector2.Min(route[p - 1], route[p]), Vector2.Max(route[p - 1], route[p]));
                Assert.False(from.X < high.X && to.X > low.X && from.Y < high.Y && to.Y > low.Y, $"link {edge} runs through the title");
            }
        }
    }

    // A place its author names is kept, as `titlePosition` is there.
    [Fact]
    public void Compass_KeepsAnAuthorsPlace() {
        (MermaidDocument _, PixelGraph? graph) = Arrange(Yaml("  class:\n    groupTitlePosition: top-right", Class), GraphEngine.Compass);
        (Vector2 min, Vector2 max, Vector2 title, Vector2 _) = Frame(graph);
        Assert.True(title.X > (min.X + max.X) / 2);
    }

    // 13.0.0 (verify-22 probe): a class namespace title is measured and drawn in the theme's fontSize, 14 px on the default theme
    // (diagram-class layout/prepare.ts groupViews), and a top-right one ends the padding (16) short of the frame: 5 px right of
    // the frame's centre for a namespace Payments round class Charge. It was 16 px, so that title stood nearly centred.
    [Fact]
    public void ClassTitle_IsClassTextAndEndsThePaddingShortOfTheFrame() {
        (MermaidDocument _, PixelGraph? graph) = Arrange(Yaml("  class:\n    groupTitlePosition: top-right", Class));
        (Vector2 _, Vector2 max, Vector2 title, Vector2 text) = Frame(graph);
        Assert.Equal(14 * 1.15f, text.Y, 0.01f);
        Assert.Equal(new LabelFont { Size = 14 }.Measure("Pay"), text.X, 0.01f);
        Assert.Equal(16, max.X - (title.X + (text.X / 2)), 0.5f);
    }

    [Fact]
    public void BottomTitle_KeepsTheContentClearOfIt() {
        (MermaidDocument _, PixelGraph? graph) = Arrange(Yaml("  class:\n    groupTitlePosition: bottom-center", Class));
        (Vector2 _, Vector2 _, Vector2 title, Vector2 text) = Frame(graph);
        PixelGraph.Box node = graph.Boxes.Single(static box => box.Label == "Charge");
        float bottom = node.Outline.Max(static point => point.Y);
        Assert.True(title.Y - (text.Y / 2) > bottom, $"title top {title.Y - (text.Y / 2)}, node bottom {bottom}");
    }

    [Fact]
    public void TopLevelKey_AppliesUnderTheTypeKey() {
        (MermaidDocument _, PixelGraph? top) = Arrange(Yaml("  groupTitlePosition: top-left", Er));
        (Vector2 min, Vector2 max, Vector2 title, Vector2 _) = Frame(top);
        Assert.True(title.X < ((min.X + max.X) / 2) - 1);
        (MermaidDocument _, PixelGraph? typed) = Arrange(Yaml("  groupTitlePosition: top-left\n  er:\n    groupTitlePosition: top-right", Er));
        (min, max, title, _) = Frame(typed);
        Assert.True(title.X > ((min.X + max.X) / 2) + 1);
    }

    [Fact]
    public void StateBottomPlace_IsIgnoredWithAWarning() {
        (MermaidDocument? document, PixelGraph? graph) = Arrange(Yaml("  state:\n    groupTitlePosition: bottom-left", State));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        (Vector2 min, Vector2 max, Vector2 title, Vector2 _) = Frame(graph);
        Assert.True(title.Y < (min.Y + max.Y) / 2);
        Assert.Equal((min.X + max.X) / 2, title.X, 1);
    }

    [Fact]
    public void Unset_KeepsTheTitleAtTheTop() {
        (MermaidDocument? document, PixelGraph? graph) = Arrange(Class);
        Assert.Empty(document.Diagnostics.ToArray());
        (Vector2 min, Vector2 max, Vector2 title, Vector2 _) = Frame(graph);
        Assert.True(title.Y < (min.Y + max.Y) / 2);
    }

    [Theory]
    [InlineData("classDiagram\nnamespace Payments {\nclass Charge\nclass Refund\n}\nCharge --> Refund")]
    [InlineData("erDiagram\nsubgraph G [Payments]\nCHARGE\nend")]
    public void Auto_TakesATopPlaceNoRouteCrosses(string body) {
        (MermaidDocument? document, PixelGraph? graph) = Arrange(Yaml("  groupTitlePosition: auto", body));
        Assert.Empty(document.Diagnostics.ToArray());
        (Vector2 min, Vector2 max, Vector2 title, Vector2 _) = Frame(graph);
        // Nothing crosses the title, so it stays at the ladder's first place.
        Assert.True(title.Y < (min.Y + max.Y) / 2);
        PixelGraph.Box box = graph.Boxes.Single(static box => box.IsCluster && box.Label.Length > 0);
        Assert.Equal(GroupTitlePlace.TopLeft, box.TitlePlace);
    }
    /// <summary>The links of the frame itself count among the lines through its title, as in 13.0.0 (core/src/layout/validate.ts countTitleCrossings).</summary>
    [Theory]
    [InlineData("Layered", "erDiagram\nsubgraph G [Shop title here]\nA\nB\nC\nend\nC ||--o{ G : x", GroupTitlePlace.TopCenter)]
    [InlineData("Swimlane", "erDiagram\nsubgraph G [Shop title here]\nA0\nA1\nA2\nA3\nend\nA0 ||--o{ G : x", GroupTitlePlace.BottomCenter)]
    [InlineData("TidyTree", "stateDiagram-v2\nstate \"Shop title here\" as G {\nA0\nA0 --> A1\n}\nA0 --> G\nA0 --> G\nA1 --> G", GroupTitlePlace.TopCenter)]
    public void Auto_KeepsOffTheFramesOwnLinks(string engine, string body, Enum place) {
        (MermaidDocument? document, PixelGraph? graph) = Arrange(Yaml("  groupTitlePosition: auto", body), Enum.Parse<GraphEngine>(engine));
        Assert.False(document.HasErrors);
        Assert.Equal(place, graph.Boxes.Single(static box => box.IsCluster && box.Label.Length > 0).TitlePlace);
    }
}
