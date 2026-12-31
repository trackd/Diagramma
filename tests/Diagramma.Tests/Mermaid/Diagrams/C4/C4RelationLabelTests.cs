using System.Numerics;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>Relation labels stay readable: they cover no element, boundary title or other label, and sit by their own line.</summary>
public sealed class C4RelationLabelTests {
    private const string Component = """
        C4Component
        Container(spa, "Single Page Application", "javascript and angular", "Provides all the internet banking functionality to customers via their web browser.")
        Container(ma, "Mobile App", "Xamarin", "Provides a limited subset to the internet banking functionality to customers via their mobile device.")
        ContainerDb(db, "Database", "Relational Database Schema", "Stores user registration information, hashed authentication credentials, access logs, etc.")
        System_Ext(mbs, "Mainframe Banking System", "Stores all of the core banking information about customers, accounts, transactions, etc.")
        Container_Boundary(api, "API Application") {
            Component(sign, "Sign In Controller", "MVC Rest Controller", "Allows users to sign in to the internet banking system")
            Component(accounts, "Accounts Summary Controller", "MVC Rest Controller", "Provides customers with a summary of their bank accounts")
            Component(security, "Security Component", "Spring Bean", "Provides functionality related to singing in, changing passwords, etc.")
            Component(mbsfacade, "Mainframe Banking System Facade", "Spring Bean", "A facade onto the mainframe banking system.")
            Rel(sign, security, "Uses")
            Rel(accounts, mbsfacade, "Uses")
            Rel(security, db, "Read & write to", "JDBC")
            Rel(mbsfacade, mbs, "Uses", "XML/HTTPS")
        }
        Rel_Back(spa, sign, "Uses", "JSON/HTTPS")
        Rel(spa, accounts, "Uses", "JSON/HTTPS")
        Rel(ma, sign, "Uses", "JSON/HTTPS")
        Rel(ma, accounts, "Uses", "JSON/HTTPS")
        UpdateRelStyle(spa, sign, $offsetY="-40")
        UpdateRelStyle(spa, accounts, $offsetX="40", $offsetY="40")
        UpdateRelStyle(ma, sign, $offsetX="-90", $offsetY="40")
        UpdateRelStyle(ma, accounts, $offsetY="-40")
        UpdateRelStyle(sign, security, $offsetX="-160", $offsetY="-10")
        UpdateRelStyle(accounts, mbsfacade, $offsetX="140", $offsetY="10")
        UpdateRelStyle(security, db, $offsetY="-40")
        UpdateRelStyle(mbsfacade, mbs, $offsetX="-70", $offsetY="-40")
        """;

    private const string Dynamic = """
        C4Dynamic
        ContainerDb(c4, "Database", "Relational Database Schema", "Stores user registration information, hashed authentication credentials, access logs, etc.")
        Container(c1, "Single-Page Application", "JavaScript and Angular", "Provides all of the Internet banking functionality to customers via their web browser.")
        Container_Boundary(b, "API Application") {
          Component(c3, "Security Component", "Spring Bean", "Provides functionality Related to signing in, changing passwords, etc.")
          Component(c2, "Sign In Controller", "Spring MVC Rest Controller", "Allows users to sign in to the Internet Banking System.")
        }
        Rel(c1, c2, "Submits credentials to", "JSON/HTTPS")
        Rel(c2, c3, "Calls isAuthenticated() on")
        Rel(c3, c4, "select * from users where username = ?", "JDBC")
        UpdateRelStyle(c1, c2, $textColor="red", $offsetY="-40")
        UpdateRelStyle(c2, c3, $textColor="red", $offsetX="-40", $offsetY="60")
        UpdateRelStyle(c3, c4, $textColor="red", $offsetY="-40", $offsetX="10")
        """;

    private const string Between = "C4Context\nSystem(a, \"Alpha\")\nSystem(b, \"Beta\")\n";
    private const string Technology = "Rel(a, b, \"Sends a long description of every account to\", \"asynchronous JSON over HTTPS\")";

    public static TheoryData<string, string, float?> Drawings {
        get {
            var data = new TheoryData<string, string, float?>();
            foreach (float? width in new float?[] { null, 800, 400 }) {
                data.Add("component", Component, width);
                data.Add("dynamic", Dynamic, width);
                data.Add("technology", Between + Technology, width);
                data.Add("between two", Between + Repeated(6), width);
                data.Add("stacked", Between + "UpdateLayoutConfig($c4ShapeInRow=\"1\")\n" + Repeated(4), width);
            }
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Drawings))]
    public void Labels_CoverNoElementTitleOrOtherLabel(string name, string source, float? width) {
        PixelGraph graph = Arrange(source, width);
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Graph.Edges;
        for (int i = 0; i < edges.Length; i++) {
            (Vector2 Min, Vector2 Max) label = Label(edges[i]);
            for (int box = 0; box < graph.Boxes.Count; box++)
                Assert.False(Overlap(label, graph.Boxes[box].IsCluster ? Title(graph, box) : Bounds(graph.Graph.Items[box])), $"{name}: label {i} covers {graph.Boxes[box].Id}");
            for (int other = 0; other < i; other++)
                Assert.False(Overlap(label, Label(edges[other])), $"{name}: labels {other} and {i}");
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(800f)]
    [InlineData(400f)]
    public void Labels_StayByTheirOwnLine(float? width) {
        foreach (string source in new[] { Component, Dynamic }) {
            PixelGraph graph = Arrange(source, width);
            for (int i = 0; i < graph.Graph.Edges.Length; i++) {
                LayeredGraph.Edge edge = graph.Graph.Edges[i];
                Assert.InRange(Distance(graph.Graph.Route(i), edge.Label), 0, MathF.Max(edge.LabelWidth, edge.LabelHeight));
            }
        }
    }

    [Fact]
    public void Relations_DoNotShareTheirLanes() {
        PixelGraph graph = Arrange(Component, 800);
        for (int i = 0; i < graph.Graph.Edges.Length; i++) {
            for (int other = 0; other < i; other++) {
                ReadOnlySpan<Vector2> route = graph.Graph.Route(i);
                for (int point = 1; point < route.Length; point++)
                    Assert.False(Along(route[point - 1], route[point], graph.Graph.Route(other)), $"{other} and {i} run on one line");
            }
        }
    }

    [Fact]
    public void AuthoredOffset_IsKeptWhereTheLabelIsClear() {
        PixelGraph plain = Arrange(Between + "Rel(a, b, \"Uses\")", null);
        PixelGraph moved = Arrange(Between + "Rel(a, b, \"Uses\")\nUpdateRelStyle(a, b, $offsetX=\"5\", $offsetY=\"-30\")", null);
        Vector2 offset = moved.Graph.Edges[0].Label - moved.Graph.Items[0].Center - (plain.Graph.Edges[0].Label - plain.Graph.Items[0].Center);
        Assert.Equal(5, offset.X, 2);
        Assert.Equal(-30, offset.Y, 2);
    }

    [Fact]
    public void AuthoredOffset_OntoAnElementIsNotUsed() {
        PixelGraph plain = Arrange(Between + "Rel(a, b, \"Uses\")", null);
        PixelGraph moved = Arrange(Between + "Rel(a, b, \"Uses\")\nUpdateRelStyle(a, b, $offsetX=\"-150\")", null);
        Assert.Equal(plain.Graph.Edges[0].Label, moved.Graph.Edges[0].Label);
    }

    [Theory]
    [InlineData("first line<br/>second line", "", "first line", "second line")]
    [InlineData("first\\nsecond", "", "first", "second")]
    [InlineData("Reads", "JSON<br>HTTPS", "Reads", "[JSON", "HTTPS]")]
    [InlineData("<b>bold</b><br>next", "", "bold", "next")]
    public void LineBreaks_AreDrawn(string label, string technology, params string[] lines) {
        var drawing = new PixelSceneBuilder();
        Arrange(Between + $"Rel(a, b, \"{label}\", \"{technology}\")", null).Draw(drawing, null);
        Assert.Equal(lines, drawing.Labels.Select(drawn => drawn.Value).Where(lines.Contains));
        Assert.Equal(lines.Length, drawing.Labels.Where(drawn => lines.Contains(drawn.Value)).Select(drawn => drawn.Y).Distinct().Count());
    }

    [Theory]
    [InlineData("`plain **bold**`", "`plain **bold**`")]
    [InlineData("\"`plain **bold**`\"", "plain bold")]
    public void BareBackticks_AreNoMarkdownString(string label, string drawn) {
        PixelScene? scene = MermaidDiagram.Arrange(Between + $"Rel(a, b, {label})\nSystem(c, {label})", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.NotNull(scene);
        Assert.Equal(drawn, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
        Assert.StartsWith(drawn, Assert.Single(scene.Parts, part => part.Id == "c").Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelfRelations_KeepTheGridAndStandBesideTheirElement(bool widthLimited) {
        const string four = Between + "Person(c, \"Gamma\")\nSystemQueue(d, \"Delta\")\n";
        float? width = widthLimited ? 700 : null;
        PixelGraph graph = Arrange(four + "Rel(a, a, \"Retries\", \"HTTPS\")\nBiRel(a, a, \"Reconciles\")\nRel(c, c, \"Thinks\")\nRel_U(d, d, \"Reads\")\nRel(a, b, \"Uses\")", width);
        Assert.Equal(4, graph.Boxes.Count);
        Assert.Equal(graph.Graph.Items[0].Center.Y, graph.Graph.Items[1].Center.Y, 1);
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Graph.Edges;
        for (int i = 0; i < edges.Length; i++) {
            (Vector2 Min, Vector2 Max) label = Label(edges[i]);
            for (int box = 0; box < graph.Boxes.Count; box++)
                Assert.False(Overlap(label, Bounds(graph.Graph.Items[box])), $"label {i} covers {graph.Boxes[box].Id}");
            for (int other = 0; other < i; other++)
                Assert.False(Overlap(label, Label(edges[other])), $"labels {other} and {i}");
            if (!edges[i].IsLoop)
                continue;
            Assert.Equal(4, graph.Graph.Route(i).Length);
            Assert.True(edges[i].Label.X > graph.Graph.Items[edges[i].From].Right);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RelationsWithinABoundary_AreDrawn(bool modern) {
        const string source = Between + "Boundary(bank, \"Bank\") {\nSystem(vault, \"Vault\")\n}\nRel(bank, vault, \"Opens\")\nRel(bank, vault, \"Counts\")\nRel(vault, bank, \"Reports\")\nRel(b, b, \"Retries\")";
        PixelScene? scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        Assert.Equal(["Opens", "Counts", "Reports", "Retries"], scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).Select(part => part.Text));
    }

    [Fact]
    public void BetaRelationsWithinABoundary_AreDrawnInsideTheCanvas() {
        const string source = "c4-beta container\nsoftwareSystem bank \"Bank\" {\ncontainer vault \"Vault\"\ncontainer api \"API\"\n}\nbank --> vault : \"Opens\"\napi --> bank : \"Reports\"\napi --> vault : \"Uses\"";
        PixelScene? scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.NotNull(scene);
        Assert.Equal(["Opens", "Reports", "Uses"], scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).Select(part => part.Text));
        int width = scene.GetSize().Width;
        for (int i = 0; i < scene.Parts.Count; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.True(min.X >= 0 && min.Y >= 0 && max.X <= width, $"{scene.Parts[i].Text}: {min} {max} of {width}");
        }
    }

    [Fact]
    public void LargestDiagram_IsPlacedWithinTheWorkBudget() {
        var source = new StringBuilder("C4Context\n");
        for (int i = 0; i < C4Layout.MaxElements; i++)
            source.Append("System(s").Append(i).Append(", \"System ").Append(i).Append("\")\n");
        for (int i = 0; i < C4Layout.MaxRelationships; i++)
            source.Append("Rel(s").Append(i * 7 % C4Layout.MaxElements).Append(", s").Append(((i * 31) + 5) % C4Layout.MaxElements).Append(", \"Relation ").Append(i).Append("\", \"HTTPS\")\n");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 800, MaxNodes = 10_000, MaxEdges = 10_000 };
        // The work budget bounds this drawing (about 2 s alone in Release, 3 s in Debug); the clock is only a hang guard,
        // loose enough that a loaded machine running the whole suite in parallel does not fail it.
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.NotNull(MermaidDiagram.Arrange(source.ToString(), options));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60), watch.Elapsed.ToString());
    }

    private static string Repeated(int count) => string.Join('\n', Enumerable.Range(0, count).Select(i =>
        (i & 1) == 0 ? $"Rel(a, b, \"Requests {i}\", \"HTTPS\")" : $"Rel(b, a, \"Answers {i}\", \"HTTPS\")"));

    private static (Vector2 Min, Vector2 Max) Label(in LayeredGraph.Edge edge) {
        Vector2 half = new Vector2(edge.LabelWidth, edge.LabelHeight) / 2;
        return (edge.Label - half, edge.Label + half);
    }

    private static (Vector2 Min, Vector2 Max) Bounds(in LayeredGraph.Item item) => (new(item.Left, item.Top), new(item.Right, item.Bottom));

    private static (Vector2 Min, Vector2 Max) Title(PixelGraph graph, int box) {
        Vector2 size = graph.Boxes[box].LabelSize;
        Vector2 min = new(graph.Graph.Items[box].Center.X - (size.X / 2), graph.Graph.Items[box].Top + 8);
        return (min, min + size);
    }

    private static bool Overlap((Vector2 Min, Vector2 Max) a, (Vector2 Min, Vector2 Max) b) =>
        MathF.Min(a.Max.X, b.Max.X) - MathF.Max(a.Min.X, b.Min.X) > 0.5f && MathF.Min(a.Max.Y, b.Max.Y) - MathF.Max(a.Min.Y, b.Min.Y) > 0.5f;

    private static float Distance(ReadOnlySpan<Vector2> route, Vector2 point) {
        float least = float.PositiveInfinity;
        for (int i = 1; i < route.Length; i++) {
            Vector2 way = route[i] - route[i - 1];
            float at = way == default ? 0 : Math.Clamp(Vector2.Dot(point - route[i - 1], way) / way.LengthSquared(), 0, 1);
            least = MathF.Min(least, Vector2.Distance(point, route[i - 1] + (way * at)));
        }
        return least;
    }

    // Whether an upright or level stretch runs on top of one of the route's for more than a few pixels.
    private static bool Along(Vector2 from, Vector2 to, ReadOnlySpan<Vector2> route) {
        for (int i = 1; i < route.Length; i++) {
            Vector2 a = route[i - 1], b = route[i];
            if (MathF.Abs(from.X - to.X) < 0.5f && MathF.Abs(a.X - b.X) < 0.5f && MathF.Abs(from.X - a.X) < 2
                && MathF.Min(MathF.Max(from.Y, to.Y), MathF.Max(a.Y, b.Y)) - MathF.Max(MathF.Min(from.Y, to.Y), MathF.Min(a.Y, b.Y)) > 4) {
                return true;
            }

            if (MathF.Abs(from.Y - to.Y) < 0.5f && MathF.Abs(a.Y - b.Y) < 0.5f && MathF.Abs(from.Y - a.Y) < 2
                && MathF.Min(MathF.Max(from.X, to.X), MathF.Max(a.X, b.X)) - MathF.Max(MathF.Min(from.X, to.X), MathF.Min(a.X, b.X)) > 4) {
                return true;
            }
        }
        return false;
    }

    private static PixelGraph Arrange(string source, float? width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }, ref title));
    }
}
