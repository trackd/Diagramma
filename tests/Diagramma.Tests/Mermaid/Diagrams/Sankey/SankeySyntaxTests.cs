using System.Globalization;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Sankey;

public sealed class SankeySyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static SankeyDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<SankeyDiagram>() : default;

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
    public void Tree_HoldsNodesAtFirstMentionAndLinks() {
        const string source = "sankey-beta\n%% energy\nAgricultural waste,Bio-conversion,124.729\n\"Bio, conversion\",\"Liquid \"\"fuel\"\"\",0.597\nAgricultural waste,\"Bio, conversion\",26.862";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        SankeyDiagram diagram = Diagram(document);
        Assert.Equal("sankey-beta", Text(document, diagram.KeywordSpan));
        Assert.Contains(SankeyParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.SankeyNode, SyntaxKind.SankeyNode, SyntaxKind.SankeyLink, SyntaxKind.SankeyNode, SyntaxKind.SankeyNode, SyntaxKind.SankeyLink, SyntaxKind.SankeyLink], Kinds(diagram.Node));
        List<SankeyNode> nodes = All<SankeyNode>(document);
        Assert.Equal(["Agricultural waste", "Bio-conversion", "Bio, conversion", "Liquid \"\"fuel\"\""], nodes.Select(node => node.Name.ToString()));
        Assert.Equal([false, false, true, true], nodes.Select(node => node.NameForm == TextForm.Quoted));
        Assert.Equal([0, 1, 2, 3], nodes.Select(node => node.Ordinal));
        List<SankeyLink> links = All<SankeyLink>(document);
        Assert.Equal([124.729, 0.597, 26.862], links.Select(link => link.Value));
        Assert.Equal(nodes[2].Node, links[2].To.Node);
        Assert.Equal("Bio, conversion", Text(document, links[2].ToSpan));
        Assert.True(diagram.TryFindNode("Bio, conversion", out SankeyNode found));
        Assert.Equal(nodes[2].Node, found.Node);
        Assert.False(diagram.TryFindNode("missing", out _));
    }

    [Fact]
    public void InlinePercentSigns_AreData() {
        using MermaidDocument document = Parse("sankey\nA %% x,B,1");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("A %% x", All<SankeyNode>(document)[0].Name.ToString());
        Assert.NotNull(MermaidDiagram.ArrangeText("sankey\nA,B,1\nB,C,2"));
    }

    [Theory]
    [InlineData("sankey-beta\na,b", DiagnosticCode.InvalidLink)]
    [InlineData("sankey-beta\n,b,1", DiagnosticCode.InvalidLink)]
    [InlineData("sankey-beta\na,\"a\",1", DiagnosticCode.InvalidLink)]
    public void MalformedLines_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\nlater,end,2", SankeyParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal(2, All<SankeyLink>(document).Last().Value);
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    /// <summary>A stray quote opens a quoted field that runs to the end, as in Mermaid 13's lexer.</summary>
    [Theory]
    [InlineData("sankey-beta\n\"a,b,1", DiagnosticCode.UnterminatedString)]
    [InlineData("sankey-beta\na\"x,b,1", DiagnosticCode.InvalidLink)]
    [InlineData("sankey-beta\nx, \"y\" ,1", DiagnosticCode.InvalidLink)]
    [InlineData("sankey-beta\na\u0007b,c,1", DiagnosticCode.InvalidLink)]
    [InlineData("sankey-beta", DiagnosticCode.EmptyDiagram)]
    [InlineData("sankey-beta\na,b,1\nb,a,1", DiagnosticCode.InvalidLink)]
    public void MermaidRejects(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source, SankeyParser.Instance);
        Assert.Contains(code, Codes(document));
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    [InlineData("sankey-beta\na,b,1", 19, DiagnosticCode.LayoutFailed)]
    public void Layout_ReportsRendererLimits(string source, int width, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, SankeyParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(SankeyLayout.Arrange(document, width, null, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("sankey-beta\n");
        for (int i = 0; i < 100; i++)
            builder.Append(CultureInfo.InvariantCulture, $"\"Source, {i % 10}\",Target {i % 7},{i + 0.5}\n");
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(100, All<SankeyLink>(document).Count);
        Assert.Equal(17, All<SankeyNode>(document).Count);
    }
}
