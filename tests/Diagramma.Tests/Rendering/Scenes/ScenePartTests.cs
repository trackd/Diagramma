using System.Numerics;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Rendering.Scenes;

/// <summary>What of a diagram can be pointed at, and marking it.</summary>
[Collection(SerialImaging.Name)]
public sealed class ScenePartTests {
    private static readonly RasterOptions s_raster = new() { Background = 0x202020 };

    private static string Svg(PixelScene scene, int background = 0x202020) => SvgEncoder.EncodeToString(scene, s_raster with { Background = background });

    private static PixelScene Arrange(string source, in PixelLayoutOptions options) {
        PixelScene? scene = MermaidDiagram.Arrange(source, options);
        Assert.NotNull(scene);
        return scene;
    }

    private static PixelScene Arrange(string source) => Arrange(source, new PixelLayoutOptions());

    private static string[] Told(PixelScene scene) => [.. Enumerable.Range(0, scene.Parts.Count).Select(scene.Describe)];

    private static int Find(PixelScene scene, string told) {
        int part = Array.IndexOf(Told(scene), told);
        Assert.True(part >= 0, told + " is not one of: " + string.Join(" | ", Told(scene)));
        return part;
    }

    /// <summary>The parts found anywhere in the drawing.</summary>
    private static HashSet<int> Sweep(PixelScene scene) {
        (int width, int height) = scene.GetSize(s_raster);
        var found = new HashSet<int>();
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++)
                found.Add(scene.HitTest(new Vector2(x, y)));
        }
        return found;
    }

    public static TheoryData<string> Sources => [
        "flowchart LR\nA[Start] -->|go| B{Choose}\nsubgraph S [Group]\nB --> C((Round))\nB -.-> D([End])\nend\nC --> C\nS --> E",
        "stateDiagram-v2\n[*] --> Idle\nIdle --> Busy: start\nstate Busy {\n[*] --> One\nOne --> [*]\n--\nTwo\n}\nnote right of Idle: waits\nBusy --> [*]",
        "classDiagram\nAnimal <|-- Dog\nAnimal : +int age\nDog : +bark()\nnote for Dog \"barks\"\nnamespace Pets {\nclass Cat\n}",
        "erDiagram\nCUSTOMER ||--o{ ORDER : places\nORDER {\nint id PK\n}",
        "requirementDiagram\nrequirement r {\nid: 1\ntext: t\n}\nelement e {\ntype: x\n}\ne - satisfies -> r",
        "mindmap\nroot((Root))\n  One\n  Two\n    Three",
        "C4Context\nPerson(a, \"User\")\nSystem(b, \"System\")\nRel(a, b, \"uses\")",
        "block-beta\ncolumns 2\na[\"First\"] b((\"Second\"))\nblock:g:2\n c d\nend\na -- \"to\" --> c",
        "architecture-beta\ngroup g(cloud)[Cloud]\nservice a(server)[Web] in g\nservice b(database)[Data] in g\njunction j\na:R -- L:b\nb:R --> L:j",
        "gitGraph\ncommit id: \"one\" tag: \"v1\"\nbranch dev\ncommit id: \"two\"\ncheckout main\nmerge dev",
        "gitGraph TB:\ncommit id: \"one\" tag: \"v1\"\nbranch dev\ncommit id: \"two\"",
        "journey\ntitle Day\nsection Work\nMake tea: 5: Me, Cat\nCode: 1: Me\nsection Home\nRest: 3",
        "timeline\ntitle History\nsection Old\n2001 : First : Second\nsection New\n2002 : Third",
        "timeline TD\nsection Old\n2001 : First : Second\nsection New\n2002 : Third",
        "kanban\n  todo[To do]\n    a[Write]\n  done[Done]\n    b[Read]@{ priority: 'High' }",
        "packet-beta\n0-15: \"Source\"\n16-47: \"Wide\"\n48: \"Flag\"",
        "sequenceDiagram\nbox Aqua Ours\nparticipant A as Alice\nend\nactor B\nA->>+B: Hello\nNote over A,B: think\nB-->>-A: Bye\nB->>B: self\nloop Every day\nA-)B: Again\nend\nrect rgb(10,20,30)\nA->>B: In\nend\ncreate participant C\nA->>C: make\ndestroy C\nA-xC: end",
    ];

    [Theory]
    [MemberData(nameof(Sources))]
    public void EveryPart_IsFoundWhereItIs(string source) {
        foreach (DiagramTheme? theme in new[] { null, DiagramTheme.ClassicDark }) {
            PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = theme });
            (int width, int height) = scene.GetSize(s_raster);
            HashSet<int> found = Sweep(scene);
            for (int i = 0; i < scene.Parts.Count; i++) {
                ScenePart part = scene.Parts[i];
                Assert.True(found.Contains(i), $"{part} is nowhere to be found");
                (Vector2 min, Vector2 max) = scene.PartBounds(i);
                Assert.True(min.X >= -1 && min.Y >= -1 && max.X <= width + 1 && max.Y <= height + 1, $"{part} at {min} to {max} is outside of {width} x {height}");
                Assert.DoesNotContain('$', part.Id);
                if (part.Kind == ScenePartKind.Edge) {
                    Assert.InRange(part.From, 0, scene.Parts.Count - 1);
                    Assert.InRange(part.To, 0, scene.Parts.Count - 1);
                    Assert.NotEqual(ScenePartKind.Edge, scene.Parts[part.From].Kind);
                    Assert.NotEqual(ScenePartKind.Edge, scene.Parts[part.To].Kind);
                }
            }
            Assert.Contains(-1, found);
            Assert.Null(scene.Chart);
        }
    }

    [Theory]
    [MemberData(nameof(Sources))]
    public void Marks_AreDrawn_AndTakenAway(string source) {
        foreach (int background in new[] { -1, 0x202020 }) {
            PixelScene scene = Arrange(source);
            string plain = Svg(scene, background);
            var all = new HashSet<string> { plain };
            for (int i = 0; i < scene.Parts.Count; i++) {
                Assert.True(scene.MarkPart(i));
                Assert.False(scene.MarkPart(i));
                Assert.Equal(i, scene.MarkedPart);
                Assert.True(all.Add(Svg(scene, background)), $"{scene.Parts[i]} looks like nothing or another one when it is marked");
            }
            Assert.True(scene.MarkPart());
            Assert.Equal(plain, Svg(scene, background));
        }
    }

    [Theory]
    [MemberData(nameof(Sources))]
    public void Pointing_AllocatesNothing(string source) {
        PixelScene scene = Arrange(source);
        int at = 0;
        Assert.Equal(0, Allocations.Measure(() => {
            for (int i = 0; i < 100; i++)
                scene.MarkAt(new Vector2(at++ * 7 % 300, at * 13 % 300));
        }, warmup: 100));
    }

    [Fact]
    public void Flowcharts() {
        PixelScene scene = Arrange("flowchart LR\nA[Start] -->|go| B{Choose}\nsubgraph S [Group]\nB e1@--> C\nend\nC --- A\nC <--> A");
        Assert.Equal(["Start", "Choose", "Group", "C", "Start → Choose: go", "Choose → C", "C – Start", "C – Start"], Told(scene));
        Assert.Equal((ScenePartKind.Node, "A"), (scene.Parts[0].Kind, scene.Parts[0].Id));
        Assert.Equal((ScenePartKind.Group, "S"), (scene.Parts[2].Kind, scene.Parts[2].Id));
        Assert.Equal("e1", scene.Parts[5].Id);
        // The middle of a node is the node, of a group what is in it or the group, and of an edge its label.
        foreach (int node in new[] { 0, 1, 3 })
            Assert.Equal(node, At(scene, node));
        (Vector2 min, Vector2 max) = scene.PartBounds(2);
        Assert.Equal(2, scene.HitTest(min + new Vector2(3)));
        Assert.Equal(2, scene.HitTest(max - new Vector2(3)));
        Assert.Equal(-1, scene.HitTest(min - new Vector2(3)));
        // A diamond's corners are not in it.
        (min, _) = scene.PartBounds(1);
        Assert.NotEqual(1, scene.HitTest(min + new Vector2(2)));
    }

    [Theory]
    [InlineData("flowchart LR")]
    [InlineData("swimlane-beta LR")]
    public void FlowchartParts_MapToSyntaxNodes(string header) {
        string source = header + "\nsubgraph S [Group]\nA[😀] & B -->|go| C\nend";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        var nodeSpans = new Dictionary<string, SourceSpan>();
        foreach (FlowchartNode node in document.Descendants<FlowchartNode>())
            nodeSpans[node.Id.ToString()] = node.Node.Span;
        var edgeSpans = new List<SourceSpan>();
        foreach (FlowchartEdge edge in document.Descendants<FlowchartEdge>())
            edgeSpans.Add(edge.Node.Span);
        foreach (ScenePart part in scene.Parts.Where(static part => part.Kind != ScenePartKind.Edge))
            Assert.Equal(nodeSpans[part.Id], part.SourceSpan);
        Assert.Equal(edgeSpans, scene.Parts.Where(static part => part.Kind == ScenePartKind.Edge).Select(static part => part.SourceSpan!.Value));
        Assert.Equal(edgeSpans[0], edgeSpans[1]);
        context.ParseReused("flowchart LR\nX --> Y");
        Assert.Equal("A", scene.Parts.Single(static part => part.Id == "A").SourceSpan!.Value.Of(source).ToString());
    }

    [Fact]
    public void SequenceParts_MapStatementsAndImplicitParticipants() {
        const string source = "sequenceDiagram\nbox Aqua Team\nparticipant A as Alice\nend\nA->>B: Hello 😀\nNote over A,B: think\nloop Repeat\nB->>A: Bye\nend";
        PixelScene scene = Arrange(source);
        Assert.Equal("participant A as Alice", scene.Parts.Single(static part => part.Id == "A").SourceSpan!.Value.Of(source).ToString());
        Assert.Equal("B", scene.Parts.Single(static part => part.Id == "B").SourceSpan!.Value.Of(source).ToString());
        Assert.Equal("A->>B: Hello 😀", scene.Parts.Single(static part => part.Kind == ScenePartKind.Edge && part.Text == "Hello 😀").SourceSpan!.Value.Of(source).ToString());
        Assert.Equal("Note over A,B: think", scene.Parts.Single(static part => part.Kind == ScenePartKind.Note).SourceSpan!.Value.Of(source).ToString());
        Assert.All(scene.Parts, static part => Assert.NotNull(part.SourceSpan));
    }

    [Theory]
    [InlineData("kanban\n  todo[To do]\n    a[Write]", "Write", "a[Write]")]
    [InlineData("packet-beta\n0-15: \"Source\"\n16-47: \"Wide\"", "16-47: Wide", "16-47: \"Wide\"")]
    [InlineData("ishikawa\nEffect\n  Cause", "Cause", "Cause")]
    public void SourceBackedParts_HaveSpans(string source, string text, string expected) {
        PixelScene scene = Arrange(source);
        Assert.NotEmpty(scene.Parts);
        Assert.All(scene.Parts, part => {
            SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.NotEmpty(span.Of(source).ToString());
        });
        Assert.Equal(expected, scene.Parts.Single(part => part.Text == text).SourceSpan!.Value.Of(source).ToString());
    }

    [Theory]
    [InlineData("stateDiagram-v2\nIdle --> Busy: start\nnote right of Idle: waits", "Idle --> Busy: start", "note right of Idle: waits")]
    [InlineData("classDiagram\nAnimal <|-- Dog\nnote for Dog \"barks\"", "Animal <|-- Dog", "note for Dog \"barks\"")]
    [InlineData("erDiagram\nCUSTOMER ||--o{ ORDER : places", "CUSTOMER ||--o{ ORDER : places", null)]
    [InlineData("requirementDiagram\nrequirement r {\nid: 1\n}\nelement e {\ntype: x\n}\ne - satisfies -> r", "e - satisfies -> r", null)]
    [InlineData("C4Context\nPerson(a, \"User\")\nSystem(b, \"System\")\nRel(a, b, \"uses\")", "Rel(a, b, \"uses\")", null)]
    [InlineData("architecture-beta\nservice a(server)[Web]\nservice b(database)[Data]\na:R --> L:b", "a:R --> L:b", null)]
    public void GraphParts_MapEdgesAndNotes(string source, string edge, string? note) {
        PixelScene scene = Arrange(source);
        Assert.Equal(edge, Assert.Single(scene.Parts.Where(static part => part.Kind == ScenePartKind.Edge)).SourceSpan!.Value.Of(source).ToString());
        if (note is not null)
            Assert.Equal(note, Assert.Single(scene.Parts.Where(static part => part.Kind == ScenePartKind.Note)).SourceSpan!.Value.Of(source).ToString());
        Assert.All(scene.Parts, static part => Assert.NotNull(part.SourceSpan));
    }

    [Fact]
    public void Mindmap_GeneratedEdgeHasNoSpan() {
        PixelScene scene = Arrange("mindmap\nroot((Root))\n  Child");
        Assert.All(scene.Parts.Where(static part => part.Kind == ScenePartKind.Node), static part => Assert.NotNull(part.SourceSpan));
        Assert.Null(Assert.Single(scene.Parts.Where(static part => part.Kind == ScenePartKind.Edge)).SourceSpan);
    }

    [Fact]
    public void TreeView_GeneratedRootHasNoSourceSpan() {
        PixelScene scene = Arrange("treeView-beta\napp\n  file");
        Assert.Null(scene.Parts[0].SourceSpan);
        Assert.All(scene.Parts.Skip(1), static part => Assert.NotNull(part.SourceSpan));
    }

    [Fact]
    public void GeneratedAndCellScenes_DoNotInventSourceSpans() {
        PixelScene cynefin = Arrange("cynefin-beta\nclear \"Routine\"");
        var defaults = cynefin.Parts.Where(part => part.Kind == ScenePartKind.Group && part.Id != "clear").ToArray();
        Assert.Equal(4, defaults.Length);
        Assert.All(defaults, static part => Assert.Null(part.SourceSpan));
        PixelScene cells = Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { Mode = LayoutMode.Cells });
        Assert.Empty(cells.Parts);
    }

    [Fact]
    public void InvisibleEdges_AreNotParts() {
        Assert.Equal(["A", "B"], Told(Arrange("flowchart LR\nA ~~~ B")));
        // Mermaid 13's block has no invisible link: `~~~` is a block there (BlockIds_FollowMermaid13sLexer).
    }

    [Fact]
    public void States() {
        PixelScene scene = Arrange("stateDiagram-v2\n[*] --> Idle\nIdle --> [*]: done\nnote right of Idle: waits");
        Assert.Equal(["start → Idle", "Idle → end: done"], Told(scene).Where(static text => text.Contains('→', StringComparison.Ordinal)));
        ScenePart note = scene.Parts[Find(scene, "waits")];
        Assert.Equal(ScenePartKind.Note, note.Kind);
        Assert.Equal("Idle", scene.Parts[note.From].Id);
        Assert.Equal((string.Empty, "start"), (scene.Parts[Find(scene, "start")].Id, "start"));
    }

    [Fact]
    public void Relations_GoTheWayTheyAreWritten() {
        Assert.Contains("Dog → Animal", Told(Arrange("classDiagram\nAnimal <|-- Dog")));
        Assert.Contains("Dog → Animal", Told(Arrange("classDiagram\nDog --|> Animal")));
        Assert.Contains("A – B: has", Told(Arrange("erDiagram\nA ||--o{ B : has")));
        Assert.Contains("e → r: <<satisfies>>", Told(Arrange("requirementDiagram\nrequirement r {\nid: 1\n}\nelement e {\ntype: x\n}\ne - satisfies -> r")));
        Assert.Contains("Root – One", Told(Arrange("mindmap\nroot((Root))\n  One")));
        Assert.Contains("one → two", Told(Arrange("gitGraph\ncommit id: \"one\"\ncommit id: \"two\"")));
    }

    [Fact]
    public void Sequences() {
        PixelScene scene = Arrange("sequenceDiagram\nautonumber\nparticipant A as Alice\nA->>+B: Hello\nNote over A,B: think hard\nB-->>-A: Bye\nalt good\nA<<->>B: both\nelse bad\nB->>B: self\nend");
        int alice = Find(scene, "Alice"), hello = Find(scene, "Alice → B: 1. Hello");
        Assert.Equal(("A", ScenePartKind.Node), (scene.Parts[alice].Id, scene.Parts[alice].Kind));
        foreach (string told in new[] { "B → Alice: 2. Bye", "Alice – B: 3. both", "B → B: 4. self", "think hard", "alt good" })
            Find(scene, told);
        // A participant is its boxes at both ends, and its lifeline.
        (Vector2 min, Vector2 max) = scene.PartBounds(alice);
        float x = (min.X + max.X) / 2;
        Assert.Equal(alice, scene.HitTest(new(x, min.Y + 5)));
        Assert.Equal(alice, scene.HitTest(new(x, max.Y - 5)));
        Assert.Equal(alice, scene.HitTest(new(x, scene.PartBounds(hello).Min.Y - 4)));
        Assert.Equal(hello, scene.HitTest((scene.PartBounds(hello).Min + scene.PartBounds(hello).Max) / 2));
    }

    [Fact]
    public void Others() {
        Assert.Equal(["Source", "Wide", "Flag"], Told(Arrange("packet-beta\n0-15: \"Source\"\n16-47: \"Wide\"\n48: \"Flag\"")).Select(static text => text[(text.IndexOf(' ', StringComparison.Ordinal) + 1)..]));
        Assert.Contains("Make tea: 5 (Me, Cat)", Told(Arrange("journey\nsection Work\nMake tea: 5: Me, Cat")));
        Assert.Equal(["Old", "2001", "First", "Second"], Told(Arrange("timeline\nsection Old\n2001 : First : Second")));
        PixelScene board = Arrange("kanban\n  todo[To do]\n    a[Write]");
        Assert.Equal([("todo", ScenePartKind.Group), ("a", ScenePartKind.Node)], board.Parts.Select(static part => (part.Id, part.Kind)));
        Assert.Equal(1, At(board, 1));
    }

    private static int At(PixelScene scene, int part) => scene.HitTest((scene.PartBounds(part).Min + scene.PartBounds(part).Max) / 2);

    [Fact]
    public void Cells_FindWhatIsInThem() {
        PixelScene scene = Arrange("flowchart LR\nA[Start] --> B[End]");
        (Vector2 min, Vector2 max) = scene.PartBounds(0);
        Vector2 middle = (min + max) / 2;
        Assert.Equal(0, scene.HitTestCell((int)(middle.X / s_raster.CellWidth), (int)(middle.Y / s_raster.CellHeight), s_raster));
        Assert.Equal(-1, scene.HitTestCell(500, 500, s_raster));
    }

    [Fact]
    public void ChartsAndDiagrams_AreAskedTheSameWay() {
        PixelScene pie = Arrange("pie\n\"Cats\": 3\n\"Dogs\": 1");
        Assert.Equal(new[] { "Cats", "Dogs" }, pie.Parts.Select(part => part.Text));
        Assert.All(pie.Parts, part => Assert.NotNull(part.SourceSpan));
        var told = new HashSet<string>();
        string plain = Svg(pie);
        for (int y = 0; y < 300; y += 5) {
            for (int x = 0; x < 300; x += 5) {
                if (pie.DescribeAt(new(x, y)) is { } text && told.Add(text)) {
                    Assert.True(pie.MarkAt(new Vector2(x, y)));
                    Assert.False(pie.MarkAt(new Vector2(x, y)));
                    Assert.NotEqual(plain, Svg(pie));
                }
            }
        }
        Assert.Equal(["Cats: 3", "Dogs: 1"], told.Order(StringComparer.Ordinal));
        pie.MarkAt(null);
        Assert.Equal(plain, Svg(pie));

        var model = new ChartModel();
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { 4, 5 }), PlotKind.Bars, "load"));
        model.XAxis.Scale = ChartScale.Category;
        model.XAxis.Categories = ["Mon", "Tue"];
        ChartView view = model.Arrange(new ChartSettings { Width = 300, Height = 200 });
        view.Mark(1);
        Vector2 at = view.Plot.Max - new Vector2(60, 5);
        Assert.Equal("load, Tue: 5", view.Scene.DescribeAt(at));
        Assert.True(view.Scene.MarkAt(at));
        // The crosshair is the host's.
        Assert.Equal(Svg(model.Arrange(new ChartSettings { Width = 300, Height = 200, Crosshair = 1, Highlight = (0, 1) }).Scene), Svg(view.Scene));

        PixelScene flow = Arrange("flowchart LR\nA[Start] --> B[End]");
        Vector2 middle = (flow.PartBounds(0).Min + flow.PartBounds(0).Max) / 2;
        Assert.Equal("Start", flow.DescribeAt(middle));
        Assert.True(flow.MarkAt(middle));
        Assert.Equal(0, flow.MarkedPart);
        Assert.True(flow.MarkAt(null));
        Assert.Null(flow.DescribeAt(Vector2.Zero));
    }

    [Fact]
    public void CellScenes_HaveNoParts() {
        PixelScene scene = Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { Mode = LayoutMode.Cells });
        Assert.Empty(scene.Parts);
        Assert.Equal(-1, scene.HitTest(new(20, 20)));
        Assert.Null(scene.DescribeAt(new(20, 20)));
        Assert.False(scene.MarkAt(new Vector2(20, 20)));
    }

    [Fact]
    public void WrongParts_AreRefused() {
        PixelScene scene = Arrange("flowchart LR\nA --> B");
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.MarkPart(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.MarkPart(-2));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.PartBounds(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Describe(3));
        Assert.Equal(-1, scene.HitTest(new(float.NaN)));
    }
}
