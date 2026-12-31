using System.Buffers;
using System.Globalization;

namespace Diagramma.Tests.Mermaid.Generation;

public sealed class FlowchartBuilderTests {
    private static string Lines(MermaidBuilder flow) => flow.ToMermaid().TrimEnd();

    [Fact]
    public void NodesEdgesAndSubgraphs_WriteReadableSource() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
            .Node("client", "Client", FlowchartNodeShape.Rounded)
            .Subgraph("Services", services => services
                .Node("Order API")
                .Decision("Cached?")
                .Subgraph("storage", "Storage", storage => storage.Database("Orders")), DiagramDirection.TopToBottom)
            .Edge("client", "Order API", "GET /orders")
            .Edge("Order API", "Cached?")
            .Edge("Cached?", "Orders", "no", FlowchartArrow.Dotted)
            .Edge("Services", "client", "replies");

        Assert.Equal("""
            flowchart LR
            client("Client")
            subgraph Services ["Services"]
              direction TB
              Order_API["Order API"]
              Cached{"Cached?"}
              subgraph storage ["Storage"]
                Orders[("Orders")]
              end
            end
            client -->|"GET /orders"| Order_API
            Order_API --> Cached
            Cached -.->|"no"| Orders
            Services -->|"replies"| client
            """, Lines(flow), ignoreLineEndingDifferences: true);

        List<FlowchartSubgraph> groups = GeneratedDiagram.All<FlowchartSubgraph>(flow);
        Assert.Equal(["Services", "storage"], groups.Select(group => group.AsNode.Id.ToString()));
        Assert.Equal(DiagramDirection.TopToBottom, groups[0].Direction);
        Assert.Equal("Services", groups[1].Node.Parent.As<FlowchartSubgraph>().AsNode.Id.ToString());
        Assert.Equal(["client>Order_API", "Order_API>Cached", "Cached>Orders", "Services>client"],
            GeneratedDiagram.All<FlowchartEdge>(flow).Select(edge => $"{edge.From.Id}>{edge.To.Id}"));
        Assert.Equal(4, flow.Arrange().Parts.Count(part => part.Kind == ScenePartKind.Edge));
    }

    [Theory]
    [InlineData(FlowchartNodeShape.Rectangle, "a[\"V\"]")]
    [InlineData(FlowchartNodeShape.Rounded, "a(\"V\")")]
    [InlineData(FlowchartNodeShape.Stadium, "a([\"V\"])")]
    [InlineData(FlowchartNodeShape.Subroutine, "a[[\"V\"]]")]
    [InlineData(FlowchartNodeShape.Cylinder, "a[(\"V\")]")]
    [InlineData(FlowchartNodeShape.Circle, "a((\"V\"))")]
    [InlineData(FlowchartNodeShape.DoubleCircle, "a(((\"V\")))")]
    [InlineData(FlowchartNodeShape.Rhombus, "a{\"V\"}")]
    [InlineData(FlowchartNodeShape.Hexagon, "a{{\"V\"}}")]
    [InlineData(FlowchartNodeShape.LeanRight, "a[/\"V\"/]")]
    [InlineData(FlowchartNodeShape.LeanLeft, "a[\\\"V\"\\]")]
    [InlineData(FlowchartNodeShape.Trapezoid, "a[/\"V\"\\]")]
    [InlineData(FlowchartNodeShape.TrapezoidAlternate, "a[\\\"V\"/]")]
    [InlineData(FlowchartNodeShape.Asymmetric, "a>\"V\"]")]
    [InlineData(FlowchartNodeShape.Ellipse, "a(-\"V\"-)")]
    public void Shapes_RoundTrip(FlowchartNodeShape shape, string statement) {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Node("a", "V", shape);
        Assert.Equal("flowchart TB\n" + statement, Lines(flow));
        Assert.Equal(shape, Assert.Single(GeneratedDiagram.All<FlowchartNode>(flow)).Shape);
    }

    [Fact]
    public void EveryShape_IsReadBackAsItself() {
        foreach (FlowchartNodeShape shape in Enum.GetValues<FlowchartNodeShape>()) {
            FlowchartBuilder flow = MermaidDiagram.Flowchart().Node("a", "V", shape);
            Assert.Equal(shape, Assert.Single(GeneratedDiagram.All<FlowchartNode>(flow)).Shape);
            Assert.NotEmpty(flow.Arrange().Parts);
        }
        Assert.Equal("flowchart TB\na[\"V\"]@{ shape: cloud }", Lines(MermaidDiagram.Flowchart().Node("a", "V", FlowchartNodeShape.Cloud)));
    }

    [Theory]
    [InlineData(FlowchartEdgeStroke.Normal)]
    [InlineData(FlowchartEdgeStroke.Dotted)]
    [InlineData(FlowchartEdgeStroke.Thick)]
    public void Arrows_RoundTripInEveryCombination(FlowchartEdgeStroke line) {
        foreach (FlowchartArrowHead start in Enum.GetValues<FlowchartArrowHead>()) {
            foreach (FlowchartArrowHead end in Enum.GetValues<FlowchartArrowHead>()) {
                foreach (int length in new[] { 1, 2, 5 }) {
                    var arrow = new FlowchartArrow { Line = line, Start = start, End = end, Length = length };
                    FlowchartBuilder flow = MermaidDiagram.Flowchart().Nodes("a", "xray").Edge("a", "xray", "label", arrow);
                    FlowchartEdge parsed = Assert.Single(GeneratedDiagram.All<FlowchartEdge>(flow));
                    Assert.Equal((line, start, end, length, "a", "xray"),
                        (parsed.Line, parsed.FromEnd, parsed.ToEnd, parsed.Length, parsed.From.Id.ToString(), parsed.To.Id.ToString()));
                }
            }
        }
    }

    [Fact]
    public void NamedArrows_AreWhatTheySay() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Nodes("a", "b");
        foreach (FlowchartArrow arrow in new[] { default, FlowchartArrow.Dotted, FlowchartArrow.Thick, FlowchartArrow.Open, FlowchartArrow.TwoWay, FlowchartArrow.Invisible, FlowchartArrow.Invisible with { Length = 3 } })
            flow.Edge("a", "b", arrow: arrow);
        Assert.Equal("flowchart TB\na\nb\na --> b\na -.-> b\na ==> b\na --- b\na <--> b\na ~~~ b\na ~~~~~ b", Lines(flow));
        GeneratedDiagram.Parse(flow);
        Assert.Equal(FlowchartArrowHead.Arrow, default(FlowchartArrow).End);
        Assert.Equal(new FlowchartArrow(), FlowchartArrow.Dotted with { Line = FlowchartEdgeStroke.Normal });
    }

    [Fact]
    public void Styles_ReachNodesSubgraphsAndEdges() {
        var danger = new MermaidStyle { Fill = 0xffe0e0, Stroke = 0xCC0000, Text = 0x000001, StrokeWidth = 2, Bold = true, Dashed = true };
        FlowchartBuilder flow = MermaidDiagram.Flowchart()
            .Style(danger, "a b", "g")
            .Subgraph("g", g => g.Nodes("a b", "c"))
            .Edge("a b", "c")
            .Edge("c", "a b", arrow: FlowchartArrow.Thick with { Style = new() { Stroke = 0x00aa00, Text = 0 } })
            .Style(default, "c");
        Assert.EndsWith("""
            a_b --> c
            c ==> a_b
            style a_b fill:#ffe0e0,stroke:#cc0000,color:#000001,stroke-width:2px,stroke-dasharray:5 5,font-weight:bold
            style g fill:#ffe0e0,stroke:#cc0000,color:#000001,stroke-width:2px,stroke-dasharray:5 5,font-weight:bold
            linkStyle 1 stroke:#00aa00,color:#000000
            """.ReplaceLineEndings("\n"), Lines(flow), StringComparison.Ordinal);
        GeneratedDiagram.Parse(flow);
        string svg = flow.ToSvg();
        foreach (string color in new[] { "#ffe0e0", "#cc0000", "#00aa00" })
            Assert.Contains(color, svg, StringComparison.OrdinalIgnoreCase);
        Assert.Throws<ArgumentException>(() => flow.Edge("c", "c", arrow: new() { Style = danger }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MermaidStyle { Fill = 0x1000000 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MermaidStyle { Text = -1 });
        Assert.Equal((0, null), (new MermaidStyle { Fill = 0 }.Fill, default(MermaidStyle).Fill));
    }

    [Theory]
    [InlineData("orders", "orders")]
    [InlineData("Order API", "Order_API")]
    [InlineData("3 apples", "n3_apples")]
    [InlineData("end", "end_")]
    [InlineData("Style", "Style_")]
    [InlineData("\u6F22\u5B57", "n")]
    [InlineData("", "n")]
    [InlineData("(a)", "a")]
    [InlineData("--x--", "x")]
    public void Names_BecomeIdsThatMermaidReads(string name, string id) {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Edge(name, name).Node(name);
        FlowchartEdge edge = Assert.Single(GeneratedDiagram.All<FlowchartEdge>(flow));
        Assert.Equal((id, id), (edge.From.Id.ToString(), edge.To.Id.ToString()));
        Assert.Contains(GeneratedDiagram.WithoutSpace(name), GeneratedDiagram.DrawnText(flow), StringComparison.Ordinal);
    }

    [Fact]
    public void Ids_OfDifferentNamesDiffer() {
        string[] names = ["a b", "a-b", "a_b", "a_b_2", "a_b!", new string('x', 100), new string('x', 40), new string('x', 99)];
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Nodes(names);
        List<FlowchartNode> nodes = GeneratedDiagram.All<FlowchartNode>(flow);
        Assert.Equal(["a_b", "a_b_2", "a_b_3", "a_b_2_2", "a_b_4"], nodes.Take(5).Select(node => node.Id.ToString()));
        Assert.Equal(names.Length, nodes.Select(node => node.Id.ToString()).Distinct().Count());
    }

    [Fact]
    public void ManyNamesThatShortenToOneId_EachGetTheNextNumber() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        for (int index = 0; index < 50_000; index++)
            flow.Node(new string((char)(0x4E00 + (index % 1000)), 1 + (index / 1000)), "x");
        Assert.Contains("\nn_50000[", flow.ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void Misuse_ThrowsWithTheNameAtFault() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Node("a").Subgraph("g", _ => { });
        Assert.Contains("'a'", Assert.Throws<ArgumentException>(() => flow.Node("a")).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => flow.Node("g"));
        Assert.Throws<ArgumentException>(() => flow.Subgraph("a", _ => { }));
        Assert.Throws<ArgumentException>(() => flow.Node("g"));
        Assert.Throws<ArgumentNullException>(() => flow.Node(null!));
        Assert.Throws<ArgumentNullException>(() => flow.Subgraph("h", null!));
        Assert.Throws<ArgumentNullException>(() => flow.Edge("a", null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => flow.Node("b", shape: (FlowchartNodeShape)9999));
        Assert.Throws<ArgumentOutOfRangeException>(() => flow.Subgraph("h", _ => { }, (DiagramDirection)255));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Flowchart((DiagramDirection)255));
        Assert.Throws<ArgumentOutOfRangeException>(() => FlowchartArrow.Dotted with { Length = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => flow.Edge("a", "a", arrow: new() { Start = (FlowchartArrowHead)9 }));
        Assert.Equal("flowchart TB\na\nsubgraph g [\"g\"]\nend\n", flow.ToMermaid());
    }

    [Fact]
    public void Collections_AddNodesEdgesAndSubgraphs() {
        (string Id, string Team, string[]? Needs)[] steps = [("build", "dev", null), ("test", "dev", ["build"]), ("ship", "ops", ["build", "test"])];
        (string From, string To, int? Count)[] calls = [("ship", "build", 12), ("ship", "test", null)];
        FlowchartBuilder flow = MermaidDiagram.Flowchart()
            .Subgraphs(steps.GroupBy(step => step.Team), team => team.Key, static (flow, team) => flow
                .Nodes(team, step => step.Id, step => step.Id.ToUpperInvariant(), step => step.Needs is null ? FlowchartNodeShape.Stadium : FlowchartNodeShape.Rectangle))
            .Edges(steps, step => step.Id, step => step.Needs, FlowchartArrow.Dotted)
            .Edges(calls, call => call.From, call => call.To,
                call => call.Count?.ToString(CultureInfo.InvariantCulture), call => call.Count > 10 ? FlowchartArrow.Thick : default);
        Assert.Equal("""
            flowchart TB
            subgraph dev ["dev"]
              build(["BUILD"])
              test["TEST"]
            end
            subgraph ops ["ops"]
              ship["SHIP"]
            end
            test -.-> build
            ship -.-> build
            ship -.-> test
            ship ==>|"12"| build
            ship --> test
            """, Lines(flow), ignoreLineEndingDifferences: true);
        GeneratedDiagram.Parse(flow);
    }

    [Fact]
    public void Clear_StartsTheSameKindOfDiagramAgain() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart(DiagramDirection.RightToLeft).Title("t").Node("a").Edge("a", "missing").Raw("x").Style(new() { Bold = true }, "a");
        flow.Clear();
        Assert.Equal("flowchart RL\n", flow.ToMermaid());
        Assert.Equal("flowchart RL\na\na --> a\nlinkStyle 0 stroke:#000000", Lines(flow.Node("a").Edge("a", "a", arrow: new() { Style = new() { Stroke = 0 } })));
    }

    [Fact]
    public void Raw_ReachesWhatTheBuilderDoesNotHave() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Node("pay").Raw("click pay callback").Raw("x --> y\n").Title("Checkout");
        Assert.Equal("---\ntitle: \"Checkout\"\n---\nflowchart TB\npay\nclick pay callback\nx --> y", Lines(flow));
        Assert.NotEmpty(flow.Arrange().Parts);
    }

    [Fact]
    public void MistakeInRaw_IsNamedWithItsLineByEveryOutput() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Title("Checkout").Node("pay").Raw("style pay fill:red;;[").Edge("pay", "pay");
        Assert.Contains("style pay", flow.ToMermaid(), StringComparison.Ordinal); // the source can still be read
        string[] messages = [
            Assert.Throws<MermaidException>(() => flow.Arrange()).Message,
            Assert.Throws<MermaidException>(() => flow.ToSvg()).Message,
            Assert.Throws<MermaidException>(() => flow.ToPng()).Message,
            Assert.Throws<MermaidException>(() => flow.ToTerminal()).Message,
        ];
        Assert.All(messages, message => {
            Assert.StartsWith("Error at line 7, column 21: ", message, StringComparison.Ordinal);
            Assert.Contains("style pay fill:red;;[", message, StringComparison.Ordinal);
        });
        Assert.NotEmpty(MermaidDiagram.Flowchart().Node("a").Arrange().Parts); // the parser is fine for the next one
        SequenceBuilder sequence = MermaidDiagram.Sequence().Participants("a", "b").Call("a", "b", "x").Raw("a ->> ").Call("a", "b", "y");
        Assert.Contains("at line 5, ", Assert.Throws<MermaidException>(() => sequence.ToSvg()).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SourceCalls_DrawWhatTheBuilderDraws() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Nodes("a", "b").Edge("a", "b");
        string source = flow.ToMermaid();
        DiagramTheme theme = DiagramTheme.Dark;
        Assert.Equal(flow.ToSvg(theme, 300), MermaidDiagram.ToSvg(source, theme, 300));
        Assert.Equal(flow.ToPng(theme, 300), MermaidDiagram.ToPng(source, theme, 300));
        Assert.Equal(flow.ToPng(theme, 300, 1.5f), MermaidDiagram.ToPng(source, theme, 300, 1.5f));
        var output = new ArrayBufferWriter<byte>();
        flow.WriteSvg(output, theme, 300);
        Assert.Equal(flow.ToSvg(theme, 300), System.Text.Encoding.UTF8.GetString(output.WrittenSpan));
        output.ResetWrittenCount();
        flow.WritePng(output, theme, 300, 2);
        Assert.Equal(flow.ToPng(theme, 300, 2), output.WrittenSpan);
        Assert.Equal(flow.ToTerminal(protocol: ImageProtocol.Kitty), MermaidDiagram.ToTerminal(source, protocol: ImageProtocol.Kitty));
        Assert.Equal(flow.ToText(60, CellCharset.Ascii), MermaidDiagram.ToText(source, 60, CellCharset.Ascii));
        Assert.True(MermaidDiagram.TryArrange(source, out PixelScene? scene));
        Assert.NotEmpty(scene.Parts);
    }

    [Fact]
    public void SourceCalls_NameTheMistakeWithItsLine() {
        const string source = "flowchart LR\nA[Start --> B";
        string message = Assert.Throws<MermaidException>(() => MermaidDiagram.ArrangeText(source)).Message;
        Assert.StartsWith("Error at line 2, ", message, StringComparison.Ordinal);
        Assert.Equal(message, Assert.Throws<MermaidException>(() => MermaidDiagram.Arrange(source)).Message);
        Assert.Equal(message, Assert.Throws<MermaidException>(() => MermaidDiagram.ToSvg(source)).Message);
        Assert.Equal(message, Assert.Throws<MermaidException>(() => MermaidDiagram.ToText(source)).Message);
        Assert.False(MermaidDiagram.TryArrange(source, out PixelScene? scene));
        Assert.Null(scene);
    }

    [Fact]
    public void Outputs_AgreeWithEachOther() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Nodes("a", "b").Edge("a", "b");
        string source = flow.ToMermaid();
        using var text = new StringWriter();
        flow.WriteTo(text);
        var buffer = new ArrayBufferWriter<char>();
        flow.WriteTo(buffer);
        Assert.Equal([source, source, source], [flow.ToString(), text.ToString(), new(buffer.WrittenSpan)]);
        Assert.StartsWith("<svg", flow.ToSvg(), StringComparison.Ordinal);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], flow.ToPng()[..4]);
        Assert.StartsWith("\x1bP", flow.ToTerminal(), StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyAndDeeplyNestedFlowcharts_AreWritten() {
        Assert.Equal("flowchart TB\n", MermaidDiagram.Flowchart().ToMermaid());
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        FlowchartBuilder inner = flow;
        for (int depth = 0; depth < 5000; depth++)
            inner = inner.InSubgraph("g" + depth.ToString(CultureInfo.InvariantCulture));
        inner.Node("leaf");
        Assert.Equal(5000, flow.ToMermaid().Split('\n').Count(line => line.Trim() == "end"));
    }
}
