using System.Globalization;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Radar;

public sealed class RadarSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    [Theory]
    [InlineData("radar-beta\naxis A, B\ncurve c{1\n,2}", 31)] // a line break before a comma: at the comma
    [InlineData("radar-beta\naxis A, B\ncurve c{1, 2\naxis C", 34)] // a curve never closed: at the next statement
    [InlineData("radar-beta\naxis A, B\ncurve c{\n1 2,\n3\n}", 32)] // inside braces on a later line: at the token
    [InlineData("radar-beta\naxis A, B\ncurve c{1 2}", 31)] // on the curve's line: at the token too
    public void Mermaid13_CurveErrorStartsOnMermaidsLine(string source, int start) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(start, document.Diagnostics.ToArray().First(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Span.Start);
    }

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static RadarDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<RadarDiagram>() : default;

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
    public void Tree_HoldsAxesCurvesValuesAndOptions() {
        const string source = "radar-beta\ntitle Grades\naxis m[\"Math\"], s[\"Science\"], e\ncurve a[\"Alice\"]{85, 90, 80}, b{e: 60, m: 70.5, s: 75} %% c\nmax 100\nmin 0\nticks 4\ngraticule polygon\nshowLegend false";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        RadarDiagram diagram = Diagram(document);
        Assert.Equal("radar-beta", Text(document, diagram.KeywordSpan));
        Assert.Contains(RadarParser.Instance, MermaidPipeline.Default.Parsers);
        List<RadarAxis> axes = All<RadarAxis>(document);
        Assert.Equal(["m", "s", "e"], axes.Select(axis => axis.Id.ToString()));
        Assert.Equal(["Math", "Science", "e"], axes.Select(axis => Text(document, axis.LabelSpan)));
        Assert.Equal([true, true, false], axes.Select(axis => axis.HasLabel));
        Assert.Equal("s[\"Science\"]", axes[1].Node.Text.ToString());
        Assert.True(diagram.TryFindAxis("e", out RadarAxis found));
        Assert.Equal(axes[2].Node, found.Node);
        List<RadarCurve> curves = All<RadarCurve>(document);
        Assert.Equal(["a", "b"], curves.Select(curve => curve.Id.ToString()));
        Assert.Equal("b{e: 60, m: 70.5, s: 75}", curves[1].Node.Text.ToString());
        List<RadarValue> values = All<RadarValue>(document);
        Assert.Equal([85, 90, 80, 60, 70.5, 75], values.Select(value => value.Value));
        Assert.Equal([false, false, false, true, true, true], values.Select(value => value.IsKeyed));
        Assert.Equal("m", Text(document, values[4].KeySpan));
        List<RadarOption> options = All<RadarOption>(document);
        Assert.Equal([RadarOptionKind.Max, RadarOptionKind.Min, RadarOptionKind.Ticks, RadarOptionKind.Graticule, RadarOptionKind.ShowLegend], options.Select(option => option.Kind));
        Assert.Equal([100, 0, 4], options.Take(3).Select(option => option.Number));
        Assert.Equal(RadarGraticule.Polygon, options[3].Graticule);
        Assert.False(options[4].IsLegendShown);
    }

    [Theory]
    [InlineData("radar-beta\naxis a,", DiagnosticCode.InvalidIdentifier)]
    [InlineData("radar-beta\ncurve c 1,2,3", DiagnosticCode.InvalidCurve)]
    [InlineData("radar-beta\ncurve c{}", DiagnosticCode.InvalidCurve)]
    [InlineData("radar-beta\ncurve c{a: 1, 2}", DiagnosticCode.InvalidCurve)]
    [InlineData("radar-beta\ncurve c{1, x}", DiagnosticCode.InvalidValue)]
    [InlineData("radar-beta\nmax big", DiagnosticCode.InvalidValue)]
    [InlineData("radar-beta\ngraticule square", DiagnosticCode.UnexpectedToken)]
    public void MalformedLines_ReportOnceAndLeaveNothingBehind(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\naxis later", RadarParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", Assert.Single(All<RadarAxis>(document)).Id.ToString());
    }

    [Theory]
    [InlineData("radar-beta\ntitle no axes", DiagnosticCode.EmptyDiagram)]
    public void Layout_ReportsRendererLimits(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, RadarParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(RadarLayout.Arrange(document, 80, null, null, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Theory]
    [InlineData("radar-beta\naxis a, b, c\ncurve c{a: 1, b: 2, d: 3}", DiagnosticCode.InvalidPoint)]
    [InlineData("radar-beta\naxis a, b, c\ncurve c{a: 1, a: 2, c: 3}", DiagnosticCode.InvalidPoint)]
    [InlineData("radar-beta\naxis A\ncurve c{A: 1}\naxis B", DiagnosticCode.InvalidPoint)]
    [InlineData("radar-beta\ncurve c{A: 1}", DiagnosticCode.InvalidAxis)]
    public void KeyedValues_NeedAnEntryForEveryAxis(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source, RadarParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Fact]
    public void ManyKeyedEntries_CheckInLinearTime() {
        var source = new System.Text.StringBuilder("radar-beta\naxis a0");
        for (int i = 1; i < 10000; i++)
            source.Append(", a").Append(i);
        source.Append("\ncurve c{");
        for (int i = 9999; i >= 0; i--)
            source.Append('a').Append(i).Append(": 1").Append(i > 0 ? ", " : "}");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using MermaidDocument document = new MermaidParserContext().ParseReused(source.ToString(), RadarParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), watch.Elapsed.ToString());
    }

    [Theory]
    [InlineData("radar-beta:axis A, B, C\ncurve c{1, 2, 3}")]
    [InlineData("radar-beta%%c\naxis A, B, C\ncurve c{1, 2, 3}")]
    [InlineData("radar-beta:%%c\naxis A, B, C\ncurve c{1, 2, 3}")]
    public void Header_TakesAGluedColonOrComment(string source) => Assert.NotNull(MermaidDiagram.ArrangeText(source));

    [Fact]
    public void KeyedValues_ResolveAgainstLaterAxes() {
        TextScene scene = MermaidDiagram.ArrangeText("radar-beta\ncurve x{c: 3, a: 1, b: 2}\naxis a, b, c");
        Assert.Equal("Axis  x\na     1 ███\nb     2 ███████\nc     3 ██████████", scene.ToText(CellCharset.Unicode));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("radar-beta\ntitle Big\naxis ");
        builder.AppendJoin(", ", Enumerable.Range(0, 30).Select(i => $"a{i}[\"Axis {i}\"]"));
        builder.Append('\n');
        for (int c = 0; c < 8; c++) {
            builder.Append(CultureInfo.InvariantCulture, $"curve c{c}{{");
            builder.AppendJoin(", ", Enumerable.Range(0, 30).Select(i => $"a{i}: {i + c}"));
            builder.Append("}\n");
        }
        builder.Append("max 100\nticks 5\ngraticule circle\nshowLegend true\n");
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(30, All<RadarAxis>(document).Count);
        Assert.Equal(240, All<RadarValue>(document).Count);
    }

    [Theory]
    [InlineData("radar-beta title Hi\naxis A, B\ncurve c{1, 2}", "Hi")]
    [InlineData("radar-beta:axis A, B curve c{1, 2}", null)]
    [InlineData("radar-beta\naxis A, B title x\ncurve c{A:1, B 2}, d{B 2, A: 1} ticks 3", "x")]
    [InlineData("radar-beta%%c\naxis A[\"multi\nline\"], B\ncurve c{\n  1,\n  2\n}", null)]
    [InlineData("radar-beta\n---\nx: 1\n---\naxis A, B\ncurve c{1, 2}", null)]
    [InlineData("radar-beta\ntitle%%x\naxis A, B\ncurve c{1, 2}", "")]
    public void StatementsFollowMermaidsTokens_NotLines(string source, string? title) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source, RadarParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(2, All<RadarAxis>(document).Count);
        Assert.Equal(title, All<Title>(document) is [var only] ? only.Text.ToString() : null);
    }

    [Theory]
    [InlineData("radar-beta\naxis A, B\ncurve c{1, -2}")]
    [InlineData("radar-beta\naxis\nA")]
    [InlineData("radar-beta\naxis A, B\ncurve c{1\n, 2}")]
    [InlineData("radar-beta\naxis A titleX")]
    [InlineData("radar-beta\naxis trueish")]
    public void OutsideMermaidsGrammar_IsAnError(string source) =>
        Assert.True(new MermaidParserContext().ParseReused(source, RadarParser.Instance).HasErrors);
}
