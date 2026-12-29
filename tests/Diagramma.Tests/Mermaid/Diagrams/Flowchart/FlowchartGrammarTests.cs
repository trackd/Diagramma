using Diagramma.Layout;
using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>Links, groups, titles, labels and shapes as Mermaid's flow.jison reads them.</summary>
[Collection(SerialImaging.Name)]
public sealed class FlowchartGrammarTests {
    private static MermaidDocument Parse(MermaidParserContext context, string body) {
        MermaidDocument document = context.Parse("flowchart TD\n" + body);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        return document;
    }

    private static List<FlowchartEdge> Edges(MermaidDocument document) {
        var edges = new List<FlowchartEdge>();
        foreach (FlowchartEdge edge in document.Descendants<FlowchartEdge>())
            edges.Add(edge);
        return edges;
    }

    private static List<string> Labels(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, body);
        Assert.True(FlowchartPixelLowering.Lower(document, new PixelLayoutOptions(), null, out PixelSceneBuilder scene, out _));
        return [.. scene.Labels.Select(static label => label.Value)];
    }

    [Theory]
    [InlineData("-->", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1)]
    [InlineData("---", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.None, 1)]
    [InlineData("---->", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 3)]
    [InlineData("-----", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.None, 3)]
    [InlineData("--o", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.Circle, 1)]
    [InlineData("--x", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.Cross, 1)]
    [InlineData("<-->", FlowchartEdgeStroke.Normal, FlowchartArrowHead.Arrow, FlowchartArrowHead.Arrow, 1)]
    [InlineData("o--o", FlowchartEdgeStroke.Normal, FlowchartArrowHead.Circle, FlowchartArrowHead.Circle, 1)]
    [InlineData("x--x", FlowchartEdgeStroke.Normal, FlowchartArrowHead.Cross, FlowchartArrowHead.Cross, 1)]
    [InlineData("-.->", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1)]
    [InlineData("-.-", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, FlowchartArrowHead.None, 1)]
    [InlineData("-...->", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 3)]
    [InlineData("<-.->", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.Arrow, FlowchartArrowHead.Arrow, 1)]
    // Mermaid 13's dotted link is `[xo<]?-?\.+-[xo>]?`: the leading dash is optional.
    [InlineData(".->", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1)]
    [InlineData("<.->", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.Arrow, FlowchartArrowHead.Arrow, 1)]
    [InlineData(".-", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, FlowchartArrowHead.None, 1)]
    [InlineData("..->", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 2)]
    [InlineData("x.-x", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.Cross, FlowchartArrowHead.Cross, 1)]
    [InlineData("o..-o", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.Circle, FlowchartArrowHead.Circle, 2)]
    [InlineData("==>", FlowchartEdgeStroke.Thick, FlowchartArrowHead.None, FlowchartArrowHead.Arrow, 1)]
    [InlineData("===", FlowchartEdgeStroke.Thick, FlowchartArrowHead.None, FlowchartArrowHead.None, 1)]
    [InlineData("<====>", FlowchartEdgeStroke.Thick, FlowchartArrowHead.Arrow, FlowchartArrowHead.Arrow, 3)]
    [InlineData("~~~", FlowchartEdgeStroke.Invisible, FlowchartArrowHead.None, FlowchartArrowHead.None, 1)]
    [InlineData("~~~~", FlowchartEdgeStroke.Invisible, FlowchartArrowHead.None, FlowchartArrowHead.None, 2)]
    public void Links(string link, FlowchartEdgeStroke stroke, FlowchartArrowHead start, FlowchartArrowHead head, int length) {
        using var context = new MermaidParserContext();
        FlowchartEdge edge = Assert.Single(Edges(Parse(context, $"A {link} B")));
        Assert.Equal((stroke, start, head, length), (edge.Line, edge.FromEnd, edge.ToEnd, edge.Length));
        Assert.Equal(link, edge.Operator.ToString());
        Assert.Equal(("A", "B"), (edge.From.Id.ToString(), edge.To.Id.ToString()));
    }

    [Theory]
    [InlineData("A-->B")]
    [InlineData("A-.->B")]
    [InlineData("A==>B")]
    [InlineData("A--oB")]
    [InlineData("A<-->B")]
    [InlineData("A---B")]
    [InlineData("A~~~B")]
    public void LinksNeedNoSpaces(string body) {
        using var context = new MermaidParserContext();
        FlowchartEdge edge = Assert.Single(Edges(Parse(context, body)));
        Assert.Equal(("A", "B"), (edge.From.Id.ToString(), edge.To.Id.ToString()));
    }

    [Theory]
    [InlineData("A .> B")]
    [InlineData("A . B")]
    [InlineData("A <. B")]
    [InlineData("A\n.. B")]
    [InlineData("A --> B\n- C")]
    [InlineData("A --> B;\n--> C")]
    [InlineData("A --> B\n-->")]
    [InlineData("classDef x fill:red\n--> B")]
    [InlineData("A --> B\nstyle B fill:red\n--> C")]
    [InlineData("subgraph S\nA\nend\n--> B")]
    public void NearMissLinks_AreRejectedAsMermaid13RejectsThem(string body) {
        using var context = new MermaidParserContext();
        Assert.True(context.Parse("flowchart TD\n" + body).HasErrors);
    }

    [Theory]
    [InlineData("A --> B\n--> C", "AB BC", "--> -->")]
    [InlineData("A --> B\n  --> C\n  --> D", "AB BC CD", "--> --> -->")]
    [InlineData("A\n\n  --> B", "AB", "-->")]
    [InlineData("A --> B\n  %% a comment\n  --> C", "AB BC", "--> -->")]
    [InlineData("A --> B\n-- text --> C", "AB BC", "--> -- text -->")]
    [InlineData("A --> B\n-->|lbl| C", "AB BC", "--> -->")]
    [InlineData("A --> B\n-.-> C\n==> D\n~~~ E", "AB BC CD DE", "--> -.-> ==> ~~~")]
    [InlineData("A\n.-> B", "AB", ".->")]
    [InlineData("A\nx--> B", "AB", "x-->")]
    [InlineData("A\n<--> B", "AB", "<-->")]
    [InlineData("A\r\n  --> B", "AB", "-->")]
    public void ChainsContinueOnTheNextLine(string body, string pairs, string operators) {
        // Mermaid 13's link tokens open with `\s*`, line breaks included: a line starting with a link continues the chain above.
        using var context = new MermaidParserContext();
        List<FlowchartEdge> edges = Edges(Parse(context, body));
        Assert.Equal(pairs, string.Join(" ", edges.Select(static edge => edge.From.Id.ToString() + edge.To.Id.ToString())));
        Assert.Equal(operators, string.Join(" ", edges.Select(static edge => edge.Operator.ToString())));
    }

    [Theory]
    [InlineData("A\nodd --> B", "oddB")]
    [InlineData("A\nx --> B", "xB")]
    public void ALineStartingWithAnIdIsANewStatement(string body, string pair) {
        using var context = new MermaidParserContext();
        FlowchartEdge edge = Assert.Single(Edges(Parse(context, body)));
        Assert.Equal(pair, edge.From.Id.ToString() + edge.To.Id.ToString());
    }

    [Theory]
    [InlineData("C*")]
    [InlineData("*")]
    [InlineData("C*,D")]
    [InlineData("C**")]
    public void ClassTargets_AreIdsNotPatterns(string targets) {
        // Mermaid 13 lexes `C*` as one node string: `class C* teal` styles a node named `C*`, never every id starting with C.
        static int Teal(string assignment) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse("flowchart LR\nC1 --> C2\nC*\nclassDef teal fill:#00ffff\n" + assignment);
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.NotNull(MermaidDiagram.ArrangeText(document));
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
            Assert.Empty(document.Diagnostics.ToArray());
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            return svg.Split("#00ffff").Length - 1;
        }

        int one = Teal("class C1 teal");
        Assert.True(one > 0);
        Assert.Equal(targets == "C*" || targets == "C*,D" ? one : 0, Teal("class " + targets + " teal"));
    }

    [Theory]
    [InlineData("A -- text --> B", "text", 1)]
    [InlineData("A -- a - b ---> B", "a - b", 2)]
    [InlineData("A <-- both --> B", "both", 1)]
    [InlineData("A -. dots ..-> B", "dots", 2)]
    [InlineData("A -. v1.2 .-> B", "v1.2", 1)]
    [InlineData("A == x = y ==> B", "x = y", 1)]
    [InlineData("A -- open --- B", "open", 1)]
    [InlineData("A -- x>y --> B[z]", "x>y", 1)]
    [InlineData("A -->|\"a|b\"| B", "a|b", 1)]
    public void InlineText(string body, string label, int length) {
        using var context = new MermaidParserContext();
        FlowchartEdge edge = Assert.Single(Edges(Parse(context, body)));
        Assert.Equal((label, length), (edge.Label.ToString(), edge.Length));
    }

    [Fact]
    public void Groups_JoinEveryNodeWithEveryNode() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "A & B[Two] --> C & D --> E");
        List<FlowchartEdge> edges = Edges(document);
        Assert.Equal(["AC", "AD", "BC", "BD", "CE", "DE"], edges.Select(static edge => edge.From.Id.ToString() + edge.To.Id.ToString()));
        Assert.All(edges, edge => Assert.Equal(edges[0].Node, edge.Chain.Node));
    }

    [Fact]
    public void EdgeIds_HaveTheirOwnProperties() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "A e1@--> B\ne1@{ animate: true }\nA --> C");
        FlowchartEdge edge = Edges(document)[0];
        Assert.Equal("e1", edge.Id.ToString());
        Assert.True(Edges(document)[1].IdSpan.IsEmpty);
        var found = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            found.Add(property);
        Assert.True(Assert.Single(found).IsOnEdge);
        Assert.Equal(edge.Node, found[0].Node.Parent);
        var diagram = new List<FlowchartDiagram>();
        foreach (FlowchartDiagram item in document.Descendants<FlowchartDiagram>())
            diagram.Add(item);
        Assert.False(diagram[0].TryFindNode("e1", out _));
        Assert.True(diagram[0].TryFindNode("A", out _));
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void EdgeIds_AreNotNodes() {
        using var context = new MermaidParserContext();
        Assert.True(context.Parse("flowchart TD\nA e1@--> B\ne1 --> C").HasErrors);
    }

    [Theory]
    [InlineData("flowchart\nA --> B", DiagramDirection.TopToBottom)]
    [InlineData("graph\nA", DiagramDirection.TopToBottom)]
    [InlineData("flowchart-elk LR\nA", DiagramDirection.LeftToRight)]
    [InlineData("graph >\nA", DiagramDirection.LeftToRight)]
    [InlineData("graph <\nA", DiagramDirection.RightToLeft)]
    [InlineData("graph ^\nA", DiagramDirection.BottomToTop)]
    [InlineData("graph v\nA", DiagramDirection.TopToBottom)]
    public void Headers(string source, DiagramDirection direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        foreach (FlowchartDiagram diagram in document.Descendants<FlowchartDiagram>())
            Assert.Equal(direction, diagram.Direction);
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Theory]
    [InlineData("subgraph My long title", "My long title")]
    [InlineData("subgraph \"Quoted (title)\"", "Quoted (title)")]
    [InlineData("subgraph one [Bracketed title]", "Bracketed title")]
    [InlineData("subgraph one", "one")]
    public void SubgraphTitles(string header, string title) => Assert.Contains(title, Labels(header + "\nA --> B\nend"));

    [Fact]
    public void SubgraphsNeedNoTitle() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "subgraph\nA --> B\nend\nsubgraph Two words\nC\nend\nsubgraph Two words\nD\nend");
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Theory]
    [InlineData("A[\"x > 5 and y < 3\"]", "x > 5 and y < 3")]
    [InlineData("A[\"<b>bold</b> and <i>italic</i>\"]", "bold and italic")]
    [InlineData("A[\"`**Bold** and *italic*`\"]", "Bold and italic")]
    [InlineData("A[\"`2 * 3 in snake_case`\"]", "2 * 3 in snake_case")]
    [InlineData("A[fa:fa-car Car]", "Car")]
    [InlineData("A[fa:fa-no-such-icon Text]", "Text")]
    [InlineData("A[fab:fa-github Code]", "Code")]
    [InlineData("A[#lt;tag#gt;]", "<tag>")]
    [InlineData("a.b/c[Dotted]", "Dotted")]
    [InlineData("A>Asymmetric]", "Asymmetric")]
    [InlineData("A>\"quoted [x]\"]", "quoted [x]")]
    // Mermaid 13 wraps a node label at 120 px, so the label may come in lines: spaces aside, the text is the same.
    public void NodeLabels(string body, string label) =>
        Assert.Contains(label.Replace(" ", "", StringComparison.Ordinal), string.Concat(Labels(body)).Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);

    [Theory]
    [InlineData("A[fa:fa-car Car]", "fa:fa-car Car")]
    [InlineData("A[Car fab:fa-github x]", "Car fab:fa-github x")]
    [InlineData("A -- fa:fa-ban no --> B", "fa:fa-ban no")]
    public void Pixels_ShowIconReferencesAsWrittenAndWarn(string body, string label) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, body);
        Assert.Contains(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document)).Parts, part => part.Text == label);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.IconNotRendered, DiagnosticSeverity.Warning), (diagnostic.Code, diagnostic.Severity));
        Assert.Contains(":fa-", document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void MarkdownLines_LoseTheirIndent() => Assert.Equal(["one", "two"], Labels("A[\"`one\n    two`\"]"));

    [Theory]
    [InlineData("A(-wide ellipse-) --> B", "wide ellipse")]
    [InlineData("A(-\"quoted (label)\"-) --> B", "quoted (label)")]
    [InlineData("A(-wide ellipse/) --> B", "wide ellipse")]
    [InlineData("A(-wide ellipse)) --> B", "wide ellipse")]
    public void Ellipse_ParsesAndRenders(string body, string label) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, body);
        var nodes = new List<FlowchartNode>();
        foreach (FlowchartNode item in document.Descendants<FlowchartNode>())
            nodes.Add(item);
        FlowchartNode node = nodes[0];
        Assert.Equal(FlowchartNodeShape.Ellipse, node.Shape);
        Assert.Equal(label, node.Label.ToString());
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("<ellipse", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("A(-missing)")]
    [InlineData("A(-missing) --> B(-valid-)")]
    public void Ellipse_RequiresClosingDelimiter(string body) {
        using var context = new MermaidParserContext();
        Assert.True(context.Parse("flowchart TD\n" + body).HasErrors);
    }

    [Theory]
    [InlineData("rect", FlowchartNodeShape.Rectangle, true)]
    [InlineData("process", FlowchartNodeShape.Rectangle, true)]
    [InlineData("database", FlowchartNodeShape.Cylinder, true)]
    [InlineData("decision", FlowchartNodeShape.Rhombus, true)]
    [InlineData("start", FlowchartNodeShape.SmallCircle, true)]
    [InlineData("stop", FlowchartNodeShape.Stop, true)]
    [InlineData("fork", FlowchartNodeShape.Fork, true)]
    [InlineData("text", FlowchartNodeShape.Text, true)]
    [InlineData("odd", FlowchartNodeShape.Asymmetric, true)]
    [InlineData("doc", FlowchartNodeShape.Document, true)]
    [InlineData("document", FlowchartNodeShape.Document, true)]
    [InlineData("delay", FlowchartNodeShape.Delay, true)]
    [InlineData("half-rounded-rectangle", FlowchartNodeShape.Delay, true)]
    [InlineData("cloud", FlowchartNodeShape.Cloud, true)]
    [InlineData("tri", FlowchartNodeShape.Triangle, true)]
    [InlineData("triangle", FlowchartNodeShape.Triangle, true)]
    [InlineData("extract", FlowchartNodeShape.Triangle, true)]
    [InlineData("flip-tri", FlowchartNodeShape.InvertedTriangle, true)]
    [InlineData("flipped-triangle", FlowchartNodeShape.InvertedTriangle, true)]
    [InlineData("manual-file", FlowchartNodeShape.InvertedTriangle, true)]
    [InlineData("hourglass", FlowchartNodeShape.Hourglass, true)]
    [InlineData("bolt", FlowchartNodeShape.Bolt, true)]
    [InlineData("datastore", FlowchartNodeShape.Datastore, true)]
    [InlineData("brace", FlowchartNodeShape.Brace, true)]
    [InlineData("person", FlowchartNodeShape.Person, true)]
    [InlineData("display", FlowchartNodeShape.CurvedTrapezoid, true)]
    public void ShapeNames(string name, FlowchartNodeShape shape, bool exact) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, $"A@{{ shape: {name}, label: \"L\" }}\nA --> B");
        foreach (FlowchartNode node in document.Descendants<FlowchartNode>()) {
            if (node.Id is "A")
                Assert.Equal(shape, node.Shape);
        }
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Equal(!exact, document.Diagnostics.ToArray().Any(static d => d is { Code: DiagnosticCode.NotRendered, Severity: DiagnosticSeverity.Info }));
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
    }

    [Theory]
    [InlineData("doc")]
    [InlineData("document")]
    public void Document_CellsReportRectangleApproximation(string name) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, $"A@{{ shape: {name}, label: \"Invoice\" }}");
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Document_BlockCellsRejectTheUnsupportedShape() =>
        Assert.False(MermaidDiagram.TryArrangeText("block\na@{ shape: doc, label: \"Invoice\" }", out _));

    [Theory]
    [InlineData("tri")]
    [InlineData("flip-tri")]
    public void Triangle_CellsReportTrapezoidApproximation(string name) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, $"A@{{ shape: {name}, label: \"Label\" }}");
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Contains(scene.Shapes.ToArray(), shape => shape.Kind == (name == "tri" ? ShapeKind.Trapezoid : ShapeKind.TrapezoidAlternate));
        Assert.False(MermaidDiagram.TryArrangeText($"block\na@{{ shape: {name} }}", out _));
    }

    [Theory]
    [InlineData("delay")]
    [InlineData("half-rounded-rectangle")]
    public void Delay_CellsReportStadiumApproximation(string name) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, $"A@{{ shape: {name}, label: \"Wait\" }}");
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Contains(scene.Shapes.ToArray(), static shape => shape.Kind == ShapeKind.Stadium);
        Assert.False(MermaidDiagram.TryArrangeText($"block\na@{{ shape: {name} }}", out _));
    }

    [Fact]
    public void Cloud_CellsReportRectangleApproximation() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "A@{ shape: cloud, label: \"Cloud\" }");
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Contains(scene.Shapes.ToArray(), static shape => shape.Kind == ShapeKind.Rectangle);
        Assert.False(MermaidDiagram.TryArrangeText("block\na@{ shape: cloud }", out _));
    }

    [Fact]
    public void StateShapes_ShowNoText() => Assert.Equal(["B"], Labels("A@{ shape: start } --> B --> C@{ shape: stop }\nB --> D@{ shape: fork }"));

    private static LayeredGraph Graph(string body, out FlowchartPixelLowering lowering) {
        using var context = new MermaidParserContext();
        Assert.True(FlowchartPixelLowering.Lower(Parse(context, body), new PixelLayoutOptions(), null, true, out _, out Vector2 _, out lowering));
        return lowering.Graph;
    }

    [Fact]
    public void Length_SpansRanks() {
        LayeredGraph one = Graph("A --> B", out _), three = Graph("A ----> B", out _);
        LayeredGraph both = Graph("A ---> C\nA --> B\nB --> C", out _);
        Assert.Equal(both.Items[0].Y + (2 * (both.Items[2].Y - both.Items[0].Y)), both.Items[1].Y, 1f);
        Assert.True(three.Items[1].Y - three.Items[0].Y > (one.Items[1].Y - one.Items[0].Y) * 1.8f);
    }

    [Fact]
    public void InvisibleLinks_PlaceButAreNotDrawn() {
        LayeredGraph graph = Graph("A ~~~ B", out FlowchartPixelLowering lowering);
        Assert.True(graph.Items[1].Y > graph.Items[0].Y);
        Assert.Empty(lowering.Drawn[0].Curve);
        Assert.DoesNotContain("<path", SvgEncoder.EncodeToString(MermaidDiagram.Arrange("flowchart TD\nA ~~~ B"), new RasterOptions()), StringComparison.Ordinal);
    }

    [Fact]
    public void Heads_AreDrawnAtTheirEnds() {
        Graph("A <--> B\nA --o C\nx1 x--x D", out FlowchartPixelLowering lowering);
        Assert.Equal([(EdgeMarker.Arrow, EdgeMarker.Arrow), (EdgeMarker.None, EdgeMarker.Circle), (EdgeMarker.Cross, EdgeMarker.Cross)], lowering.Lines.Select(static line => (line.Start, line.End)));
    }

    [Fact]
    public void Cells_DrawEveryHead() {
        foreach (string link in (string[])["<-->", "o--o", "x--x", "---->", "-.-", "===", "~~~"])
            Assert.NotNull(MermaidDiagram.ArrangeText($"flowchart TD\nA {link} B"));
    }

    [Fact]
    public void Everything_ParsesWithoutAllocating() {
        const string source = "flowchart LR\nA & B --> C & D\nC <-- text --> E>Flag]\nE e1@-.-> F\ne1@{ animate: true }\nF ~~~ G\nsubgraph A long title\nH@{ shape: doc }\nend\nA -->|\"x|y\"| H";
        using var context = new MermaidParserContext();
        Assert.False(context.Parse(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.Parse(source)));
    }

    /// <summary>A <c>;</c> in an <c>id&gt;text]</c> label is text, as in any other label, and <c>style</c> takes every id a node can have.</summary>
    [Theory]
    [InlineData("graph\nB>a &amp; b]\n", "a &amp; b")]
    [InlineData("graph\nA --> B>x; y]\nB --> C\n", "x; y")]
    [InlineData("flowchart\nG.h[one] --> B\nstyle G.h fill:#123456\n", "fill=\"#123456\"")]
    [InlineData("agentflow\nG.h[one] --> B\nstyle G.h fill:#123456\n", "fill=\"#123456\"")]
    public void TagLabelsAndStyledIds_AreReadWhole(string source, string drawn) {
        using var context = new MermaidParserContext();
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(context.Parse(source)));
        Assert.Contains(drawn, Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }
}
