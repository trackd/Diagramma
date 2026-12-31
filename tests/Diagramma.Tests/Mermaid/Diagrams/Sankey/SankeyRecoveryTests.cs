using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sankey;

public sealed class SankeyRecoveryTests {
    [Fact]
    public void WarmedWarningRecovery_DoesNotAllocateDiagnosticStrings() {
        const string source = "sankey\nA,B,-2\nB,C,1;\nC,D,nope";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        Assert.Equal(3, context.ParseReused(source).Diagnostics.ToArray().Length);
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
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.SankeyInvalidValue), (warning.Severity, warning.Code));
        Assert.Equal(text, document.Text(warning.Span).ToString());
        var links = new List<SankeyLink>();
        foreach (SankeyLink link in document.Descendants<SankeyLink>())
            links.Add(link);
        Assert.Equal(2, links.Count);
        Assert.Equal(expected, links[0].Value);
        Assert.Equal(text, document.Text(links[0].ValueSpan).ToString());
        Assert.Equal(3, links[1].Value);
        foreach (bool modern in new[] { false, true }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document,
                new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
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
        MermaidDocument document = context.ParseReused("sankey\nA,B," + text);
        Assert.False(document.HasErrors);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.SankeyValueTrailingText), (warning.Severity, warning.Code));
        Assert.Equal(text, document.Text(warning.Span).ToString());
        foreach (SankeyLink link in document.Descendants<SankeyLink>())
            Assert.Equal(expected, link.Value);
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
    }

    [Fact]
    public void QuotedValue_IsACsvFieldAndKeepsItsContentSpan() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sankey\nA,B,\" 2.5 \"");
        Assert.Empty(document.Diagnostics.ToArray());
        foreach (SankeyLink link in document.Descendants<SankeyLink>()) {
            Assert.Equal(2.5, link.Value);
            Assert.Equal("2.5", document.Text(link.ValueSpan).ToString());
        }
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
    }

    [Fact]
    public void ExtraCsvField_RemainsASyntaxErrorAndRecoversAtTheNextRecord() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sankey\nA,B,1,2\nRecovered,End,3");
        Assert.True(document.HasErrors);
        Assert.Equal(DiagnosticCode.InvalidLink, Assert.Single(document.Diagnostics.ToArray()).Code);
        int count = 0;
        foreach (SankeyLink link in document.Descendants<SankeyLink>()) {
            count++;
            Assert.Equal("Recovered", link.From.Name.ToString());
            Assert.Equal(3, link.Value);
        }
        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData("Review,Ready 東京,8", "Ready 東京")]
    [InlineData("Göteborg,b,1", "Göteborg")]
    [InlineData("\"Göteborg, city\",b,1", "Göteborg, city")]
    [InlineData("a,Москва – север,1", "Москва – север")]
    [InlineData("a,שלום עולם,1", "שלום עולם")]
    [InlineData("a,می\u200Cخواهم,1", "می\u200Cخواهم")]
    [InlineData("a,😀 👩\u200D💻,1", "😀 👩\u200D💻")]
    public void Name_InAnyScriptIsDrawnWithAWarning(string record, string name) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sankey\n" + record + "\nx,Ålesund,1");
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.NotInMermaid), (warning.Severity, warning.Code));
        Assert.Contains("Mermaid 13 refuses this name", warning.Message, StringComparison.Ordinal);
        Assert.Equal(name, document.Text(warning.Span).ToString());
        List<string> names = [];
        foreach (SankeyLink link in document.Descendants<SankeyLink>()) {
            names.Add(link.From.Name.ToString());
            names.Add(link.To.Name.ToString());
        }
        Assert.Contains(name, names);
        Assert.Contains("Ålesund", names);
        string svg = MermaidDiagram.ToSvg("sankey\n" + record + "\nx,Ålesund,1");
        Assert.Contains("Ålesund", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("a\tb,c,1", "a sankey name takes no tab")]
    [InlineData("a\u0085b,c,1", "a sankey name takes no tab")]
    [InlineData("a{half a pair},c,1", "a sankey name takes no tab")]
    [InlineData("a#9829;b,c,1", "a sankey name takes no tab")]
    [InlineData("a,b,1é", "digits 0 to 9")]
    [InlineData("a,b,１", "digits 0 to 9")]
    public void Field_WithWhatIsNoNameOrNumberIsRefusedAndSaysWhy(string record, string message) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sankey\n" + record.Replace("{half a pair}", "\uD83D", StringComparison.Ordinal) + "\nx,y,1");
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCode.InvalidLink), (error.Severity, error.Code));
        Assert.Contains(message, error.Message, StringComparison.OrdinalIgnoreCase);
    }
}
