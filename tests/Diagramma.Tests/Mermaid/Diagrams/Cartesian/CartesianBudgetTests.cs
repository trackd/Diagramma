using Diagramma.Layout;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianBudgetTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PixelPointAndCategoryCounts_CanExceedTheLegacySixtyFourLimit(bool modern, bool categories) {
        using var context = new MermaidParserContext();
        string source = Points(65, categories);
        var document = context.Parse(source);
        var scene = Arrange(document, modern);
        Assert.Equal(65, scene.Chart!.Model.Series[0].Data.Count);
        if (categories)
            Assert.Equal(65, scene.Chart.Model.XAxis.Categories!.Length);
        else
            Assert.Equal((1d, 65d), scene.Chart.XRange);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void PixelSeries_CanExceedTheLegacyEightSeriesLimit() {
        using var context = new MermaidParserContext();
        var source = new StringBuilder("xychart\nx-axis [A,B]\ny-axis 0 --> 10\n");
        for (int i = 0; i < 9; i++)
            source.Append("line \"S").Append(i).Append("\" [").Append(i).Append(',').Append(i + 1).Append("]\n");
        var document = context.Parse(source.ToString());
        var scene = Arrange(document, true);
        Assert.Equal(9, scene.Chart!.Model.Series.Count);
        Assert.Equal("S8", scene.Chart.Model.Series[8].Name);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void PixelInput_CanExceedTheCellSourceLengthCapWithFewActualItems() {
        using var context = new MermaidParserContext();
        string source = "%% " + new string('x', Diagramma.Mermaid.Parsing.SceneParser.MaxCellSourceLength) + "\nxychart\nline [1,2]";
        var document = context.Parse(source);
        Assert.False(document.HasErrors);
        var scene = Arrange(document, true);
        Assert.Equal(2, scene.Chart!.Model.Series[0].Data.Count);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Null(MermaidDiagram.ArrangeText(context.Parse(source), new TextLayoutOptions { Width = 160 }));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Budget_CountsOnlyDataPointsAtItsExactBoundary(int budget, bool success) {
        using var context = new MermaidParserContext();
        const string source = "xychart\nx-axis [A,B,C]\ny-axis 0 --> 10\nbar [1,2,3]";
        var document = context.Parse(source);
        var scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = budget, MaxEdges = 0 });
        Assert.Equal(success, scene is not null);
        if (success) {
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(3, scene!.Chart!.Model.Series[0].Data.Count);
        }
        else {
            var diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyNodes, diagnostic.Code);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
            Assert.Equal(new SourceSpan(source.LastIndexOf('3'), 1), diagnostic.Span);
            Assert.Equal("3", document.Text(diagnostic.Span).ToString());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RaisedHostBudget_AllowsMoreThanTheDefaultTenThousandItems(bool modern) {
        using var context = new MermaidParserContext();
        string source = Points(10_010, false);
        var document = context.Parse(source);
        Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
        var larger = context.Parse(source);
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(larger, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, MaxNodes = 10_011 }));
        Assert.Equal(10_010, scene.Chart!.Model.Series[0].Data.Count);
        Assert.Empty(larger.Diagnostics.ToArray());
    }

    [Fact]
    public void RepeatedBudgetFailures_KeepOneSourceErrorAndPermitALargerRetry() {
        using var context = new MermaidParserContext();
        var document = context.Parse(Points(4, false));
        var small = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 3 };
        Assert.Null(MermaidDiagram.Arrange(document, small));
        Assert.Null(MermaidDiagram.Arrange(document, small));
        var error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
        Assert.Equal("3", document.Text(error.Span).ToString());
        var retry = MermaidDiagram.Arrange(document, small with { MaxNodes = 4 });
        Assert.NotNull(retry);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("xychart-beta\n  x-axis [a, b, c]\n  bar [11, 12, 13]\n  line [21, 22, 23]\n", 4, "22")]
    [InlineData("xychart-beta\n  x-axis [a, b, c]\n  bar [11, 12, 13]\n  line [21, 22, 23]\n", 1, "12")]
    [InlineData("xychart\nline [1]\nline [2]", 1, "2")]
    [InlineData("xychart\nx-axis [A]\nline [1,2,3]", 2, "3")]
    public void BudgetOverflow_IdentifiesTheAuthoredItemBeforeReplacementOrClipping(string source, int budget, string offending) {
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxNodes = budget }));
        var diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyNodes, diagnostic.Code);
        Assert.Equal(offending, document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData("xychart-beta\n  x-axis [a, b, c]\n  bar [11, 12, 13]\n  line [21, 22, 23]\n", 6)]
    [InlineData("xychart-beta\n  x-axis [a, b, c, d, e]\n  bar [1, 2]\n", 2)]
    [InlineData("xychart\nx-axis [A,B]\nx-axis [C]\nline [1]\nline [2]", 2)]
    public void Budget_DoesNotCountCategoriesOrPlots_AsMermaid13(string source, int budget) {
        // Mermaid 13 limits.spec.ts: the data points of every plot count against maxNodes, the categories of an axis do not.
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = budget }));
        Assert.False(document.HasErrors);
    }

    [Fact]
    public void DefaultBudget_IsMermaid13sTenThousandDataPoints() {
        using var context = new MermaidParserContext();
        var document = context.Parse(Points(10_000, false));
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        document = context.Parse(Points(10_001, false));
        Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void CellSeriesAndPointCaps_RemainSeparateFromPixelHostBudgets() {
        using var context = new MermaidParserContext();
        var document = context.Parse(Points(65, false));
        Assert.False(CartesianLowering.Lower(document, 240, null, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
        string source = "xychart\n" + string.Concat(Enumerable.Repeat("line [1,2]\n", 9));
        document = context.Parse(source);
        Assert.False(CartesianLowering.Lower(document, 240, null, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    private static string Points(int count, bool categories) {
        var source = new StringBuilder("xychart\n");
        if (categories) {
            source.Append("x-axis [");
            for (int i = 0; i < count; i++) {
                if (i > 0)
                    source.Append(',');
                source.Append('C').Append(i);
            }
            source.Append("]\n");
        }
        source.Append("line [");
        for (int i = 0; i < count; i++) {
            if (i > 0)
                source.Append(',');
            source.Append(i);
        }
        return source.Append(']').ToString();
    }
    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document,
        new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
