using System.Globalization;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Pie;

public sealed class PieSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static PieDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<PieDiagram>() : default;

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
    public void Tree_HoldsHeaderOptionsTitlesAndSlices() {
        const string source = "pie showData title Pets\n  \"Dogs\" : 386\n\"Cats: big\":85.5 %% c\ntitle Later";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        PieDiagram diagram = Diagram(document);
        Assert.Equal("pie", Text(document, diagram.KeywordSpan));
        Assert.True(diagram.HasShowData);
        Assert.Equal("showData", Text(document, diagram.ShowDataSpan));
        Assert.Contains(PieParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.Title, SyntaxKind.PieSlice, SyntaxKind.PieSlice, SyntaxKind.Title], Kinds(diagram.Node));
        Assert.Equal(["Pets", "Later"], All<Title>(document).Select(title => title.Text.ToString()));
        List<PieSlice> slices = All<PieSlice>(document);
        Assert.Equal(["Dogs", "Cats: big"], slices.Select(slice => slice.Label.ToString()));
        Assert.Equal([386, 85.5], slices.Select(slice => slice.Value));
        Assert.Equal("85.5", Text(document, slices[1].ValueSpan));
        Assert.False(Diagram(Parse("pie\n\"a\": 1")).HasShowData);
    }

    [Theory]
    [InlineData("pie \"a\": 1\n\"b\": 2", "a|b", "", "")]
    [InlineData("pie%%c\n\"a\": 1", "a", "", "")]
    [InlineData("pie\n\"a\nb\": 1", "a\nb", "", "")]
    [InlineData("pie\ntitle\n\"a\": 1", "a", "", "")]
    [InlineData("pie\naccDescr\n{ long\ntext }\n\"a\": 1", "a", "", "long\ntext")]
    [InlineData("pie\n\"<b x=\"y\">a</b>\": 1", "<b x=\"y\">a</b>", "", "")]
    [InlineData("---\ntitle: T\n---\npie\n%%{init: {}}%%\n\"a\": 1", "a", "", "")]
    [InlineData("pie\naccTitle: Pets\n\"a\": 1", "a", "Pets", "")]
    public void StatementsFollowMermaidsTokens_NotLines(string source, string labels, string accTitle, string accDescr) {
        using MermaidDocument document = Parse(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
        Assert.Equal(labels.Split('|'), All<PieSlice>(document).Select(slice => slice.Label.ToString()));
        Assert.Equal(accTitle, string.Concat(All<AccessibleTitle>(document).Select(item => item.NormalizedText.ToString())));
        Assert.Equal(accDescr, string.Concat(All<AccessibleDescription>(document).Select(item => item.NormalizedText.ToString())));
        Assert.NotNull(MermaidDiagram.Arrange(source));
    }

    [Theory]
    [InlineData("pie\n\"a\": 1 \"b\": 2")]
    [InlineData("pied\n\"a\": 1")]
    [InlineData("pie\n\"a\": 1 2")]
    [InlineData("pie showData showData\n\"a\": 1")]
    public void OutsideMermaidsGrammar_IsAnError(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("pie\na: 1", DiagnosticCode.InvalidSlice)]
    [InlineData("pie\n\"a\" 1", DiagnosticCode.InvalidSlice)]
    [InlineData("pie\n\"a\": -1", DiagnosticCode.InvalidValue)]
    [InlineData("pie\n\"a\": NaN", DiagnosticCode.InvalidValue)]
    [InlineData("pie\n\"a\":", DiagnosticCode.InvalidValue)]
    [InlineData("pie showDataX", DiagnosticCode.UnexpectedToken)]
    [InlineData("pieX", DiagnosticCode.ExpectedHeader)]
    public void MalformedLines_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\n\"later\": 2", PieParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", All<PieSlice>(document).Single().Label.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source + "\n\"later\": 2", out _));
    }

    [Theory]
    [InlineData("pie\n\"a\": 0", DiagnosticCode.EmptyDiagram)]
    [InlineData("pie title T", DiagnosticCode.EmptyDiagram)]
    public void Layout_ReportsRendererLimits(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, PieParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(PieLayout.Arrange(document, 80, null, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Fact]
    public void Layout_CapsSlicesAt32() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie\n" + string.Concat(Enumerable.Range(0, 33).Select(i => $"\"s{i}\": 1\n")), PieParser.Instance);
        Assert.False(PieLayout.Arrange(document, 80, null, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(Codes(document)));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("pie showData title Big\n");
        for (int i = 0; i < 100; i++)
            builder.Append(CultureInfo.InvariantCulture, $"\"Slice {i}\" : {i * 1.5}\n");
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(148.5, All<PieSlice>(document)[^1].Value);
    }
}
