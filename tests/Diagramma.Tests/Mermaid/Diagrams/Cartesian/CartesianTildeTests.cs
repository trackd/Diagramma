using Diagramma.Charts;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

/// <summary>
/// Mermaid 13 reads no <c>~T~</c> generics in an xychart: its title, axis titles, categories and series names are drawn with
/// the tildes as written (v12's <c>parseGenericTypes</c> runs over class members and er types only), and an unquoted tilde is
/// a syntax error.
/// </summary>
public sealed class CartesianTildeTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QuotedTildes_AreDrawnAsWritten(bool modern) {
        using var context = new MermaidParserContext();
        var document = context.ParseReused("xychart\ntitle \"List~T~ and Map~K,V~\"\nx-axis \"Axis~T~\" [\"a~b~\", \"c~d~\", e]\ny-axis \"Y~T~\" 0 --> 10\nbar \"B~T~\" [1,2,3]\nline \"L~T~\" [1,2,3]");
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        Assert.Empty(document.Diagnostics.ToArray());
        ChartModel model = scene.Chart!.Model;
        Assert.Equal("List~T~ and Map~K,V~", model.Title);
        Assert.Equal("Axis~T~", model.XAxis.Title);
        Assert.Equal(new[] { "a~b~", "c~d~", "e" }, model.XAxis.Categories);
        Assert.Equal("Y~T~", model.YAxis.Title);
        Assert.Equal(new[] { "B~T~", "L~T~" }, model.Series.Select(series => series.Name));
        string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new Diagramma.RasterOptions());
        foreach (string text in new[] { "List~T~ and Map~K,V~", "Axis~T~", "a~b~", "c~d~", "Y~T~", "B~T~", "L~T~" })
            Assert.Contains(">" + text + "<", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("&lt;T&gt;", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("xychart\ntitle List~T~\nbar [2,3]")]
    [InlineData("xychart\nx-axis X~T~ 0 --> 5\nbar [2,3]")]
    [InlineData("xychart\nx-axis [a~b~, c]\nbar [2,3]")]
    public void UnquotedTildes_AreSyntaxErrors(string source) {
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused(source).HasErrors);
    }
}
