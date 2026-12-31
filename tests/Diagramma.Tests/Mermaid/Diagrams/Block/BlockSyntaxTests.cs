using System.Globalization;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Block;

public sealed class BlockSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static BlockDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<BlockDiagram>() : default;

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static List<SyntaxKind> Kinds(SyntaxNode node) {
        var kinds = new List<SyntaxKind>();
        foreach (SyntaxNode child in node.Children())
            kinds.Add(child.Kind);
        return kinds;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    [Fact]
    public void Tree_HoldsItemsCompositesAndEdges() {
        const string source = "block-beta\ncolumns 3\na[\"A\"]:2 space:1 b((\"B\"))\nblock:group[\"G\"]:2\n  columns 1\n  c{{\"C\"}}\nend\nclass c hot\narrow<[\"go\"]>(right)\na -- \"uses\" --> c -- \"then\" --> b\nclassDef hot fill:#f00";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        BlockDiagram diagram = Diagram(document);
        Assert.Equal("block-beta", Text(document, diagram.KeywordSpan));
        Assert.Contains(BlockParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.BlockColumns, SyntaxKind.BlockNode, SyntaxKind.BlockSpace, SyntaxKind.BlockNode, SyntaxKind.BlockComposite, SyntaxKind.StyleClassAssignment, SyntaxKind.BlockNode, SyntaxKind.BlockMention, SyntaxKind.BlockEdge, SyntaxKind.BlockMention, SyntaxKind.BlockEdge, SyntaxKind.BlockMention, SyntaxKind.StyleClassDefinition], Kinds(diagram.Node));
        Assert.Equal(3, All<BlockColumns>(document)[0].Count);
        List<BlockMention> nodes = All<BlockMention>(document);
        Assert.Equal(["a", "b", "c", "arrow", "a", "c", "b"], nodes.Select(node => node.Id.ToString()));
        Assert.Equal((BlockShape?[])[BlockShape.Rectangle, BlockShape.Circle, BlockShape.Hexagon, null, null, null, null], nodes.Select(node => node.Shape));
        Assert.Equal(("A", TextForm.Quoted), (nodes[0].Label.ToString(), nodes[0].LabelForm));
        Assert.Equal(["a", "b", "c", "arrow"], All<BlockNode>(document).Select(node => node.Id.ToString()));
        Assert.True(nodes[4].TryGetTarget(out BlockNode target) && target.Node == nodes[0].Node && !nodes[4].IsFirst);
        Assert.Equal([2, 1, 1, 1, 1, 1, 1], nodes.Select(node => node.Columns));
        Assert.Equal("a[\"A\"]:2", nodes[0].Node.Text.ToString());
        Assert.Equal(BlockArrowDirection.Right, nodes[3].Arrow);
        Assert.Equal("\"go\"", Text(document, nodes[3].ArrowLabelSpan));
        Assert.Equal(1, All<BlockSpace>(document).Single().Columns);
        BlockComposite group = All<BlockComposite>(document).Single();
        Assert.Equal("group", group.Id.ToString());
        Assert.Equal(2, group.Columns);
        Assert.True(group.IsClosed);
        Assert.Equal([SyntaxKind.BlockColumns, SyntaxKind.BlockNode], Kinds(group.Node));
        List<BlockEdge> edges = All<BlockEdge>(document);
        Assert.Equal(["a", "c"], edges.Select(edge => edge.From.ToString()));
        Assert.Equal(["c", "b"], edges.Select(edge => edge.To.ToString()));
        Assert.Equal(["\"uses\"", "\"then\""], edges.Select(edge => Text(document, edge.LabelSpan)));
        Assert.Equal([false, false], edges.Select(edge => edge.IsPiped));
        Assert.True(diagram.TryFindBlock("group", out SyntaxNode found));
        Assert.True(found.Is<BlockComposite>());
        Assert.NotNull(MermaidDiagram.ArrangeText(source));
    }

    [Theory]
    [InlineData("block-beta\nend", DiagnosticCode.UnmatchedEnd)]
    [InlineData("block-beta\nblock:g\nend", DiagnosticCode.UnexpectedToken)]
    [InlineData("block-beta\na --> space", DiagnosticCode.InvalidEdge)]
    [InlineData("block-beta\n[\"x\"]", DiagnosticCode.UnexpectedToken)]
    [InlineData("block-beta\naccTitle: x", DiagnosticCode.UnexpectedToken)]
    [InlineData("block-beta\nlinkStyle 0 stroke:red", DiagnosticCode.UnexpectedToken)]
    [InlineData("block-beta\nclassDef DEFAULT fill:red", DiagnosticCode.InvalidIdentifier)]
    [InlineData("block-beta\nclass -a c", DiagnosticCode.InvalidStyle)]
    [InlineData("block-beta\na:::c", DiagnosticCode.UnexpectedToken)]
    public void MalformedStatements_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\nlater", BlockParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", All<BlockMention>(document).Last().Id.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    // Mermaid 13's lexer stays in a shape, a link's label or an arrow's directions until its closer, so nothing after resumes;
    // a text that ends inside reports the innermost opener left open: a string, else a shape or block arrow (parser-base.ts).
    [InlineData("block-beta\na[x", DiagnosticCode.UnterminatedShape)]
    [InlineData("block-beta\na[x]\nb", DiagnosticCode.InvalidShapeLabel)]
    [InlineData("block-beta\na[\"x\"", DiagnosticCode.UnterminatedShape)]
    [InlineData("block-beta\na<[\"x\"]>(sideways)", DiagnosticCode.InvalidDirection)]
    [InlineData("block-beta\na<[\"x\"", DiagnosticCode.UnterminatedShape)]
    [InlineData("block-beta\na<[\"x", DiagnosticCode.UnterminatedString)]
    [InlineData("block-beta\na -- b", DiagnosticCode.InvalidEdge)]
    [InlineData("block-beta\na -- \"x", DiagnosticCode.UnterminatedString)]
    [InlineData("block-beta\na[\"x", DiagnosticCode.UnterminatedString)]
    [InlineData("block-beta\na[\"`x", DiagnosticCode.UnterminatedString)]
    public void MalformedShapes_AreRejected(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source, BlockParser.Instance);
        Assert.Equal(code, Codes(document)[0]);
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    // A pair Mermaid 13 has no shape for is `na`, drawn as flowchart's rect (diagram-block layout/kinds.ts), as the square is.
    [InlineData("block-beta\na(\"x\"]", "block-beta\na[\"x\"]")]
    [InlineData("block-beta\na>\"x\")", "block-beta\na[\"x\"]")]
    [InlineData("block-beta\na[(\"x\"]", "block-beta\na[\"x\"]")]
    // jison's style state reads the ids over a line break, as Mermaid 13 does: both blocks are styled.
    [InlineData("block-beta\na b\nstyle a,\nb fill:#f00", "block-beta\na b\nstyle a,b fill:#f00")]
    public void OpenDecisions_FollowMermaid13(string source, string same) {
        static string Svg(string text) {
            return SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(text, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());
        }

        Assert.Equal(Svg(same), Svg(source));
    }

    [Theory]
    [InlineData("block-beta\ncolumns 0\na", 0)]
    [InlineData("block-beta\ncolumns auto\na", 0)]
    [InlineData("block-beta\ncolumns 03 a", 3)]
    [InlineData("block-beta\ncolumns\n3 a", 3)]
    public void Columns_FollowMermaid13(string source, int count) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source, BlockParser.Instance);
        Assert.Empty(Codes(document));
        Assert.Equal(count, All<BlockColumns>(document).Single().Count);
    }

    [Fact]
    public void ZeroSpan_IsOneWithAWarning() {
        using MermaidDocument document = new MermaidParserContext().ParseReused("block-beta\na:0", BlockParser.Instance);
        Assert.False(document.HasErrors);
        Assert.Equal(DiagnosticCode.InvalidValue, Assert.Single(Codes(document)));
        Assert.Equal(1, All<BlockMention>(document).Single().Columns);
    }

    [Theory]
    [InlineData("block-beta\na:1001", ":1001", 1000)]
    [InlineData("block-beta\ncolumns 2\na:5000 b", ":5000", 1000)]
    [InlineData("block-beta\na:1000", null, 1000)]
    [InlineData("block-beta\na:99999999999999999999 b:2000", ":99999999999999999999", 1000)]
    public void SpansPastMermaidsCap_AreCutWithOneWarning(string source, string? at, int columns) {
        // Mermaid 13 (diagram-block builder.ts): MAX_SPAN is 1,000, and one BLOCK_TRUNCATED warning names the first cut span.
        using MermaidDocument document = new MermaidParserContext().ParseReused(source, BlockParser.Instance);
        Assert.False(document.HasErrors);
        Diagnostic[] diagnostics = document.Diagnostics.ToArray();
        if (at is null) {
            Assert.Empty(diagnostics);
        }
        else {
            Diagnostic warning = Assert.Single(diagnostics);
            Assert.Equal((DiagnosticCode.BlockTruncated, DiagnosticSeverity.Warning, at), (warning.Code, warning.Severity, document.Text(warning.Span).ToString()));
        }
        Assert.Equal(columns, All<BlockMention>(document).First().Columns);
    }

    [Theory]
    [InlineData("block-beta\nspace:100001\na", 100000, true)]
    [InlineData("block-beta\nspace:100000\na", 100000, false)]
    public void SpacesPastMermaidsCap_AreCutWithAWarning(string source, int cells, bool warned) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source, BlockParser.Instance);
        Assert.False(document.HasErrors);
        Assert.Equal(warned, document.Diagnostics.ToArray().Any(static d => d.Code == DiagnosticCode.BlockTruncated));
        Assert.Equal(cells, All<BlockSpace>(document).Single().Columns);
    }

    [Fact]
    public void CompositeNamingAnEarlierBlock_BecomesThatBlock() {
        const string source = "block-beta\na[\"A\"] b\nblock:a\n  c\nend";
        using MermaidDocument document = new MermaidParserContext().ParseReused(source, BlockParser.Instance);
        Assert.Empty(Codes(document));
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 })!;
        SceneShape[] shapes = scene.Shapes.ToArray();
        SceneShape a = Assert.Single(shapes, shape => shape.Id == "a");
        Assert.Equal(ShapeKind.Cluster, a.Kind);
        SceneShape c = Assert.Single(shapes, shape => shape.Id == "c");
        Assert.InRange(c.X, a.X + 1, a.X + a.Width - c.Width - 1);
    }

    [Theory]
    [InlineData("block-beta\na#35;b", "a#b")]
    [InlineData("block-beta\na%%{init: {}}%%b", "ab")]
    public void Ids_ReadAsMermaid13CooksThem(string source, string id) =>
        Assert.Single(MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 })!.Shapes.ToArray(), shape => shape.Id == id);

    [Fact]
    public void UnclosedComposite_IsReported() {
        using MermaidDocument document = new MermaidParserContext().ParseReused("block-beta\nblock:g\n  a", BlockParser.Instance);
        Assert.Equal(DiagnosticCode.UnclosedBlock, Assert.Single(Codes(document)));
        Assert.False(All<BlockComposite>(document).Single().IsClosed);
    }

    [Theory]
    [InlineData("block-beta\n  classDef a fill:red", 80, DiagnosticCode.EmptyDiagram)]
    [InlineData("block-beta\ncolumns 65\na", 80, DiagnosticCode.ValueOutOfRange)]
    [InlineData("block-beta\na", 4, DiagnosticCode.LayoutFailed)]
    public void Layout_ReportsRendererLimits(string source, int width, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, BlockParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(BlockLayout.Arrange(document, width, out _));
        Assert.Equal(code, Assert.Single(Codes(document).Where(static found => found is not (DiagnosticCode.StylePropertyDropped or DiagnosticCode.StyleValueDropped))));
    }

    [Fact]
    public void Layout_LimitsNestingToTheSharedLimit() {
        const int Depth = MermaidLimits.MaxDepth + 1;
        string source = "block-beta\n" + string.Concat(Enumerable.Range(0, Depth).Select(_ => "block\n")) + "a\n" + string.Concat(Enumerable.Range(0, Depth).Select(_ => "end\n"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, BlockParser.Instance);
        Assert.False(BlockLayout.Arrange(document, 240, out _));
        Assert.Equal(DiagnosticCode.NestingTooDeep, Assert.Single(Codes(document)));
    }

    [Fact]
    public void ArrowShorthands_XAndY_AreBothWays() {
        using MermaidDocument document = new MermaidParserContext().ParseReused("block-beta\na<[\"x\"]>(x)\nb<[\"y\"]>(y)", BlockParser.Instance);
        Assert.Equal([BlockArrowDirection.LeftRight, BlockArrowDirection.UpDown], All<BlockMention>(document).Select(node => node.Arrow));
        Assert.NotNull(MermaidDiagram.ArrangeText("block-beta\na<[\"x\"]>(x)"));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("block-beta\ncolumns 4\nclassDef c fill:#123456\n");
        for (int i = 0; i < 5; i++) {
            builder.Append(CultureInfo.InvariantCulture, $"block:g{i}:2\n  columns 2\n");
            for (int j = 0; j < 4; j++)
                builder.Append(CultureInfo.InvariantCulture, $"  n{i}x{j}[\"Node {j}\"] space\n");
            builder.Append(CultureInfo.InvariantCulture, $"end\nclass n{i}x0 c\n");
        }
        for (int i = 1; i < 5; i++)
            builder.Append(CultureInfo.InvariantCulture, $"n{i - 1}x0 -- \"to\" --> n{i}x0\n");
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(5, All<BlockComposite>(document).Count);
        Assert.Equal(4, All<BlockEdge>(document).Count);
    }
}
