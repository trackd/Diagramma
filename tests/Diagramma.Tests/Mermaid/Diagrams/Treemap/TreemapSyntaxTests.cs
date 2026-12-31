using Diagramma.Mermaid;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Treemap;

public sealed class TreemapSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static TreemapDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<TreemapDiagram>() : default;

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
    public void Tree_NestsItemsByIndentation() {
        const string source = "treemap-beta\n\"Section 1\":::big\n    \"Leaf 1.1\": 12\n\t\"Section 1.2\"\n      \"Leaf 1.2.1\": 1.5%% c\n\"Leaf 2\": 20:::small\nclassDef big fill:#f00";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        TreemapDiagram diagram = Diagram(document);
        Assert.Equal("treemap-beta", Text(document, diagram.KeywordSpan));
        Assert.Contains(TreemapParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.TreemapItem, SyntaxKind.TreemapItem, SyntaxKind.StyleClassDefinition], Kinds(diagram.Node));
        List<TreemapItem> items = All<TreemapItem>(document);
        Assert.Equal(["Section 1", "Leaf 1.1", "Section 1.2", "Leaf 1.2.1", "Leaf 2"], items.Select(item => item.Label.ToString()));
        Assert.Equal([false, true, false, true, true], items.Select(item => item.IsLeaf));
        Assert.Equal([0, 12, 0, 1.5, 20], items.Select(item => item.Value));
        Assert.Equal([0, 4, 1, 6, 0], items.Select(item => item.Indent));
        Assert.Equal(["big", "", "", "", "small"], items.Select(item => Text(document, item.ClassSpan)));
        Assert.Equal(items[0].Node, items[2].Node.Parent);
        Assert.Equal(items[2].Node, items[3].Node.Parent);
        Assert.Equal([SyntaxKind.TreemapItem, SyntaxKind.TreemapItem], Kinds(items[0].Node));
        Assert.EndsWith("\"Leaf 1.2.1\": 1.5", items[0].Node.Text.ToString(), StringComparison.Ordinal);
        Assert.Equal("big", document.Text(All<StyleClassDefinition>(document).Single().NamesSpan).ToString());
    }

    [Theory]
    [InlineData("treemap\nleaf: 1", DiagnosticCode.InvalidItem)]
    [InlineData("treemap\n\"a\" 1", DiagnosticCode.InvalidItem)]
    [InlineData("treemap\n\"a\": -1", DiagnosticCode.InvalidValue)]
    [InlineData("treemap\n\"a\": 1:::-x", DiagnosticCode.InvalidIdentifier)]
    [InlineData("treemap\n\"a\": 1:::bad name", DiagnosticCode.InvalidItem)]
    [InlineData("treemap\nclassDef x fill:red", DiagnosticCode.InvalidStyle)]
    public void MalformedLines_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\n\"later\": 2", TreemapParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", All<TreemapItem>(document).Last().Label.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    [InlineData("treemap \"a\": 1\n\"b\": 2", "a|b")]
    [InlineData("treemap\n\"a\":1,\"b\":2", "a|b")]
    [InlineData("treemap\n\"A\"\n: 1", "A")]
    [InlineData("treemap\n\"a\nb\": 1", "a\nb")]
    [InlineData("treemap\n\"<span class=\"x\">y</span>\": 1", "<span class=\"x\">y</span>")]
    [InlineData("treemap\nclassDef\nbig fill:red\n\"a\": 1:::big", "a")]
    [InlineData("treemap\n\"a\": 1 title T", "a")]
    [InlineData("treemap\n\"\": 1", "")]
    [InlineData("treemap\n\"a\"\n%% c\n\"b\": 2\n%%{init: {}}%%", "a|b")]
    public void RowsFollowMermaidsTokens_NotLines(string source, string labels) {
        using MermaidDocument document = Parse(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
        Assert.Equal(labels.Split('|'), All<TreemapItem>(document).Select(item => item.Label.ToString()));
        Assert.NotNull(MermaidDiagram.Arrange(source));
    }

    [Fact]
    public void BlanksBeforeAName_AreItsIndent_WhereverTheyAre() {
        // The blank before an inline comment indents the next row, as Mermaid's lexer reads it.
        using MermaidDocument document = Parse("treemap\n\"r\"\n\"a\" %% c\n\"b\": 2");
        List<TreemapItem> items = All<TreemapItem>(document);
        Assert.Equal([0, 0, 1], items.Select(item => item.Indent));
        Assert.Equal(items[1].Node, items[2].Node.Parent);
    }

    [Theory]
    [InlineData("treemap\n\"a\":1,\"b\":2", 1)]
    [InlineData("treemap\n\"a\" \"b\": 1", 1)]
    [InlineData("treemap\n\"a\": 1 classDef cc fill:red", 1)]
    [InlineData("treemap \"a\": 1", 0)]
    [InlineData("treemap\ntitle t \"a\": 1", 0)]
    [InlineData("treemap\n\"a\": 1\n\"b\": 2", 0)]
    public void ASecondRowOnALine_IsAWarning(string source, int warnings) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.Equal(warnings, document.Diagnostics.ToArray().Count(d => d.Code is DiagnosticCode.StatementsOnOneLine && d.Severity is DiagnosticSeverity.Warning));
        Assert.False(document.HasErrors);
    }

    [Fact]
    public void ValuesAreReadAsMermaidReadsThem_WithAWarning() {
        using MermaidDocument document = Parse("treemap\n\"a\": 1_000\n\"b\": 1.2.3\n\"c\": .\n\"d\": 1,000");
        Assert.Equal([DiagnosticCode.InvalidValue, DiagnosticCode.InvalidValue, DiagnosticCode.InvalidValue], Codes(document));
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal([1, 1.2, double.NaN, 1000], All<TreemapItem>(document).Select(item => item.Value));
        Assert.NotNull(MermaidDiagram.ArrangeText("treemap\n\"a\": 1_000\n\"b\": 1.2.3\n\"c\": .\n\"d\": 1,000"));
    }

    [Fact]
    public void UnreadableClassStyles_AreAWarning() {
        using MermaidDocument document = Parse("treemap\nclassDef big fill:nope\n\"a\": 1:::big");
        Assert.False(document.HasErrors);
        Assert.True(TreemapLayout.Arrange(document, 80, null, out _));
        Assert.Equal([DiagnosticCode.StyleValueDropped, DiagnosticCode.InvalidStyle], Codes(document));
    }

    [Theory]
    [InlineData("treemap\n\"a\": 1 ")]
    [InlineData("treemap\n\"a\": 1\n  \n  \"b\": 1")]
    [InlineData("treemap\n\"A\": 1 :::cls")]
    [InlineData("treemap\n\"A\": 1\n  :::cls")]
    public void OutsideMermaidsGrammar_IsAnError(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
    }

    [Fact]
    public void ItemsUnderALeaf_JoinTheLeafsParent() {
        using MermaidDocument document = new MermaidParserContext().ParseReused("treemap\n\"s\"\n \"a\": 1\n  \"b\": 2\n\"c\": 3", TreemapParser.Instance);
        Assert.Empty(Codes(document));
        List<TreemapItem> items = All<TreemapItem>(document);
        Assert.Equal(["s", "a", "b", "c"], items.Select(item => item.Label.ToString()));
        Assert.Equal(items[0].Node, items[2].Node.Parent);
    }

    [Theory]
    [InlineData("treemap\n\"a\": 0", 80, DiagnosticCode.EmptyDiagram)]
    [InlineData("treemap\n\"a\": 1", 11, DiagnosticCode.LayoutFailed)]
    public void Layout_ReportsRendererLimits(string source, int width, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, TreemapParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(TreemapLayout.Arrange(document, width, null, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Layout_LimitsDepthToTheSharedLimit(bool pixels) {
        // Mermaid 13 limits.spec.ts: 100 sections and a leaf under them are within maxDepth 100, one more level is not, and
        // the error is at the first row over it.
        using var context = new MermaidParserContext();
        foreach (int sections in (int[])[MermaidLimits.MaxDepth, MermaidLimits.MaxDepth + 1]) {
            string source = "treemap-beta\n" + string.Concat(Enumerable.Range(0, sections).Select(i => new string(' ', i) + $"\"s{i}\"\n")) + new string(' ', sections) + "\"leaf\": 1\n";
            MermaidDocument document = context.ParseReused(source, TreemapParser.Instance);
            Assert.False(document.HasErrors);
            bool drawn = pixels ? OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }) is not null : TreemapLayout.Arrange(document, 400, null, out _);
            Assert.Equal(sections == MermaidLimits.MaxDepth, drawn);
            if (drawn)
                continue;
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.NestingTooDeep, error.Code);
            Assert.Equal(source.IndexOf("\"leaf\"", StringComparison.Ordinal), error.Span.Start);
        }
    }

    [Theory]
    [InlineData(4, null)]
    [InlineData(2, "\"s3\"")]
    public void Layout_DepthCapFollowsTheHostLimit(int limit, string? offending) {
        const string source = "treemap-beta\n\"s0\"\n \"s1\"\n  \"s2\"\n   \"s3\"\n    \"leaf\": 1\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxDepth = limit });
        Assert.Equal(offending is null, scene is not null);
        if (offending is not null)
            Assert.Equal(source.IndexOf(offending, StringComparison.Ordinal), Assert.Single(document.Diagnostics.ToArray()).Span.Start);
    }

    [Fact]
    public void Layout_CountsSectionsAndLeavesAgainstTheNodeLimit() {
        const string source = "treemap-beta\n\"A\"\n  \"B\": 1\n  \"C\": 2\n\"D\"\n  \"E\": 3\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 5 }));
        document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 3 }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.TooManyNodes, source.IndexOf("\"D\"", StringComparison.Ordinal)), (error.Code, error.Span.Start));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("treemap-beta\nclassDef cc fill:#123456\n");
        for (int i = 0; i < 20; i++) {
            builder.Append(CultureInfo.InvariantCulture, $"\"Section {i}\":::cc\n");
            for (int j = 0; j < 4; j++)
                builder.Append(CultureInfo.InvariantCulture, $"    \"Leaf {i}.{j}\": {j + 1}.5\n");
        }
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(100, All<TreemapItem>(document).Count);
        Assert.Equal(20, Kinds(Diagram(document).Node).Count(kind => kind == SyntaxKind.TreemapItem));
    }
}
