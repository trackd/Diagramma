using System.Numerics;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

/// <summary>Places probed against Mermaid 13.0.0: each box stands in line with its row, and a rank's boxes with each other on the side their links come in by.</summary>
public sealed class JsonRankTests {
    private const string Tree = "{\"a\": {\"x\": 1, \"b\": {\"c\": 1}, \"d\": [1, 2]}, \"e\": {\"f\": 1, \"g\": 2}}";
    private const string Cycle = "root: &r\n  name: Root\n  self: *r\n  child: &c\n    parent: *r\ncopy: *c";

    // Per box, in the order they are written, its top from that of the first. Heights do not depend on the font, widths do.
    [Theory]
    [InlineData("LR", new float[] { -95.2f, -59.1f, 33.1f, 61.2f })]
    [InlineData("RL", new float[] { -95.2f, -59.1f, 33.1f, 61.2f })]
    [InlineData("TB", new float[] { 144.2f, 356.6f, 356.6f, 144.2f })]
    [InlineData("BT", new float[] { -212.4f, -360.6f, -392.7f, -180.3f })]
    public void Boxes_StandWhereTheirRowsAre(string direction, float[] expected) =>
        AssertTops("json\ndirection " + direction + "\n" + Tree, expected);

    [Theory]
    [InlineData("LR", new float[] { -67.1f, 31.2f })]
    [InlineData("RL", new float[] { -67.1f, 31.2f })]
    [InlineData("TB", new float[] { 144.2f, 356.6f })]
    [InlineData("BT", new float[] { -212.4f, -360.6f })]
    public void References_TakePartInTheRanks(string direction, float[] expected) =>
        AssertTops("yaml\ndirection " + direction + "\n" + Cycle, expected);

    [Fact]
    public void Ranks_LineUpOnTheSideTheirLinksComeInBy() {
        SceneArea[] right = Boxes("json\ndirection LR\n" + Tree);
        Assert.Equal(right[2].Min.X, right[3].Min.X, 2);
        Assert.Equal(right[1].Min.X, right[4].Min.X, 2);
        SceneArea[] left = Boxes("json\ndirection RL\n" + Tree);
        Assert.Equal(left[2].Max.X, left[3].Max.X, 2);
        Assert.Equal(left[1].Max.X, left[4].Max.X, 2);
    }

    [Fact]
    public void DownwardLinks_LeaveBySidesOfTheirBoxAndNest() {
        Vector2[][] routes = Routes("json\ndirection TB\n" + Tree);
        Assert.Equal(4, routes.Length);
        // Out of the side at the row's height, then down into the middle of the box, with a step only where another box is in line.
        Assert.Equal([5, 3, 3, 3], routes.Select(route => route.Length).OrderDescending());
        Assert.All(routes, route => {
            Assert.Equal(route[0].Y, route[1].Y, 2);
            Assert.Equal(route[^1].X, route[^2].X, 2);
        });
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("RL")]
    [InlineData("TB")]
    [InlineData("BT")]
    public void References_NeverRunAlongAnotherLine(string direction) {
        // Six rows of two boxes name one box, whose own row leads to one of them.
        Vector2[][] routes = Routes("yaml\ndirection " + direction + "\nroot: &r\n  one: &a\n    k0: *r\n    k1: *r\n    k2: *r\n  two:\n    k0: *a\n    k1: *r\n  three: *r");
        Assert.Equal(9, routes.Length);
        for (int a = 0; a < routes.Length; a++) {
            for (int b = a + 1; b < routes.Length; b++) {
                for (int i = 1; i < routes[a].Length; i++) {
                    for (int j = 1; j < routes[b].Length; j++)
                        Assert.False(Beside(routes[a][i - 1], routes[a][i], routes[b][j - 1], routes[b][j]), $"{a} and {b}");
                }
            }
        }
    }

    [Fact]
    public void ManyReferences_AreRoutedOnce() {
        string source = "yaml\nroot: &r\n" + string.Concat(Enumerable.Range(0, 60).Select(i => $"  k{i}: *r\n"));
        Assert.Equal(61, Routes(source).Length);
    }

    /// <summary>A row whose boxes turn out to be on its other side has the boxes placed again, as in Mermaid 13; past a count of boxes and bends only once.</summary>
    [Fact]
    public void ManyPoints_ArePlacedAtMostTwice() {
        Assert.Equal(50_000, JsonLayout.ManyPoints);
        const string Source = "yaml\ndirection TB\n\nk0:\n  k0: &a0\n    k0: *a0\n    k1: 12\n    k2: *a0\n    k3: *a0\n  k1:\n    k0: *a0\n  k2:\n    k0: *a0\n    k1: *a0\n    k2: *a0\n  k3:\n    k0: *a0\n    k1: *a0";
        try {
            Boxes(Source);
            (int placed, _, int points) = JsonLayout.t_placed;
            Assert.Equal(5, placed);
            JsonLayout.t_manyPoints = points;
            Boxes(Source);
            Assert.Equal(5, JsonLayout.t_placed.Placed);
            JsonLayout.t_manyPoints = points - 1;
            Boxes(Source);
            Assert.Equal(2, JsonLayout.t_placed.Placed);
        }
        finally {
            JsonLayout.t_manyPoints = null;
        }
    }

    /// <summary>The number of boxes alone never refuses a reference, under any engine.</summary>
    [Theory]
    [InlineData("LR", nameof(GraphEngine.Default))]
    [InlineData("TB", nameof(GraphEngine.Default))]
    [InlineData("LR", nameof(GraphEngine.TidyTree))]
    [InlineData("TB", nameof(GraphEngine.Compass))]
    public void TwoReferencesAmongManyBoxes_AreDrawnRoundThem(string direction, string engine) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(ManyBoxes(300, 2, direction));
        PixelScene scene = Assert.IsType<PixelScene>(SceneParser.Arrange(document, new LayoutSettings { Engine = Enum.Parse<GraphEngine>(engine) }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code != DiagnosticCode.RasterTooLarge);
        SceneArea[] boxes = scene.PartAreas.ToArray().Where(area => !area.Line && scene.Parts[area.Part] is { Kind: ScenePartKind.Node, From: < 0 }).ToArray();
        Assert.Equal(301, boxes.Length);
        SceneArea[] references = scene.PartAreas.ToArray().Where(area => area.Line && document.Text(scene.Parts[area.Part].SourceSpan!.Value).StartsWith("*")).ToArray();
        Assert.Equal(2, references.Length);
        foreach (SceneArea reference in references) {
            for (int i = 1; i < reference.Points!.Length; i++) {
                foreach (SceneArea box in boxes)
                    Assert.False(PixelRoutes.Crosses(reference.Points[i - 1], reference.Points[i], box.Min + Vector2.One, box.Max - Vector2.One));
            }
        }
    }

    /// <summary>
    /// The engines that set no ranks: each line turns between its box and the next, so none runs through a box, along another row's line
    /// or out past the drawing.
    /// </summary>
    [Theory]
    [InlineData("LR", nameof(GraphEngine.TidyTree))]
    [InlineData("TB", nameof(GraphEngine.TidyTree))]
    [InlineData("RL", nameof(GraphEngine.TidyTree))]
    [InlineData("BT", nameof(GraphEngine.TidyTree))]
    [InlineData("LR", nameof(GraphEngine.Compass))]
    [InlineData("TB", nameof(GraphEngine.Compass))]
    [InlineData("RL", nameof(GraphEngine.Compass))]
    [InlineData("BT", nameof(GraphEngine.Compass))]
    [InlineData("LR", nameof(GraphEngine.Grid))]
    [InlineData("TB", nameof(GraphEngine.Grid))]
    [InlineData("RL", nameof(GraphEngine.Grid))]
    [InlineData("BT", nameof(GraphEngine.Grid))]
    public void LinksUnderAnEngineWithoutRanks_KeepToTheirGap(string direction, string engine) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"yaml\ndirection {direction}\n\na: &r\n  x: 1\n  y:\n    z: 2\nb:\n  v:\n    - 1\n    - 2\n    - q: 1\nc: 3\nd:\n  e:\n    f: *r\n");
        PixelScene scene = Assert.IsType<PixelScene>(SceneParser.Arrange(document, new LayoutSettings { Engine = Enum.Parse<GraphEngine>(engine) }));
        Assert.Empty(document.Diagnostics.ToArray());
        SceneArea[] areas = scene.PartAreas.ToArray();
        SceneArea[] boxes = areas.Where(area => !area.Line && scene.Parts[area.Part] is { Kind: ScenePartKind.Node, From: < 0 }).ToArray();
        SceneArea[] lines = areas.Where(area => area.Line).ToArray();
        Assert.Equal((8, 8), (boxes.Length, lines.Length));
        (Vector2 low, Vector2 high) = (boxes.Aggregate(boxes[0].Min, (least, box) => Vector2.Min(least, box.Min)), boxes.Aggregate(boxes[0].Max, (most, box) => Vector2.Max(most, box.Max)));
        foreach (SceneArea line in lines) {
            Vector2[] points = line.Points!;
            for (int i = 1; i < points.Length; i++) {
                Assert.True(points[i].X == points[i - 1].X || points[i].Y == points[i - 1].Y, "a slanted line");
                Assert.All(boxes, box => Assert.False(PixelRoutes.Crosses(points[i - 1], points[i], box.Min + Vector2.One, box.Max - Vector2.One)));
                // Tracks beside the outermost box, and no further.
                Assert.InRange(points[i].X, low.X - 40, high.X + 40);
                Assert.InRange(points[i].Y, low.Y - 40, high.Y + 40);
                foreach (SceneArea other in lines) {
                    if (scene.Parts[other.Part].From == scene.Parts[line.Part].From)
                        continue;
                    // Lines to the same box enter it together.
                    bool together = i == points.Length - 1 && scene.Parts[other.Part].To == scene.Parts[line.Part].To;
                    for (int j = 1; j < other.Points!.Length - (together ? 1 : 0); j++)
                        Assert.False(Along(points[i - 1], points[i], other.Points[j - 1], other.Points[j]), "two lines on one track");
                }
            }
        }

        static bool Along(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
            return (a.X == b.X && c.X == d.X && MathF.Abs(a.X - c.X) < 2 && MathF.Min(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, d.Y)) - MathF.Max(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, d.Y)) > 4)
            || (a.Y == b.Y && c.Y == d.Y && MathF.Abs(a.Y - c.Y) < 2 && MathF.Min(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X)) - MathF.Max(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X)) > 4);
        }
    }

    /// <summary>The grid puts a box beside its parent whatever the direction: the line runs level from its row into that box, not over it.</summary>
    [Theory]
    [InlineData("LR")]
    [InlineData("TB")]
    [InlineData("RL")]
    [InlineData("BT")]
    public void BoxBesideItsParentInAGrid_IsEnteredAtTheSideThatFacesIt(string direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"yaml\ndirection {direction}\n\nx: 1\na:\n  y: 2\n  b:\n    c: 3\n    d: 4\n");
        PixelScene scene = Assert.IsType<PixelScene>(SceneParser.Arrange(document, new LayoutSettings { Engine = GraphEngine.Grid }));
        Assert.Empty(document.Diagnostics.ToArray());
        SceneArea[] areas = scene.PartAreas.ToArray();
        SceneArea[] lines = areas.Where(area => area.Line).ToArray();
        Assert.Equal(2, lines.Length);
        int beside = 0;
        foreach (SceneArea line in lines) {
            (Vector2 Min, Vector2 Max) from = Box(scene.Parts[line.Part].From);
            (Vector2 Min, Vector2 Max) to = Box(scene.Parts[line.Part].To);
            if ((to.Min.X <= from.Max.X && to.Max.X >= from.Min.X) || to.Min.Y > from.Max.Y || to.Max.Y < from.Min.Y)
                continue;
            beside++;
            Assert.Equal(2, line.Points!.Length);
            Assert.Equal(line.Points[0].Y, line.Points[1].Y);
            Assert.Equal(to.Min.X > from.Max.X ? to.Min.X : to.Max.X, line.Points[1].X, 1f);
        }
        Assert.NotEqual(0, beside);

        (Vector2 Min, Vector2 Max) Box(int part) {
            SceneArea area = Assert.Single(areas, area => !area.Line && area.Part == part);
            return (area.Min, area.Max);
        }
    }

    /// <summary>Where the search has no steps left the references keep a plain route, and the warning names them.</summary>
    [Theory]
    [InlineData(nameof(GraphEngine.Default))]
    [InlineData(nameof(GraphEngine.TidyTree))]
    public void ReferencesPastTheSearch_AreDrawnPlainAndNamed(string engine) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(ManyBoxes(1000, 1000, "TB"));
        PixelScene scene = Assert.IsType<PixelScene>(SceneParser.Arrange(document, new LayoutSettings { Engine = Enum.Parse<GraphEngine>(engine) }));
        Assert.Equal(1999, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Matches(@"^\d+ references are drawn on a plain route.*: \*r on line \d+, .* and \d+ more\.$", warning.Message);
        Assert.Equal("*r", document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData(2, 100, DiagnosticCode.TooManyNodes, "This drawing has more than the 2 boxes and rows that PixelLayoutOptions.MaxNodes allows: the data has 11 values, 6 of them collections.")]
    [InlineData(100, 3, DiagnosticCode.TooManyEdges, "This drawing has more than the 3 links that PixelLayoutOptions.MaxEdges allows: the data has 6 collections and 2 references.")]
    public void ACap_IsNamedWithWhatTheDataHas(int nodes, int edges, DiagnosticCode code, string message) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(ManyBoxes(5, 2, "LR"));
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxNodes = nodes, MaxEdges = edges }));
        Assert.Equal((code, message), Assert.Single(document.Diagnostics.ToArray().Select(diagnostic => (diagnostic.Code, diagnostic.Message))));
    }

    /// <summary>A root with so many boxes under it, the first of which refer to one of their number.</summary>
    private static string ManyBoxes(int boxes, int references, string direction) => $"yaml\ndirection {direction}\n\nroot: &r\n  v: 1\n"
        + string.Concat(Enumerable.Range(0, boxes - 1).Select(i => $"b{i}:\n  v: {(i < references ? "*r" : "1")}\n"));

    private static Vector2[][] Routes(string source) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return [.. scene.PartAreas.ToArray().Where(area => area.Line).Select(area => area.Points!)];
    }

    private static bool Beside(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
        bool flat = MathF.Abs(a.Y - b.Y) < 0.01f;
        if (flat != (MathF.Abs(c.Y - d.Y) < 0.01f))
            return false;
        if (!flat)
            (a, b, c, d) = (new(a.Y, a.X), new(b.Y, b.X), new(c.Y, c.X), new(d.Y, d.X));
        return MathF.Abs(a.Y - c.Y) < 3 && MathF.Min(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X)) - MathF.Max(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X)) > 1;
    }

    private static SceneArea[] Boxes(string source) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return [.. scene.PartAreas.ToArray().Where(area => !area.Line && scene.Parts[area.Part] is { Kind: ScenePartKind.Node, From: < 0 })];
    }

    private static void AssertTops(string source, float[] expected) {
        SceneArea[] boxes = Boxes(source);
        Assert.Equal(expected.Length + 1, boxes.Length);
        for (int i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], boxes[i + 1].Min.Y - boxes[0].Min.Y, 0.2f);
    }
}
