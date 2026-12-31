using System.Globalization;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static CartesianDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<CartesianDiagram>() : default;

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
    public void Tree_HoldsAxesCategoriesSeriesAndValues() {
        const string source = "xychart-beta horizontal\ntitle \"Sales\"\nx-axis Months [jan, \"feb, mar\", apr]\ny-axis \"Revenue (in $)\" 4000 --> 11000 %% c\nbar [5000, 6000.5, 7500]\nline \"Trend\" [5000, -6000, 7500]";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        CartesianDiagram diagram = Diagram(document);
        Assert.Equal("xychart-beta", Text(document, diagram.KeywordSpan));
        Assert.True(diagram.IsHorizontal);
        Assert.False(Diagram(Parse("xychart\nbar [1]")).IsHorizontal);
        Assert.False(Diagram(Parse("xychart vertical\nbar [1]")).IsHorizontal);
        Assert.Contains(CartesianParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.Title, SyntaxKind.CartesianAxis, SyntaxKind.CartesianAxis, SyntaxKind.CartesianSeries, SyntaxKind.CartesianSeries], Kinds(diagram.Node));
        List<CartesianAxis> axes = All<CartesianAxis>(document);
        Assert.Equal((CartesianAxisKind.X, CartesianAxisForm.Categories, "Months"), (axes[0].Axis, axes[0].Form, Text(document, axes[0].TitleSpan)));
        Assert.Equal(["jan", "feb, mar", "apr"], All<CartesianCategory>(document).Select(category => category.Text.ToString()));
        Assert.Equal((CartesianAxisKind.Y, CartesianAxisForm.Range, "Revenue (in $)", 4000, 11000), (axes[1].Axis, axes[1].Form, Text(document, axes[1].TitleSpan), axes[1].Minimum, axes[1].Maximum));
        Assert.Equal("11000", Text(document, axes[1].MaximumSpan));
        List<CartesianSeries> series = All<CartesianSeries>(document);
        Assert.Equal([CartesianSeriesKind.Bar, CartesianSeriesKind.Line], series.Select(item => item.Kind));
        Assert.Equal([false, true], series.Select(item => item.HasName));
        Assert.Equal("Trend", Text(document, series[1].NameSpan));
        Assert.Equal([5000, 6000.5, 7500, 5000, -6000, 7500], All<CartesianValue>(document).Select(value => value.Value));
        Assert.Equal("-6000", All<CartesianValue>(document)[4].Node.Text.ToString());
    }

    [Fact]
    public void LaterAxisStatements_ChangeOnlyWhatTheyGive() {
        string[] rows = MermaidDiagram.ArrangeText("xychart\nx-axis [a, b]\nx-axis Later\nbar [1, 2]")!.ToText().Split('\n');
        int axis = Array.FindIndex(rows, static row => row.Contains('└'));
        Assert.Equal(["a", "b"], rows[axis + 1].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal("Later", rows[axis + 2].Trim());
    }

    [Theory]
    [InlineData("xychart\nx-axis []", DiagnosticCode.InvalidAxis)]
    [InlineData("xychart\ny-axis [a, b]", DiagnosticCode.InvalidAxis)]
    [InlineData("xychart\nx-axis 1 -> 5", DiagnosticCode.InvalidAxis)]
    [InlineData("xychart\nbar 1, 2", DiagnosticCode.InvalidSeries)]
    [InlineData("xychart\nbar [1, x]", DiagnosticCode.InvalidValue)]
    [InlineData("xychart\nbar []", DiagnosticCode.InvalidValue)]
    [InlineData("xychart\narea [1]", DiagnosticCode.UnexpectedToken)]
    [InlineData("xychart sideways", DiagnosticCode.UnexpectedToken)]
    public void MalformedLines_ReportOnceAndLeaveNothingBehind(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\nline [7]", CartesianParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal(7, Assert.Single(All<CartesianValue>(document)).Value);
        Assert.Empty(All<CartesianCategory>(document));
        Assert.False(MermaidDiagram.TryArrangeText(source + "\nline [7]", out _));
    }

    [Theory]
    // Mermaid draws plots of unequal length, and a plot shorter than its categories: the text does too, with no error.
    [InlineData("xychart\nx-axis [a, b, c]\nbar [1, 2]", 2)]
    [InlineData("xychart\nbar [1, 2]\nline [1]", 2)]
    public void Layout_DrawsUnequalPlots(string source, int marked) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, CartesianParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(CartesianLayout.Arrange(document, 80, null, out TextScene? scene));
        Assert.False(document.HasErrors);
        // Each bar reaches the axis row above the corner; a line's single point shares the first bar's cell.
        string[] rows = scene!.ToText().Split('\n');
        string floor = rows[Array.FindIndex(rows, static row => row.Contains('└')) - 1];
        Assert.Equal(marked, floor.Count(static glyph => glyph is '█' or '×'));
    }

    [Theory]
    // The header may repeat, statements need no separator, keywords take any case, and a range may run down.
    [InlineData("xychart\nxychart horizontal\nbar [1]")]
    [InlineData("xychart bar [1] line [2] title a")]
    [InlineData("xychart\nbar \"a\" [1 \"peak\", 2]")]
    public void InMermaidsGrammar_IsRead(string source) {
        using MermaidDocument document = Parse(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("xychart", DiagnosticCode.EmptyDiagram)]
    [InlineData("xychart\ntitle T\nx-axis [a, b]", DiagnosticCode.EmptyDiagram)]
    // `accTitle:` takes the blanks after it, line breaks too, and then the line.
    [InlineData("xychart\naccTitle:\nbar [1]", DiagnosticCode.EmptyDiagram)]
    [InlineData("xychart\ntitle \"\"\nbar [1]", DiagnosticCode.UnexpectedToken)]
    [InlineData("xychart\ntitle \"open\nbar [1]", DiagnosticCode.UnterminatedString)]
    [InlineData("xychart\ntitle a(b\nbar [1]", DiagnosticCode.UnexpectedToken)]
    [InlineData("xychart\ntitle a#quot;b\nbar [1]", DiagnosticCode.UnexpectedToken)]
    [InlineData("xychart\ntitle `md`\nbar [1]", DiagnosticCode.UnexpectedToken)]
    [InlineData("xychart\ntitle a --> b\nbar [1]", DiagnosticCode.UnexpectedToken)]
    [InlineData("xychart\ntitle bar line chart\nbar [1]", DiagnosticCode.UnexpectedToken)]
    [InlineData("xychart\ntitle T%% c\nbar [1]", DiagnosticCode.UnexpectedToken)]
    [InlineData("xychart\nx-axis Year2024 [a]\nbar [1]", DiagnosticCode.InvalidAxis)]
    [InlineData("xychart\nbar [5000, -6e3]", DiagnosticCode.InvalidSeries)]
    // v12's directive regex reads on to the end of the text: the plot is gone.
    [InlineData("xychart\ntitle a %%{x}\nbar [1]", DiagnosticCode.EmptyDiagram)]
    public void OutsideMermaidsGrammar_IsAnError(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(code, document.Diagnostics.ToArray().First(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Code);
    }

    [Fact]
    public void Layout_CapsSeriesAndPoints() {
        using var context = new MermaidParserContext();
        // A narrow width is no error: Mermaid's plot is never under three columns.
        MermaidDocument narrow = context.ParseReused("xychart\nbar [1, 2]", CartesianParser.Instance);
        Assert.True(CartesianLayout.Arrange(narrow, 4, null, out TextScene? small));
        Assert.Contains("    └───", small!.ToText().Split('\n'));
        // Eight plots and 64 points or categories are drawn; one more of either is refused.
        MermaidDocument most = context.ParseReused("xychart\n" + string.Concat(Enumerable.Range(0, 8).Select(i => $"bar [{i}]\n")), CartesianParser.Instance);
        Assert.True(CartesianLayout.Arrange(most, 80, null, out _));
        most = context.ParseReused("xychart\nline [" + string.Join(", ", Enumerable.Range(0, 64)) + "]", CartesianParser.Instance);
        Assert.True(CartesianLayout.Arrange(most, 80, null, out _));
        MermaidDocument document = context.ParseReused("xychart\n" + string.Concat(Enumerable.Range(0, 9).Select(i => $"bar [{i}]\n")), CartesianParser.Instance);
        Assert.False(CartesianLayout.Arrange(document, 80, null, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(Codes(document)));
        document = context.ParseReused("xychart\nbar [" + string.Join(", ", Enumerable.Range(0, 65)) + "]", CartesianParser.Instance);
        Assert.False(CartesianLayout.Arrange(document, 240, null, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(Codes(document)));
        document = context.ParseReused("xychart\nx-axis [" + string.Join(", ", Enumerable.Range(0, 65).Select(static i => $"c{i}")) + "]\nbar [1]", CartesianParser.Instance);
        Assert.False(CartesianLayout.Arrange(document, 240, null, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(Codes(document)));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("xychart-beta\ntitle Big\nx-axis Months [");
        builder.AppendJoin(", ", Enumerable.Range(0, 60).Select(i => $"\"m {i}\""));
        builder.Append("]\ny-axis Revenue 0 --> 1000\n");
        for (int s = 0; s < 8; s++) {
            builder.Append(s % 2 == 0 ? "bar " : "line ").Append(CultureInfo.InvariantCulture, $"\"S{s}\" [");
            builder.AppendJoin(", ", Enumerable.Range(0, 60).Select(i => ((i * 10.5) + s).ToString(CultureInfo.InvariantCulture)));
            builder.Append("]\n");
        }
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(60, All<CartesianCategory>(document).Count);
        Assert.Equal(480, All<CartesianValue>(document).Count);
    }
}
