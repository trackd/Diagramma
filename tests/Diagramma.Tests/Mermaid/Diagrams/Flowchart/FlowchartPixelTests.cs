using System.Globalization;
using System.Numerics;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;
using Diagramma.Tests.Layout.Pixels.Layered;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

[Collection(SerialImaging.Name)]
public sealed class FlowchartPixelTests {
    private static readonly Dictionary<string, string> s_samples = new() {
        ["fixture"] = ImagingSamples.FixtureBlocks().First(static block => block.StartsWith("flowchart", StringComparison.Ordinal)),
        ["imaging"] = ImagingSamples.Flowchart,
        ["shapes"] = """
            flowchart TD
            A[Rectangle] --> B(Rounded) --> C([Stadium]) --> D[[Subroutine]]
            A --> E[(Database)] --> F((Circle)) --> G(((Double)))
            A --> H{Decision?} --> I{{Hexagon}} --> J[/Lean right/]
            H --> K[\Lean left\] --> L[/Trapezoid\] --> M[\Alternate/]
            """,
        ["edges"] = """
            flowchart LR
            A -->|solid| B
            A -.->|dotted| C
            A ==>|thick| D
            A ---|open| E
            B --> F
            C -- inline text --> F
            D --> F
            F --> F
            F -->|back to start| A
            """,
        ["clusters"] = """
            flowchart TB
            Start([Start]) --> a1
            subgraph one [Ingest]
              a1[Read] --> a2[Parse]
            end
            subgraph two [Process]
              direction LR
              b1[Validate] --> b2[Store]
              subgraph inner [Nested]
                c1[(Cache)] --> c2[(Log)]
              end
            end
            a2 -->|rows| b1
            b2 --> Stop([Stop])
            a1 -.-> c1
            one --> two
            """,
        ["isolated-direction"] = """
            flowchart TB
            subgraph row [Left to right]
              direction LR
              x --> y --> z
            end
            p --> row
            """,
        ["styles"] = """
            flowchart TD
            A[Plain] --> B[Filled]:::warm
            A --> C[Bold text here]
            subgraph S [Styled group]
              B --> D{Direct}
            end
            classDef warm fill:#8a3b12,stroke:#ffb454,color:#ffffff
            style C font-weight:bold,stroke-width:3px
            style D fill:#12408a,color:#ffffff
            style S fill:#202838,stroke:#5080c0
            """,
        ["long"] = """
            flowchart TD
            A["A label that is long enough to wrap onto several lines of text"] --> B{"Is this wide decision<br/>readable?"}
            B -->|"yes, it certainly is"| C["Two<br/>lines"]
            B -->|no| D[Überprüfung größer 漢字]
            C --> E[End]
            D --> E
            A --> E
            """,
        ["cycle"] = "flowchart TD\n A --> B\n B --> C\n C --> A\n C --> D\n D --> B\n D --> D",
        ["parallel"] = "flowchart LR\n A --> B\n A --> B\n A -->|two| B\n B --> A\n Lone\n Other",
        ["document"] = "flowchart TD\nA@{ shape: doc, label: \"Invoice\" } --> B@{ shape: document, label: \"A longer<br/>document label\" }\nB --> C[End]",
        ["triangles"] = "flowchart TD\nA@{ shape: tri, label: \"Extract<br/>records\" } --> B@{ shape: flip-tri, label: \"Manual file\" }\nB --> C[End]",
        ["delay"] = "flowchart TD\nA[Start] --> B@{ shape: delay, label: \"Wait<br/>for approval\" } --> C[End]",
        ["cloud"] = "flowchart TD\nA[Start] --> B@{ shape: cloud, label: \"Cloud<br/>service\" } --> C[End]",
        ["symbols"] = """
            flowchart TD
            A[Start] --> h@{ shape: hourglass, label: "Collate" } --> b@{ shape: bolt, label: "Link" } --> c@{ shape: cross-circ }
            A --> s@{ shape: sm-circ } --> d@{ shape: choice } --> p@{ shape: anchor } --> c
            h --> c
            b --> d
            b --> b
            """,
        ["variants"] = """
            flowchart TD
            A@{ shape: datastore, label: "Orders<br/>by day" } --> B@{ shape: notch-rect, label: "Card" } --> C@{ shape: notch-pent, label: "Loop limit" }
            A --> D@{ shape: lin-rect, label: "Lined" } --> E@{ shape: div-rect, label: "Divided" } --> F@{ shape: win-pane, label: "Storage" }
            A --> G@{ shape: tag-rect, label: "Tagged" } --> H@{ shape: sl-rect, label: "Manual input" } --> I@{ shape: folder, label: "F" }
            A --> J@{ shape: tag-doc, label: "Tagged document" } --> K@{ shape: lin-doc, label: "Lined document" } --> L@{ shape: h-cyl, label: "Queue" }
            A --> M@{ shape: lin-cyl, label: "Disk" } --> N@{ shape: bang, label: "Bang" }
            """,
        ["figures"] = """
            flowchart TD
            A@{ shape: person, label: "Customer" } --> B@{ shape: docs, label: "Orders<br/>and<br/>invoices" } --> C@{ shape: st-rect, label: "Workers" }
            A --> D@{ shape: console, label: "Shell" } --> E@{ shape: browser, label: "x" } --> F@{ shape: bucket, label: "one<br/>two<br/>three<br/>four<br/>five<br/>six<br/>seven<br/>eight<br/>nine<br/>ten" }
            A --> G@{ shape: flag, label: "Paper tape" } --> H@{ shape: bow-rect, label: "Stored<br/>data" } --> I@{ shape: curv-trap, label: "Display<br/>of<br/>results" }
            N@{ shape: brace, label: "Left note<br/>two lines" } -.- A
            A -.- O@{ shape: brace-r, label: "Right" } -.- P@{ shape: braces, label: "Both" }
            E --> E
            C --> B
            """,
        ["workflow"] = """
            flowchart TD
            commit([Commit pushed]) --> lint[Lint] & build
            """.Replace(" & build", "\n commit --> build[Build]", StringComparison.Ordinal) + """

            build --> unit[Unit tests]
            build --> e2e[End-to-end tests]
            lint --> gate{All green?}
            unit --> gate
            e2e --> gate
            gate -->|no| notify[Notify author]
            gate -->|yes| staging[(Staging)]
            staging --> smoke{Smoke test}
            smoke -->|pass| production[(Production)]
            smoke -->|fail| rollback[[Roll back]]
            rollback --> notify
            notify -.->|fix| commit
            """,
        ["large"] = ImagingSamples.LargeFlowchart(),
    };

    public static TheoryData<string> Names() => [.. s_samples.Keys];

    public static TheoryData<string, string> NamesAndDirections() {
        var data = new TheoryData<string, string>();
        foreach (string name in s_samples.Keys) {
            foreach (string direction in (string[])["TB", "BT", "LR", "RL"])
                data.Add(name, direction);
        }
        return data;
    }

    private static string WithDirection(string name, string direction) {
        string source = s_samples[name];
        int line = source.IndexOf('\n', StringComparison.Ordinal);
        return $"flowchart {direction}{source[line..]}";
    }

    [Fact]
    public void ALinkIntoAGroupsMember_LeavesTheOtherLinksWhereTheyAre() {
        // G --> p ends on the layout's line through G, which runs on inside the group and is not drawn there: it is no line that
        // n2 --> n3 has to keep off.
        const string Group = "flowchart BT\nsubgraph G [Group]\nn0\nn1\nn2\nn3\nn4\nn5\nn0 --> n1\nn0 --> n2\nn2 --> n3\nn1 --> n4\nn2 --> n5\nend\nG --> n1\nG --> p";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Group);
        Assert.True(FlowchartPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true, out _, out _, out FlowchartPixelLayout? layout));
        int box = layout.Boxes.ToList().FindIndex(item => item.Label == "n3");
        Assert.Equal(layout.Graph.Items[box].X, layout.Drawn[2].Route[^1].X, 0.1f);
    }

    [Theory]
    [CombinatorialCurves]
    public void ALinksOwnCurve_LeavesAndEntersOnTheFlowSides(string curve, string direction, string chart) {
        // Mermaid 13 draws every curve over the routed points (shared/src/svg/route.ts), whatever the other links have.
        using var context = new MermaidParserContext();
        string source = $"flowchart {direction}\nA e1@--> B\nA e2@--> C\nA e3@--> D\nlinkStyle default interpolate {chart}\ne1@{{ curve: {curve} }}\ne3@{{ curve: {curve} }}";
        Assert.True(FlowchartPixelLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true, out _, out _, out FlowchartPixelLayout? layout));
        bool down = direction is "TB" or "BT";
        float way = direction is "TB" or "LR" ? 1 : -1;
        LayeredGraph.Item[] items = layout.Graph.Items.ToArray();
        for (int e = 0; e < 3; e++) {
            Vector2[] route = layout.Drawn[e].Route;
            LayeredGraph.Edge edge = layout.Graph.Edges[e];
            float gap = down ? route[^1].Y - route[0].Y : route[^1].X - route[0].X;
            (LayeredGraph.Item from, LayeredGraph.Item to) = (items[edge.From], items[edge.To]);
            float between = down ? MathF.Abs(to.Center.Y - from.Center.Y) - ((from.Height + to.Height) / 2) : MathF.Abs(to.Center.X - from.Center.X) - ((from.Width + to.Width) / 2);
            Assert.Equal(between * way, gap, 0.1f);
        }
    }

    private sealed class CombinatorialCurvesAttribute : Xunit.Sdk.DataAttribute {
        private static readonly string[] s_curves = ["basis", "bumpX", "bumpY", "cardinal", "catmullRom", "monotoneX", "monotoneY", "natural", "linear", "step", "stepBefore", "stepAfter", "rounded"];

        public override IEnumerable<object[]> GetData(System.Reflection.MethodInfo testMethod) =>
            from curve in s_curves from direction in (string[])["TB", "LR", "BT", "RL"] from chart in (string[])["rounded", "basis", "linear", "step"] select new object[] { curve, direction, chart };
    }

    [Theory]
    [InlineData("stepBefore")]
    [InlineData("stepAfter")]
    public void AStepNearAnEnd_MovesOnlyBetweenNeighbouringRanks(string curve) {
        using var context = new MermaidParserContext();
        Assert.True(FlowchartPixelLayout.Arrange(context.ParseReused($"flowchart TB\nA --> B\nB --> C\nC --> D\nA --> D\nA --> E\nlinkStyle default interpolate {curve}"), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true, out _, out _, out FlowchartPixelLayout? layout));
        LayeredGraph.Item[] items = layout.Graph.Items.ToArray();
        for (int e = 0; e < 5; e++) {
            Vector2[] route = layout.Drawn[e].Route;
            LayeredGraph.Edge edge = layout.Graph.Edges[e];
            for (int k = 1; k < route.Length; k++) {
                for (int i = 0; i < items.Length; i++) {
                    if (i != edge.From && i != edge.To)
                        Assert.False(PixelRoutes.Crosses(route[k - 1] - ShiftOf(layout), route[k] - ShiftOf(layout), new(items[i].Left, items[i].Top), new(items[i].Right, items[i].Bottom)), $"{curve} {e} {i}");
                }
            }
        }
        Vector2[] near = layout.Drawn[4].Route;
        Assert.Equal(4, near.Length);
        bool before = curve == "stepBefore";
        Assert.True(before == (MathF.Abs(near[1].Y - near[0].Y) < MathF.Abs(near[3].Y - near[2].Y)));

        static Vector2 ShiftOf(FlowchartPixelLayout layout) {
            return layout.DrawnLabel(0) - layout.Graph.Edges[0].Label;
        }
    }

    [Fact]
    public void AGroupLinksLabel_IsClearOfALineFromOutside() {
        LayeredGraph graph = Laid("flowchart TB\nOut --> In\nsubgraph Sub\nIn\nend\nSub -->|starts| In");
        LayeredGraph.Edge edge = graph.Edges[1];
        float half = edge.LabelWidth / 2;
        Assert.True(MathF.Abs(graph.Route(0)[^1].X - edge.Label.X) > half, $"{graph.Route(0)[^1].X} {edge.Label.X} {half}");
        Assert.InRange(graph.Route(1)[0].X, edge.Label.X - half, edge.Label.X + half);
    }

    [Fact]
    public void AGroupLinksLabel_IsBelowTheTitleItsLineStartsBeside() {
        LayeredGraph graph = Laid("flowchart TB\nsubgraph f [Work]\na[Plan] --> b[Do]\nend\nf -->|start| a\nb -->|back| f");
        LayeredGraph.Item group = graph.Items[0];
        for (int e = 1; e < 3; e++)
            Assert.True(graph.Edges[e].Label.Y - (graph.Edges[e].LabelHeight / 2) > group.Top + 24, $"{graph.Edges[e].Label.Y} {group.Top}");
    }

    private static LayeredGraph Laid(string source) {
        using var context = new MermaidParserContext();
        Assert.True(FlowchartPixelLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true, out _, out _, out FlowchartPixelLayout? layout));
        return layout.Graph;
    }

    [Theory]
    [InlineData("A(-this is an ellipse-)", 204, 60)]
    [InlineData("A@{ icon: \"fa:user\", form: \"square\", label: \"User Icon\", pos: \"t\", h: 60 }", 84, 108)]
    public void EllipsesAndIcons_HaveMermaid13sSize(string node, int width, int height) {
        using var context = new MermaidParserContext();
        Assert.True(FlowchartPixelLayout.Arrange(context.ParseReused("flowchart TD\n" + node), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, false, out _, out Vector2 size, out _));
        Assert.Equal(width, MathF.Ceiling(size.X));
        Assert.Equal(height, MathF.Ceiling(size.Y));
    }

    [Fact]
    public void SwimlaneLabel_BetweenTasksSideBySideKeepsOffBoth() {
        // Mermaid 13's swimlane makes an edge label a node of the layout (edgeLabelNodes.ts) and anchors it on the route clear of
        // the nodes (labelAnchoring.ts): a long label between two tasks on one rank gets room of its own rather than lying on them.
        const string Source = """
            swimlane-beta TB
              subgraph L1[Intake]
                A[Collect request]
              end
              subgraph L2[Review]
                B[Review request]
              end
              A -- a rather long label between them --> B
            """;
        foreach (DiagramTheme theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            Arrange(Source, out PixelScene scene, new PixelLayoutOptions { DefaultTheme = theme });
            int edge = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Edge);
            SceneArea label = scene.PartAreas.ToArray().Single(area => area.Part == edge && !area.Line);
            SceneArea[] nodes = [.. scene.PartAreas.ToArray().Where(area => scene.Parts[area.Part].Kind == ScenePartKind.Node)];
            Assert.Equal(2, nodes.Length);
            foreach (SceneArea node in nodes) {
                Assert.False(label.Min.X < node.Max.X && node.Min.X < label.Max.X && label.Min.Y < node.Max.Y && node.Min.Y < label.Max.Y,
                    $"{theme == DiagramTheme.Classic}: the label {label.Min}-{label.Max} lies on {scene.Parts[node.Part].Id} {node.Min}-{node.Max}");
            }
        }
    }

    [Fact]
    public void SwimlaneEdges_AvoidCrossingTheRoutesBeforeThem() {
        // Mermaid 13's swimlane router (orthogonalRouter/router.ts): edges between lanes route first, then the shorter, and a step
        // across an earlier route costs 1000, so the three Disagree exits go round the drawing rather than through the column.
        const string Source = """
            swimlane-beta TD
            subgraph X1
              A(Start)
              B{{B------}}
              I[I]
              id1[(Database)]
            end
            subgraph X3
              Sys1
              E
            end
            subgraph X2
              C{{C------------}}
              D{{D}}
              F
              G@{ shape: notch-pent }
              H
              exit(Exit)
            end
              A --> Sys1
              --> B
              -->|Agree| C
              -->|Agree| D
              -->|Agree| E
              --> F
              --> G
              --> H[H-]
              --> I
              --> exit
              B -->|Disagree| exit
              C -->|Disagree| exit
              D -->|Disagree| exit
            """;
        Arrange(Source, out PixelScene scene, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Vector2[][] routes = [.. scene.PartAreas.ToArray().Where(static area => area.Line).Select(static area => area.Points!)];
        Assert.Equal(13, routes.Length);
        Assert.Equal(0, Crossings(routes));

        static int Crossings(Vector2[][] routes) {
            int count = 0;
            for (int i = 0; i < routes.Length; i++) {
                for (int j = i + 1; j < routes.Length; j++) {
                    for (int a = 1; a < routes[i].Length; a++) {
                        for (int b = 1; b < routes[j].Length; b++) {
                            if (Turn(routes[i][a - 1], routes[i][a], routes[j][b - 1]) * Turn(routes[i][a - 1], routes[i][a], routes[j][b]) < -0.01f
                                && Turn(routes[j][b - 1], routes[j][b], routes[i][a - 1]) * Turn(routes[j][b - 1], routes[j][b], routes[i][a]) < -0.01f) {
                                count++;
                            }
                        }
                    }
                }
            }

            return count;
        }

        static float Turn(Vector2 a, Vector2 b, Vector2 c) {
            return ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
        }
    }

    /// <summary>
    /// 13.0.0 spreads every property of a checked style over the outline and the label (core/src/svg/declarations.ts checkStyle; found by
    /// tools/mermaid-comparison/style-effects.mjs): ours read them and drew none of these.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\nA[Orders]\nstyle A rx:12\n", "rx=\"12\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A ry:9px\n", "rx=\"9\"")]
    [InlineData("flowchart LR\nA[Orders]:::hot\nclassDef hot RX:6pt\n", "rx=\"8\"")]
    [InlineData("flowchart LR\nA[Orders]:::hot\nclassDef hot rx:12\nstyle A rx:5 !important\n", "rx=\"5\"")]
    [InlineData("classDiagram\nclass A\nstyle A rx:12\n", "rx=\"12\"")]
    [InlineData("stateDiagram-v2\nA --> B\nstyle A rx:12\n", "rx=\"12\"")]
    [InlineData("erDiagram\nA {\nint id\n}\nstyle A rx:12\n", "rx=\"12\"")]
    [InlineData("requirementDiagram\nelement b {\ntype: part\n}\nstyle b rx:12\n", "rx=\"12\"")]
    [InlineData("block\nA[\"Orders\"]\nstyle A rx:12\n", "rx=\"12\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A fill:#f96,fill-opacity:0.4\n", "fill-opacity=\"0.4\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A stroke:#c0f,stroke-opacity:40%\n", "stroke-opacity=\"0.4\"")]
    [InlineData("flowchart LR\nA --> B\nlinkStyle 0 stroke:#c0f,stroke-opacity:0.4\n", "stroke-opacity=\"0.4\"")]
    [InlineData("flowchart LR\nA e1@--> B\nclassDef hot stroke:#c0f\nclass e1 hot\n", "stroke=\"#cc00ff\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A letter-spacing:3px\n", "letter-spacing=\"3\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A font-weight:300\n", "font-weight=\"300\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A font-style:oblique\n", "font-style=\"italic\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A font-family:Georgia, serif\n", "font-family=\"Georgia, serif,")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A stroke-linejoin:round\n", "stroke-linejoin=\"round\"")]
    [InlineData("flowchart LR\nA --> B\nlinkStyle 0 stroke-width:4px,stroke-linejoin:bevel\n", "stroke-linejoin=\"bevel\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A stroke-dasharray:6 3,stroke-linecap:round\n", "stroke-linecap=\"round\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A text-decoration:overline\n", "text-decoration=\"overline\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A text-decoration:underline overline line-through\n", "text-decoration=\"underline overline line-through\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A letter-spacing:10%\n", "letter-spacing=\"1.4\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A font-weight:900\n", "font-weight=\"bold\"")]
    [InlineData("flowchart LR\nA[Orders]\nstyle A font-family:Courier New\n", "font-family=\"Courier New,")]
    [InlineData("stateDiagram-v2\nA --> B\nstyle A fill:#f96\n", "fill=\"#1f2240\"")]
    [InlineData("json\n{\"a\":\"b\"}\nstyle a opacity:0.5\n", "fill-opacity=\"0.5\"")]
    [InlineData("c4-beta\nperson a \"A\"\nperson b \"B\"\na --> b : \"Reads\" :::slow\nstyle slow line:dashed\n", "stroke-dasharray=\"3 3\"")]
    [InlineData("flowchart LR\nsubgraph G\nA\nend\nA --> B\nstyle G fill:#f96,fill-opacity:0.3\n", "fill=\"#ffe0d1\"")]
    [InlineData("zenuml\n group Shop #ffd9b3 { A B }\n A.order() {\n B.pay()\n }\n", "rx=\"2\" fill=\"#ffd9b3\"")]
    [InlineData("json\n{\"a\":\"b\"}\nstyle a fill:gold !important\n", "fill=\"#ffd700\"")]
    [InlineData("stateDiagram-v2\n[*] --> A\nclassDef hot stroke-dasharray:6 3\nclass A hot\n", "stroke-dasharray=\"6 3\"")]
    [InlineData("treemap-beta\n\"S\":::hot\n  \"L\": 5\nclassDef hot text-decoration:underline\n", "text-decoration=\"underline\"")]
    public void Mermaid13_StyleProperties_AreDrawn(string source, string expected) {
        string svg = StyledSvg(source);
        Assert.Contains(expected, svg);
        XDocument.Parse(svg);
    }

    /// <summary>
    /// 13.0.0 fades a shape's element, so that its outline and its shadow fade with its fill as one, and its words by the same share: the shadow
    /// showed through the fill, and a block's words stayed dark.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\nA[Orders]\nstyle A opacity:0.5\n")]
    [InlineData("block\nA[\"Orders\"]\nstyle A opacity:0.5\n")]
    [InlineData("stateDiagram-v2\nOrders --> B\nstyle Orders opacity:0.5\n")]
    [InlineData("classDiagram\nclass Orders\nstyle Orders opacity:0.5\n")]
    [InlineData("usecase\nA(Orders)\nstyle A opacity:0.5\n")]
    public void Opacity_FadesAShapeOnce_AndItsWords(string source) {
        var svg = XDocument.Parse(StyledSvg(source));
        XElement group = Assert.Single(svg.Descendants(), static e => e.Name.LocalName == "g" && (string?)e.Attribute("opacity") == "0.5");
        Assert.NotEmpty(group.Elements());
        Assert.DoesNotContain(group.Elements(), static e => (string?)e.Attribute("stroke-opacity") == "0.5" || (string?)e.Attribute("fill-opacity") == "0.5");
        XElement text = svg.Descendants().First(static e => e.Name.LocalName == "text" && e.Value == "Orders");
        Assert.Equal("0.5", (string?)text.Attribute("fill-opacity") ?? (string?)text.Attribute("opacity"));
    }

    /// <summary>A property that nothing draws says so from every form of a style, and once.</summary>
    [Theory]
    [InlineData("flowchart LR\nA --> B\nstyle A mix-blend-mode:multiply\n")]
    [InlineData("flowchart LR\nA:::hot --> B\nclassDef hot mix-blend-mode:multiply\n")]
    [InlineData("flowchart LR\nA --> B\nlinkStyle 0 mix-blend-mode:multiply\n")]
    [InlineData("stateDiagram-v2\nA --> B\nstyle A mix-blend-mode:multiply\n")]
    [InlineData("classDiagram\nclass A\nstyle A mix-blend-mode:multiply\n")]
    [InlineData("block\nA\nstyle A mix-blend-mode:multiply\n")]
    public void MixBlendMode_IsReportedFromEveryForm(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Diagnostic notice = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, notice.Code);
        Assert.Contains("mix-blend-mode", document.Text(notice.Span).ToString());
    }

    /// <summary>13.0.0 runs a thick line up to its label's box; ours stopped its own width short of it.</summary>
    [Fact]
    public void AThickLine_ReachesItsLabel() {
        var svg = XDocument.Parse(StyledSvg("flowchart LR\nA -->|yes| B\nlinkStyle 0 stroke-width:4px\n"));
        XElement[] halves = [.. svg.Descendants().Where(static e => e.Name.LocalName == "path" && (string?)e.Attribute("stroke-width") == "4")];
        Assert.Equal(2, halves.Length);
        XElement box = svg.Descendants().First(static e => (string?)e.Attribute("rx") == "6");
        float left = Number(box, "x"), right = left + Number(box, "width");
        // The box is drawn over the line, so its round ends are under it.
        Assert.InRange(End(halves[0], last: true), left - 0.1f, left + 0.6f);
        Assert.InRange(End(halves[1], last: false), right - 0.6f, right + 0.1f);

        static float Number(XElement element, string name) {
            return float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);
        }

        static float End(XElement path, bool last) {
            string[] points = ((string)path.Attribute("d")!).TrimStart('M').Split([' ', 'C'], StringSplitOptions.RemoveEmptyEntries);
            return float.Parse((last ? points[^1] : points[0]).Split(',')[0], CultureInfo.InvariantCulture);
        }
    }

    /// <summary>A style's words reach the SVG only as numbers and colours read here, or as a family list of checked characters.</summary>
    [Theory]
    [InlineData("rx:1e9")]
    [InlineData("rx:-5")]
    [InlineData("rx:12\"onload=\"x")]
    [InlineData("letter-spacing:3px\"onload=\"x")]
    [InlineData("stroke-opacity:url(x)")]
    [InlineData("font-family:a\"onload=\"x")]
    [InlineData("font-family:a<script>onload=x")]
    public void Mermaid13_StyleValues_NothingUnreadIsWritten(string style) {
        string svg = StyledSvg($"flowchart LR\nA[Orders]\nstyle A {style}\n");
        Assert.DoesNotContain("onload=", svg);
        Assert.DoesNotContain("1e9", svg);
        XDocument.Parse(svg);
    }

    /// <summary>A spaced label is measured as it is drawn, so it breaks where it no longer fits its box; 13.0.0 measures it without the spacing.</summary>
    [Fact]
    public void LetterSpacing_IsMeasured() {
        static float Height(string svg) {
            return float.Parse(((string)XDocument.Parse(svg).Root!.Attribute("viewBox")!).Split(' ')[3], CultureInfo.InvariantCulture);
        }

        float plain = Height(StyledSvg("flowchart LR\nA[Orders of the store]\n")), spaced = Height(StyledSvg("flowchart LR\nA[Orders of the store]\nstyle A letter-spacing:3px\n"));
        Assert.True(spaced > plain + 10, $"{plain} {spaced}");
    }

    private static string StyledSvg(string source) {
        using var context = new MermaidParserContext();
        return FlatSvg.EncodeToString(MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
    }

    /// <summary>
    /// 13.0.0 (gitneo caps probe; diagram-flowchart render/render.ts edgeLine): the edges' group draws round caps, a dotted edge
    /// butt ones, and an author's <c>stroke-linecap</c> (core svg/declarations.ts LINE_CAPS) wins over both: link 0 (solid, 5 5)
    /// is round, link 1 (dotted, 8 3) butt, link 2 butt as written and link 3 square as written. They were all butt.
    /// </summary>
    [Fact]
    public void Mermaid13_LinkDashes_EndAsMermaidCapsThem() {
        const string source = "flowchart LR\n  A --> B\n  B -.-> C\n  C --> D\n  D --> E\n  linkStyle 0 stroke-dasharray: 5 5\n  linkStyle 1 stroke-dasharray: 8 3\n"
            + "  linkStyle 2 stroke-dasharray: 6 4,stroke-linecap: butt\n  linkStyle 3 stroke-dasharray: 6 4 2 4,stroke-linecap: square\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.NotRendered);
        XElement[] dashed = [.. XDocument.Parse(svg).Descendants().Where(static e => e.Attribute("stroke-dasharray") is not null)];
        Assert.Equal(["5 5", "8 3", "6 4", "6 4 2 4"], dashed.Select(static e => (string)e.Attribute("stroke-dasharray")!));
        Assert.Equal([null, "butt", "butt", "square"], dashed.Select(static e => (string?)e.Attribute("stroke-linecap")));
    }

    /// <summary>
    /// 13.0.0 (gitneo anim probes; diagram-flowchart and diagram-agentflow render/render.ts edgeLine, shared/src/svg/document.ts
    /// animateEdge): an animated edge (<c>animate: true</c>, <c>animation: fast|slow</c>) draws 9 5 in place of its own pattern,
    /// a dotted arrow's and a linkStyle's, with round caps unless the author sets one, and SVG moves it with a SMIL animate,
    /// 20 s fast, 50 s slow. They were solid, or dotted, and reported as not rendered.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\n  A e1@--> B\n  B e2@-.-> C\n  C e3@--> D\n  e1@{ animation: slow }\n  e2@{ animate: true }\n  e3@{ animate: true }\n  linkStyle 2 stroke-dasharray: 2 2,stroke-linecap: square\n",
        "50 20 20", "- - square")]
    [InlineData("agentflow\nA e1@--> B\nB e2@-.- C\ne1@{ animate: true }\ne2@{ animation: slow }\n", "20 50", "- -")]
    public void Mermaid13_AnimatedEdges_DrawNineFiveAndMoveInSvg(string source, string seconds, string caps) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.NotRendered);
        XElement[] dashed = [.. XDocument.Parse(svg).Descendants().Where(static e => e.Attribute("stroke-dasharray") is not null)];
        Assert.All(dashed, static e => Assert.Equal("9 5", (string?)e.Attribute("stroke-dasharray")));
        Assert.Equal(seconds, string.Join(' ', dashed.Select(static e => (string?)e.Elements().Single(static c => c.Name.LocalName == "animate").Attribute("dur"))));
        Assert.Equal(caps, string.Join(' ', dashed.Select(static e => (string?)e.Attribute("stroke-linecap") ?? "-")));
    }

    /// <summary>
    /// 13.0.0's own dashes, the same in every theme family and all cut square (gitneo dt probes, 12 themes; the types'
    /// render/render.ts, diagram-block render/edges.ts): a dotted flowchart, agentflow and block edge 2 2, a class `..` line 3 3
    /// and its note line 2 2, a non-identifying ER line 8 8, a state's note line 5 5 and its regions' divider 10 10, a requirement
    /// relation 10 7. An offset moves a dotted edge's dashes, and 0 makes it solid. Flowchart, block, ER and state note lines had
    /// dashes that grew with the line's width, with round caps. Swimlane edges take the flowchart's patterns, a use case's include,
    /// extend and note lines are 3 3 (diagram-usecase render/edges.ts, metrics.ts), and both draw the author's dashes, offset, cap
    /// and animation.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\nA -.-> B\nB -.-> C\nC -.-> D\nD -.-> E\nlinkStyle 1 stroke-dashoffset:1\nlinkStyle 2 stroke-dasharray:0\nlinkStyle 3 stroke-linecap:round\n", "2 2 butt,2 2 @1 butt,2 2 round")]
    [InlineData("agentflow\nA --> B\nB -.- C\n", "2 2 butt")]
    [InlineData("block-beta\ncolumns 3\nA space B\nA -.-> B\n", "2 2 butt")]
    [InlineData("classDiagram\nA ..> B\nnote for A \"n\"\n", "3 3 butt,2 2 butt")]
    [InlineData("erDiagram\nA ||..o{ B : may\n", "8 8 butt")]
    [InlineData("stateDiagram-v2\nstate C {\n X\n --\n Y\n}\nnote right of C\n n\nend note\n", "10 10 butt,5 5 butt")]
    [InlineData("requirementDiagram\nrequirement r {\nid: 1\n}\nelement e {\ntype: s\n}\ne - satisfies -> r\n", "10 7 butt")]
    [InlineData(SwimlaneDashes, "9 5 round 20s,9 5 butt 50s,12 4 2 4 @3 round,10 6 butt,2 2 square,2 2 butt")]
    [InlineData(UsecaseDashes, "9 5 round 20s,9 5 round 50s,9 5 square 20s,3 3 butt,12 4 2 4 @3 butt,10 6 round")]
    public void Mermaid13_DashPatterns_AreDrawnAsMermaidWritesThem(string source, string expected) {
        foreach (string theme in (string[])["default", "redux", "neo", "classic"]) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused($"---\nconfig:\n  theme: {theme}\n---\n{source}");
            string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
            Assert.DoesNotContain(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.NotRendered);
            // A labelled line is drawn in two pieces.
            var drawn = new List<string>();
            foreach (XElement line in XDocument.Parse(svg).Descendants().Where(static e => e.Attribute("stroke-dasharray") is not null)) {
                string dash = $"{line.Attribute("stroke-dasharray")!.Value}{(line.Attribute("stroke-dashoffset") is { } offset ? $" @{offset.Value}" : "")} {(string?)line.Attribute("stroke-linecap") ?? "round"}"
                    + (line.Elements().SingleOrDefault(static e => e.Name.LocalName == "animate") is { } moving ? $" {moving.Attribute("dur")!.Value}s" : "");
                if (drawn.Count == 0 || drawn[^1] != dash)
                    drawn.Add(dash);
            }
            Assert.Equal(expected.Split(',').Order(), drawn.Distinct().Order());
        }
    }

    /// <summary>
    /// 13.0.0's bang (shared/src/shapes/extended.ts bangPoints): 14 spikes from the top, the notches at 0.82 of the way out, in
    /// the view 13.0.0 gives it. An edge ends on the line between the spikes' tips, never in a notch: the side of the box is one.
    /// </summary>
    [Fact]
    public void Bang_HasMermaid13Spikes_AndEdgesStopAtTheirTips() {
        string svg = Rendered("default", "n@{ shape: bang, label: \"Hi there\" }");
        Assert.Contains("viewBox=\"0 0 196 81\"", svg, StringComparison.Ordinal);
        float[] at = [.. XDocument.Parse(svg).Descendants().Last(static e => e.Name.LocalName == "polygon").Attribute("points")!.Value
            .Split(' ', ',').Select(static number => float.Parse(number, CultureInfo.InvariantCulture))];
        Assert.Equal(56, at.Length);
        // 13.0.0's points, from the box's centre at 98,40.05: a tip, a notch, a tip, and the notch at the right.
        (int Point, float X, float Y)[] points = [(0, 0, -32.05f), (1, 16.42f, -25.62f), (2, 39.05f, -28.88f), (7, 73.8f, 0)];
        foreach ((int point, float x, float y) in points) {
            Assert.Equal(98 + x, at[point * 2], 0.02f);
            Assert.Equal(40.05f + y, at[(point * 2) + 1], 0.02f);
        }

        // The spikes above and below the side stand 87.74 px out, the notch between them 73.8.
        XElement line = XDocument.Parse(Rendered("default", "n@{ shape: bang, label: \"Hi there\" } --- B")).Descendants()
            .Single(static e => e.Name.LocalName is "path" or "line" or "polyline" && e.Attribute("stroke") is not null && (string?)e.Attribute("fill") is null or "none");
        string start = line.Name.LocalName == "line" ? line.Attribute("x1")!.Value : line.Attribute(line.Name.LocalName == "path" ? "d" : "points")!.Value.TrimStart('M').Split(',', ' ')[0];
        Assert.Equal(98 + 87.74f, float.Parse(start, CultureInfo.InvariantCulture), 0.05f);
    }

    /// <summary>
    /// The solid symbols (13.0.0 in Edge, 12 themes): a filled circle of 7 and a 10 x 70 bar in the ink of a node's outline, the
    /// indigo themes' in the lines', each outlined at the theme's width; a stop circle of 9 filled as a node with a solid one of
    /// 5 in it. An author's fill reaches only the stop circle's disc.
    /// </summary>
    [Theory]
    [InlineData("classic", "#9370db", "#ececff", "1")]
    [InlineData("forest", "#13540c", "#cde498", "1")]
    [InlineData("neutral", "#999999", "#eeeeee", "1")]
    [InlineData("default", "#1f2240", "#f0f1fe", "2")]
    [InlineData("dark", "#e8e9f7", "#23254a", "2")]
    [InlineData("redux", "#28253d", "#ffffff", "2")]
    public void SolidSymbols_TakeTheOutlinesInk(string theme, string ink, string disc, string width) {
        XElement[] drawn = [.. XDocument.Parse(Rendered(theme, "a@{ shape: f-circ }\nb@{ shape: fr-circ }\nc@{ shape: fork }")).Descendants()
            .Where(static e => e.Name.LocalName is "circle" || (e.Name.LocalName is "rect" && (string?)e.Attribute("width") == "10"))];
        Assert.Equal(["5", "7", "9", "bar"], drawn.Select(static e => (string?)e.Attribute("r") ?? "bar").Distinct().Order());
        foreach (IGrouping<string, XElement> symbol in drawn.GroupBy(static e => (string?)e.Attribute("r") ?? "bar")) {
            Assert.Equal(symbol.Key == "9" ? disc : ink, Assert.Single(symbol, static e => (string?)e.Attribute("fill") is not (null or "none")).Attribute("fill")!.Value);
            XElement line = Assert.Single(symbol, static e => e.Attribute("stroke") is not null);
            Assert.Equal((ink, width), (line.Attribute("stroke")!.Value, line.Attribute("stroke-width")!.Value));
        }

        string styled = Rendered(theme, "a@{ shape: f-circ }\nb@{ shape: fr-circ }\nc@{ shape: fork }\nstyle a fill:#ffaa00\nstyle b fill:#ffaa00\nstyle c fill:#ffaa00");
        XElement filled = Assert.Single(XDocument.Parse(styled).Descendants(), static e => (string?)e.Attribute("fill") == "#ffaa00");
        Assert.Equal("9", (string?)filled.Attribute("r"));
    }

    /// <summary><c>( )</c> has the theme's radius (shared/src/shapes/basic.ts rounded): 5, 12 in the modern themes, 3 in neo.</summary>
    [Theory]
    [InlineData("classic", "5")]
    [InlineData("default", "12")]
    [InlineData("redux", "12")]
    [InlineData("neo", "3")]
    public void RoundedNode_HasTheThemesRadius(string theme, string radius) =>
        Assert.Contains($"rx=\"{radius}\"", Rendered(theme, "n(Hi there)"), StringComparison.Ordinal);

    [Theory]
    [InlineData("flowchart LR\nA --> B\nB --o C\nC --x D")]
    [InlineData("agentflow LR\nA --> B")]
    [InlineData("swimlane-beta LR\nsubgraph L1\nA --> B\nB --o C\nC --x D\nend")]
    [InlineData("block-beta\ncolumns 7\nA space B space C space D\nA --> B\nB --o C\nC --x D")]
    public void EdgeEnds_HaveTheThemesSizeAndGap(string body) {
        // 13.0.0's arrowhead, circle and cross (shared/src/svg/arrowheads.ts): the modern themes' and the classic family's.
        bool all = body.Contains("--o", StringComparison.Ordinal);
        foreach ((string theme, float length, float width, float radius, float cross) in ((string, float, float, float, float)[])[
            ("default", 10.5f, 12.78f, 7, 10.4f), ("neo", 10.5f, 12.78f, 7, 10.4f), ("redux", 10.5f, 12.78f, 7, 10.4f), ("classic", 8, 8, 5.5f, 9), ("forest", 8, 8, 5.5f, 9)]) {
            XElement[] drawn = Drawn(theme, "", body);
            Assert.Contains(drawn, element => {
                if (element.Name.LocalName != "polygon")
                    return false;
                float[] at = [.. element.Attribute("points")!.Value.Split(' ', ',').Select(static value => float.Parse(value, CultureInfo.InvariantCulture))];
                return at.Length == 6 && Near(MathF.Abs(at[0] - at[2]), length) && Near(MathF.Abs(at[3] - at[5]), width);
            });
            if (!all)
                continue;
            Assert.Contains(drawn, element => element.Name.LocalName == "circle" && Near(Number(element, "r"), radius));
            Assert.Equal(2, drawn.Count(element => element.Name.LocalName == "line" && Near(Number(element, "stroke-width"), 2) &&
                Near(MathF.Abs(Number(element, "x1") - Number(element, "x2")), cross) && Near(MathF.Abs(Number(element, "y1") - Number(element, "y2")), cross)));
        }
        if (all)
            Assert.Contains(Drawn("default", "circleArrowheadSize: 20", body), element => element.Name.LocalName == "circle" && Near(Number(element, "r"), 10));

        static bool Near(float value, float expected) {
            return MathF.Abs(value - expected) < 0.02f;
        }

        static float Number(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }

        static XElement[] Drawn(string theme, string variables, string body) {
            using var context = new MermaidParserContext();
            return [.. XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(context.ParseReused($"---\nconfig:\n  theme: {theme}\n  themeVariables: {{{variables}}}\n---\n{body}\n"),
                new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Descendants()];
        }
    }

    private static string Rendered(string theme, string nodes) {
        using var context = new MermaidParserContext();
        return FlatSvg.EncodeToString(MermaidDiagram.Arrange(context.ParseReused($"---\nconfig:\n  theme: {theme}\n---\nflowchart LR\n{nodes}\n"),
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
    }

    private const string SwimlaneDashes = """
        swimlane-beta LR
        subgraph s [Lane one]
        A e1@--> B
        A e2@-.-> D
        D e3@==> E
        end
        subgraph t [Lane two]
        C
        F
        end
        B e4@--> C
        D e5@--> F
        C e6@-.-> F
        E e7@-.-> F
        e1@{ animate: true }
        e2@{ animation: slow }
        linkStyle 1 stroke-linecap:butt
        linkStyle 3 stroke-dasharray:12 4 2 4,stroke-dashoffset:3
        linkStyle 4 stroke-dasharray:10 6,stroke-linecap:butt
        linkStyle 5 stroke-linecap:square

        """;

    private const string UsecaseDashes = """
        usecase-beta
        actor User
        User e1@--> Login
        User e2@--> Pay
        Login e3@..> : include Auth
        Login ..> : extend Zed
        User e4@--> Help
        User e5@--> Out
        note for Zed "a note"
        e1@{ animate: true }
        e2@{ animation: slow }
        e3@{ animation: fast }
        style e3 stroke-dasharray:3 1,stroke-linecap:square
        style e4 stroke-dasharray:12 4 2 4,stroke-dashoffset:3
        style e5 stroke-dasharray:10 6,stroke-linecap:round

        """;

    private static FlowchartPixelLayout Arrange(string source, out PixelScene scene, PixelLayoutOptions? options = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        bool ok = FlowchartPixelLayout.Arrange(document, options ?? new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, true, out PixelSceneBuilder builder, out Vector2 size, out FlowchartPixelLayout layout);
        Assert.True(ok, string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        scene = builder.Build(size.X, size.Y);
        return layout;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StepNumbers_DrawEachStepInABadgeBesideItsEdge(bool numbers) {
        // render/step.ts: with flowchart.stepNumbers an edge's step draws its number at 11 px in a 9 px dot of the line colour.
        string source = "---\nconfig:\n  flowchart:\n    stepNumbers: " + (numbers ? "true" : "false") + "\n---\nflowchart LR\n  A e1@--> B\n  B e2@--> C\n  e1@{ step: 1 }\n  e2@{ step: 12 }\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder builder, out _, out _));
        GeometryLabel[] badges = [.. builder.Labels.Where(label => label.Value is "1" or "12")];
        Diagnostic[] notRendered = [.. document.Diagnostics.ToArray().Where(diagnostic => diagnostic.Code == DiagnosticCode.NotRendered)];
        if (!numbers) {
            Assert.Empty(badges);
            Assert.Equal(2, notRendered.Length);
            return;
        }
        Assert.Empty(notRendered);
        Assert.Equal(2, badges.Length);
        Assert.All(badges, badge => Assert.Equal(11, badge.FontSize));
        Assert.Contains(builder.Commands, command => command.Kind == PixelCommandKind.FillEllipse && command.Ink.Rgb == DiagramTheme.Default.Line && command.B == new Vector2(9));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EdgeLabel_InterruptsDottedConnectionAndRemainsHittable(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA -.->|ready| B");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false,
            out PixelSceneBuilder builder, out Vector2 size, out _));
        GeometryLabel label = Assert.Single(builder.Labels, item => item.Value == "ready");
        PixelCommand[] tracks = [.. builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeBezier)];
        Assert.Equal(2, tracks.Length);
        Assert.All(tracks, track => {
            Assert.True(track.Dotted);
            Assert.DoesNotContain(builder.Points.Skip(track.First).Take(track.Count),
                point => point.X >= label.Left && point.X <= label.Left + label.Width
                    && MathF.Abs(point.Y - label.Y) <= label.FontSize / 2);
        });
        PixelScene scene = builder.Build(size.X, size.Y);
        int edge = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Edge);
        Assert.Equal(edge, scene.HitTest(new Vector2(label.X, label.Y), 0));
    }

    [Theory]
    [InlineData(true, 152f, 40.1f, 14f)]
    [InlineData(false, 180f, 48.4f, 16f)]
    public void Mermaid13_RectanglesUseReferenceMinimumWidthAndThemeTypography(bool redux, float width, float height, float fontSize) {
        DiagramTheme theme = DiagramTheme.Default with { ReduxColorSlots = redux, Tokens = redux ? ThemeTokens.Indigo : ThemeTokens.Classic };
        FlowchartPixelLayout chart = Arrange("flowchart TD\nA[Start]", out _, new PixelLayoutOptions { DefaultTheme = theme });
        Assert.Equal(width, chart.Graph.Items[0].Width, 2);
        Assert.Equal(height, chart.Graph.Items[0].Height, 2);
        Assert.Equal(fontSize * 1.15f, chart.Boxes[0].Text.Size.Y, 2);
    }

    /// <summary>
    /// PNG draws the theme's shadow unblurred where Mermaid 13.0.0's drop-shadow filter puts it, in its colour, and over the outline
    /// as well as the fill, as the filter does (pixel profiles against Edge's rendering of the same SVG): 4 px past the stroke
    /// at 0.06 in the default theme, 1 px down at 0.25 black in neo, 1 px right and 2 down at #b9b9b9 0.2 in neo dark. It was
    /// 4 px down and right in every theme, from the fill's edge (1 px short of the SVG's).
    /// </summary>
    [Theory]
    [InlineData("default", 4, 4, 240, 255)]
    [InlineData("neo", 0, 1, 255, 255)]
    [InlineData("neo-dark", 1, 2, 78, 51)]
    public void Mermaid13_PngShadowFallsWhereTheFilterPutsIt(string theme, int right, int down, int shadowGreen, int pageGreen) {
        string source = "---\nconfig:\n  theme: " + theme + "\n---\nflowchart LR\n  A[Box]\n";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement box = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants().Single(static e => e.Attribute("filter") is not null);
        float Number(string name) {
            return float.Parse((string)box.Attribute(name)!, CultureInfo.InvariantCulture);
        }

        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        int Green(float x, float y) {
            return raster.Pixels.Span[((((int)y * raster.Width) + (int)x) * 4) + 1];
        }

        float half = Number("stroke-width") / 2, edge = Number("x") + Number("width") + half, bottom = Number("y") + Number("height") + half;
        float middleY = Number("y") + (Number("height") / 2), middleX = Number("x") + (Number("width") / 2);
        if (right > 0)
            Assert.InRange(Green(edge + right - 0.5f, middleY), shadowGreen - 3, shadowGreen + 3);
        Assert.Equal(pageGreen, Green(edge + right + 0.5f, middleY));
        if (theme == "neo")
            Assert.InRange(Green(middleX, bottom + 0.5f), 170, 200);
        else
            Assert.InRange(Green(middleX, bottom + down - 0.5f), shadowGreen - 3, shadowGreen + 3);
        Assert.Equal(pageGreen, Green(middleX, bottom + down + 0.5f));
    }

    [Theory]
    [InlineData("flowchart TD\nA[Start]")]
    [InlineData("swimlane-beta LR\nsubgraph Lane\nA[Start]\nend")]
    public void Mermaid13_DefaultNodesHaveDropShadowsButLanesDoNot(string source) {
        FlowchartPixelLayout chart = Arrange(source, out PixelScene scene, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        // SVG: Mermaid 13's filter on the node's one filled and outlined shape, and no drawn shadow.
        XElement shape = Assert.Single(root.Descendants(), element => element.Attribute("filter") is not null);
        Assert.Equal("drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))", (string?)shape.Attribute("filter"));
        Assert.NotNull(shape.Attribute("stroke"));
        Assert.NotEqual("none", (string?)shape.Attribute("fill"));
        Assert.DoesNotContain(root.Descendants(ns + "polygon"), element => (string?)element.Attribute("fill") == "#000000" && element.Attribute("fill-opacity") is not null);
        // Pixels and geometry: the outline moved 4 px right and down, in the translucent ink, and grown by half its 2 px outline,
        // as SVG's filter shadows the outline with the fill (corner 1 px out each way).
        var shadows = new List<Vector2[]>();
        var sink = new ShadowSink(shadows);
        scene.Draw(new RasterOptions(), ref sink);
        Vector2 nodeCorner = Assert.Single(chart.Boxes.Where(box => !box.IsCluster)).Outline[0];
        Vector2 first = Assert.Single(shadows)[0];
        Assert.Equal(nodeCorner.X + 3, first.X, 2);
        Assert.Equal(nodeCorner.Y + 3, first.Y, 2);
        Assert.DoesNotContain("filter=", FlatSvg.EncodeToString(ArrangeScene(DiagramTheme.Classic), new RasterOptions()));
        Assert.DoesNotContain("filter=", FlatSvg.EncodeToString(ArrangeScene(DiagramTheme.Default with { ReduxColorSlots = false, Tokens = ThemeTokens.Classic }), new RasterOptions()));

        PixelScene ArrangeScene(DiagramTheme theme) {
            Arrange(source, out PixelScene result, new PixelLayoutOptions { DefaultTheme = theme });
            return result;
        }
    }

    [Theory]
    [InlineData("default", "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))")]
    [InlineData("redux", "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))")]
    [InlineData("redux-color", "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))")]
    [InlineData("dark", "drop-shadow(4px 4px 0 rgb(255 255 255 / 0.06))")]
    [InlineData("redux-dark", "drop-shadow(4px 4px 0 rgb(255 255 255 / 0.06))")]
    [InlineData("redux-dark-color", "drop-shadow(4px 4px 0 rgb(255 255 255 / 0.06))")]
    [InlineData("neo", "drop-shadow(0 1px 2px rgb(0 0 0 / 0.25))")]
    [InlineData("neo-dark", "drop-shadow(1px 2px 2px rgb(185 185 185 / 0.2))")]
    [InlineData("classic", null)]
    [InlineData("classic-dark", null)]
    [InlineData("forest", null)]
    [InlineData("neutral", null)]
    [InlineData("base", null)]
    public void Mermaid13_ShadowFilterIsTheThemesDropShadow(string theme, string? filter) {
        // Mermaid 13's dropShadow per theme (theme.spec.ts, "createTheme: drop shadow"); none writes no filter.
        foreach (string body in (string[])["flowchart TD\nA[Start] --> B[End]", "stateDiagram-v2\n[*] --> A\nA --> [*]"]) {
            string source = "%%{init: {'theme':'" + theme + "'}}%%\n" + body;
            PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
            string[] filters = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!.Descendants()
                .Select(element => (string?)element.Attribute("filter")).OfType<string>().Distinct().ToArray();
            Assert.Equal(filter is null ? [] : [filter], filters);
        }
    }

    /// <summary>The filter's offsets and blur grow with the geometry, which is written multiplied by the scale; its color does not change.</summary>
    [Theory]
    [InlineData("default", 1, "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))")]
    [InlineData("default", 2, "drop-shadow(8px 8px 0 rgb(0 0 0 / 0.06))")]
    [InlineData("default", 3, "drop-shadow(12px 12px 0 rgb(0 0 0 / 0.06))")]
    [InlineData("dark", 2, "drop-shadow(8px 8px 0 rgb(255 255 255 / 0.06))")]
    [InlineData("neo", 2, "drop-shadow(0 2px 4px rgb(0 0 0 / 0.25))")]
    [InlineData("neo-dark", 1, "drop-shadow(1px 2px 2px rgb(185 185 185 / 0.2))")]
    [InlineData("neo-dark", 8, "drop-shadow(8px 16px 16px rgb(185 185 185 / 0.2))")]
    public void Mermaid13_ShadowFilterFollowsTheScale(string theme, int scale, string filter) {
        string source = "%%{init: {'theme':'" + theme + "'}}%%\nflowchart TD\nA[Start] --> B[End]";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string[] filters = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { Scale = scale })).Root!.Descendants()
            .Select(element => (string?)element.Attribute("filter")).OfType<string>().Distinct().ToArray();
        Assert.Equal([filter], filters);
    }

    // 13.0.0 (verify-22 probes, flowchart LR, two of each over "Document text" and "B"): shared/src/shapes/extended.ts
    // stackedDocument draws kit.ts wave three times, 10 apart up and to the right; taggedDocument adds the line from
    // (W/2 - 12, H/2 - 14) to (W/2, H/2 - 26); linedDocument stands its rule RULE (8) inside the left side. Each wave half
    // is the quadratic 13.0.0 draws (sampled here), and the views are 13.0.0's.
    [Theory]
    [InlineData("docs", 410, 87, "28,8 180,8 180,48.1|18,18 170,18 170,58.1|8,28 160,28 160,68.1", null)]
    [InlineData("tag-doc", 370, 67, "8,8 160,8 160,48.1", "148,44.1,160,32.1")]
    // The rule runs from the top down to the wave; 13.0.0 stops it at H/2 - 6, 1.84 px past the wave here (a deliberate
    // difference).
    [InlineData("lin-doc", 386, 67, "8,8 168,8 168,48.1", "16,8,16,50.26")]
    public void Mermaid13_DocumentShapesAreDrawnAsMermaid13DrawsThem(string shape, int width, int height, string layers, string? line) {
        string source = "flowchart LR\n  A@{ shape: " + shape + ", label: \"Document text\" } --> B@{ shape: " + shape + ", label: \"B\" }";
        Arrange(source, out PixelScene scene, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(width.ToString(CultureInfo.InvariantCulture), (string?)root.Attribute("width"));
        Assert.Equal(height.ToString(CultureInfo.InvariantCulture), (string?)root.Attribute("height"));
        string[] outlines = [.. root.Descendants().Where(static e => e.Name.LocalName == "polygon").Select(static e => (string?)e.Attribute("points") ?? "")];
        foreach (string start in layers.Split('|'))
            Assert.Contains(outlines, points => points.StartsWith(start + " ", StringComparison.Ordinal));
        // The wave's lowest point on the first node: 13.0.0's left half dips 6 below its line, 10 above the bottom.
        Assert.Contains(outlines, points => points.Contains(shape == "docs" ? " 46,74.1 " : shape == "lin-doc" ? " 48,54.1 " : " 46,54.1 ", StringComparison.Ordinal));
        string[] lines = [.. root.Descendants().Where(static e => e.Name.LocalName == "line")
            .Select(static e => string.Join(",", (string?)e.Attribute("x1"), (string?)e.Attribute("y1"), (string?)e.Attribute("x2"), (string?)e.Attribute("y2")))];
        if (line is null)
            Assert.Empty(lines);
        else
            Assert.Contains(line, lines);
    }

    [Theory]
    [InlineData("A@{ label: \"\" }", "A")]
    [InlineData("A[Text]@{ label: '' }", "Text")]
    [InlineData("A[Text]@{ label: \" \" }", "")]
    public void Mermaid13_AnEmptyMetadataLabel_KeepsTheText(string node, string label) {
        FlowchartPixelLayout chart = Arrange("flowchart LR\n  " + node, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(label, Assert.Single(chart.Boxes.Where(static box => !box.IsCluster)).Label);
    }

    // 13.0.0: a label without text has no height, so its box is the padding alone, 24 px of a rectangle's 40.1.
    [Theory]
    [InlineData("A[\" \"]", 24)]
    [InlineData("A[\"` `\"]", 24)]
    [InlineData("A(((\" \")))", 56)]
    [InlineData("A@{ shape: cloud, label: \" \" }", 22.21f)]
    public void Mermaid13_LabelWithoutText_HasNoHeight(string node, float height) {
        FlowchartPixelLayout chart = Arrange("flowchart LR\n  " + node, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        FlowchartPixelLayout.Box box = Assert.Single(chart.Boxes.Where(static box => !box.IsCluster));
        Assert.Equal(height, box.Outline.Max(static p => p.Y) - box.Outline.Min(static p => p.Y), 0.05f);
    }

    // 13.0.0: a label of invisible characters alone keeps its line but takes no minimum width.
    [Theory]
    [InlineData("A[\"#nbsp;\"]", 44, 40.1f)]
    [InlineData("A[\"#8203;\"]", 44, 40.1f)]
    public void Mermaid13_InvisibleLabel_TakesNoMinimumWidth(string node, float width, float height) {
        FlowchartPixelLayout chart = Arrange("flowchart LR\n  " + node, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        FlowchartPixelLayout.Box box = Assert.Single(chart.Boxes.Where(static box => !box.IsCluster));
        Assert.Equal(width, box.Outline.Max(static p => p.X) - box.Outline.Min(static p => p.X), 0.05f);
        Assert.Equal(height, box.Outline.Max(static p => p.Y) - box.Outline.Min(static p => p.Y), 0.05f);
    }

    // 13.0.0 (verify-22 probes) reads a flowchart label as it reads agentflow's (core text/label-source.ts labelSource): a blank
    // line between written lines goes, and so do the line breaks at the end; two <br>s in the middle keep the empty line between.
    [Theory]
    [InlineData("A[\"one<br><br>two<br>\"]", 72.3f)]
    [InlineData("A[\"x<br/>\"]", 40.1f)]
    [InlineData("A[\"a\n\n b\"]", 56.2f)]
    [InlineData("A[\"one\n\n  \ntwo\n\n\"]", 56.2f)]
    [InlineData("A[\"<b>x</b><br><br>\"]", 40.1f)]
    public void Mermaid13_LabelLines_DropBlankLinesAndEndBreaks(string node, float height) {
        FlowchartPixelLayout chart = Arrange("flowchart LR\n  " + node, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        FlowchartPixelLayout.Box box = Assert.Single(chart.Boxes.Where(static box => !box.IsCluster));
        Assert.Equal(height, box.Outline.Max(static p => p.Y) - box.Outline.Min(static p => p.Y), 0.05f);
    }

    [Fact]
    public void Mermaid13_EdgeLabelLines_DropBlankLines() {
        FlowchartPixelLayout chart = Arrange("flowchart TB\n  A -- \"x\n\ny\" --> B", out PixelScene scene, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        // 13.0.0 draws it as "x\ny": 168 x 187 both.
        Assert.Equal((168, 187), scene.GetSize());
        Assert.NotNull(chart);
    }

    [Theory]
    [InlineData("none", null)]
    [InlineData(" NONE ", null)]
    // Mermaid 13.0.0 keeps its theme's shadow for any other value a document sets (probed: an init or front-matter
    // drop-shadow(…), valid or not, leaves --_ds at the theme's; only the site configuration's reaches it).
    [InlineData("drop-shadow(8px 6px 0 red)", "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))")]
    [InlineData("url(#x)", "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))")]
    public void Mermaid13_DocumentDropShadowNoneTakesTheShadowAway(string value, string? filter) {
        // Every type Diagramma casts the theme's shadow on (core/src/theme/vocabulary.ts dropShadow; each renderer reads
        // theme.value('dropShadow') === 'none').
        foreach (string body in (string[])["flowchart TD\nA[Start] --> B[End]", "stateDiagram-v2\n[*] --> A\nA --> [*]\nnote right of A: n\nstate C {\nD\n}",
            "classDiagram\nclass A\nA <|-- B", "erDiagram\nA ||--o{ B : has", "mindmap\nroot((R))\n  A[Child]"]) {
            string source = "%%{init: {'themeVariables': {'dropShadow': '" + value + "'}}}%%\n" + body;
            PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
            string[] filters = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!.Descendants()
                .Select(element => (string?)element.Attribute("filter")).OfType<string>().Distinct().ToArray();
            Assert.Equal(filter is null ? [] : [filter], filters);
            var shadows = new List<Vector2[]>();
            var sink = new ShadowSink(shadows);
            scene.Draw(new RasterOptions(), ref sink);
            Assert.Equal(filter is null, shadows.Count == 0);
        }
    }

    [Fact]
    public void Mermaid13_DocumentDropShadowNoneTakesBlockShadowsAway() {
        static int Shadows(string source) {
            var shadows = new List<Vector2[]>();
            var sink = new ShadowSink(shadows);
            MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }).Draw(new RasterOptions(), ref sink);
            return shadows.Count;
        }
        Assert.Equal(2, Shadows("block-beta\nA B"));
        Assert.Equal(0, Shadows("%%{init: {'themeVariables': {'dropShadow': 'none'}}}%%\nblock-beta\nA B"));
    }

    /// <summary>Keeps the points of each polygon filled in the theme's shadow ink (black at 15 of 255).</summary>
    private struct ShadowSink(List<Vector2[]> shadows) : IGeometrySink {
        public readonly void BeginFrame(in GeometryFrame frame) { }
        public readonly void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) { }
        public readonly void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) {
            if (ink == new RgbaColor(0x000000, 15))
                shadows.Add(points.ToArray());
        }
        public readonly void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) { }
        public readonly void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) { }
        public readonly void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) { }
        public readonly void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) { }
        public readonly void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) { }
        public readonly void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) { }
        public readonly void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) { }
        public readonly void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) { }
        public readonly void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) { }
        public readonly void ClearRectangle(float left, float top, float right, float bottom, int background) { }
        public readonly void DrawText(in GeometryText text) { }
        public readonly void DrawLabel(in GeometryLabel label) { }
        public readonly void EndFrame() { }
    }

    [Fact]
    public void Mermaid13_NodeTextWrapsAtReferenceWidthAndRespectsHostLimit() {
        const string source = "flowchart TD\nA[Read a record from the external archive]";
        FlowchartPixelLayout normal = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default with { ReduxColorSlots = false, Tokens = ThemeTokens.Classic } });
        FlowchartPixelLayout narrow = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, WrapWidth = 45 });
        Assert.Equal(["Read a record", "from the", "external archive"], normal.Boxes[0].Text.Lines.ToArray().Select(line => line.Text));
        Assert.True(narrow.Boxes[0].Text.Lines.Count > normal.Boxes[0].Text.Lines.Count);
    }

    [Fact]
    public void Mermaid13_EdgeLabelsUseOutlinedBoxesAndLinkColor() {
        Arrange("flowchart LR\nA -->|ready| B\nlinkStyle 0 stroke:#3a86ff", out PixelScene scene,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement box = Assert.Single(root.Descendants(ns + "rect"), rect => (string?)rect.Attribute("stroke") == "#3a86ff");
        Assert.Equal("6", box.Attribute("rx")!.Value);
        int edge = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Edge);
        (Vector2 min, Vector2 max) = scene.PartBounds(edge);
        Assert.Equal(edge, scene.HitTest((min + max) / 2));
    }

    [Fact]
    public void Mermaid13_ExplicitFillsChooseContrastingTextUnlessOverridden() {
        const string source = "flowchart TD\nA[Light]\nB[Dark]\nC[Explicit]\nstyle A fill:#d8f3dc\nstyle B fill:#123456\nstyle C fill:#d8f3dc,color:#abcdef";
        FlowchartPixelLayout chart = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        // theme.ink (core/src/theme/theme.ts): the node text where it meets AA on the fill, else black or white.
        Assert.Equal([DiagramTheme.Default.NodeText.Rgb, 0xffffff, 0xabcdef], chart.Boxes.Select(box => box.Color));
        // The contrast rule is Mermaid 13's in every theme.
        FlowchartPixelLayout classic = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic });
        Assert.Equal([DiagramTheme.Classic.NodeText.Rgb, 0xffffff, 0xabcdef], classic.Boxes.Select(box => box.Color));
    }

    [Fact]
    public void Mermaid13_DecisionAndDocumentUseReferenceDimensions() {
        const string source = "flowchart TD\nA{Ready?}\nB@{shape: doc, label: \"Read a record from the external archive\"}";
        FlowchartPixelLayout chart = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default with { ReduxColorSlots = false, Tokens = ThemeTokens.Classic } });
        // The label's box fits inside the rhombus (w/W + h/H <= 1), and the rhombus is a square.
        Vector2 text = chart.Boxes[0].Text.Size;
        LayeredGraph.Item diamond = chart.Graph.Items[0];
        Assert.True((text.X / diamond.Width) + (text.Y / diamond.Height) <= 1, $"{text} in {diamond.Width} x {diamond.Height}");
        Assert.Equal(diamond.Width, diamond.Height, 2);
        // The long document label wraps inside Mermaid's `wrappingWidth` (200) and keeps the `padding` (15) on each side;
        // the wave at the bottom adds room below the padded text.
        PixelText label = chart.Boxes[1].Text;
        LayeredGraph.Item document = chart.Graph.Items[1];
        Assert.True(label.Lines.Count > 1);
        Assert.True(document.Width <= 200 && label.Size.X + (2 * 15) <= document.Width + 0.5f, $"{label.Size} in {document.Width}");
        Assert.True(document.Height > label.Size.Y + (2 * 15), $"{label.Size} in {document.Height}");
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("swimlane-beta TD")]
    public void Mermaid13_DocumentUsesReferenceTwoPartWave(string header) {
        FlowchartPixelLayout chart = Arrange($"{header}\nA@{{shape: doc, label: \"Document\"}}", out _,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        FlowchartPixelLayout.Box box = Assert.Single(chart.Boxes);
        Vector2[] outline = box.Outline;
        float bottom = outline[2].Y + 10;
        Assert.Equal(PixelShapes.Mermaid13Document, box.Shape);
        Assert.Equal(bottom - 16, outline[12].Y, 2);
        Assert.Equal(bottom - 10, outline[22].Y, 2);
        Assert.Equal(bottom - 4, outline[32].Y, 2);
        Assert.Equal(bottom - 10, outline[42].Y, 2);
        Assert.Equal(((outline[0].Y + bottom) / 2) - 5, box.LabelCenter.Y, 2);
    }

    [Fact]
    public void Mermaid13_RoundedNodesUseDiagramPaddingRatherThanThemePadding() {
        FlowchartPixelLayout chart = Arrange("flowchart TD\nA(Start)", out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(150, chart.Graph.Items[0].Width, 2);
        // Mermaid's flowchart `padding` (15) above and below the label.
        Assert.Equal(chart.Boxes[0].Text.Size.Y + (2 * 15), chart.Graph.Items[0].Height, 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mermaid13_StadiumAndHexagonUseThemeSpecificDimensions(bool redux) {
        static FlowchartPixelLayout Draw(bool reduxSlots) {
            return Arrange("flowchart TD\nA([Start])\nB{{Review}}", out _,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default with { ReduxColorSlots = reduxSlots, Tokens = reduxSlots ? ThemeTokens.Indigo : ThemeTokens.Classic } });
        }

        FlowchartPixelLayout chart = Draw(redux), other = Draw(!redux);
        // Both shapes hold their padded label; the redux theme pads both more than the classic one.
        for (int i = 0; i < 2; i++) {
            Vector2 text = chart.Boxes[i].Text.Size;
            Assert.True(chart.Graph.Items[i].Width > text.X + (chart.Graph.Items[i].Height / 2) && chart.Graph.Items[i].Height > text.Y,
                $"shape {i} is {chart.Graph.Items[i].Width} x {chart.Graph.Items[i].Height} for {text}");
            Assert.Equal(redux, chart.Graph.Items[i].Width > other.Graph.Items[i].Width);
            Assert.Equal(redux, chart.Graph.Items[i].Height >= other.Graph.Items[i].Height);
        }
        float hexHeight = chart.Graph.Items[1].Height;
        Vector2[] outline = chart.Boxes[1].Outline;
        Assert.Equal(hexHeight / (redux ? 3.5f : 4), outline[0].X - outline[5].X, 2);
    }

    [Fact]
    public void Mermaid13_SourceGeometryHonorsDirectivePrecedenceAndHostWrapLimit() {
        const string source = "---\nconfig:\n  flowchart:\n    wrappingWidth: 40\n    minNodeWidth: 100\n    padding: 10\n---\n"
            + "%%{init: {'flowchart': {'wrappingWidth': 200, 'minNodeWidth': 80, 'padding': 20}}}%%\n"
            + "flowchart TD\nA[Start]\nB[Read a record from the external archive]";
        DiagramTheme theme = DiagramTheme.Default with { ReduxColorSlots = false, Tokens = ThemeTokens.Classic };
        FlowchartPixelLayout chart = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = theme, WrapWidth = 500 });
        Assert.Equal(160, chart.Graph.Items[0].Width, 2);
        // The directive's padding (20) wins over the front matter's (10), above and below the label.
        Assert.Equal(chart.Boxes[0].Text.Size.Y + (2 * 20), chart.Graph.Items[0].Height, 2);
        Assert.Equal(2, chart.Boxes[1].Text.Lines.Count);
        FlowchartPixelLayout limited = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = theme, WrapWidth = 45 });
        Assert.True(limited.Boxes[1].Text.Lines.Count > chart.Boxes[1].Text.Lines.Count);
    }

    [Fact]
    public void Mermaid13_InvalidSourceGeometryReportsWarningAndUsesDefaults() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'flowchart': {'wrappingWidth': -1, 'minNodeWidth': 'wide', 'padding': false}}}%%\nflowchart TD\nA[Start]");
        Assert.True(FlowchartPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true,
            out _, out _, out FlowchartPixelLayout chart));
        Assert.Equal(152, chart.Graph.Items[0].Width, 2);
        Assert.Equal(3, document.Diagnostics.ToArray().Count(d => d.Code == DiagnosticCode.NotRendered));
    }

    [Fact]
    public void Mermaid13_ZeroSourceWrapWidthUsesReferenceFallback() {
        const string source = "%%{init: {'flowchart': {'wrappingWidth': 0}}}%%\nflowchart TD\nA[Read a record from the external archive]";
        FlowchartPixelLayout chart = Arrange(source, out _, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default with { ReduxColorSlots = false, Tokens = ThemeTokens.Classic },
            WrapWidth = 500
        });
        Assert.Equal(2, chart.Boxes[0].Text.Lines.Count);
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("RL")]
    public void Width_TightensThenTurnsOnlyBelowBreakpoint(string direction) {
        string source = $"flowchart {direction}\nA[First] --> B[Second] --> C[Third] --> D[Fourth] --> E[Fifth] --> F[Sixth] --> G[Seventh] --> H[Eighth]";
        FlowchartPixelLayout baseline = Arrange(source, out PixelScene normal);
        FlowchartPixelLayout wide = Arrange(source, out PixelScene wideScene, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 10_000 });
        Assert.Equal(FlatSvg.EncodeToString(normal, new RasterOptions()), FlatSvg.EncodeToString(wideScene, new RasterOptions()));
        Assert.Equal(baseline.Graph.Width, wide.Graph.Width);

        FlowchartPixelLayout atBreakpoint = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 640 });
        Assert.True(atBreakpoint.Graph.Width < baseline.Graph.Width);
        Vector2 across = atBreakpoint.Graph.Items[7].Center - atBreakpoint.Graph.Items[0].Center;
        Assert.True(MathF.Abs(across.X) > MathF.Abs(across.Y));

        FlowchartPixelLayout narrow = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 200 });
        Vector2 down = narrow.Graph.Items[7].Center - narrow.Graph.Items[0].Center;
        Assert.True(down.Y > MathF.Abs(down.X));
        Assert.True(narrow.Graph.Width < atBreakpoint.Graph.Width);
        LayeredGraphTests.CheckBoxes(narrow.Graph);
        LayeredGraphTests.CheckRoutes(narrow.Graph);
    }

    [Fact]
    public void Width_KeepsHorizontalLayoutWhenItFits() {
        const string source = "flowchart LR\nA --> B";
        FlowchartPixelLayout baseline = Arrange(source, out PixelScene normal);
        float width = baseline.Graph.Width;
        FlowchartPixelLayout fitting = Arrange(source, out PixelScene adaptive, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = width });
        Assert.Equal(FlatSvg.EncodeToString(normal, new RasterOptions()), FlatSvg.EncodeToString(adaptive, new RasterOptions()));
        Assert.True(fitting.Graph.Items[1].X > fitting.Graph.Items[0].X);
    }

    [Fact]
    public void Width_DoesNotTurnIfTightLayoutFits() {
        const string source = "flowchart LR\nA[First] --> B[Second]";
        FlowchartPixelLayout loose = Arrange(source, out _);
        FlowchartPixelLayout tightReference = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, NodeSpacing = 25, RankSpacing = 37.5f });
        float budget = (loose.Graph.Width + tightReference.Graph.Width) / 2;
        Assert.True(budget < 640 && tightReference.Graph.Width < budget);
        FlowchartPixelLayout adaptive = Arrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = budget });
        Assert.Equal(tightReference.Graph.Width, adaptive.Graph.Width, 3);
        Assert.True(adaptive.Graph.Items[1].X > adaptive.Graph.Items[0].X);
    }

    [Fact]
    public void Width_ProducesValidNestedRoutes() {
        FlowchartPixelLayout adaptive = Arrange(WithDirection("clusters", "LR"), out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 160 });
        LayeredGraphTests.CheckBoxes(adaptive.Graph);
        LayeredGraphTests.CheckRoutes(adaptive.Graph);
        Assert.All(adaptive.Drawn.Where(static edge => edge.Route.Length > 0),
            edge => Assert.True(edge.Curve.Length > 0));
    }

    [Fact]
    public void Width_RejectsInvalidBudgets() {
        foreach (float width in (float[])[0, -1, float.NaN, float.PositiveInfinity])
            Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = width }));
    }

    [Theory]
    [MemberData(nameof(NamesAndDirections))]
    public void EverySample_KeepsTheGeometryInvariants(string name, string direction) {
        FlowchartPixelLayout chart = Arrange(WithDirection(name, direction), out _);
        LayeredGraphTests.CheckBoxes(chart.Graph);
        LayeredGraphTests.CheckRoutes(chart.Graph);
        ReadOnlySpan<LayeredGraph.Item> items = chart.Graph.Items;
        for (int i = 0; i < chart.Boxes.Count; i++) {
            FlowchartPixelLayout.Box box = chart.Boxes[i];
            Vector2 half = box.Text.Size / 2, center = box.LabelCenter;
            Vector2 offset = chart.LabelOffset(box, new(items[i].Width, items[i].Height));
            // A title a route runs through moves along its band, as in Mermaid 13 (titles.ts clearTitles; GroupTitleCorpusTests).
            var rest = new Vector2(items[i].X + offset.X, center.Y);
            if (!box.IsCluster || chart.Drawn.All(drawn => !RunsThrough(drawn.Route, rest, half)))
                Assert.Equal(rest.X, center.X, 1);
            if (box.IsCluster) {
                Assert.True(center.Y - half.Y >= items[i].Top && half.X * 2 <= items[i].Width);
                for (int j = 0; j < chart.Boxes.Count; j++) {
                    if (items[j].Parent == i)
                        Assert.True(items[j].Top >= center.Y + half.Y, $"box {j} covers its cluster's title");
                }
                continue;
            }
            Assert.Equal(items[i].Y + offset.Y, center.Y, 1);
            if (PixelShapes.IsSymbol(box.Shape))
                continue;
            foreach (Vector2 corner in (Vector2[])[-half, half, new(half.X, -half.Y), new(-half.X, half.Y)])
                Assert.True(Distance(box.Outline, center + corner, out bool inside) >= 0 && inside, $"label of box {i} ({box.Shape}) leaves its outline");
            foreach ((string text, float width) in box.Text.Lines)
                Assert.True(width >= new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }.Font.Measure(text) - 0.01f && width <= items[i].Width);
        }
        for (int e = 0; e < chart.Drawn.Count; e++) {
            (Vector2[] route, Vector2[] curve) = chart.Drawn[e];
            if (route.Length == 0)
                continue;
            LayeredGraph.Edge edge = chart.Graph.Edges[e];
            Assert.True(MathF.Abs(Distance(chart.Boxes[edge.From].Outline, route[0], out _)) < 0.1f, $"edge {e} starts off its outline");
            Assert.True(MathF.Abs(Distance(chart.Boxes[edge.To].Outline, route[^1], out _)) < 0.1f, $"edge {e} ends off its outline");
            Assert.Equal(1, curve.Length % 3);
            Assert.True(Vector2.Distance(curve[0], route[0]) < 0.01f);
            Assert.InRange(Vector2.Distance(curve[^1], route[^1]), 0, 12);
            CheckCurve(chart, e, curve);
        }
    }

    private static bool RunsThrough(Vector2[] route, Vector2 center, Vector2 half) {
        for (int i = 1; i < route.Length; i++) {
            if (PixelRoutes.Meets(route[i - 1], route[i], center - half, center + half, edges: false))
                return true;
        }
        return false;
    }

    [Theory]
    [InlineData("flowchart TD\nA@{ shape: doc, label: \"Invoice\" }")]
    [InlineData("swimlane-beta TD\nA@{ shape: doc, label: \"Invoice\" }")]
    public void Document_HasWavyOutlineAndStyledRendering(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source + "\nstyle " + (source.StartsWith("block", StringComparison.Ordinal) ? "a" : "A") + " fill:#123456,stroke:#abcdef,stroke-dasharray:8 4");
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("<polygon", svg, StringComparison.Ordinal);
        Assert.Contains("#123456", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#abcdef", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("stroke-dasharray=\"8 4\"", svg, StringComparison.Ordinal);
        Assert.Single(scene.Parts);
        (Vector2 min, Vector2 max) = scene.PartBounds(0);
        Assert.Equal(0, scene.HitTest((min + max) / 2));
        Assert.Equal(-1, scene.HitTest(new Vector2(min.X + ((max.X - min.X) * 0.75f), max.Y - 0.1f), 0));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Overlay });
        Assert.True(ImagingSamples.Alpha(raster, (int)((min.X + max.X) / 2), (int)((min.Y + max.Y) / 2)) > 0);
        Assert.Equal(0, ImagingSamples.Alpha(raster, (int)(min.X + ((max.X - min.X) * 0.75f)), (int)(max.Y - 2)));
    }

    [Theory]
    [InlineData("flowchart TD", "A")]
    [InlineData("swimlane-beta TD", "A")]
    public void Cloud_HasBulgedOutlineAndStyledRendering(string header, string id) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"{header}\n{id}@{{ shape: cloud, label: \"Cloud service\" }}\nstyle {id} fill:#123456,stroke:#abcdef,stroke-dasharray:8 4");
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        XElement root = XDocument.Parse(svg).Root!;
        XElement polygon = Assert.Single(root.Descendants("{http://www.w3.org/2000/svg}polygon"), static element => (string?)element.Attribute("fill") == "#123456");
        Assert.True(polygon.Attribute("points")!.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 72);
        Assert.Contains("#abcdef", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("stroke-dasharray=\"8 4\"", svg, StringComparison.Ordinal);
        Assert.Single(scene.Parts);
        (Vector2 min, Vector2 max) = scene.PartBounds(0);
        Vector2 center = (min + max) / 2, corner = min + new Vector2(1);
        Assert.Equal(0, scene.HitTest(center, 0));
        Assert.Equal(-1, scene.HitTest(corner, 0));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Overlay });
        Assert.True(ImagingSamples.Alpha(raster, (int)center.X, (int)center.Y) > 0);
        Assert.Equal(0, ImagingSamples.Alpha(raster, (int)corner.X, (int)corner.Y));
    }

    [Theory]
    [InlineData("flowchart TD", "A", "tri", false)]
    [InlineData("flowchart TD", "A", "flip-tri", true)]
    [InlineData("swimlane-beta TD", "A", "tri", false)]
    [InlineData("swimlane-beta TD", "A", "flip-tri", true)]
    public void Triangle_HasCorrectOutlineAndStyledRendering(string header, string id, string shape, bool inverted) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"{header}\n{id}@{{ shape: {shape}, label: \"Triangle\" }}\nstyle {id} fill:#123456,stroke:#abcdef,stroke-dasharray:8 4");
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        XElement root = XDocument.Parse(svg).Root!;
        XElement polygon = Assert.Single(root.Descendants("{http://www.w3.org/2000/svg}polygon"), static element => (string?)element.Attribute("fill") == "#123456");
        string[] vertices = polygon.Attribute("points")!.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, vertices.Length);
        Assert.Contains("stroke-dasharray=\"8 4\"", svg, StringComparison.Ordinal);
        Assert.Single(scene.Parts);
        (Vector2 min, Vector2 max) = scene.PartBounds(0);
        Assert.Equal(0, scene.HitTest((min + max) / 2));
        Vector2 corner = new(min.X + 2, inverted ? max.Y - 2 : min.Y + 2);
        Assert.Equal(-1, scene.HitTest(corner, 0));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Overlay });
        Assert.Equal(0, ImagingSamples.Alpha(raster, (int)corner.X, (int)corner.Y));
        Assert.True(ImagingSamples.Alpha(raster, (int)((min.X + max.X) / 2), (int)((min.Y + max.Y) / 2)) > 0);
    }

    [Theory]
    [InlineData("flowchart TD", "A", "delay")]
    [InlineData("flowchart TD", "A", "half-rounded-rectangle")]
    [InlineData("swimlane-beta TD", "A", "delay")]
    [InlineData("swimlane-beta TD", "A", "half-rounded-rectangle")]
    public void Delay_HasFlatLeftAndRoundedRight(string header, string id, string shape) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"{header}\n{id}@{{ shape: {shape}, label: \"Wait\" }}\nstyle {id} fill:#123456,stroke:#abcdef,stroke-dasharray:8 4");
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        XElement root = XDocument.Parse(svg).Root!;
        XElement polygon = Assert.Single(root.Descendants("{http://www.w3.org/2000/svg}polygon"), static element => (string?)element.Attribute("fill") == "#123456");
        string[] vertices = polygon.Attribute("points")!.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.True(vertices.Length > 5);
        Assert.Equal(vertices[0].Split(',')[0], vertices[^1].Split(',')[0]);
        Assert.Contains("stroke-dasharray=\"8 4\"", svg, StringComparison.Ordinal);
        Assert.Single(scene.Parts);
        (Vector2 min, Vector2 max) = scene.PartBounds(0);
        Vector2 squareCorner = min + new Vector2(2), roundedCorner = new(max.X - 2, min.Y + 2);
        Assert.Equal(0, scene.HitTest(squareCorner, 0));
        Assert.Equal(-1, scene.HitTest(roundedCorner, 0));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Overlay });
        Assert.True(ImagingSamples.Alpha(raster, (int)squareCorner.X, (int)squareCorner.Y) > 0);
        Assert.Equal(0, ImagingSamples.Alpha(raster, (int)roundedCorner.X, (int)roundedCorner.Y));
    }

    [Fact]
    public void Delay_LargeOutlineFitsPointBuffer() {
        Span<Vector2> points = stackalloc Vector2[PixelShapes.MaxPoints];
        int count = PixelShapes.Outline(PixelShapes.Delay, new Vector2(2000), new Vector2(4000), points);
        Assert.InRange(count, 4, PixelShapes.MaxPoints);
        Assert.Equal(0, points[0].X);
        Assert.Equal(0, points[count - 1].X);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void Delay_MultilineLabelFitsOutline(float padding) {
        string text = string.Join("<br/>", Enumerable.Repeat("W", 6));
        FlowchartPixelLayout chart = Arrange($"flowchart TD\nA@{{ shape: delay, label: \"{text}\" }}", out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Padding = padding });
        FlowchartPixelLayout.Box box = Assert.Single(chart.Boxes);
        Vector2 half = box.Text.Size / 2;
        // Mermaid 13 grows a delay by a quarter of its height for the half circle (shared/src/shapes/extended.ts delay), so a
        // tall label's right corners reach into the arc; its left corners and its width stay inside the shape.
        foreach (Vector2 corner in (Vector2[])[-half, new(-half.X, half.Y)]) {
            float distance = Distance(box.Outline, box.LabelCenter + corner, out bool inside);
            Assert.True(inside || distance < 0.01f);
        }
        Assert.True(box.LabelCenter.X + half.X <= box.Outline.Max(point => point.X));
    }

    [Fact]
    public void LinkInterpolation_UsesDefaultsAndPerEdgeOverrides() {
        const string body = "flowchart TD\nA --> B\nA --> C\nB --> D\nC --> D\nD --> A\n";
        FlowchartPixelLayout basis = Arrange(body + "linkStyle default interpolate basis\n", out _);
        FlowchartPixelLayout styled = Arrange(body + "linkStyle default interpolate linear\nlinkStyle 2 interpolate basis\nlinkStyle 0 stroke:#123456", out PixelScene scene);
        Assert.All(styled.Drawn.Where((_, index) => index != 2), static edge => Assert.True(IsLinear(edge.Curve)));
        // Mermaid 13 draws a d3 curve name as its `curved` S on whatever route the diagram's curve gives the edge.
        Assert.False(IsLinear(styled.Drawn[2].Curve));
        Assert.False(IsLinear(basis.Drawn[2].Curve));
        Assert.Contains(styled.Drawn.Where((_, index) => index != 2), edge => !basis.Drawn.Any(other => other.Curve.SequenceEqual(edge.Curve)));
        Assert.Contains("#123456", FlatSvg.EncodeToString(scene, new RasterOptions()), StringComparison.OrdinalIgnoreCase);

        static bool IsLinear(Vector2[] curve) {
            for (int i = 1; i + 2 < curve.Length; i += 3) {
                Vector2 line = curve[i + 2] - curve[i - 1], control = curve[i] - curve[i - 1], other = curve[i + 1] - curve[i - 1];
                if (MathF.Abs((line.X * control.Y) - (line.Y * control.X)) > 0.01f ||
                    MathF.Abs((line.X * other.Y) - (line.Y * other.X)) > 0.01f) {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// Mermaid 13 draws every d3 curve name (bumpX, bumpY, cardinal, catmullRom, monotoneX, monotoneY, natural) as basis, its one
    /// `curved` (shared/src/svg/route.ts D3_CURVES): the stepped layout's ports and ranks, each gap crossed in one S along the flow,
    /// with no run across it (probed in Edge: all eight draw the same path, 405 by 476).
    /// </summary>
    [Theory]
    [InlineData("bumpX")]
    [InlineData("bumpY")]
    [InlineData("cardinal")]
    [InlineData("catmullRom")]
    [InlineData("monotoneX")]
    [InlineData("monotoneY")]
    [InlineData("natural")]
    public void D3Curves_AreMermaidsOneCurvedSweep(string name) {
        const string body = "flowchart TD\nA[Start] --> B{Is it?}\nB -->|Yes| C[OK]\nB -->|No| D[Not OK]\nC --> E[End]\nD --> E\nA --> E\n";
        static string Config(string curve) {
            return "---\nconfig:\n  flowchart:\n    curve: " + curve + "\n---\n";
        }

        FlowchartPixelLayout basis = Arrange(Config("basis") + body, out _), named = Arrange(Config(name) + body, out _);
        Assert.Equal(basis.Drawn.Count, named.Drawn.Count);
        for (int e = 0; e < basis.Drawn.Count; e++)
            Assert.Equal(basis.Drawn[e].Curve, named.Drawn[e].Curve);
        foreach ((Vector2[] route, _) in basis.Drawn) {
            for (int i = 1; i < route.Length; i++)
                Assert.False(MathF.Abs(route[i].Y - route[i - 1].Y) < 0.01f && MathF.Abs(route[i].X - route[i - 1].X) > 0.01f, $"{route[i - 1]} to {route[i]} runs across the flow");
        }
        // Each end leaves and arrives along the flow, as the curve's first and last handles do.
        foreach ((_, Vector2[] curve) in basis.Drawn) {
            Assert.True(MathF.Abs(curve[1].X - curve[0].X) < 0.01f);
            Assert.True(MathF.Abs(curve[^2].X - curve[^1].X) < 0.01f);
        }
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("flowchart LR")]
    public void DefaultRoutes_RunAtRightAnglesOnTracksAndStraightWhereTheyCan(string header) {
        // Mermaid 13's default `rounded` curve routes stepped (shared/src/svg/route.ts `curveRouting`): every leg runs along
        // or across the flow, a fan-out leaves its box from ends of its own and turns on tracks, and an edge between boxes
        // in line runs straight.
        FlowchartPixelLayout layout = Arrange(header + "\nA --> B & C & D\nB --> E\nC --> E\nD --> E\nE --> F\n", out _);
        foreach ((Vector2[] route, _) in layout.Drawn) {
            for (int i = 1; i < route.Length; i++)
                Assert.True(MathF.Abs(route[i].X - route[i - 1].X) < 0.6f || MathF.Abs(route[i].Y - route[i - 1].Y) < 0.6f, $"{route[i - 1]} to {route[i]}");
        }
        Assert.Equal(2, layout.Drawn[^1].Route.Length);
        Vector2 start = layout.Drawn[0].Route[0], second = layout.Drawn[1].Route[0], third = layout.Drawn[2].Route[0];
        Assert.Equal(3, new[] { start, second, third }.Distinct().Count());
        // With the diagram's curve set to basis, routes cut across as before.
        FlowchartPixelLayout basis = Arrange(header + "\nA --> B & C & D\nlinkStyle default interpolate basis\n", out _);
        Assert.Contains(basis.Drawn, edge => edge.Route.Zip(edge.Route.Skip(1)).Any(pair => MathF.Abs(pair.First.X - pair.Second.X) > 1 && MathF.Abs(pair.First.Y - pair.Second.Y) > 1));
    }

    [Fact]
    public void StepInterpolation_UsesMidpointAndSkipsDuplicatePoints() {
        var points = new List<Vector2>();
        PixelEdges.Step([new(0, 0), new(10, 20), new(10, 30), new(20, 30)], points);
        Assert.Equal((Vector2[])[new(0, 0), new(5, 0), new(5, 20), new(10, 20), new(10, 30), new(15, 30), new(20, 30)], points);
        PixelEdges.Step([new(1, 1), new(1, 1)], points);
        Assert.Equal((Vector2[])[new(1, 1), new(1, 1)], points);
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("swimlane-beta TD")]
    public void StepInterpolation_SourceAndPerEdgeStylesRenderWithoutDiagnostics(string header) {
        string body = header + "\nA e@--> B\nA --> C\nB --> D\nC --> D\nD --> A\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'flowchart': {'curve': 'step'}}}%%\n" + body + "e@{ curve: linear }\n");
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body + "linkStyle default interpolate step\ne@{ curve: linear }\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(FlatSvg.EncodeToString(expected, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
        PixelScene allLinear = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body + "linkStyle default interpolate linear\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.NotEqual(FlatSvg.EncodeToString(allLinear, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
    }

    [Fact]
    public void StepInterpolation_ClipsEdgesAndMarkersToNodeOutlines() {
        const string source = "flowchart LR\nA[Start] --> B[First]\nA --> C[Second]\nB --> D[Finish]\nC --> D\nlinkStyle default interpolate step";
        FlowchartPixelLayout chart = Arrange(source, out _);
        for (int i = 0; i < chart.Drawn.Count; i++) {
            LayeredGraph.Edge edge = chart.Graph.Edges[i];
            Vector2[] route = chart.Drawn[i].Route;
            Assert.InRange(Distance(chart.Boxes[edge.From].Outline, route[0], out _), 0, 0.01f);
            Assert.InRange(Distance(chart.Boxes[edge.To].Outline, route[^1], out _), 0, 0.01f);
        }
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("swimlane-beta TD")]
    public void LinkInterpolation_AffectsSvgAndRetainsEdgeHitTesting(string header) {
        string source = header + "\nA --> B\nA --> C\nB --> D\nC --> D\nD --> A\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source + "linkStyle default interpolate linear");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        string linear = FlatSvg.EncodeToString(scene, new RasterOptions());
        PixelScene curved = MermaidDiagram.Arrange(source + "linkStyle default interpolate basis", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.NotEqual(FlatSvg.EncodeToString(curved, new RasterOptions()), linear);
        var straightRaster = new RgbaRaster();
        var curvedRaster = new RgbaRaster();
        scene.Rasterize(straightRaster, new RasterOptions { Labels = RasterLabels.Overlay });
        curved.Rasterize(curvedRaster, new RasterOptions { Labels = RasterLabels.Overlay });
        Assert.False(straightRaster.Pixels.Span.SequenceEqual(curvedRaster.Pixels.Span));
        PixelScene simple = MermaidDiagram.Arrange(header + "\nA --> B\nlinkStyle 0 interpolate linear", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        int edge = Enumerable.Range(0, simple.Parts.Count).Single(i => simple.Parts[i].Kind == ScenePartKind.Edge);
        (Vector2 min, Vector2 max) = simple.PartBounds(edge);
        Assert.Equal(edge, simple.HitTest((min + max) / 2, 0.1f));
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("swimlane-beta TD")]
    public void EdgeCurve_OverridesLinkStylesAndUsesLastValue(string header) {
        // An explicit step differs on a clear fork; basis and linear should agree on a straight route.
        string source = header + "\nA e1@--> B\nA e2@--> C\nlinkStyle default interpolate linear\nlinkStyle 0 interpolate linear\n";
        string properties = "e1@{ curve: linear }\ne1@{ curve: \"step\" }\ne2@{ curve: linear }\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source + properties);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source + "linkStyle 0 interpolate step", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        string svg = FlatSvg.EncodeToString(actual, new RasterOptions());
        Assert.Equal(FlatSvg.EncodeToString(expected, new RasterOptions()), svg);
        // A swimlane gives each task outside a lane its own rank (Mermaid 13), so both of its edges are straight.
        PixelScene linear = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        if (!header.StartsWith("swimlane", StringComparison.Ordinal))
            Assert.NotEqual(FlatSvg.EncodeToString(linear, new RasterOptions()), svg);
        var actualRaster = new RgbaRaster();
        var expectedRaster = new RgbaRaster();
        actual.Rasterize(actualRaster, new RasterOptions { Labels = RasterLabels.Overlay });
        expected.Rasterize(expectedRaster, new RasterOptions { Labels = RasterLabels.Overlay });
        Assert.True(actualRaster.Pixels.Span.SequenceEqual(expectedRaster.Pixels.Span));

        PixelScene simple = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(header + "\nA e@--> B\ne@{ curve: linear }", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        int edge = Enumerable.Range(0, simple.Parts.Count).Single(i => simple.Parts[i].Kind == ScenePartKind.Edge);
        (Vector2 min, Vector2 max) = simple.PartBounds(edge);
        Assert.Equal(edge, simple.HitTest((min + max) / 2, 0.1f));
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("swimlane-beta TD")]
    public void EdgeCurve_UnsupportedLastValueReportsAndUsesLinkStyle(string header) {
        string source = header + "\nA e@--> B\nA --> C\nB --> D\nC --> D\nD --> A\nlinkStyle default interpolate linear\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source + "e@{ curve: basis, animation: bogus }\ne@{ curve: bogus }");
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic[] diagnostics = document.Diagnostics.ToArray();
        Assert.Equal(2, diagnostics.Count(static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == DiagnosticCode.NotRendered && document.Text(diagnostic.Span) is "curve");
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(FlatSvg.EncodeToString(expected, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
    }

    [Fact]
    public void EdgeCurve_CellsReportUnsupportedProperty() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\nA e@--> B\ne@{ curve: linear }");
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void EdgeCurve_GroupedEdgeIdTargetsFirstEdgeAndOverridesLaterLinkStyle() {
        const string source = "flowchart TD\nA & B e@--> C & D\n";
        FlowchartPixelLayout actual = Arrange(source + "e@{ curve: linear }\nlinkStyle default interpolate basis", out _);
        FlowchartPixelLayout expected = Arrange(source + "linkStyle default interpolate basis\nlinkStyle 0 interpolate linear", out _);
        Assert.Equal(4, actual.Drawn.Count);
        for (int i = 0; i < actual.Drawn.Count; i++)
            Assert.Equal(expected.Drawn[i].Curve, actual.Drawn[i].Curve);
    }

    [Theory]
    [InlineData("flowchart TD", "---\nconfig:\n  flowchart:\n    curve: linear\n---\n")]
    [InlineData("flowchart TD", "---\nconfig: { flowchart: { curve: 'linear' } }\n---\n")]
    [InlineData("flowchart TD", "%%{init: {'flowchart': {'curve': 'linear'}}}%%\n")]
    [InlineData("swimlane-beta TD", "---\nconfig:\n  flowchart:\n    curve: linear\n---\n")]
    [InlineData("swimlane-beta TD", "---\nconfig: { flowchart: { curve: 'linear' } }\n---\n")]
    [InlineData("swimlane-beta TD", "%%{init: {'flowchart': {'curve': 'linear'}}}%%\n")]
    public void DiagramCurve_ReadsSourceConfig(string header, string config) {
        string body = header + "\nA --> B\nA --> C\nB --> D\nC --> D\nD --> A\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(config + body);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body + "linkStyle default interpolate linear", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(FlatSvg.EncodeToString(expected, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("swimlane-beta TD")]
    public void DiagramCurve_BasisConfigMatchesLinkStyle(string header) {
        string body = header + "\nA --> B\nA --> C\nB --> D\nC --> D\nD --> A\n";
        PixelScene actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {'flowchart': {'curve': 'basis'}}}%%\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body + "linkStyle default interpolate basis", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(FlatSvg.EncodeToString(expected, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("swimlane-beta TD")]
    public void DiagramCurve_DirectivesOverrideFrontMatterAndEdgeStylesOverrideConfig(string header) {
        const string config = "---\nconfig:\n  theme: dark\n  flowchart:\n    curve: basis\n---\n%%{init: {'flowchart': {'curve': 'linear'}}}%%\n";
        string body = header + "\nA e@--> B\nA --> C\nB --> D\nC --> D\nD --> A\nlinkStyle 0 interpolate basis\ne@{ curve: linear }\n";
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Terminal };
        PixelScene actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(config + body, options));
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body + "linkStyle default interpolate linear", options));
        Assert.Null(actual.Theme);
        Assert.Equal(FlatSvg.EncodeToString(expected, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData("'bogus'")]
    [InlineData("null")]
    [InlineData("{ 'bad': 'value' }")]
    [InlineData("['linear']")]
    public void DiagramCurve_UnsupportedValuesReportAndUseDefault(string value) {
        const string body = "flowchart TD\nA --> B\nA --> C\nB --> D\nC --> D\nD --> A\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'flowchart': {{'curve': {value}}}}}}}%%\n" + body);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered && document.Text(diagnostic.Span).Contains("curve", StringComparison.Ordinal));
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(FlatSvg.EncodeToString(expected, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData("rounded", null)]
    [InlineData("natural", "basis")]
    [InlineData("catmullRom", "basis")]
    [InlineData("stepBefore", "stepBefore")]
    [InlineData("stepAfter", "stepAfter")]
    public void DiagramCurve_AcceptsMermaidCurveNames(string value, string? drawnAs) {
        // Mermaid 13's curve names (shared/src/svg/route.ts `curveKind`): rounded is the default, the d3 curves are drawn
        // as S-curves and the step curves as steps.
        const string body = "flowchart TD\nA --> B\nA --> C\nB --> D\nC --> D\nD --> A\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'flowchart': {{'curve': '{value}'}}}}}}%%\n" + body);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(drawnAs is null ? body : body + $"linkStyle default interpolate {drawnAs}\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(FlatSvg.EncodeToString(expected, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
    }

    [Fact]
    public void DiagramCurve_MissingYamlValueAndCellRenderingReportUnsupported() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  flowchart:\n    curve:\n---\nflowchart TD\nA --> B");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);

        document = context.ParseReused("---\nconfig:\n  flowchart:\n    curve: linear\n---\nflowchart TD\nA --> B");
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    /// <summary>The drawn curve, sampled, enters no box it does not belong to, and passes under its own label.</summary>
    private static void CheckCurve(FlowchartPixelLayout chart, int index, Vector2[] curve) {
        LayeredGraph.Edge edge = chart.Graph.Edges[index];
        float nearest = float.PositiveInfinity;
        for (int i = 1; i < curve.Length; i += 3) {
            Vector2 last = curve[i - 1];
            for (int step = 0; step <= 12; step++) {
                float t = step / 12f, u = 1 - t;
                Vector2 point = (u * u * u * curve[i - 1]) + (3 * u * u * t * curve[i]) + (3 * u * t * t * curve[i + 1]) + (t * t * t * curve[i + 2]);
                nearest = MathF.Min(nearest, FromSegment(edge.Label, last, point));
                last = point;
                for (int box = 0; box < chart.Boxes.Count; box++) {
                    if (chart.Boxes[box].IsCluster)
                        continue;
                    float distance = Distance(chart.Boxes[box].Outline, point, out bool inside);
                    Assert.False(inside && distance > 0.5f, $"edge {index} runs {distance} px through box {box}");
                }
            }
        }
        if (edge.HasLabel && !edge.IsLoop)
            Assert.True(nearest <= MathF.Max(edge.LabelHeight, 24) / 2, $"edge {index} passes {nearest} px from its label");

        static float FromSegment(Vector2 point, Vector2 a, Vector2 b) {
            Vector2 leg = b - a;
            float along = leg == Vector2.Zero ? 0 : Math.Clamp(Vector2.Dot(point - a, leg) / leg.LengthSquared(), 0, 1);
            return Vector2.Distance(point, a + (leg * along));
        }
    }

    /// <summary>Distance to a polygon's border, and whether the point is inside.</summary>
    private static float Distance(ReadOnlySpan<Vector2> polygon, Vector2 point, out bool inside) {
        float best = float.PositiveInfinity;
        inside = false;
        Vector2 previous = polygon[^1];
        foreach (Vector2 next in polygon) {
            Vector2 side = next - previous;
            float t = side.LengthSquared() == 0 ? 0 : Math.Clamp(Vector2.Dot(point - previous, side) / side.LengthSquared(), 0, 1);
            best = MathF.Min(best, Vector2.Distance(point, previous + (side * t)));
            if ((previous.Y > point.Y) != (next.Y > point.Y) && point.X < previous.X + ((point.Y - previous.Y) / (next.Y - previous.Y) * side.X))
                inside = !inside;
            previous = next;
        }
        return best;
    }

    [Theory]
    [InlineData("TB", 0, 1)]
    [InlineData("BT", 0, -1)]
    [InlineData("LR", 1, 0)]
    [InlineData("RL", -1, 0)]
    public void AcyclicRanks_AreMonotonic(string direction, int x, int y) {
        foreach (string name in (string[])["fixture", "imaging", "shapes", "styles", "long", "large"]) {
            FlowchartPixelLayout chart = Arrange(WithDirection(name, direction), out _);
            foreach (LayeredGraph.Edge edge in chart.Graph.Edges) {
                Assert.False(edge.Reversed);
                Vector2 step = chart.Graph.Items[edge.To].Center - chart.Graph.Items[edge.From].Center;
                Assert.True(Vector2.Dot(step, new(x, y)) > 0, name);
            }
        }
    }

    [Fact]
    public void Chains_AreStraight() {
        FlowchartPixelLayout chart = Arrange(s_samples["shapes"], out _);
        foreach ((int a, int b) in ((int, int)[])[(1, 2), (2, 3), (4, 5), (5, 6), (8, 9), (10, 11), (11, 12)])
            Assert.Equal(chart.Graph.Items[a].X, chart.Graph.Items[b].X, 1);
    }

    [Fact]
    public void Crossings_StayAtTheRecordedNumbers() {
        foreach ((string name, int recorded) in ((string, int)[])[("fixture", 0), ("imaging", 0), ("shapes", 0), ("workflow", 1), ("long", 0), ("large", 0), ("cycle", 1)]) {
            int crossings = Arrange(s_samples[name], out _).Graph.Crossings;
            Assert.True(crossings <= recorded, $"{name}: {crossings} crossings, recorded {recorded}");
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void EverySample_RendersToEveryOutput(string name) {
        PixelScene scene = MermaidDiagram.Arrange(s_samples[name], new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Null(scene.Cells);
        var raster = new RasterOptions { Background = 0x1e1e1e, Scale = name == "large" ? 1 : 2 };
        (int width, int height) = scene.GetSize(raster);
        XElement root = Parse(FlatSvg.EncodeToString(scene, raster)).Root!;
        Assert.Equal($"0 0 {width} {height}", (string?)root.Attribute("viewBox"));
        var renderer = new ImageRenderer();
        byte[] png = renderer.RenderPng(scene, new ImageOptions { Raster = raster });
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png[..4]);
        Assert.Equal(width, renderer.LastRgba.Width);
        Assert.Equal(height, renderer.LastRgba.Height);
        foreach (ImageProtocol protocol in (ImageProtocol[])[ImageProtocol.Sixel, ImageProtocol.Kitty, ImageProtocol.ITerm2])
            Assert.StartsWith("\e", renderer.RenderTerminal(scene, new ImageOptions { Raster = raster, Protocol = protocol }), StringComparison.Ordinal);
    }

    private static XDocument Parse(string svg) {
        using var reader = XmlReader.Create(new StringReader(svg), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(reader);
    }

    [Fact]
    public void Svg_LabelsUseTheMeasuredFont() {
        XNamespace svg = "http://www.w3.org/2000/svg";
        foreach (LabelFont font in (LabelFont[])[new(), new() { Kind = LabelFontKind.Monospace, Size = 12 }]) {
            PixelScene scene = MermaidDiagram.Arrange("flowchart TD\n A[One] --> B[Two]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Font = font });
            XElement[] labels = [.. Parse(FlatSvg.EncodeToString(scene, new RasterOptions { Scale = 2 })).Descendants(svg + "text")];
            Assert.Equal(["One", "Two"], labels.Select(static label => label.Value));
            Assert.All(labels, label => Assert.Equal(font.Family, (string?)label.Attribute("font-family")));
            Assert.All(labels, label => Assert.Equal((font.Size * 2).ToString(CultureInfo.InvariantCulture), (string?)label.Attribute("font-size")));
            Assert.All(labels, static label => Assert.Equal("middle", (string?)label.Attribute("text-anchor")));
        }
    }

    [Fact]
    public void CellMode_DrawsEveryTypesCellScene() {
        int count = 0;
        var renderer = new ImageRenderer();
        foreach (string source in ImagingSamples.FixtureBlocks()) {
            _ = MermaidDiagram.TryArrangeText(source, out TextScene? cells);
            _ = MermaidDiagram.TryArrange(source, out PixelScene? scene, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Mode = LayoutMode.Cells });
            Assert.Equal(cells is null, scene is null);
            if (cells is null)
                continue;
            Assert.NotNull(scene!.Cells);
            var options = new ImageOptions();
            Assert.Equal(renderer.RenderSvg(cells, options), renderer.RenderSvg(scene, options));
            Assert.Equal(renderer.RenderPng(cells, options), renderer.RenderPng(scene, options));
            Assert.Equal(renderer.RenderTerminal(cells, options), renderer.RenderTerminal(scene, options));
            Parse(renderer.RenderSvg(scene, options));
            count++;
        }
        Assert.True(count >= 20, $"only {count} types");
    }

    [Fact]
    public void CellMode_UsesTheCellSceneForFlowcharts() {
        PixelScene scene = MermaidDiagram.Arrange(ImagingSamples.Flowchart, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Mode = LayoutMode.Cells });
        Assert.Equal(MermaidDiagram.ArrangeText(ImagingSamples.Flowchart)!.ToText(), scene.Cells!.ToText());
    }

    [Fact]
    public void Styles_ReachTheDrawing() {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(s_samples["styles"], new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions());
        foreach (string color in (string[])["#8a3b12", "#ffb454", "#12408a", "#202838", "#5080c0"])
            Assert.Contains(color, svg, StringComparison.Ordinal);
        Assert.Contains("font-weight=\"bold\"", svg, StringComparison.Ordinal);
        Assert.Contains("stroke-width=\"3\"", svg, StringComparison.Ordinal);
    }

    /// <summary>An authored <c>stroke-width</c> is drawn as written: a fraction, one above 8, and 0, which draws no line (13.0.0).</summary>
    [Theory]
    [InlineData("0.5px", "0.5")]
    [InlineData("4", "4")]
    [InlineData("12px", "12")]
    [InlineData("0", "0")]
    public void StrokeWidth_IsDrawnAsWritten(string width, string drawn) {
        XElement root = Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange($"flowchart LR\nsubgraph g\nA\nend\nB ==> C\nstyle A stroke-width:{width}\nstyle g stroke-width:{width}\nlinkStyle 0 stroke-width:{width}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions())).Root!;
        Assert.Equal(3, root.Descendants().Count(element => (string?)element.Attribute("stroke-width") == drawn));
    }

    [Fact]
    public void EdgeStyles_ReachTheDrawing() {
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange("flowchart LR\n A --> B\n B -.-> C\n C ==> D\n D --- E", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions())).Root!;
        XElement[] paths = [.. root.Descendants(svg + "path")];
        Assert.Equal(["1", "1", "3.5", "1"], paths.Select(static path => (string)path.Attribute("stroke-width")!));
        Assert.Equal([false, true, false, false], paths.Select(static path => path.Attribute("stroke-dasharray") is not null));
        Assert.Equal(3, root.Descendants(svg + "polygon").Count());
    }

    [Fact]
    public void Caption_And_AccessibleText_AreKept() {
        PixelScene scene = MermaidDiagram.Arrange("---\ntitle: Release flow\n---\nflowchart TD\n accTitle: Accessible\n accDescr: Described\n A --> B", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal("Accessible", scene.AccessibleTitle);
        Assert.Equal("Described", scene.AccessibleDescription);
        Assert.Contains(">Release flow</text>", FlatSvg.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    [Fact]
    public void Clicks_BindAsMermaid13Does() {
        PixelScene scene = MermaidDiagram.Arrange("""
            flowchart LR
             click B "/early" "early tip"
             A --> B
             click A,B href "/a" "tip" _blank
             click A call go(1)
             click B "/b" ""
             subgraph S
              C
             end
             click S "/s" "group"
            """, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        ScenePart a = scene.Parts.Single(static part => part.Id == "A"), b = scene.Parts.Single(static part => part.Id == "B");
        Assert.Equal(("/a", "_blank", "tip"), (a.Link?.Url, a.Link?.Target, a.Tooltip));
        Assert.Equal(["go"], a.Callbacks.Select(static callback => callback.Name));
        Assert.Equal("1", a.Callbacks[0].Arguments);
        // B's first link came before B existed; its last tooltip is empty, which leaves none.
        Assert.Equal(("/b", null, null), (b.Link?.Url, b.Link?.Target, b.Tooltip));
        ScenePart group = scene.Parts.Single(static part => part.Id == "S");
        Assert.Null(group.Link);
        Assert.Null(group.Tooltip);
    }

    [Fact]
    public void StyleOnlyNode_IsDrawnOutsideSubgraphs() {
        PixelScene scene = MermaidDiagram.Arrange("flowchart TD\n subgraph S\n  A\n  style Q fill:#fff\n end", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        ScenePart q = scene.Parts.Single(static part => part.Id == "Q");
        Assert.Equal(ScenePartKind.Node, q.Kind);
        Assert.Equal("Q", q.Text);
    }

    [Theory]
    [InlineData("A@{\n  label: \"This is }\"\n  other: \"clock\"\n}", "This is }")]
    [InlineData("A@{\n  label: |\n    first\n    second\n  other: \"clock\"\n}", "first\nsecond")]
    [InlineData("A@{ shape: rect, label: \"x\" }", "x")]
    public void NodeData_SeparatesPairsByNewline(string node, string label) {
        PixelScene scene = MermaidDiagram.Arrange("flowchart TB\n" + node, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(label, Assert.Single(scene.Parts).Text);
    }

    [Fact]
    public void Subgraph_ListedInALaterSubgraph_IsNestedThere() {
        PixelScene scene = MermaidDiagram.Arrange("flowchart TB\n subgraph B\n  c\n end\n subgraph A\n  a\n  B\n end", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        int a = scene.Parts.ToList().FindIndex(static part => part.Id == "A"), b = scene.Parts.ToList().FindIndex(static part => part.Id == "B");
        (Vector2 outerMin, Vector2 outerMax) = scene.PartBounds(a);
        (Vector2 innerMin, Vector2 innerMax) = scene.PartBounds(b);
        Assert.True(outerMin.X <= innerMin.X && outerMin.Y <= innerMin.Y && innerMax.X <= outerMax.X && innerMax.Y <= outerMax.Y);
    }

    [Fact]
    public void UnrenderedStatements_AreReported() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\n A --> B\n linkStyle 0 stroke:#ff0000\n click A \"https://example.com\"\n subgraph S\n C --> S\n end");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        // The click is kept as a link, and the edge from C into its own subgraph is drawn (Mermaid 13 #415).
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.False(document.HasErrors);
    }

    [Theory]
    [InlineData(DiagnosticCode.TooManyNodes)]
    [InlineData(DiagnosticCode.TooManyEdges)]
    [InlineData(DiagnosticCode.TooManyVertices)]
    [InlineData(DiagnosticCode.SubgraphTooDeep)]
    public void Limits_AreReported(DiagnosticCode code) {
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal };
        options = code switch {
            DiagnosticCode.TooManyNodes => options with { MaxNodes = 2 },
            DiagnosticCode.TooManyEdges => options with { MaxEdges = 1 },
            DiagnosticCode.TooManyVertices => options with { MaxVertices = 4 },
            _ => options with { MaxDepth = 1 },
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\n A --> B\n B --> C\n subgraph S\n subgraph T\n C\n end\n end");
        Assert.Null(OrNull.Arrange(document, options));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == code);
    }

    [Fact]
    public void LargerThanTheCellPath_StillArranges_EvenAfterItFailed() {
        var source = new StringBuilder("flowchart TD\n");
        for (int i = 1; i < 800; i++)
            source.Append(CultureInfo.InvariantCulture, $" N{(i - 1) / 2} --> N{i}\n");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        Assert.Null(OrNull.ArrangeText(document));
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(MermaidDiagram.TryArrange("flowchart TD\n A --> ", out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
    }

    [Theory]
    [InlineData("imaging")]
    [InlineData("clusters")]
    [InlineData("large")]
    public void ReusedOutputs_AllocateNothing(string name) {
        PixelScene scene = MermaidDiagram.Arrange(s_samples[name], new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        var renderer = new ImageRenderer();
        var bytes = new ByteBuffer(1 << 22);
        var text = new TextBufferWriter(1 << 22);
        foreach (string output in (string[])["svg", "png", "sixel", "kitty", "iterm2"]) {
            var options = new ImageOptions { Protocol = output is "svg" or "png" ? default : Enum.Parse<ImageProtocol>(output, ignoreCase: true), Compression = PngCompression.Stored };
            int iterations = name == "large" ? 4 : 32;
            Assert.Equal(0, Allocations.Measure(() => {
                bytes.Clear();
                text.Clear();
                if (output == "svg")
                    renderer.WriteSvg(scene, bytes, options);
                else if (output == "png")
                    renderer.WritePng(scene, bytes, options);
                else
                    renderer.WriteTerminal(scene, text, options);
            }, iterations: iterations));
        }
    }
}
