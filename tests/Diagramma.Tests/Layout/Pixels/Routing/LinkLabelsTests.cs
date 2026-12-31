using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Routing;

/// <summary>
/// A labelled link carries its label on a part of its own, never on one it shares with another link, in every engine: a
/// deliberate difference from Mermaid 13.0.0, whose tidy-tree and compass engines set it where the shared trunk turns.
/// </summary>
public sealed class LinkLabelsTests {
    private static readonly LayeredSpacing Spacing = new(50, 50, 20, 8, 100_000);

    // From, to, and the label's width: a fan, a join, links back and forth, and three links between two boxes.
    private static readonly (int From, int To, float Label)[][] Shapes = [
        [(0, 1, 0), (0, 2, 30), (0, 3, 0), (0, 4, 90)],
        [(1, 0, 30), (2, 0, 30), (3, 0, 0)],
        [(0, 1, 40), (1, 0, 80)],
        [(0, 1, 20), (1, 0, 40), (0, 1, 30)],
    ];

    public static TheoryData<int, int, int> Drawings() {
        var data = new TheoryData<int, int, int>();
        foreach (GraphEngine engine in (GraphEngine[])[GraphEngine.TidyTree, GraphEngine.Compass, GraphEngine.Grid, GraphEngine.Swimlane]) {
            foreach (FlowDirection direction in (FlowDirection[])[FlowDirection.Down, FlowDirection.Up, FlowDirection.Right, FlowDirection.Left]) {
                for (int shape = 0; shape < Shapes.Length; shape++)
                    data.Add((int)engine, (int)direction, shape);
            }
        }

        return data;
    }

    private static LayeredGraph Arrange(GraphEngine engine, FlowDirection direction, (int From, int To, float Label)[] links, float tailMark = 0, float headMark = 0) {
        var graph = new LayeredGraph { Stepped = true };
        for (int i = 0; i <= links.Max(static link => Math.Max(link.From, link.To)); i++)
            graph.AddNode(150, 80);
        for (int e = 0; e < links.Length; e++) {
            graph.AddEdge(links[e].From, links[e].To, links[e].Label, links[e].Label > 0 ? 20 : 0);
            graph.SetMarks(e, tailMark, headMark);
        }
        Assert.True(GraphEngines.Arrange(graph, direction, Spacing, new LayoutSettings { Engine = engine }));
        return graph;
    }

    private static (Vector2 Min, Vector2 Max) Label(in LayeredGraph.Edge edge) {
        Vector2 half = new Vector2(edge.LabelWidth, edge.LabelHeight) / 2;
        return (edge.Label - half, edge.Label + half);
    }

    [Theory]
    [MemberData(nameof(Drawings))]
    public void ALabel_StandsOnItsOwnLinkAlone(int engine, int direction, int shape) {
        LayeredGraph graph = Arrange((GraphEngine)engine, (FlowDirection)direction, Shapes[shape]);
        for (int e = 0; e < graph.Edges.Length; e++) {
            if (!graph.Edges[e].HasLabel)
                continue;
            (Vector2 min, Vector2 max) = Label(graph.Edges[e]);
            Assert.True(Meets(graph.Route(e), min, max), $"label {e} is off its link");
            for (int other = 0; other < graph.Edges.Length; other++) {
                if (other == e)
                    continue;
                Assert.False(Meets(graph.Route(other), min + Vector2.One, max - Vector2.One), $"link {other} runs through label {e}");
                if (!graph.Edges[other].HasLabel)
                    continue;
                (Vector2 low, Vector2 high) = Label(graph.Edges[other]);
                Assert.False(min.X < high.X - 0.5f && low.X < max.X - 0.5f && min.Y < high.Y - 0.5f && low.Y < max.Y - 0.5f, $"label {other} covers label {e}");
            }
        }
    }

    /// <summary>The trunk splits past the mark the links share at their box, so that a crow's foot is drawn in full.</summary>
    [Theory]
    [InlineData((int)GraphEngine.TidyTree)]
    [InlineData((int)GraphEngine.Compass)]
    public void ATrunk_LeavesTheMarksTheirRoom(int engine) {
        LayeredGraph graph = Arrange((GraphEngine)engine, FlowDirection.Down, Shapes[0], tailMark: 34, headMark: 34);
        for (int e = 0; e < graph.Edges.Length; e++) {
            ReadOnlySpan<Vector2> route = graph.Route(e);
            Assert.True(Vector2.Distance(route[0], route[1]) >= 34, $"link {e} turns {Vector2.Distance(route[0], route[1])} px from its box");
            Assert.True(Vector2.Distance(route[^2], route[^1]) >= 34, $"link {e} turns {Vector2.Distance(route[^2], route[^1])} px before its end");
        }
    }

    /// <summary>
    /// The work grows with the links, not with links times labels: a row of links from one box, each labelled, with and without
    /// room below the trunk, doubled twice. The count is of tests, so that it does not vary with the machine.
    /// </summary>
    [Theory]
    [InlineData(140)]
    [InlineData(70)]
    public void ALabel_CostsNoMoreInALongerRow(float bottom) {
        long few = Work(200, bottom), many = Work(800, bottom);
        Assert.InRange(many, few, few * 7);

        static long Work(int links, float bottom) {
            var routes = new List<List<Vector2>>();
            var boxes = new List<(Vector2 Min, Vector2 Max)>();
            var sizes = new Vector2[links];
            for (int i = 0; i < links; i++) {
                float x = (i * 100) + 50;
                routes.Add([new(links * 50, 40), new(links * 50, 52), new(x, 52), new(x, bottom)]);
                boxes.Add((new(x - 40, bottom), new(x + 40, bottom + 40)));
                sizes[i] = new(40 + (i % 37), 20);
            }
            var set = new Vector2?[links];
            long work = LinkLabels.Detach(routes, sizes, boxes, set);
            LinkLabels.Place(routes, sizes, boxes, new bool[links], set, out int tests);
            return work + tests;
        }
    }

    /// <summary>A link from a box to itself is drawn beside the box in every lane layout, its label on it, and a second on the other side (Mermaid 13's selfLoops.ts).</summary>
    [Theory]
    [InlineData((int)FlowDirection.Down)]
    [InlineData((int)FlowDirection.Up)]
    [InlineData((int)FlowDirection.Right)]
    [InlineData((int)FlowDirection.Left)]
    public void ASelfLoop_StandsBesideItsBox(int direction) {
        LayeredGraph graph = Arrange(GraphEngine.Swimlane, (FlowDirection)direction, [(0, 1, 30), (0, 0, 40), (0, 0, 0)]);
        LayeredGraph.Item box = graph.Items[0];
        bool across = (FlowDirection)direction is FlowDirection.Right or FlowDirection.Left;
        float half = (across ? box.Height : box.Width) / 2;
        // 13's reach: the label's middle on the leg, 16 px clear of the box; 26 px without one.
        float reach = MathF.Max(26, 16 + ((across ? 20 : 40) / 2));
        Assert.Equal(half + reach, MathF.Abs(Leg(1)), 0.1f);
        Assert.Equal(half + 26, MathF.Abs(Leg(2)), 0.1f);
        Assert.True(Leg(1) * Leg(2) < 0);
        Assert.Equal(half + reach, MathF.Abs(across ? graph.Edges[1].Label.Y - box.Center.Y : graph.Edges[1].Label.X - box.Center.X), 0.1f);

        // How far a loop's outer leg is from the middle of the box, and on which side.
        float Leg(int edge) {
            ReadOnlySpan<Vector2> route = graph.Route(edge);
            Assert.Equal(4, route.Length);
            return across ? route[1].Y - box.Center.Y : route[1].X - box.Center.X;
        }
    }

    /// <summary>
    /// The line of a link from a box or a frame to itself is drawn, beside the box, in every engine and type: engines that end it on
    /// the outline lost it when it was cut there.
    /// </summary>
    [Theory]
    [InlineData("stateDiagram-v2\nA --> A\nA --> B\n")]
    [InlineData("stateDiagram-v2\nstate A {\n a --> b\n}\nA --> A : again\n")]
    [InlineData("flowchart LR\nA -->|again| A\nA --> B\n")]
    [InlineData("flowchart TB\nsubgraph A\n a --> b\nend\nA -->|again| A\n")]
    [InlineData("classDiagram\nA --> A : again\nA --> B\n")]
    [InlineData("erDiagram\nA ||--o{ A : again\n")]
    [InlineData("requirementDiagram\nrequirement a {\nid: 1\n}\na - refines -> a\n")]
    public void ASelfLoop_HasItsLineInEveryEngine(string source) {
        foreach (string engine in (string[])["layered", "compass", "tidy-tree", "grid", "swimlane"]) {
            using var context = new MermaidParserContext();
            PixelScene scene = MermaidDiagram.Arrange(context.ParseReused($"---\nconfig:\n  layout: {engine}\n---\n{source}"), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
            XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
            Assert.True(svg.Descendants().Any(static e => e.Name.LocalName == "path" && (string?)e.Attribute("fill") == "none" && Turns((string)e.Attribute("d")!)),
                $"{engine} draws no line for {source}");
        }

        // A line that goes both ways: a loop, or the half of one on either side of its label, not a straight link or a mark.
        static bool Turns(string path) {
            float[] at = [.. path.Split(['M', 'C', 'L', 'Z', ' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(static n => float.Parse(n, CultureInfo.InvariantCulture))];
            float[] x = [.. at.Where(static (_, i) => i % 2 == 0)], y = [.. at.Where(static (_, i) => i % 2 == 1)];
            float wide = x.Max() - x.Min(), high = y.Max() - y.Min();
            return MathF.Min(wide, high) > 1 && MathF.Max(wide, high) > 8;
        }
    }

    /// <summary>Compass leads a loop round the right side of its box, 12 px clear, and the next one round that (compass/route.ts).</summary>
    [Fact]
    public void CompassSelfLoops_GoRoundTheBox() {
        LayeredGraph graph = Arrange(GraphEngine.Compass, FlowDirection.Down, [(0, 0, 0), (0, 0, 0)]);
        LayeredGraph.Item box = graph.Items[0];
        for (int e = 0; e < 2; e++) {
            ReadOnlySpan<Vector2> route = graph.Route(e);
            float clear = 12 * (e + 1);
            Assert.Equal(6, route.Length);
            Assert.Equal(box.Right + clear, route[2].X, 0.01f);
            Assert.Equal(box.Bottom + clear, route[1].Y, 0.01f);
            Assert.Equal(box.Top - clear, route[4].Y, 0.01f);
        }
    }

    /// <summary>
    /// Under compass a state is as wide as its links back and their labels need: they stay inside it, clear of each other, of the
    /// link they return and of the boxes. Mermaid 13.0.0 draws them over each other and out of the state.
    /// </summary>
    [Theory]
    [InlineData("state Active {\nOff --> On: EvLockPressed\nOn --> Off: EvLockPressed\n--\nLeft --> Right: EvLockPressed\nRight --> Left: EvLockPressed\n--\nUp --> Down: EvLockPressed\nDown --> Up: EvLockPressed\n}\n")]
    [InlineData("state Active {\nOff --> On: EvNewValue\nOn --> Off: EvNewValueRejected\nOn --> Off: EvNewValueSaved\n}\n")]
    [InlineData("state Active {\nOff --> Inner: EvNewValue\nInner --> Off: EvNewValueRejected\nInner --> Off: EvNewValueSaved\nstate Inner {\nA --> B\n}\n}\n")]
    [InlineData("direction LR\nstate Active {\nOff --> On: EvNewValue\nOn --> Off: EvNewValueRejected\nOn --> Off: EvNewValueSaved\n}\n")]
    public void CompassLinksBack_StayInsideTheirState(string body) {
        using var context = new MermaidParserContext();
        PixelGraph drawing = Assert.IsType<PixelGraph>(StateLayout.Arrange(context.ParseReused("---\nconfig:\n  layout: compass\n---\nstateDiagram-v2\n" + body), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        LayeredGraph graph = drawing.Graph;
        LayeredGraph.Item frame = graph.Items[drawing.Boxes.ToList().FindIndex(static box => box.Id == "Active")];
        var labels = new List<(Vector2 Min, Vector2 Max)>();
        for (int e = 0; e < graph.Edges.Length; e++) {
            Assert.All(graph.Route(e).ToArray(), point => Assert.True(point.X > frame.Left && point.X < frame.Right && point.Y > frame.Top && point.Y < frame.Bottom, $"link {e} at {point}"));
            if (graph.Edges[e].HasLabel)
                labels.Add(Label(in graph.Edges[e]));
        }
        Assert.True(labels.Count >= 3);
        for (int i = 0; i < labels.Count; i++) {
            (Vector2 min, Vector2 max) = labels[i];
            Assert.True(min.X > frame.Left && max.X < frame.Right && min.Y > frame.Top && max.Y < frame.Bottom, $"label {i} at {min} to {max}");
            Assert.DoesNotContain(labels.Skip(i + 1), other => other.Min.X < max.X && other.Max.X > min.X && other.Min.Y < max.Y && other.Max.Y > min.Y);
        }
    }

    /// <summary>No label, no change: links that share a trunk split midway, as in Mermaid 13.0.0.</summary>
    [Fact]
    public void UnlabelledLinks_SplitMidway() {
        LayeredGraph graph = Arrange(GraphEngine.Compass, FlowDirection.Down, [(0, 1, 0), (0, 2, 0)]);
        ReadOnlySpan<Vector2> route = graph.Route(1);
        Assert.Equal((graph.Items[0].Bottom + graph.Items[2].Top) / 2, route[1].Y, 0.01f);
    }

    /// <summary>
    /// A flowchart's own lanes: the labels of links back and forth show whole, inside the drawing. Where they would cover each
    /// other, each moves back from its arrowhead by the same length.
    /// </summary>
    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    public void AFlowchartsLane_MovesTheLabelsOfLinksBackAndForthApart(string direction) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused($"---\nconfig:\n  layout: swimlane\n---\nflowchart {direction}\nA -->|This is the first link| B\nB -->|This is the link back| A\n"), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Vector2[] at = [.. svg.Descendants().Where(static e => e.Name.LocalName == "text" && e.Value.StartsWith("This", StringComparison.Ordinal))
            .Select(static e => new Vector2(float.Parse((string)e.Attribute("x")!, CultureInfo.InvariantCulture), float.Parse((string)e.Attribute("y")!, CultureInfo.InvariantCulture)))];
        Assert.Equal(2, at.Length);
        Assert.InRange((at[1].Y - at[0].Y) * (direction == "TB" ? 1 : -1), 24, 40);
        Assert.All(at, place => Assert.InRange(place.X, 65, float.Parse(((string)svg.Attribute("viewBox")!).Split(' ')[2], CultureInfo.InvariantCulture) - 65));
    }

    /// <summary>
    /// So many links between two boxes that Mermaid 13 sets most of their labels far from any line: each is on its own link, clear
    /// of the others, in a lane no wider than what is drawn. Between two lanes the room is where the links from one to the other
    /// run, and each box stays in its own.
    /// </summary>
    [Theory]
    [InlineData("TB", 40, false)]
    [InlineData("LR", 40, false)]
    [InlineData("TB", 200, false)]
    [InlineData("TB", 14, true)]
    [InlineData("TB", 50, true)]
    [InlineData("TB", 200, true)]
    [InlineData("LR", 14, true)]
    [InlineData("LR", 50, true)]
    [InlineData("LR", 200, true)]
    public void AFlowchartsLane_SetsTheLabelsOfManyLinksOnTheirOwnLinks(string direction, int count, bool two) {
        using var context = new MermaidParserContext();
        string links = string.Concat(Enumerable.Range(0, count).Select(static i => $"A -->|L{i}| B\n"));
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused($"swimlane-beta {direction}\nsubgraph Lane\nA\n{(two ? "end\nsubgraph Other\n" : "")}B\nend\n{links}"), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        var at = svg.Descendants().Where(static e => e.Name.LocalName == "text" && e.Value.StartsWith('L') && e.Value != "Lane")
            .ToDictionary(static e => e.Value, static e => new Vector2(float.Parse((string)e.Attribute("x")!, CultureInfo.InvariantCulture), float.Parse((string)e.Attribute("y")!, CultureInfo.InvariantCulture)));
        Assert.Equal(count, at.Count);
        Vector2[] places = [.. at.Values];
        for (int i = 0; i < places.Length; i++) {
            for (int j = 0; j < i; j++)
                Assert.True(MathF.Abs(places[i].X - places[j].X) > 24 || MathF.Abs(places[i].Y - places[j].Y) > 20, $"Labels {i} and {j} cover each other.");
        }

        (Vector2 Min, Vector2 Max) a = scene.PartBounds(Part("A")), b = scene.PartBounds(Part("B"));
        if (two) {
            Assert.All([("Lane", a), ("Other", b)], pair => {
                (Vector2 min, Vector2 max) = scene.PartBounds(Part(pair.Item1, ScenePartKind.Group));
                Assert.Equal(pair.Item2, (Vector2.Clamp(pair.Item2.Min, min, max), Vector2.Clamp(pair.Item2.Max, min, max)));
            });
            return;
        }
        Vector2 low = Vector2.Min(a.Min, b.Min) - new Vector2(80), high = Vector2.Max(a.Max, b.Max) + new Vector2(80);
        Assert.All(places, place => Assert.Equal(Vector2.Clamp(place, low, high), place));

        int Part(string id, ScenePartKind kind = ScenePartKind.Node) {
            return Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == kind && scene.Parts[i].Id == id);
        }
    }

    /// <summary>
    /// The room for the labels of many links between two lanes is between the boxes only, not once more on their far sides; and
    /// where the host has less, the boxes come as close as the labels let them.
    /// </summary>
    [Theory]
    [InlineData(20, null, 1000)]
    [InlineData(50, null, 1220)]
    [InlineData(20, 800f, 800)]
    [InlineData(30, 800f, 810)]
    [InlineData(50, 800f, 855)]
    public void AFlowchartsLanes_LeaveNoRoomOutsideTheirLinks(int count, float? available, float most) {
        using var context = new MermaidParserContext();
        string links = string.Concat(Enumerable.Range(0, count).Select(static i => $"A -->|L{i}| B\n"));
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused($"swimlane-beta TB\nsubgraph Lane\nA\nend\nsubgraph Other\nB\nend\n{links}"),
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = available });
        Assert.InRange(scene.GetSize().Width, 1, most);
        (float left, float right) = (float.PositiveInfinity, float.NegativeInfinity);
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Kind == ScenePartKind.Group)
                continue;
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            (left, right) = (MathF.Min(left, min.X), MathF.Max(right, max.X));
        }
        (Vector2 first, _) = scene.PartBounds(Part("Lane"));
        (_, Vector2 last) = scene.PartBounds(Part("Other"));
        Assert.InRange(left - first.X, 0, 45);
        Assert.InRange(last.X - right, 0, 45);
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Vector2[] places = [.. svg.Descendants().Where(static e => e.Name.LocalName == "text" && e.Value.StartsWith('L') && e.Value != "Lane")
            .Select(static e => new Vector2(float.Parse((string)e.Attribute("x")!, CultureInfo.InvariantCulture), float.Parse((string)e.Attribute("y")!, CultureInfo.InvariantCulture)))];
        Assert.Equal(count, places.Length);
        for (int i = 0; i < places.Length; i++) {
            for (int j = 0; j < i; j++)
                Assert.True(MathF.Abs(places[i].X - places[j].X) > 24 || MathF.Abs(places[i].Y - places[j].Y) > 20, $"Labels {i} and {j} cover each other.");
        }

        int Part(string id) {
            return Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Group && scene.Parts[i].Id == id);
        }
    }

    /// <summary>Where the labels are far too many for their boxes the room for them is known at once: one layout, not two, and no row across the lane.</summary>
    [Fact]
    public void AFlowchartsLane_LaysOutManyLabelledLinksOnce() {
        (float width, long steps) = Lane(200);
        Assert.InRange(width, 0, 600);
        // The allowance, and what is spent after it on labels.
        Assert.InRange(steps, 1, LaneWork.Allowance(3, 200) * 3 / 2);
        Assert.InRange(Lane(40).Width, 0, 600);

        static (float Width, long Steps) Lane(int links) {
            using var context = new MermaidParserContext();
            string source = "swimlane-beta TB\nsubgraph Lane\nA\nB\nend\n" + string.Concat(Enumerable.Range(0, links).Select(static i => $"A -->|L{i}| B\n"));
            PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
            return (scene.GetSize().Width, LaneWork.Spent);
        }
    }

    private static bool Meets(ReadOnlySpan<Vector2> route, Vector2 min, Vector2 max) {
        for (int i = 1; i < route.Length; i++) {
            if (PixelRoutes.Crosses(route[i - 1], route[i], min, max))
                return true;
        }

        return false;
    }
}
