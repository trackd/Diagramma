using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sankey;

public sealed class SankeyRecoveryTests {
    [Fact]
    public void WarmedWarningRecovery_DoesNotAllocateDiagnosticStrings() {
        const string source = "sankey\nA,B,-2\nB,C,1;\nC,D,nope";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.Parse(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.Parse(source)));
        Assert.Equal(3, context.Parse(source).Diagnostics.ToArray().Length);
    }

    [Theory]
    [InlineData("-1", 0)]
    [InlineData("nope", 0)]
    [InlineData("Infinity", 0)]
    [InlineData("-Infinity", 0)]
    [InlineData("1e999", 0)]
    public void InvalidNumbers_RetainSourceValuesAndWarnWithoutDiscardingTheDiagram(string text, double expected) {
        string source = "sankey\nWrong,B," + text + "\nRecovered,C,3";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        Assert.False(document.HasErrors);
        var warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.SankeyInvalidValue), (warning.Severity, warning.Code));
        Assert.Equal(text, document.Text(warning.Span).ToString());
        var links = new List<SankeyLink>();
        foreach (var link in document.Descendants<SankeyLink>())
            links.Add(link);
        Assert.Equal(2, links.Count);
        Assert.Equal(expected, links[0].Value);
        Assert.Equal(text, document.Text(links[0].ValueSpan).ToString());
        Assert.Equal(3, links[1].Value);
        foreach (bool modern in new[] { false, true }) {
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document,
                new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic }));
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            XNamespace ns = "http://www.w3.org/2000/svg";
            Assert.Equal(new[] { "Wrong 0", "B 0", "Recovered 3", "C 3" }, svg.Descendants(ns + "text").Select(label => label.Value));
            Assert.Single(document.Diagnostics.ToArray());
        }
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("1;", 1)]
    [InlineData("1 2", 1)]
    [InlineData("2e+", 2)]
    [InlineData(".5tail", 0.5)]
    [InlineData("0x10", 0)]
    public void TrailingValueText_UsesTheDecimalPrefixWithAWarning(string text, double expected) {
        using var context = new MermaidParserContext();
        var document = context.Parse("sankey\nA,B," + text);
        Assert.False(document.HasErrors);
        var warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.SankeyValueTrailingText), (warning.Severity, warning.Code));
        Assert.Equal(text, document.Text(warning.Span).ToString());
        foreach (var link in document.Descendants<SankeyLink>())
            Assert.Equal(expected, link.Value);
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void QuotedValue_IsACsvFieldAndKeepsItsContentSpan() {
        using var context = new MermaidParserContext();
        var document = context.Parse("sankey\nA,B,\" 2.5 \"");
        Assert.Empty(document.Diagnostics.ToArray());
        foreach (var link in document.Descendants<SankeyLink>()) {
            Assert.Equal(2.5, link.Value);
            Assert.Equal("2.5", document.Text(link.ValueSpan).ToString());
        }
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void ExtraCsvField_RemainsASyntaxErrorAndRecoversAtTheNextRecord() {
        using var context = new MermaidParserContext();
        var document = context.Parse("sankey\nA,B,1,2\nRecovered,End,3");
        Assert.True(document.HasErrors);
        Assert.Equal(DiagnosticCode.InvalidLink, Assert.Single(document.Diagnostics.ToArray()).Code);
        int count = 0;
        foreach (var link in document.Descendants<SankeyLink>()) {
            count++;
            Assert.Equal("Recovered", link.From.Name.ToString());
            Assert.Equal(3, link.Value);
        }
        Assert.Equal(1, count);
    }
}
