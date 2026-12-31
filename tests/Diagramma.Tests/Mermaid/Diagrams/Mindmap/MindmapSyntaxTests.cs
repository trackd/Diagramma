using Diagramma.Mermaid;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Mindmap;

public sealed class MindmapSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static MindmapDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<MindmapDiagram>() : default;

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
    public void Tree_NestsNodesByIndentation() {
        const string source = "mindmap\n  root((Root))\n    a[Square]\n      ::icon(fa fa-book)\n      b{{Hex}}\n\t\t\tc(Rounded)\n    Bare text %% c\n    d[Sub]\n    e))Bang((\n    f)Cloud(\n    g:::urgent\n    h\n    :::large";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        MindmapDiagram diagram = Diagram(document);
        Assert.Equal("mindmap", Text(document, diagram.KeywordSpan));
        Assert.Contains(MindmapParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.MindmapNode], Kinds(diagram.Node));
        List<MindmapNode> nodes = All<MindmapNode>(document);
        Assert.Equal(["root", "a", "b", "c", "", "d", "e", "f", "", ""], nodes.Select(node => node.Id.ToString()));
        // A bare id runs to the end of its line, `%%` and `:::` included, as in Mermaid 13's model.
        Assert.Equal(["Root", "Square", "Hex", "Rounded", "Bare text %% c", "Sub", "Bang", "Cloud", "g:::urgent", "h"], nodes.Select(node => node.Label.ToString()));
        Assert.Equal([MindmapNodeShape.Circle, MindmapNodeShape.Square, MindmapNodeShape.Hexagon, MindmapNodeShape.Rounded, MindmapNodeShape.Default, MindmapNodeShape.Square, MindmapNodeShape.Bang, MindmapNodeShape.Cloud, MindmapNodeShape.Default, MindmapNodeShape.Default], nodes.Select(node => node.Shape));
        Assert.Equal([2, 4, 6, 3, 4, 4, 4, 4, 4, 4], nodes.Select(node => node.Indent)); // a tab is one column, as in Mermaid
        Assert.Equal(nodes[1].Node, nodes[2].Node.Parent);
        Assert.Equal(nodes[0].Node, nodes[3].Node.Parent);
        Assert.Equal([SyntaxKind.MindmapIcon, SyntaxKind.MindmapNode], Kinds(nodes[1].Node));
        Assert.Equal("fa fa-book", All<MindmapIcon>(document).Single().Value.ToString());
        Assert.Equal("fa-book", Text(document, All<MindmapIcon>(document).Single().NameSpan));
        Assert.Equal(nodes[9].Node, Assert.Single(All<MindmapClass>(document), item => item.Names.ToString() == "large").Node.Parent);
        Assert.Single(All<MindmapClass>(document));
        Assert.EndsWith(":::large", nodes[0].Node.Text.ToString(), StringComparison.Ordinal);
        Assert.True(diagram.TryFindNode("b", out MindmapNode b));
        Assert.Equal("Hex", b.Label.ToString());
    }

    [Theory]
    [InlineData("mindmap\n  r\n    a[]", DiagnosticCode.UnterminatedShape)]
    [InlineData("mindmap\n  r\n    a[\"\"]", DiagnosticCode.UnterminatedShape)]
    [InlineData("mindmap\n  r\n    a[\"k\" l]", DiagnosticCode.UnterminatedShape)]
    [InlineData("mindmap\n  r\n    a{b}", DiagnosticCode.UnexpectedToken)]
    [InlineData("mindmap\n  r\n    a[x] b", DiagnosticCode.UnexpectedToken)]
    [InlineData("mindmap\n  r\n    mindmap", DiagnosticCode.UnexpectedToken)]
    [InlineData("mindmap\n  r\n    []", DiagnosticCode.InvalidIdentifier)]
    [InlineData("mindmap\n  r\n    (())", DiagnosticCode.InvalidIdentifier)]
    [InlineData("mindmap\n  r\n    [x", DiagnosticCode.UnterminatedShape)]
    [InlineData("mindmap\n  r\n    a[x", DiagnosticCode.UnterminatedShape)]
    [InlineData("mindmap\n  r\nsecond root", DiagnosticCode.InvalidItem)]
    public void MalformedLines_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\n    later", MindmapParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", All<MindmapNode>(document).Last().Label.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Fact]
    public void Comments_EndOnlyAfterAShape_AndBareQuotesAreText() {
        using MermaidDocument document = Parse("mindmap\n  r[R] %% c\n    a[x %% y]\n    \"q\"");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(["R", "x %% y"], All<MindmapNode>(document).Take(2).Select(node => node.Label.ToString()));
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("mindmap\n  r\n    \"a string\""));
        Assert.Contains(scene.Parts, part => part.Text == "\"a string\"");
    }

    [Fact]
    public void DecorationBeforeTheRoot_IsUnexpected() {
        using MermaidDocument document = new MermaidParserContext().ParseReused("mindmap\n  ::icon(fa fa-book)\n  :::cls\n  r", MindmapParser.Instance);
        Assert.Equal([DiagnosticCode.UnexpectedToken, DiagnosticCode.UnexpectedToken], Codes(document));
        Assert.Single(All<MindmapNode>(document));
    }

    /// <summary>Mermaid 13 detects a mindmap by its first word starting with <c>mindmap</c>; its keyword ends in <c>\b</c>, so the rest is the root.</summary>
    [Theory]
    [InlineData("mindmap;\n  a", ";")]
    [InlineData("mindmap:\n  a", ":")]
    [InlineData("mindmap-x\n  a", "-x")]
    [InlineData("mindmap%% c\n  a", "a")]
    public void TextGluedToTheHeader_IsTheRoot(string source, string root) {
        using MermaidDocument document = Parse(source);
        Assert.False(document.HasErrors);
        Assert.Equal(root, All<MindmapNode>(document)[0].Label.ToString());
    }

    /// <summary>
    /// Right after the header a blank run of more than one line break (blanks behind the keyword, a directive on its line, a blank
    /// or directive line below it) is a statement of its own in Mermaid 13, so the node after it is unexpected. A comment line
    /// ends such a run with a line break of its own. Later, a node may not follow two such runs in a row: a bare <c>%%</c> line
    /// takes the blanks before it, and the blank run after it is a statement of its own.
    /// </summary>
    [Theory]
    [InlineData("mindmap \n  root", true)]
    [InlineData("mindmap\t\nroot", true)]
    [InlineData("mindmap  \n\n  root", true)]
    [InlineData("mindmap %%{init: {}}%%\nroot", true)]
    [InlineData("mindmap\n%%{init: {}}%%\nroot", true)]
    [InlineData("mindmap\n\n%%{init: {}}%%\nroot", true)]
    [InlineData("mindmap\n  \n%%{init: {}}%%\nroot", true)]
    [InlineData("mindmap\n\nroot", true)]
    [InlineData("mindmap%%{init: {}}%%\nroot", false)]
    [InlineData("mindmap %% c\n  root", false)]
    [InlineData("mindmap\n\n%% c\nroot", false)]
    [InlineData("mindmap \n", false)]
    [InlineData("mindmap\nroot\n\n%%{init: {}}%%\n  a", false)]
    [InlineData("mindmap\nroot\n\n\n  a", false)]
    [InlineData("mindmap\n  root\n\n%%\n\n    b\n", true)]
    [InlineData("mindmap\nroot\n  a\n\n  %%\n   \n  b", true)]
    [InlineData("mindmap\nroot\n  a\n\n  %% c\n\n  b", false)]
    [InlineData("mindmap\nroot\n  a\n  %%\n  b", false)]
    [InlineData("mindmap\nroot\n  a\n  \n  \n  b", false)]
    public void BlankRunsRightAfterTheHeader_AreAStatementAsInMermaid(string source, bool error) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(error ? [DiagnosticCode.UnexpectedToken] : [], Codes(document));
    }

    [Fact]
    public void AWordThatOnlyStartsWithTheKeyword_IsNoHeader() {
        using MermaidDocument document = Parse("mindmapx\n  a");
        Assert.Equal(DiagnosticCode.ExpectedHeader, document.Diagnostics.ToArray()[0].Code);
    }

    [Theory]
    [InlineData("mindmap\n", 80, DiagnosticCode.EmptyDiagram)]
    public void Layout_ReportsRendererLimits(string source, int width, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, MindmapParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(MindmapLayout.Arrange(document, width, null, out _));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(code, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
    }

    [Fact]
    public void Layout_LimitsBranchesToTheSharedEdgeLimit() {
        // Each child is an edge from its parent; the edge limit is the lower of the two.
        string source = "mindmap\n  r\n" + string.Concat(Enumerable.Range(0, MermaidLimits.MaxEdges + 1).Select(i => $"    n{i}\n"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, MindmapParser.Instance);
        Assert.False(MindmapLayout.Arrange(document, 240, null, out _));
        Assert.Equal(DiagnosticCode.TooManyEdges, Assert.Single(Codes(document)));
    }

    [Fact]
    public void Icons_AreLeftOutOfTheOutline() {
        // Mermaid 13's outline draws a node's label alone (diagram-mindmap ascii.ts); the pixel drawing keeps the icon.
        TextScene? scene = MermaidDiagram.ArrangeText("mindmap\n  r\n    a[Books]\n    ::icon(fa fa-book)");
        Assert.NotNull(scene);
        Assert.Equal("r\n└── Books", scene.ToText());
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("mindmap\n  root((Root))\n");
        for (int i = 0; i < 20; i++) {
            builder.Append(CultureInfo.InvariantCulture, $"    b{i}[Branch {i}]\n      ::icon(fa fa-book)\n");
            for (int j = 0; j < 3; j++)
                builder.Append(CultureInfo.InvariantCulture, $"      Leaf {i}.{j}\n");
        }
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(81, All<MindmapNode>(document).Count);
        Assert.Equal(20, All<MindmapIcon>(document).Count);
    }

    [Theory]
    [InlineData("[Scope]", "Scope", MindmapNodeShape.Square)]
    [InlineData("(Budget)", "Budget", MindmapNodeShape.Rounded)]
    [InlineData("((Done))", "Done", MindmapNodeShape.Circle)]
    [InlineData("{{Back end}}", "Back end", MindmapNodeShape.Hexagon)]
    [InlineData(")Cloud(", "Cloud", MindmapNodeShape.Cloud)]
    [InlineData("))Bang((", "Bang", MindmapNodeShape.Bang)]
    [InlineData("[\"a (b)\"]", "a (b)", MindmapNodeShape.Square)]
    public void ShapesNeedNoId(string line, string label, MindmapNodeShape shape) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"mindmap\n  {line}\n    child\n    {line}\n    {line}");
        Assert.False(document.HasErrors);
        MindmapNode[] nodes = Nodes(document);
        Assert.Equal(4, nodes.Length);
        foreach (int i in (int[])[0, 2, 3]) {
            Assert.True(nodes[i].IdSpan.IsEmpty);
            Assert.Equal(label, nodes[i].Label.ToString());
            Assert.Equal(shape, nodes[i].Shape);
        }
    }

    [Theory]
    [InlineData("a)b[x]", "b[x", MindmapNodeShape.Cloud)]
    [InlineData("a(x]", "x", MindmapNodeShape.Cloud)]
    [InlineData("a[x)", "x", MindmapNodeShape.Square)]
    [InlineData("a(-x-)", "x-", MindmapNodeShape.Default)]
    [InlineData("a[x\n  y]", "x\n  y", MindmapNodeShape.Square)]
    public void AnyCloser_EndsAShape(string line, string label, MindmapNodeShape shape) {
        using MermaidDocument document = Parse("mindmap\n  r\n    " + line + "\n    b");
        Assert.Empty(Codes(document));
        Assert.Equal((label, shape), (Nodes(document)[1].Label.ToString(), Nodes(document)[1].Shape));
        Assert.Equal(3, Nodes(document).Length);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void DirectivesInALabel_AreNotText() =>
        Assert.Contains(MermaidDiagram.Arrange("mindmap\n  r\n    a %%{init: {}}%% b").Parts, part => part.Text == "a b");

    [Fact]
    public void AccessibilityLines_AreNoNodes() {
        using MermaidDocument document = Parse("mindmap\naccTitle: T\n  r\n  accDescr {\n a\n }\n    b accTitle: x");
        Assert.Empty(Codes(document));
        Assert.Equal(["r", "b accTitle: x"], Nodes(document).Select(node => node.Label.ToString()));
        PixelScene scene = MermaidDiagram.Arrange(document);
        Assert.Equal(("T", "a"), (scene.AccessibleTitle, scene.AccessibleDescription));
    }

    [Theory]
    [InlineData("a(b\n%% c\nd)", "b\nd")]
    [InlineData("a(b\n %% c\n\n%% d\ne)", "b\ne")]
    [InlineData("a(b\n%% c %%{init:\n{}}%% d\ne)", "b\ne")]
    [InlineData("a(b\n%%\nd)", "b\n%%\nd")]
    [InlineData("a(b %% c)", "b %% c")]
    [InlineData("a(%% c)", "%% c")]
    public void CommentLinesInALabel_AreNotText(string node, string label) {
        PixelScene scene = MermaidDiagram.Arrange("mindmap\n  r\n    " + node);
        Assert.Equal(label.Split('\n'), scene.Parts.Where(part => part.Text is not (null or "" or "r")).SelectMany(part => part.Text.Split('\n')));
    }

    [Fact]
    public void BareDecorations_SetNothing() {
        using MermaidDocument document = Parse("mindmap\n  r\n  ::icon()\n  :::  \n    b\n  :::");
        Assert.Empty(Codes(document));
        Assert.Equal([SyntaxKind.MindmapNode], Kinds(Nodes(document)[0].Node));
    }

    private static MindmapNode[] Nodes(MermaidDocument document) {
        var nodes = new List<MindmapNode>();
        foreach (MindmapNode node in document.Descendants<MindmapNode>())
            nodes.Add(node);
        return [.. nodes];
    }

    [Fact]
    public void ShapesWithoutIds_AreDrawnInCellsAndPixels() {
        const string source = "mindmap\n  ((Project))\n    [Scope]\n    (Budget)\n      {{Back end}}";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        foreach (string label in (string[])["Project", "Scope", "Budget", "Back end"])
            Assert.Contains(label, scene.ToText(), StringComparison.Ordinal);
        Assert.Null(MermaidDiagram.Arrange(source).Cells);
    }

    [Theory]
    [InlineData("hello there (world)", "hello there", "world")]
    [InlineData("a.b[x]", "a.b", "x")]
    [InlineData("v1.0: release {{y}}", "v1.0: release", "y")]
    [InlineData("::other", "", "::other")]
    [InlineData("a:::", "", "a:::")]
    public void IdsAreAnyText(string line, string id, string label) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("mindmap\n  r\n    " + line);
        Assert.False(document.HasErrors);
        MindmapNode node = Nodes(document)[1];
        Assert.Equal(id, node.Id.ToString());
        Assert.Equal(label, node.Label.ToString());
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
    }
}
