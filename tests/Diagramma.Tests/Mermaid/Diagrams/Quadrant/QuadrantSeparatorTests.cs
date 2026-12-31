using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Quadrant;

public sealed class QuadrantSeparatorTests {
    [Theory]
    // Mermaid 13 reports where the styles should start: the line break, the `;`, or past the blank.
    [InlineData("classDef empty", 14)]
    [InlineData("classDef empty;", 14)]
    [InlineData("classDef empty ;", 15)]
    public void EmptyClassStyle_ReportsWhereTheStylesShouldStartAndRecovers(string invalid, int at) {
        string source = "quadrantChart\n" + invalid + "\nAlpha: [0.2,0.3];";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidStyle, diagnostic.Code);
        Assert.Equal(source.IndexOf(invalid, StringComparison.Ordinal) + at, diagnostic.Span.Start);
        int count = 0;
        foreach (QuadrantPoint point in document.Descendants<QuadrantPoint>()) {
            Assert.Equal("Alpha: [0.2,0.3]", point.Node.Text.ToString());
            count++;
        }
        Assert.Equal(1, count);
        foreach (StyleClassDefinition style in document.Descendants<StyleClassDefinition>())
            Assert.Fail("An empty class declaration must not commit a style row.");
    }

    [Fact]
    public void Title_OwnsItsPhysicalLineIncludingSemicolons() {
        const string source = "quadrantChart; title Cost; value\nAlpha: [0.2,0.3];";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        int count = 0;
        foreach (Title title in document.Descendants<Title>()) {
            Assert.Equal("title Cost; value", title.Node.Text.ToString());
            count++;
        }
        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData("quadrantChart;\nAlpha: [0.2,0.3];\nBeta: [0.8,0.7];")]
    [InlineData("quadrantChart; Alpha: [0.2,0.3]; Beta: [0.8,0.7];")]
    [InlineData("quadrantChart\nAlpha: [0.2,0.3]; %% ignored; Missing: [0.5,0.5]\nBeta: [0.8,0.7];")]
    public void Separators_KeepCoordinatesAndOriginalRanges(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        var points = new List<QuadrantPoint>();
        foreach (QuadrantPoint point in document.Descendants<QuadrantPoint>())
            points.Add(point);
        Assert.Equal(2, points.Count);
        Assert.Equal("Alpha: [0.2,0.3]", points[0].Node.Text.ToString());
        Assert.Equal("Beta: [0.8,0.7]", points[1].Node.Text.ToString());
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QuotedAndEncodedSemicolons_StayInText(bool modern) {
        const string body = "x-axis Low #59; cost --> High #59; cost\n\"Keep; this\": [0.2,0.3]\nOther: [0.8,0.7]";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("quadrantChart\n" + body, options));
        PixelScene actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("quadrantChart;" + body.Replace('\n', ';') + ";", options));
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }
}
