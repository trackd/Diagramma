using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>Swimlanes, which are flowcharts with a layout of their own, and use case diagrams.</summary>
[Collection(SerialImaging.Name)]
public sealed class SwimlaneUsecaseTests {
    internal const string Lanes = "\nsubgraph Applicant\napply[Submit application]\nsign[Sign agreement]\nend\nsubgraph Reviewer\nscreen[Screen application]\ndecide{Approved?}\nend\nsubgraph sys [System]\ncreate[Create account]\nnotify[Send welcome email]\nend\napply -->|Application received| screen\nscreen --> decide\ndecide -->|Approved| create --> notify --> sign\ndecide -->|Needs changes| apply";
    internal const string Nested = "\nsubgraph Shop\na[Order] --> b[Pack]\nsubgraph Back [Back office]\nc[Invoice]\nd((Book))\nsubgraph Deep\ng[Archive]\nend\nend\nb --> c --> d --> g\nend\nsubgraph Post\ne[Ship] --> e\nend\nsubgraph Empty\nend\nb --> e\nx[Outside] --> a\nd -.-> e\na --> e\na --> h[Beside]";
    internal const string Cases = "usecase-beta\ndirection LR\nactor Customer(\"The customer\"), Broker@{ type: hollow, business: true }\nactor Staff('Order staff')@{\n  type: awesome\n} <<Employee>>:::person\nsystemBoundary ordering[Ordering System]@{ type: package }:::system\n  %% inside\n  Browse(\"Browse products\")\n  Checkout(\"`Check **out**\nnow`\") <<Core>>\n  Review[Review order]\nend\nsystemBoundary \"Other system\"\n  actor Clerk\nend\n\"Reset password\"\njson OrderData@{\n  \"status\": \"pending\", \"items\": [{ \"name\": \"Book } \\\" x\" }], \"tags\": [\"a\", \"b\"], \"none\": {}\n}:::data\nnote for Checkout \"`Validates the **cart**`\"\nCustomer starts@-- \"places order\" ---> Checkout\nCustomer --> Browse\nCheckout pays@..> : include Payment\nApply ..> : EXTEND Checkout\nBroker --|> Customer\nClerk --o Review\nReview x-- why --Staff\nReview --> OrderData\nCustomer -- files R&D report --> Reset_password\nOther_system@{ type: package }\nstarts@{ animate: true }\nclassDef system stroke:#c8a02a,stroke-width:2px\nclassDef data,person stroke:#3572a5\nclass Browse data\nstyle pays stroke:#6b46c1";

    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(static diagnostic => diagnostic.Code)];

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static PixelScene Arrange(string source, PixelLayoutOptions? options = null) {
        PixelScene? scene = MermaidDiagram.Arrange(source, options ?? new PixelLayoutOptions());
        Assert.NotNull(scene);
        return scene;
    }

    private static string[] Told(PixelScene scene) => [.. Enumerable.Range(0, scene.Parts.Count).Select(scene.Describe)];

    private static int Part(PixelScene scene, string id) => scene.Parts.ToList().FindIndex(part => part.Id == id && part.Kind != ScenePartKind.Edge);

    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string id) => scene.PartBounds(Part(scene, id));

    private static Vector2 Middle(PixelScene scene, string id) => (Bounds(scene, id).Min + Bounds(scene, id).Max) / 2;

    // ----- swimlanes

    [Theory]
    [InlineData("flowchart TD\na ~~~|hello| b")]
    [InlineData("swimlane-beta TD\nsubgraph one [One]\na\nend\nsubgraph two [Two]\nb\nend\na ~~~|hello| b")]
    public void InvisibleLink_ShowsItsLabelInCells(string source) {
        string text = Told(source);
        Assert.Contains("hello", text);
        Assert.DoesNotContain("▼", text);
        Assert.DoesNotContain("hello", Told(source.Replace("|hello|", "")));

        static string Told(string source) {
            return MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 }).ToText(CellCharset.Unicode);
        }
    }

    [Fact]
    public void InvisibleLink_ShowsItsLabelWithoutALine() {
        const string source = "swimlane-beta TD\nsubgraph one [One]\na\nend\nsubgraph two [Two]\nb\nend\na ~~~|\"hello\"| b\na --> b";
        PixelScene scene = Arrange(source), bare = Arrange(source.Replace("|\"hello\"|", ""));
        int part = scene.Parts.ToList().FindIndex(static part => part.Kind == ScenePartKind.Edge && part.Text == "hello");
        Assert.True(part >= 0);
        Assert.NotEqual(default, scene.PartBounds(part));
        Assert.Contains(">hello<", FlatSvg.Of(new ImageRenderer().RenderSvg(scene)));
        Assert.Single(bare.Parts, static part => part.Kind == ScenePartKind.Edge);
    }

    [Theory]
    [InlineData("LR", false)]
    [InlineData("RL", false)]
    [InlineData("LR", true)]
    [InlineData("RL", true)]
    public void HorizontalLanes_StretchRanksByTheNodesAspectRatio(string direction, bool modern) {
        string source = "swimlane-beta " + direction + "\nsubgraph Client\nsubgraph Browser\nA[Request] --> B[Validate]\nend\nC[Confirm]\nend\nsubgraph Server\nD[Process]\nend\nB --> C\nC --> D";
        PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, RankSpacing = 50 });
        (Vector2 Min, Vector2 Max) a = Bounds(scene, "A");
        (Vector2 Min, Vector2 Max) b = Bounds(scene, "B");
        float gap = direction == "LR" ? b.Min.X - a.Max.X : a.Min.X - b.Max.X;
        // Mermaid 13's flowAxisStretch: the pitch of the ranks grows with how much wider than tall the nodes are.
        Vector2 node = a.Max - a.Min;
        Assert.InRange((gap + node.X) / ((node.Y + 50) * (node.X / node.Y)), 1, 2);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.From == Part(scene, "A") && part.To == Part(scene, "B"));
        Assert.True(edge.Directed);
    }

    [Theory]
    [InlineData("LR", false)]
    [InlineData("RL", false)]
    [InlineData("TD", false)]
    [InlineData("BT", false)]
    [InlineData("LR", true)]
    [InlineData("RL", true)]
    [InlineData("TD", true)]
    [InlineData("BT", true)]
    public void NestedLaneBoxes_ContainTheFullNodeWidthAtEveryHostBudget(string direction, bool modern) {
        string source = "swimlane-beta " + direction + "\nsubgraph Client\nsubgraph Browser\nA[Request] --> B[Validate]\nend\nC[Confirm]\nend\nsubgraph Server\nD[Process]\nend\nB --> C\nC --> D";
        foreach (float width in new[] { 300f, 600f, 1200f }) {
            PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width });
            (Vector2 Min, Vector2 Max) group = Bounds(scene, "Browser");
            foreach (string id in new[] { "A", "B" }) {
                (Vector2 Min, Vector2 Max) node = Bounds(scene, id);
                Assert.True(node.Min.X >= group.Min.X && node.Max.X <= group.Max.X && node.Min.Y >= group.Min.Y && node.Max.Y <= group.Max.Y,
                    $"{id} protrudes from Browser in {direction}, modern={modern}, width={width}: {node} outside {group}");
            }
            (Vector2 Min, Vector2 Max) outside = Bounds(scene, "C");
            Assert.True(outside.Max.X <= group.Min.X || outside.Min.X >= group.Max.X || outside.Max.Y <= group.Min.Y || outside.Min.Y >= group.Max.Y);
            (Vector2 Min, Vector2 Max) parent = Bounds(scene, "Client");
            Assert.True(group.Min.X >= parent.Min.X && group.Max.X <= parent.Max.X && group.Min.Y >= parent.Min.Y && group.Max.Y <= parent.Max.Y,
                $"Browser outside Client in {direction}, modern={modern}: {group} outside {parent}; A={Bounds(scene, "A")}, B={Bounds(scene, "B")}");
            foreach (ScenePart? edge in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)) {
                Assert.InRange(edge.From, 0, scene.Parts.Count - 1);
                Assert.InRange(edge.To, 0, scene.Parts.Count - 1);
            }
        }
    }

    [Fact]
    public void Swimlanes_AreFlowcharts() {
        using MermaidDocument document = Parse("swimlane-beta LR" + Lanes);
        Assert.Empty(document.Diagnostics.ToArray());
        FlowchartDiagram diagram = All<FlowchartDiagram>(document).Single();
        Assert.Equal(("swimlane-beta", DiagramDirection.LeftToRight), (diagram.Keyword.ToString(), diagram.Direction));
        Assert.Equal(FlowchartParser.Instance, document.Parser);
        // Cells have no lanes, but draw it.
        Assert.NotNull(MermaidDiagram.ArrangeText("swimlane-beta" + Lanes, new TextLayoutOptions { Width = 120 }));
    }

    [Theory]
    [InlineData("LR", true)]
    [InlineData("RL", true)]
    [InlineData("TB", false)]
    [InlineData("BT", false)]
    public void Mermaid13_SwimlanesUsePaletteAndReferenceLabelOrientation(string direction, bool rotated) {
        string source = $"swimlane-beta {direction}\nsubgraph Client\nA[Request]\nend\nsubgraph Server\nB[Process]\nend\nA --> B";
        PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#fdf4ff");
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("stroke") == "#e879f9");
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#f0fdfa");
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("stroke") == "#2dd4bf");
        XElement label = Assert.Single(root.Descendants(svg + "text"), element => element.Value == "Client");
        Assert.Equal(rotated, label.Attribute("transform") is not null);
        if (rotated)
            Assert.StartsWith("rotate(-90 ", (string)label.Attribute("transform")!, StringComparison.Ordinal);
        Assert.Equal(Part(scene, "Client"), scene.HitTest(Bounds(scene, "Client").Min + new Vector2(3), 0));
    }

    [Fact]
    public void Mermaid13_SwimlaneExplicitStylesOverridePalette() {
        const string source = "swimlane-beta LR\nsubgraph Client\nA\nend\nstyle Client fill:#123456,stroke:#abcdef";
        PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#123456");
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("stroke") == "#abcdef");
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("RL")]
    public void Mermaid13_HorizontalLanesReserveSpaceBetweenCrossLaneNodes(string direction) {
        string source = $"swimlane-beta {direction}\nsubgraph Client\nA[Request]\nend\nsubgraph Server\nB[Process]\nend\nA --> B";
        PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        (Vector2 clientMin, Vector2 clientMax) = Bounds(scene, "Client");
        (Vector2 serverMin, Vector2 serverMax) = Bounds(scene, "Server");
        Vector2 request = Middle(scene, "A"), process = Middle(scene, "B");

        Assert.Equal(clientMax.Y, serverMin.Y, 1);
        Assert.True(clientMax.Y - clientMin.Y > 120);
        Assert.True(serverMax.Y - serverMin.Y > 120);
        Assert.True(request.Y < (clientMin.Y + clientMax.Y) / 2);
        Assert.True(process.Y > (serverMin.Y + serverMax.Y) / 2);
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("RL")]
    public void Mermaid13_HorizontalSwimlaneNodesClearTheTitleBand(string direction) {
        string source = $"swimlane-beta {direction}\nsubgraph Client\nA[Request]\nend\nsubgraph Server\nB[Process]\nend\nA --> B";
        PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        (Vector2 laneMin, _) = Bounds(scene, "Client");
        float titleBandRight = laneMin.X + 36;

        Assert.True(Bounds(scene, "A").Min.X >= titleBandRight);
        Assert.True(Bounds(scene, "B").Min.X >= titleBandRight);
    }

    [Theory]
    [InlineData("LR", 1)]
    [InlineData("RL", -1)]
    public void Mermaid13_HorizontalSwimlanesKeepDirectedOrder(string direction, int sign) {
        string source = $"swimlane-beta {direction}\nsubgraph Customer\nA[Browse] --> B[Place order]\nend\nsubgraph Fulfillment\nC[Validate] --> D{{In stock?}}\nD -->|yes| E[Pack]\nD -->|no| F[Backorder]\nend\nsubgraph Delivery\nG[Ship] --> H[Notify customer]\nend\nB --> C\nE --> G";
        PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });

        foreach ((string? from, string? to) in new[] { ("A", "B"), ("C", "D"), ("D", "E"), ("G", "H") })
            Assert.True((Middle(scene, to).X - Middle(scene, from).X) * sign > 0, $"{from} -> {to}: {Middle(scene, from)} -> {Middle(scene, to)} in {direction}");
        foreach ((string? from, string? to) in new[] { ("B", "C"), ("E", "G") })
            Assert.True((Middle(scene, to).X - Middle(scene, from).X) * sign >= 0);
        Assert.InRange((Middle(scene, "H").X - Middle(scene, "A").X) * sign, 600, 3200);
    }

    [Theory]
    [InlineData("LR", true, 1)]
    [InlineData("RL", true, -1)]
    [InlineData("TB", false, 1)]
    [InlineData("BT", false, -1)]
    public void Mermaid13_CrossLaneEdgesCanShareRankButSameLaneNodesCannot(string direction, bool across, int sign) {
        string source = $"swimlane-beta {direction}\nsubgraph First\nA --> C\nend\nsubgraph Second\nB --> D\nend\nA --> B\nC --> D";
        PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        float Rank(string id) {
            return across ? Middle(scene, id).X : Middle(scene, id).Y;
        }

        Assert.Equal(Rank("A"), Rank("B"), 2);
        Assert.Equal(Rank("C"), Rank("D"), 2);
        Assert.True((Rank("C") - Rank("A")) * sign > 0);
        Assert.Equal(4, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        foreach (string id in new[] { "A", "B", "C", "D" })
            Assert.Equal(Part(scene, id), scene.HitTest(Middle(scene, id), 0));
    }

    [Theory]
    [InlineData("LR", true, 1)]
    [InlineData("RL", true, -1)]
    [InlineData("TB", false, 1)]
    [InlineData("BT", false, -1)]
    public void Mermaid13_SwimlaneBranchesFollowDeclarationOrder(string direction, bool across, int sign) {
        string source = $"swimlane-beta {direction}\nsubgraph First\nA --> B{{Decision}}\nB -->|yes| C[Pack]\nB -->|no| D[Backorder]\nend\nsubgraph Second\nE[Ship]\nend\nC --> E";
        PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        float Rank(string id) {
            return across ? Middle(scene, id).X : Middle(scene, id).Y;
        }

        Assert.True((Rank("C") - Rank("B")) * sign > 0);
        Assert.True((Rank("D") - Rank("C")) * sign > 0);
        Assert.Equal(Rank("C"), Rank("E"), 2);
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("LR")]
    public void Mermaid13_CompactSwimlanesKeepNestedAndCyclicNodesSeparate(string direction) {
        PixelScene scene = Arrange("swimlane-beta " + direction + Nested, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        ScenePart[] nodes = [.. scene.Parts.Where(part => part.Kind == ScenePartKind.Node)];
        for (int i = 0; i < nodes.Length; i++) {
            (Vector2 amin, Vector2 amax) = Bounds(scene, nodes[i].Id);
            for (int j = i + 1; j < nodes.Length; j++) {
                (Vector2 bmin, Vector2 bmax) = Bounds(scene, nodes[j].Id);
                Assert.True(amax.X <= bmin.X || bmax.X <= amin.X || amax.Y <= bmin.Y || bmax.Y <= amin.Y);
            }
        }
    }

    [Fact]
    public void Mermaid13_DecisionBranchAvoidsUnrelatedNodes() {
        const string source = "swimlane-beta LR\nsubgraph Customer\nA[Browse] --> B[Place order]\nend\nsubgraph Fulfillment\nC[Validate] --> D{In stock?}\nD -->|yes| E[Pack]\nD -->|no| F[Backorder]\nend\nsubgraph Delivery\nG[Ship] --> H[Notify customer]\nend\nB --> C\nE --> G";
        PixelScene scene = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        int edge = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Edge && part.Text == "yes");
        Assert.True(edge >= 0);
        ScenePart branch = scene.Parts[edge];
        Assert.Equal("D", scene.Parts[branch.From].Id);
        Assert.Equal("E", scene.Parts[branch.To].Id);
        Assert.True(branch.Directed);
        Vector2[] points = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edge && area.Line).Points!;
        foreach (ScenePart node in scene.Parts.Where(part => part.Kind == ScenePartKind.Node && part.Id is not ("D" or "E")))
            SwimlaneDirectRoutingTests.AssertAvoidsNode(scene, points, node.Id);
    }

    [Theory]
    [InlineData("", 0, 1)]
    [InlineData(" TB", 0, 1)]
    [InlineData(" BT", 0, -1)]
    [InlineData(" LR", 1, 0)]
    [InlineData(" RL", -1, 0)]
    public void Lanes_AreBesideEachOther_AndRanksGoAlongThem(string direction, int x, int y) {
        PixelScene scene = Arrange("swimlane-beta" + direction + Lanes);
        var way = new Vector2(x, y);
        string[] order = ["apply", "screen", "decide", "create", "notify", "sign"];
        for (int i = 1; i < order.Length; i++)
            // Mermaid 13 gives each lane its own ranks: a step into another lane can stay on its rank, but never goes back.
            Assert.True(Vector2.Dot(Middle(scene, order[i]) - Middle(scene, order[i - 1]), way) > -0.5f, order[i]);
        (Vector2 Min, Vector2 Max) a = Bounds(scene, "Applicant"), b = Bounds(scene, "Reviewer"), c = Bounds(scene, "sys");
        // As long as each other, and touching.
        bool across = x != 0;
        Assert.Equal(across ? a.Min.X : a.Min.Y, across ? c.Min.X : c.Min.Y, 1);
        Assert.Equal(across ? a.Max.X : a.Max.Y, across ? c.Max.X : c.Max.Y, 1);
        Assert.Equal(across ? a.Max.Y : a.Max.X, across ? b.Min.Y : b.Min.X, 1);
        Assert.Equal(across ? b.Max.Y : b.Max.X, across ? c.Min.Y : c.Min.X, 1);
        foreach ((string node, (Vector2 Min, Vector2 Max) lane) in new[] { ("apply", a), ("sign", a), ("screen", b), ("decide", b), ("create", c), ("notify", c) }) {
            (Vector2 min, Vector2 max) = Bounds(scene, node);
            Assert.True(min.X > lane.Min.X && min.Y > lane.Min.Y && max.X < lane.Max.X && max.Y < lane.Max.Y, node);
        }
        // In one lane and on one line.
        Assert.Equal(across ? Middle(scene, "apply").Y : Middle(scene, "apply").X, across ? Middle(scene, "sign").Y : Middle(scene, "sign").X, 1);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" BT")]
    [InlineData(" LR")]
    [InlineData(" RL")]
    public void Boxes_InLanes_HoldWhatIsInThem_AndNothingElse(string direction) {
        PixelScene scene = Arrange("swimlane-beta" + direction + Nested);
        var inside = new Dictionary<string, string[]> { ["Shop"] = ["a", "b", "c", "d", "g", "h", "Back", "Deep"], ["Back"] = ["c", "d", "g", "Deep"], ["Deep"] = ["g"], ["Post"] = ["e"], ["Empty"] = [] };
        foreach ((string group, string[] members) in inside) {
            (Vector2 low, Vector2 high) = Bounds(scene, group);
            Assert.True(high.X > low.X && high.Y > low.Y);
            foreach (ScenePart part in scene.Parts.Where(static part => part.Kind == ScenePartKind.Node)) {
                // A node beside Shop's is written in no lane.
                if (part.Id is "h" or "x")
                    continue;
                (Vector2 min, Vector2 max) = Bounds(scene, part.Id);
                bool within = min.X >= low.X && min.Y >= low.Y && max.X <= high.X && max.Y <= high.Y, apart = max.X <= low.X || min.X >= high.X || max.Y <= low.Y || min.Y >= high.Y;
                Assert.True(members.Contains(part.Id) ? within : apart, $"{part.Id} and {group} in '{direction}'");
            }
        }
        // No two nodes overlap.
        ScenePart[] nodes = [.. scene.Parts.Where(static part => part.Kind == ScenePartKind.Node)];
        foreach (ScenePart p in nodes) {
            foreach (ScenePart q in nodes) {
                (Vector2 Min, Vector2 Max) a = Bounds(scene, p.Id), b = Bounds(scene, q.Id);
                Assert.True(p == q || a.Max.X <= b.Min.X || b.Max.X <= a.Min.X || a.Max.Y <= b.Min.Y || b.Max.Y <= a.Min.Y, $"{p.Id} and {q.Id} overlap");
            }
        }
    }

    /// <summary>An edge is found beside its node, and what is found in a node's middle is the node: no line runs through one.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" LR")]
    public void Routes_GoAroundNodes(string direction) {
        foreach (string body in new[] { Lanes, Nested }) {
            PixelScene scene = Arrange("swimlane-beta" + direction + body);
            // The lines, not their labels: with Mermaid 13's lanes side by side, a label between two tasks of one rank can
            // reach over one of them.
            foreach (SceneArea area in scene.PartAreas.ToArray().Where(static area => area.Line)) {
                ScenePart edge = scene.Parts[area.Part];
                foreach (ScenePart node in scene.Parts.Where(part => part.Kind == ScenePartKind.Node)) {
                    if (node.Id != scene.Parts[edge.From].Id && node.Id != scene.Parts[edge.To].Id)
                        SwimlaneDirectRoutingTests.AssertAvoidsNode(scene, area.Points!, node.Id);
                }
            }
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("direction LR\n")]
    public void Mermaid13_UsecaseNoteOfAMemberStaysOutsideTheBoundary(string direction) {
        // Mermaid 13 (usecase layout/notes.ts): a note is never a member of a boundary; e2e usecase.spec.ts#8.
        PixelScene scene = Arrange("usecase-beta\n" + direction + "actor User\nsystemBoundary \"Authentication System\"\n  Login(\"Sign in\")\n  Reset[Reset password]\nend\nUser --> Login\nnote for Login \"Requires an active session\"");
        int note = scene.Parts.ToList().FindIndex(static part => part.Kind == ScenePartKind.Note);
        Assert.True(note >= 0);
        (Vector2 min, Vector2 max) = scene.PartBounds(note);
        (Vector2 low, Vector2 high) = Bounds(scene, "Authentication_System");
        bool inside = min.X >= low.X && min.Y >= low.Y && max.X <= high.X && max.Y <= high.Y;
        bool overlaps = min.X < high.X && max.X > low.X && min.Y < high.Y && max.Y > low.Y;
        Assert.False(inside || overlaps, $"note {min}-{max} in boundary {low}-{high}");
    }

    [Fact]
    public void GroupEndpoints_RetainBothRelationships() {
        using MermaidDocument document = Parse("swimlane-beta\nsubgraph L\na\nend\nsubgraph M\nb\nend\na --> M\na --> b");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(2, edges.Length);
        Assert.Equal("M", scene.Parts[edges[0].To].Id);
        Assert.Equal("b", scene.Parts[edges[1].To].Id);
    }

    [Fact]
    public void ManyNodes_AreDrawnInTime() {
        string source = "swimlane-beta\n" + string.Join('\n', Enumerable.Range(0, 8).Select(static lane => $"subgraph L{lane}\n" + string.Join('\n', Enumerable.Range(0, 60).Select(i => $"n{lane}_{i}")) + "\nend"))
            + "\n" + string.Join('\n', Enumerable.Range(1, 59).SelectMany(static i => Enumerable.Range(0, 8).Select(lane => $"n{lane}_{i - 1} --> n{(lane + i) % 8}_{i}")));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(488 + 472, Arrange(source).Parts.Count);
        // The steps are the limit, on every machine. The minute is no speed limit: it only stops a layout that hangs, for steps not counted.
        Assert.InRange(LaneWork.Spent, 1, 2 * LaneWork.Allowance(488, 472));
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 60);
    }

    // ----- use cases

    [Fact]
    public void Mermaid13_ColorsActorsBoundariesAndUsecasesAndRespectsStyles() {
        const string source = "usecase-beta\nactor Customer\nsystemBoundary Shop\nBrowse(\"Browse\")\nend\nCustomer --> Browse\nstyle Browse fill:#123456,stroke:#654321";
        static string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        string modern = Render(DiagramTheme.Default);
        Assert.Contains("fill=\"#fdf4ff\"", modern);
        Assert.Contains("stroke=\"#e879f9\"", modern);
        Assert.Contains("fill=\"#f5f3ff\"", modern);
        Assert.Contains("stroke=\"#a78bfa\"", modern);
        Assert.Contains("fill=\"#123456\"", modern);
        Assert.Contains("stroke=\"#654321\"", modern);
        (Vector2 min, Vector2 max) = Bounds(Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), "Browse");
        Assert.True(max.X - min.X >= 160);
        Assert.True(max.Y - min.Y >= 53.8f - 0.01f);
        Assert.DoesNotContain("fill=\"#fdf4ff\"", Render(DiagramTheme.Classic));
    }

    [Fact]
    public void Mermaid13_DefaultUsecaseHasTealFillAndBorder() {
        string svg = FlatSvg.EncodeToString(Arrange("usecase-beta\nBrowse(\"Browse\")", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Contains("fill=\"#f0fdfa\"", svg);
        Assert.Contains("stroke=\"#2dd4bf\"", svg);
    }

    [Fact]
    public void Mermaid13_UsecaseUsesReferenceActorAndLabelMetrics() {
        const string source = "usecase-beta\nactor Customer\nsystemBoundary Shop\n Browse(\"Browse\")\nend\nCustomer --> Browse";
        XNamespace ns = "http://www.w3.org/2000/svg";
        static XElement Render(PixelLayoutOptions options) {
            return XDocument.Parse(FlatSvg.EncodeToString(Arrange(source, options), new RasterOptions())).Root!;
        }

        XElement root = Render(new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal("391", root.Attribute("width")!.Value);
        Assert.Equal("162", root.Attribute("height")!.Value);
        Assert.Contains(root.Descendants(ns + "circle"), circle => (string?)circle.Attribute("r") == "12" && (string?)circle.Attribute("stroke") == "#a78bfa");
        Assert.Equal("14", Assert.Single(root.Descendants(ns + "text"), text => text.Value == "Customer").Attribute("font-size")!.Value);
        Assert.Equal("14", Assert.Single(root.Descendants(ns + "text"), text => text.Value == "Shop").Attribute("font-size")!.Value);
        Assert.Equal("12", Assert.Single(root.Descendants(ns + "text"), text => text.Value == "Browse").Attribute("font-size")!.Value);
        // One layout in every theme: the classic family draws the same actor, with its 16 px base font for the boundary
        // and the fixed actor and use case sizes.
        XElement classic = Render(new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic });
        Assert.Contains(classic.Descendants(ns + "circle"), circle => (string?)circle.Attribute("r") == "12");
        Assert.Equal("14", Assert.Single(classic.Descendants(ns + "text"), text => text.Value == "Customer").Attribute("font-size")!.Value);
        Assert.Equal("16", Assert.Single(classic.Descendants(ns + "text"), text => text.Value == "Shop").Attribute("font-size")!.Value);
        Assert.Equal("12", Assert.Single(classic.Descendants(ns + "text"), text => text.Value == "Browse").Attribute("font-size")!.Value);
    }

    [Fact]
    public void Usecases_HaveEverything() {
        using MermaidDocument document = Parse(Cases);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(DiagramDirection.LeftToRight, All<UsecaseDirection>(document).Single().Direction);
        UsecaseElement[] declared = [.. All<UsecaseElement>(document).Where(static element => element.Kind != UsecaseElementKind.Reference)];
        Assert.Equal(["Actor Customer", "Actor Broker", "Actor Staff", "Ellipse Browse", "Ellipse Checkout", "Rectangle Review", "Actor Clerk"], declared.Select(static element => element.Kind + " " + element.Id.ToString()));
        Assert.Equal((TextForm.SingleQuoted, "Order staff", "Employee"), (declared[2].LabelForm, declared[2].Label.ToString(), declared[2].Stereotype.ToString()));
        Assert.Equal((TextForm.Markdown | TextForm.Quoted, "Core"), (declared[4].LabelForm, declared[4].Stereotype.ToString()));
        // A quoted name is a name with its label: like a bare name, it declares no shape.
        Assert.True(All<UsecaseElement>(document).Single(static element => element.Id.SequenceEqual("Reset password")) is { IsQuoted: true, Kind: UsecaseElementKind.Reference });
        Assert.Equal(["type=hollow", "business=true", "type=awesome", "type=package", "type=package", "animate=true"], All<UsecaseMetadata>(document).Select(static data => data.Key.ToString() + "=" + data.Value.ToString()));
        List<UsecaseBoundary> boundaries = All<UsecaseBoundary>(document);
        Assert.Equal(["ordering/Ordering System", "Other system/Other system"], boundaries.Select(static boundary => boundary.Id.ToString() + "/" + boundary.Title.ToString()));
        Assert.Equal(["Browse", "Checkout", "Review"], Ids(boundaries[0].Elements));
        Assert.Equal(["Other_system", "starts"], All<UsecaseAssignment>(document).Select(static assignment => assignment.Target.ToString()));
        Assert.Equal(("OrderData", '{', '}'), (All<UsecaseJson>(document)[0].Id.ToString(), All<UsecaseJson>(document)[0].Body[0], All<UsecaseJson>(document)[0].Body[^1]));
        Assert.Equal("Checkout", All<UsecaseNote>(document).Single().Target.ToString());

        static List<string> Ids(SyntaxChildren<UsecaseElement> elements) {
            var ids = new List<string>();
            foreach (UsecaseElement element in elements)
                ids.Add(element.Id.ToString());
            return ids;
        }
    }

    [Theory]
    [InlineData("A --> B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1, "")]
    [InlineData("A-->B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1, "")]
    [InlineData("A <-- B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.Arrow, FlowchartArrowHead.None, 1, "")]
    [InlineData("A -- B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.None, 1, "")]
    [InlineData("A --o B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Circle, 1, "")]
    [InlineData("A o-- B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.Circle, FlowchartArrowHead.None, 1, "")]
    [InlineData("A --x B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Cross, 1, "")]
    [InlineData("A x-- B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.Cross, FlowchartArrowHead.None, 1, "")]
    [InlineData("A ----> B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 3, "")]
    [InlineData("A ---- B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.None, 3, "")]
    [InlineData("A -- says hi --> B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1, "says hi")]
    [InlineData("A -- \"a -- b\" ---> B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 2, "a -- b")]
    [InlineData("A -- \"`two\nlines`\" -- B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.None, 1, "two\nlines")]
    [InlineData("A <-- back -- B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.Arrow, FlowchartArrowHead.None, 1, "back")]
    [InlineData("A o-- why -- B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.Circle, FlowchartArrowHead.None, 1, "why")]
    [InlineData("A -- 1.5 € --x B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Cross, 1, "1.5 €")]
    [InlineData("A ..> : include B", "A B", UsecaseRelationKind.Include, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1, "")]
    [InlineData("A ..>:Extend B", "A B", UsecaseRelationKind.Extend, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1, "")]
    [InlineData("A --|> B", "A B", UsecaseRelationKind.Generalization, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1, "")]
    [InlineData("A e1@--> B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1, "")]
    [InlineData("1mg --> o2", "1mg o2", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1, "")]
    [InlineData("A -- \"Quoted end\"", "A Quoted end", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.None, 1, "")]
    [InlineData("A(\"a\") --> B[b]", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1, "")]
    [InlineData("actor A --> B", "A B", UsecaseRelationKind.Association, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1, "")]
    public void Relations_AreRead(string line, string ends, UsecaseRelationKind kind, FlowchartArrowHead start, FlowchartArrowHead end, int length, string label) {
        using MermaidDocument document = Parse("usecase-beta\n" + line);
        Assert.Empty(document.Diagnostics.ToArray());
        UsecaseRelation relation = All<UsecaseRelation>(document).Single();
        var names = new List<string>();
        foreach (UsecaseElement element in relation.Ends)
            names.Add(element.Id.ToString());
        Assert.Equal(ends, string.Join(' ', names));
        Assert.Equal((kind, start, end, length, label), (relation.Kind, relation.FromEnd, relation.ToEnd, relation.Length, relation.Label.ToString()));
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Theory]
    [InlineData("A --> ", DiagnosticCode.InvalidIdentifier)]
    [InlineData("A -> B", DiagnosticCode.InvalidLink)]
    [InlineData("A ---o B", DiagnosticCode.InvalidLink)]
    [InlineData("A o--- B", DiagnosticCode.InvalidLink)]
    [InlineData("A ..> B", DiagnosticCode.InvalidLink)]
    [InlineData("A ..> : use B", DiagnosticCode.InvalidLink)]
    [InlineData("A --> B C", DiagnosticCode.UnexpectedToken)]
    [InlineData("A --> B ; C", DiagnosticCode.UnexpectedToken)]
    [InlineData("A(\"a", DiagnosticCode.UnterminatedString)]
    [InlineData("A(a", DiagnosticCode.UnterminatedShape)]
    [InlineData("A(a[b])", DiagnosticCode.InvalidShapeLabel)]
    [InlineData("actor", DiagnosticCode.InvalidIdentifier)]
    [InlineData("actor A[a]", DiagnosticCode.InvalidLink)]
    [InlineData("actor end", DiagnosticCode.InvalidIdentifier)]
    [InlineData("actor A@{ type }", DiagnosticCode.InvalidAttributes)]
    [InlineData("A <<b", DiagnosticCode.InvalidAttribute)]
    [InlineData("A:::", DiagnosticCode.InvalidIdentifier)]
    [InlineData("direction XY", DiagnosticCode.InvalidDirection)]
    [InlineData("note A \"b\"", DiagnosticCode.InvalidNote)]
    [InlineData("note for A", DiagnosticCode.InvalidNote)]
    [InlineData("json A@{ \"a\": 1", DiagnosticCode.UnbalancedBracket)]
    [InlineData("systemBoundary S", DiagnosticCode.UnclosedBlock)]
    [InlineData("systemBoundary S\nA --> B\nend", DiagnosticCode.UnexpectedToken)]
    [InlineData("systemBoundary S\nnote for A \"b\"\nend", DiagnosticCode.UnexpectedToken)]
    [InlineData("skinparam x", DiagnosticCode.UnexpectedToken)]
    public void MalformedLines_ReportOnce(string line, DiagnosticCode code) {
        using MermaidDocument document = Parse("usecase-beta\n" + line);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.False(MermaidDiagram.TryArrange("usecase-beta\n" + line, out _));
    }

    [Theory]
    [InlineData("usecase-beta\nactor A\nusecase b\nA --> b", "A(label)")]
    [InlineData("usecase-beta\nA -> B", "'A --> B'")]
    [InlineData("wardley-beta\nA B", "'A -> B'")]
    public void LinkError_NamesTheTypesOwnForms(string source, string form) {
        using MermaidDocument document = Parse(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidLink, error.Code);
        Assert.Contains(form, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("source,target,value", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("actor A\nA(\"a\")", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("systemBoundary S\nA(a)\nend\nsystemBoundary T\nA(a)\nend", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("A e@--> B\nB e@--> A", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("actor A\nA ..> : include B", DiagnosticCode.InvalidEdge)]
    [InlineData("actor A\nA --|> B", DiagnosticCode.InvalidEdge)]
    [InlineData("json J@{}\nA --o J", DiagnosticCode.InvalidEdge)]
    [InlineData("systemBoundary S\nend\nA --> S", DiagnosticCode.InvalidEdge)]
    [InlineData("note for A \"b\"", DiagnosticCode.InvalidNote)]
    [InlineData("json J@{}\nnote for J \"b\"", DiagnosticCode.InvalidNote)]
    [InlineData("json J@{ \"a\": }", DiagnosticCode.InvalidJson)]
    [InlineData("actor A@{ color: red }", DiagnosticCode.InvalidAttributes)]
    [InlineData("actor A@{ type: awesome, business: true }", DiagnosticCode.InvalidAttributes)]
    [InlineData("actor A@{ type: hollow, icon: \"x\" }", DiagnosticCode.InvalidAttributes)]
    [InlineData("A[a]@{ business: true }", DiagnosticCode.InvalidAttributes)]
    [InlineData("A[a]\nA@{ type: hollow }", DiagnosticCode.InvalidAttributes)]
    [InlineData("Nothing@{ type: hollow }", DiagnosticCode.InvalidIdentifier)]
    public void WrongMeanings_AreReported(string body, DiagnosticCode code) {
        using MermaidDocument document = Parse("usecase-beta\n" + body);
        Assert.Null(OrNull.Arrange(document));
        Assert.Equal([code], Codes(document));
    }

    [Fact]
    public void Usecases_SayWhatTheyAre() {
        PixelScene scene = Arrange(Cases);
        string[] told = Told(scene);
        foreach (string expected in new[] {
            "The customer", "Broker", "«Employee»\nOrder staff", "«Core»\nCheck out\nnow", "Reset password", "Payment", "Ordering System", "OrderData", "Validates the cart",
            "Checkout → Payment: «include»", "Apply → Checkout: «extend»", "The customer → Checkout: places order", "Broker → The customer", "Staff → Review order: why",
        }) {
            Assert.True(told.Contains(expected), expected + " is not in: " + string.Join(" | ", told));
        }

        Assert.Equal(Part(scene, "Checkout"), scene.Parts[Array.IndexOf(told, "Validates the cart")].From);
        // Elements are in their boundary.
        (Vector2 low, Vector2 high) = Bounds(scene, "ordering");
        foreach (string id in new[] { "Browse", "Checkout", "Review" })
            Assert.True(Vector2.Clamp(Bounds(scene, id).Min, low, high) == Bounds(scene, id).Min && Vector2.Clamp(Bounds(scene, id).Max, low, high) == Bounds(scene, id).Max);
        Assert.False(Vector2.Clamp(Middle(scene, "Customer"), low, high) == Middle(scene, "Customer"));
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        foreach (string color in new[] { "#c8a02a", "#3572a5", "#6b46c1" })
            Assert.Contains(color, svg, StringComparison.OrdinalIgnoreCase);
        foreach (string cell in new[] { "items[0].name", "Book } &quot; x", "tags", "none", "{}" })
            Assert.Contains(cell.Replace("&quot;", "\"", StringComparison.Ordinal), XDocument.Parse(svg).Descendants().Where(static e => e.Name.LocalName == "text").Select(static e => e.Value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("direction TB\n")]
    [InlineData("direction BT\n")]
    [InlineData("direction RL\n")]
    public void Directions_AreKept(string direction) {
        PixelScene scene = Arrange("usecase-beta\n" + direction + "actor A\nA --> B");
        Vector2 way = Middle(scene, "B") - Middle(scene, "A");
        Vector2 wanted = direction.Contains("TB", StringComparison.Ordinal) ? new(0, 1) : direction.Contains("BT", StringComparison.Ordinal) ? new(0, -1) : direction.Contains("RL", StringComparison.Ordinal) ? new(-1, 0) : new(1, 0);
        Assert.True(Vector2.Dot(way, wanted) > 40);
    }

    [Fact]
    public void Width_TightensAndTurnsWideUsecaseGraphs() {
        const string source = "usecase-beta\ndirection LR\nactor Customer\nCustomer --> Browse\nBrowse --> Checkout\nCheckout --> Review\nReview --> Search\nSearch --> Pay";
        PixelScene baseline = Arrange(source);
        PixelScene wide = Arrange(source, new PixelLayoutOptions { Width = 1200 });
        Assert.Equal(FlatSvg.EncodeToString(baseline, new RasterOptions()), FlatSvg.EncodeToString(wide, new RasterOptions()));

        PixelScene narrow = Arrange(source, new PixelLayoutOptions { Width = 300 });
        Vector2 way = Middle(narrow, "Pay") - Middle(narrow, "Customer");
        Assert.True(MathF.Abs(way.Y) > MathF.Abs(way.X), $"Pay is at {way}; narrow width is {narrow.GetSize().Width}, baseline width is {baseline.GetSize().Width}");
        Assert.True(narrow.GetSize().Width < baseline.GetSize().Width);
    }

    [Fact]
    public void LongRelations_SpanRanks() {
        float one = Distance("A --> B"), three = Distance("A ----> B");
        Assert.True(three > one + 60);

        static float Distance(string line) {
            PixelScene scene = Arrange("usecase-beta\n" + line);
            return Middle(scene, "B").X - Middle(scene, "A").X;
        }
    }

    [Fact]
    public void Variants_LookDifferent() {
        string[] looks = [.. new[] { "actor A", "actor A@{ type: hollow }", "actor A@{ type: awesome }", "actor A@{ icon: \"x\" }", "actor A@{ business: true }", "A(A)", "A[A]", "A(A)@{ business: true }" }
            .Select(static line => FlatSvg.EncodeToString(Arrange("usecase-beta\n" + line), new RasterOptions()))];
        Assert.Equal(looks.Length, looks.Distinct().Count());
        Assert.NotEqual(Look("rect"), Look("package"));

        static string Look(string type) {
            return FlatSvg.EncodeToString(Arrange("usecase-beta\nsystemBoundary S@{ type: " + type + " }\nA(a)\nend"), new RasterOptions());
        }
    }

    [Fact]
    public void Duplicates_InJson_HaveTheirLastValueInTheirFirstPlace() {
        string svg = FlatSvg.EncodeToString(Arrange("usecase-beta\njson J@{ \"a\": 1, \"b\": 2, \"a\": 3 }"), new RasterOptions());
        List<string> texts = [.. XDocument.Parse(svg).Descendants().Where(static e => e.Name.LocalName == "text").Select(static e => e.Value)];
        Assert.Equal(["J", "a", "3", "b", "2"], texts);
    }

    // ----- both

    public static TheoryData<string> Sources => ["swimlane-beta" + Lanes, "swimlane-beta LR" + Lanes, "swimlane-beta BT" + Nested, "swimlane-beta RL" + Nested, Cases];

    [Theory]
    [MemberData(nameof(Sources))]
    public void EveryPart_IsInThePicture(string source) {
        foreach (DiagramTheme? theme in new[] { null, DiagramTheme.ClassicDark }) {
            PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme });
            string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
            Assert.DoesNotContain("NaN", svg, StringComparison.Ordinal);
            (int width, int height) = scene.GetSize();
            for (int i = 0; i < scene.Parts.Count; i++) {
                (Vector2 min, Vector2 max) = scene.PartBounds(i);
                Assert.True(min.X >= -1 && min.Y >= -1 && max.X <= width + 1 && max.Y <= height + 1, $"{scene.Parts[i]} at {min} to {max} is outside of {width} x {height}");
                Assert.NotEqual(min, max);
                Assert.True(scene.MarkPart(i));
            }
        }
    }

    [Fact]
    public void BrokenSources_DoNotThrow() {
        var random = new Random(21);
        using var context = new MermaidParserContext();
        foreach (string source in new[] { "swimlane-beta" + Lanes, "swimlane-beta LR" + Nested, Cases }) {
            for (int round = 0; round < 500; round++) {
                int at = random.Next(source.Length), length = random.Next(1, 14);
                string broken = round % 2 == 0 ? source.Remove(at, Math.Min(length, source.Length - at)) : source.Insert(at, "\"`[]{}():@<>-,'\n"[random.Next(16)].ToString());
                MermaidDocument document = context.ParseReused(broken);
                if (document.Parser is not null && OrNull.Arrange(document) is null)
                    Assert.NotEmpty(Codes(document));
            }
        }
    }

    /// <summary>A markdown string spans lines: a comment line in it is cut, as Mermaid 13 cuts it before it reads the diagram.</summary>
    [Fact]
    public void CommentLineInAMarkdownString_IsCut() {
        PixelScene scene = Arrange("usecase-beta\nC(\"`first\n%% not drawn\nlast`\")");
        Assert.Equal("first\nlast", scene.Parts[Part(scene, "C")].Text);
    }

    /// <summary>However a source ends.</summary>
    [Fact]
    public void EveryBeginning_IsRead() {
        using var context = new MermaidParserContext();
        for (int length = 12; length <= Cases.Length; length++)
            context.ParseReused(Cases[..length]);
    }

    [Fact]
    public void Parsing_AllocatesNothing() {
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => {
            context.ParseReused("swimlane-beta");
            context.ParseReused(Cases);
        }));
    }
}
