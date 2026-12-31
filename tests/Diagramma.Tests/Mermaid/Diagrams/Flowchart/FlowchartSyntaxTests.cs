using Diagramma.Mermaid;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class FlowchartSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.ParseFlowchart(source);

    private static string S(ReadOnlySpan<char> text) => text.ToString();

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static List<string> Names(MermaidDocument document, NameList list) {
        var names = new List<string>();
        foreach (SourceSpan name in list)
            names.Add(document.Text(name).ToString());
        return names;
    }

    private static FlowchartDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<FlowchartDiagram>() : default;

    private static FlowchartNode Node(MermaidDocument document, string id) => Diagram(document).TryFindNode(id, out FlowchartNode node) ? node : throw new KeyNotFoundException(id);

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    [Fact]
    public void Header_RecordsKeywordAndDirection() {
        using MermaidDocument document = Parse("graph LR\nA");
        Assert.Empty(document.Diagnostics.ToArray());
        FlowchartDiagram diagram = Diagram(document);
        Assert.Equal(SyntaxKind.FlowchartDiagram, diagram.Node.Kind);
        Assert.Equal("graph", Text(document, diagram.KeywordSpan));
        Assert.Equal("LR", Text(document, diagram.DirectionSpan));
        Assert.Equal(DiagramDirection.LeftToRight, diagram.Direction);
    }

    [Fact]
    public void Pipeline_DispatchesOnTheHeader() {
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused("%% comment\nflowchart TD\nA").HasErrors);
        MermaidDocument other = context.ParseReused("unknownDiagram\n  root");
        Assert.Equal(DiagnosticCode.ExpectedHeader, Assert.Single(other.Diagnostics.ToArray()).Code);
        Assert.Equal([FlowchartParser.Instance, SequenceParser.Instance, StateParser.Instance, ClassParser.Instance, EntityParser.Instance, JourneyParser.Instance, TimelineParser.Instance, PacketParser.Instance, PieParser.Instance, QuadrantParser.Instance, SankeyParser.Instance, TreemapParser.Instance, RadarParser.Instance, GanttParser.Instance, CartesianParser.Instance, RequirementParser.Instance, MindmapParser.Instance, KanbanParser.Instance, ArchitectureParser.Instance, C4Parser.Instance, GitParser.Instance, BlockParser.Instance, TreeViewParser.Instance, IshikawaParser.Instance, VennParser.Instance, CynefinParser.Instance, RailroadParser.Instance, WardleyParser.Instance, UsecaseParser.Instance, InfoParser.Instance, EventModelingParser.Instance, AgentflowParser.Instance, Diagramma.Mermaid.Diagrams.Json.JsonParser.Instance, Diagramma.Mermaid.Diagrams.ZenUml.ZenUmlParser.Instance], MermaidPipeline.Default.Parsers);
    }

    [Fact]
    public void EveryShapeName_ParsesToANamedShape() {
        var seen = new HashSet<FlowchartNodeShape>();
        foreach (string name in FlowchartSyntaxParser.ShapeNameList) {
            // Mermaid's own names (`forkJoin`, `lean_right`) are not for authors: flowcharts reject them.
            if (name.Any(static c => char.IsUpper(c) || c == '_'))
                continue;
            using MermaidDocument document = Parse($"flowchart TD\nA@{{ shape: {name} }}");
            Assert.False(document.HasErrors, name);
            FlowchartNodeShape shape = Assert.Single(All<FlowchartNode>(document)).Shape;
            Assert.True(Enum.IsDefined(shape), name);
            seen.Add(shape);
        }
        // Only the ellipse, (-text-), has no shape name.
        Assert.Equal([FlowchartNodeShape.Ellipse], Enum.GetValues<FlowchartNodeShape>().Where(shape => !seen.Contains(shape)));
    }

    [Theory]
    [InlineData("bang", FlowchartNodeShape.Bang)]
    [InlineData("collate", FlowchartNodeShape.Hourglass)]
    [InlineData("lightning-bolt", FlowchartNodeShape.Bolt)]
    [InlineData("summary", FlowchartNodeShape.CrossedCircle)]
    [InlineData("sm-circ", FlowchartNodeShape.SmallCircle)]
    [InlineData("choice", FlowchartNodeShape.Choice)]
    [InlineData("anchor", FlowchartNodeShape.Anchor)]
    [InlineData("data-store", FlowchartNodeShape.Datastore)]
    [InlineData("card", FlowchartNodeShape.NotchedRectangle)]
    [InlineData("loop-limit", FlowchartNodeShape.NotchedPentagon)]
    [InlineData("shaded-process", FlowchartNodeShape.LinedRectangle)]
    [InlineData("div-proc", FlowchartNodeShape.DividedRectangle)]
    [InlineData("internal-storage", FlowchartNodeShape.WindowPane)]
    [InlineData("tagged-process", FlowchartNodeShape.TaggedRectangle)]
    [InlineData("manual-input", FlowchartNodeShape.SlopedRectangle)]
    [InlineData("directory", FlowchartNodeShape.Folder)]
    [InlineData("tag-doc", FlowchartNodeShape.TaggedDocument)]
    [InlineData("lin-doc", FlowchartNodeShape.LinedDocument)]
    [InlineData("das", FlowchartNodeShape.HorizontalCylinder)]
    [InlineData("disk", FlowchartNodeShape.LinedCylinder)]
    [InlineData("comment", FlowchartNodeShape.Brace)]
    [InlineData("brace-r", FlowchartNodeShape.BraceRight)]
    [InlineData("braces", FlowchartNodeShape.Braces)]
    [InlineData("display", FlowchartNodeShape.CurvedTrapezoid)]
    [InlineData("stored-data", FlowchartNodeShape.BowRectangle)]
    [InlineData("paper-tape", FlowchartNodeShape.Flag)]
    [InlineData("bucket", FlowchartNodeShape.Bucket)]
    [InlineData("documents", FlowchartNodeShape.StackedDocument)]
    [InlineData("processes", FlowchartNodeShape.StackedRectangle)]
    [InlineData("console", FlowchartNodeShape.Console)]
    [InlineData("browser", FlowchartNodeShape.Browser)]
    [InlineData("person", FlowchartNodeShape.Person)]
    public void ShapeNames_HaveTheirOwnPublicShape(string name, FlowchartNodeShape shape) {
        using MermaidDocument document = Parse($"flowchart TD\nA@{{ shape: {name} }}");
        Assert.Equal(shape, Assert.Single(All<FlowchartNode>(document)).Shape);
    }

    [Theory]
    [InlineData("A[Text]", FlowchartNodeShape.Rectangle)]
    [InlineData("A(Text)", FlowchartNodeShape.Rounded)]
    [InlineData("A([Text])", FlowchartNodeShape.Stadium)]
    [InlineData("A[[Text]]", FlowchartNodeShape.Subroutine)]
    [InlineData("A[(Text)]", FlowchartNodeShape.Cylinder)]
    [InlineData("A((Text))", FlowchartNodeShape.Circle)]
    [InlineData("A(((Text)))", FlowchartNodeShape.DoubleCircle)]
    [InlineData("A{Text}", FlowchartNodeShape.Rhombus)]
    [InlineData("A{{Text}}", FlowchartNodeShape.Hexagon)]
    [InlineData("A[/Text/]", FlowchartNodeShape.LeanRight)]
    [InlineData("A[\\Text\\]", FlowchartNodeShape.LeanLeft)]
    [InlineData("A[/Text\\]", FlowchartNodeShape.Trapezoid)]
    [InlineData("A[\\Text/]", FlowchartNodeShape.TrapezoidAlternate)]
    [InlineData("A@{shape: hex, label: \"Text\"}", FlowchartNodeShape.Hexagon)]
    public void Shapes_MapToKindsWithLabelSpans(string statement, FlowchartNodeShape shape) {
        using MermaidDocument document = Parse("flowchart TD\n" + statement);
        Assert.False(document.HasErrors);
        FlowchartNode node = Assert.Single(All<FlowchartNode>(document));
        Assert.Equal(shape, node.Shape);
        Assert.Equal("A", S(node.Id));
        Assert.Equal("Text", S(node.Label));
        Assert.True(node.HasLabel);
        Assert.Equal((2, 1), (node.Node.Line, node.Node.Column));
    }

    [Fact]
    public void Labels_LastDeclarationWinsAndQuotedSpansExcludeQuotes() {
        using MermaidDocument document = Parse("flowchart TD\nA[First] --> B\nA(\" second [x] \")\nB");
        FlowchartNode a = Node(document, "A");
        Assert.Equal(FlowchartNodeShape.Rounded, a.Shape);
        Assert.Equal(" second [x] ", S(a.Label));
        Assert.Equal(TextForm.Quoted, a.LabelForm);
        FlowchartNode b = Node(document, "B");
        Assert.False(b.HasLabel);
        Assert.Equal("B", S(b.Label));
        Assert.Equal(2, All<FlowchartNode>(document).Count);
    }

    [Fact]
    public void ChainedEdges_ShareChainAndKeepOperatorAndLabelSpans() {
        using MermaidDocument document = Parse("flowchart TD\nA --> B -.-> C ==>|go| D --- E -- inline text --> F\nF -. dotted .-> A");
        Assert.False(document.HasErrors);
        List<FlowchartEdge> edges = All<FlowchartEdge>(document);
        Assert.Equal(6, edges.Count);
        Assert.Equal([edges[0].Node, edges[0].Node, edges[0].Node, edges[0].Node, edges[0].Node, edges[5].Node], edges.Select(e => e.Chain.Node));
        Assert.Equal(["-->", "-.->", "==>", "---", "-- inline text -->", "-. dotted .->"], edges.Select(e => Text(document, e.OperatorSpan)));
        Assert.Equal([FlowchartEdgeStroke.Normal, FlowchartEdgeStroke.Dotted, FlowchartEdgeStroke.Thick, FlowchartEdgeStroke.Normal, FlowchartEdgeStroke.Normal, FlowchartEdgeStroke.Dotted], edges.Select(e => e.Line));
        Assert.Equal(FlowchartArrowHead.None, edges[3].ToEnd);
        Assert.Equal("go", S(edges[2].Label));
        Assert.Equal("inline text", S(edges[4].Label));
        Assert.False(edges[0].HasLabel);
        Assert.Equal(["A", "B", "C", "D", "E", "F"], edges.Select(e => S(e.From.Id)));
        Assert.Equal("A", S(edges[5].To.Id));
    }

    [Fact]
    public void Subgraphs_NestRecordDirectionAndAdoptForwardReferences() {
        const string source = "flowchart TD\nX --> Y\nsubgraph outer [Outer]\ndirection LR\nX\nsubgraph inner\nZ\nend\nend\nY";
        using MermaidDocument document = Parse(source);
        Assert.False(document.HasErrors);
        List<FlowchartSubgraph> subgraphs = All<FlowchartSubgraph>(document);
        Assert.Equal(2, subgraphs.Count);
        Assert.Equal("outer", S(subgraphs[0].AsNode.Id));
        Assert.Equal("Outer", S(subgraphs[0].AsNode.Label));
        Assert.Equal(DiagramDirection.LeftToRight, subgraphs[0].Direction);
        Assert.Null(subgraphs[1].Direction);
        Assert.Equal(subgraphs[0].Node, subgraphs[1].Node.Parent);
        Assert.StartsWith("subgraph outer", S(subgraphs[0].Node.Text), StringComparison.Ordinal);
        Assert.EndsWith("end\nend", S(subgraphs[0].Node.Text), StringComparison.Ordinal);
        // X was a root forward reference; the first subgraph naming it adopts it.
        Assert.True(Node(document, "X").TryGetSubgraph(out FlowchartSubgraph owner));
        Assert.Equal(subgraphs[0].Node, owner.Node);
        Assert.True(Node(document, "Z").TryGetSubgraph(out owner));
        Assert.Equal(subgraphs[1].Node, owner.Node);
        Assert.False(Node(document, "Y").TryGetSubgraph(out _));
        Assert.True(Node(document, "inner").IsSubgraph);
        // Tree order: X moved under outer, so the root lists the edge, Y and outer.
        var root = new List<SyntaxKind>();
        foreach (SyntaxNode child in Diagram(document).Node.Children())
            root.Add(child.Kind);
        Assert.Equal([SyntaxKind.FlowchartNode, SyntaxKind.FlowchartEdge, SyntaxKind.FlowchartSubgraph], root);
    }

    [Fact]
    public void StylesClassesLinkStylesAndClicks_AreRecordedWithSpans() {
        const string source = "flowchart TD\nA:::hot:::big --> B\nclassDef hot fill:#f00,color:#fff\nclass A,B hot\nstyle B stroke:#00f\n"
            + "linkStyle 0 stroke:#ff3\nclick A callback \"Tip\"\nclick B href \"https://example.com\" \"Go\" _blank";
        using MermaidDocument document = Parse(source);
        Assert.False(document.HasErrors);
        List<StyleClassReference> classes = All<StyleClassReference>(document);
        Assert.Equal(["hot", "big"], classes.Select(c => S(c.Name)));
        Assert.All(classes, c => Assert.Equal("A", S(c.Owner.As<FlowchartNode>().Id)));
        StyleClassDefinition classDef = Assert.Single(All<StyleClassDefinition>(document));
        Assert.Equal("hot", Text(document, classDef.NamesSpan));
        Assert.Equal(["fill:#f00", "color:#fff"], All<StyleDeclaration>(document).Take(2).Select(d => S(d.Property) + ":" + S(d.Value)));
        StyleClassAssignment assignment = Assert.Single(All<StyleClassAssignment>(document));
        Assert.Equal(["A", "B"], Names(document, assignment.Targets));
        Assert.Equal(["hot"], Names(document, assignment.Classes));
        StyleStatement style = Assert.Single(All<StyleStatement>(document));
        Assert.Equal(("B", "stroke:#00f"), (Text(document, style.TargetsSpan), S(style.Value)));
        LinkStyle link = Assert.Single(All<LinkStyle>(document));
        Assert.Equal(0, Assert.Single(All<LinkStyleTarget>(document)).Index);
        Assert.Equal("stroke:#ff3", S(link.Value));
        List<Click> clicks = All<Click>(document);
        Assert.Equal((ClickAction.Callback, "callback", "Tip", LinkTarget.None), (clicks[0].Action, S(clicks[0].Value), S(clicks[0].Tooltip), clicks[0].Window));
        Assert.Equal((ClickAction.Link, "https://example.com", "Go", LinkTarget.Blank), (clicks[1].Action, S(clicks[1].Value), S(clicks[1].Tooltip), clicks[1].Window));
        Assert.True(clicks[1].TryGetTarget(out SyntaxNode clicked));
        Assert.Equal("B", S(clicked.As<FlowchartNode>().Id));
        Assert.Equal((7, 1), (clicks[0].Node.Line, clicks[0].Node.Column));
    }

    [Fact]
    public void InlineProperties_AreChildrenOfTheirNode() {
        using MermaidDocument document = Parse("flowchart TD\nA@{ shape: cyl, label: \"Store\", icon: \"fa:db\" }");
        Assert.False(document.HasErrors);
        FlowchartNode node = Node(document, "A");
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in node.Node.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(["shape", "label", "icon"], properties.Select(p => S(p.Key)));
        Assert.Equal(["cyl", "Store", "fa:db"], properties.Select(p => S(p.Value)));
        Assert.Equal([false, true, true], properties.Select(p => p.HasQuotedValue));
        Assert.Equal(FlowchartNodeShape.Cylinder, node.Shape);
        Assert.Equal("Store", S(node.Label));

        // Text has no icons: as Mermaid 13's text, the node is drawn with its label and the icon is dropped with a located warning.
        Assert.True(FlowchartTextLayout.Arrange(document, 80, null, null, out _));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.AsciiDropped, diagnostic.Code);
        Assert.StartsWith("icon", Text(document, diagnostic.Span), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("flowchart XY\nA", DiagnosticCode.InvalidDirection, "XY")]
    [InlineData("pie\nA", DiagnosticCode.ExpectedHeader, "pie")]
    [InlineData("flowchart TD\nA -->", DiagnosticCode.InvalidIdentifier, "")]
    [InlineData("flowchart TD\nA ~~> B", DiagnosticCode.InvalidEdge, "~~> B")]
    [InlineData("flowchart TD\nA -- missing B", DiagnosticCode.InvalidEdgeLabel, " -- missing B")] // the link token takes its blanks
    [InlineData("flowchart TD\nA@{shape: blob}", DiagnosticCode.UnknownShape, "@{shape: blob")]
    [InlineData("flowchart TD\nA[a (b) c]", DiagnosticCode.InvalidShapeLabel, "(b) c")]
    [InlineData("flowchart TD\nend", DiagnosticCode.UnmatchedEnd, "end")]
    [InlineData("flowchart TD\nsubgraph g\nA", DiagnosticCode.UnclosedSubgraph, "subgraph g")]
    [InlineData("flowchart TD\nclick A", DiagnosticCode.InvalidClick, "click A")]
    [InlineData("flowchart TD\nlinkStyle x stroke:red", DiagnosticCode.InvalidLinkStyle, "linkStyle x stroke:red")]
    [InlineData("flowchart TD\nA --> class", DiagnosticCode.ReservedIdentifier, "class")]
    [InlineData("flowchart TD\nA[\"open", DiagnosticCode.UnterminatedString, "\"open")]
    [InlineData("flowchart TD\nA]", DiagnosticCode.UnbalancedBracket, "]")]
    [InlineData("flowchart TD\nA\u0007", DiagnosticCode.ControlCharacter, "\u0007")]
    public void MalformedInput_ReportsLocatedDiagnostics(string source, DiagnosticCode code, string text) {
        using MermaidDocument document = Parse(source);
        Assert.True(document.HasErrors);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(text, Text(document, diagnostic.Span));
        Assert.False(string.IsNullOrEmpty(diagnostic.Message));
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Fact]
    public void Mermaid13_DirectionOutsideSubgraphsIsAWarningAndIgnored() {
        // e2e flowchart/visual-check/68 and 69 (inheritDir): Mermaid 13 draws the header's direction.
        const string source = "flowchart TB\n  direction LR\n  subgraph A\n  direction TB\n  a --> b\n  end\n  subgraph B\n  c --> d\n  end";
        using MermaidDocument document = Parse(source);
        Assert.False(document.HasErrors);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.DirectionOutsideSubgraph, DiagnosticSeverity.Warning, "LR"), (diagnostic.Code, diagnostic.Severity, Text(document, diagnostic.Span)));
        Assert.Equal(DiagramDirection.TopToBottom, Diagram(document).Direction);
        Assert.True(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Fact]
    public void Errors_DoNotStopLaterStatements() {
        using MermaidDocument document = Parse("flowchart TD\nA ~~> B\nC --> D\nend");
        Assert.Equal([DiagnosticCode.InvalidEdge, DiagnosticCode.UnmatchedEnd], document.Diagnostics.ToArray().Select(d => d.Code));
        Assert.True(Diagram(document).TryFindNode("D", out _));
    }

    [Fact]
    public void NotRenderedStatements_AreDiagnosticsButStillProduceAScene() {
        const string source = "flowchart TD\nA --> B\nlinkStyle default stroke:#f00\nclick A cb";
        Assert.NotNull(MermaidDiagram.ArrangeText(source));
        using MermaidDocument document = Parse(source);
        Assert.True(FlowchartTextLayout.Arrange(document, 80, null, null, out TextScene? scene));
        Assert.NotNull(scene);
        // The parse warns CALLBACK_IGNORED for `click A cb`, as Mermaid 13 does without the interactions plugin.
        Assert.Equal([(DiagnosticSeverity.Warning, DiagnosticCode.CallbackIgnored), (DiagnosticSeverity.Warning, DiagnosticCode.NotRendered), (DiagnosticSeverity.Info, DiagnosticCode.NotRendered)],
            document.Diagnostics.ToArray().Select(d => (d.Severity, d.Code)));
    }

    [Fact]
    public void LargeFlowchart_ParsesWithoutANodeCap() {
        using MermaidDocument document = Parse(Layered(200, 10));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(200, All<FlowchartNode>(document).Count);
        Assert.Equal(190, All<FlowchartEdge>(document).Count);
        Assert.Equal("Node 199", S(Node(document, "N199").Label));
        Assert.NotNull(MermaidDiagram.ArrangeText(Layered(200, 4), new TextLayoutOptions { Width = 240 }));
    }

    [Fact]
    public void LayoutLimits_AreDiagnosticsOnTheDocument() {
        using MermaidDocument document = Parse(Layered(FlowchartTextLayout.MaxLayoutNodes + 1, 600));
        Assert.False(document.HasErrors);
        Assert.False(FlowchartTextLayout.Arrange(document, 240, null, null, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void Dispose_ReturnsTables() {
        MermaidDocument document = Parse("flowchart TD\nA --> B");
        document.Dispose();
        Assert.True(document.Rows.IsEmpty);
        Assert.True(document.SourceText.IsEmpty);
    }

    [Fact]
    public void Handles_ThrowAfterDisposeOrReparse() {
        MermaidDocument document = Parse("flowchart TD\nA --> B");
        FlowchartNode node = Node(document, "A");
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => node.Shape);

        using var context = new MermaidParserContext();
        FlowchartEdge edge = All<FlowchartEdge>(context.ParseReused("flowchart TD\nA --> B"))[0];
        context.ParseReused("flowchart TD\nA --> B");
        Assert.Throws<ObjectDisposedException>(() => edge.Line);
    }

    [Fact]
    public void Sequences_ThrowAfterReparse() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\nA --> B");
        SyntaxNode root = document.Root;
        SyntaxChildren children = root.Children();
        SyntaxDescendants<FlowchartNode> nodes = document.Descendants<FlowchartNode>();
        context.ParseReused("flowchart TD\nC --> D");
        Assert.Throws<ObjectDisposedException>(() => { foreach (SyntaxNode _ in children) { } });
        Assert.Throws<ObjectDisposedException>(() => { foreach (FlowchartNode _ in nodes) { } });
        Assert.NotEqual(root, document.Root);
    }

    [Fact]
    public void DefaultSequences_AreEmpty() {
        foreach (SyntaxNode _ in default(SyntaxChildren))
            Assert.Fail("a child of nothing");
        foreach (FlowchartNode _ in default(SyntaxChildren<FlowchartNode>))
            Assert.Fail("a child of nothing");
        foreach (FlowchartNode _ in default(SyntaxDescendants<FlowchartNode>))
            Assert.Fail("a descendant of nothing");
    }

    private const string Rich = "subgraph g [Group]\ndirection LR\nN0:::hot\nend\nclassDef hot fill:#f00\nstyle N1 stroke:#00f\n"
        + "N2@{shape: cyl, label: \"Store\"} -. maybe .-> N3\nN3 -->|\"yes\"| N4\nlinkStyle 0 stroke:#f00\nclick N5 href \"https://example.com\" _blank\n";

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        string source = Layered(200, 10) + Rich;
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(0, allocated);
        Assert.Equal(201, All<FlowchartNode>(document).Count);
        Assert.Same(document, context.ParseReused("flowchart TD\nA"));
    }

    [Fact]
    public void Enumeration_DoesNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Layered(200, 10) + Rich);
        int Walk() {
            int total = 0;
            foreach (FlowchartNode node in document.Descendants<FlowchartNode>())
                total += node.Id.Length + (int)node.Shape;
            foreach (FlowchartEdge edge in document.Descendants<FlowchartEdge>())
                total += edge.From.Id.Length;
            foreach (SyntaxNode child in document.Root.Children())
                foreach (SyntaxNode grandchild in child.Children())
                    total += (int)grandchild.Kind;
            return total + document.Root.Descendants<SyntaxNode>().GetEnumerator().Current.Index;
        }

        int expected = Walk();
        int actual = 0;
        Assert.Equal(0, Allocations.Measure(() => actual = Walk()));
        Assert.Equal(expected, actual);
    }

    private static string Layered(int nodes, int perRank) {
        var builder = new StringBuilder("flowchart TD\n");
        for (int i = 0; i < nodes; i++)
            builder.Append(CultureInfo.InvariantCulture, $"N{i}[Node {i}]\n");
        for (int i = perRank; i < nodes; i++)
            builder.Append(CultureInfo.InvariantCulture, $"N{i - perRank} --> N{i}\n");
        return builder.ToString();
    }
}
