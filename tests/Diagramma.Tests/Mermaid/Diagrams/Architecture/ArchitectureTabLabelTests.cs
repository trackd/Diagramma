using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

[Collection(SerialAllocations.Name)]
public sealed class ArchitectureTabLabelTests {
    [Theory]
    [InlineData("group g(cloud)[Gro\tup]", "Gro up")]
    [InlineData("service a(server)[Ser\tvice]", "Ser vice")]
    [InlineData("service a(server)['Quo\tte']", "Quo te")]
    [InlineData("service a \"Text\ticon\"[API]", "Text icon")]
    [InlineData("service a \"Text\\ticon\"[API]", "Text icon")]
    [InlineData("service a(server)[\"`**Bold\tlabel**`\"]", "Bold label")]
    [InlineData("service a(server)[\"`**Bold** and `a\tb``\"]", "Bold and a b")]
    [InlineData("service a(server)[Gro&#9;up]", "Gro up")]
    [InlineData("service a(server)[Gro#9;up]", "Gro up")]
    [InlineData("service a(server)[\"`**Gro&#9;up**`\"]", "Gro up")]
    [InlineData("service a(server)[A]\nservice b(database)[B]\na:R -[Read\tdata]-> L:b", "Read data")]
    public void TabLabels_MatchMeasuredSpacesAndKeepOriginalSource(string body, string expected) {
        string source = "architecture-beta\n" + body;
        string normalized = source.Replace('\t', ' ').Replace("\\t", " ", StringComparison.Ordinal)
            .Replace("&#9;", " ", StringComparison.Ordinal).Replace("#9;", " ", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default, DiagramTheme.Dark }) {
            var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            PixelScene ordinary = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(normalized, options));
            Assert.Equal(SvgEncoder.EncodeToString(ordinary, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
            ScenePart part = Assert.Single(scene.Parts, part => part.Text.Replace('\n', ' ').Contains(expected, StringComparison.Ordinal));
            Assert.Equal(body[(body.LastIndexOf('\n') + 1)..], document.Text(part.SourceSpan!.Value).ToString());
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData("service a(server)[\"Gro\\tup\"]")]
    [InlineData("service a(server)[A]\nservice b(server)[B]\na:R -[\"Read\\tdata\"]-> L:b")]
    public void QuotedTitleEscapes_RemainLiteral(string body) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("architecture-beta\n" + body));
        Assert.Contains(scene.Parts, part => part.Text.Contains("\\t", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("group g(cloud)[Gro\tup]", "group g(cloud)[Gro up]")]
    [InlineData("service a \"Text\\ticon\"[API]", "service a \"Text icon\"[API]")]
    [InlineData("service a(server)[\"`**Bold\tlabel**`\"]", "service a(server)[\"`**Bold label**`\"]")]
    [InlineData("service a(server)[\"`**Bold** and `a\tb``\"]", "service a(server)[\"`**Bold** and `a b``\"]")]
    public void PlainTabNormalization_AddsNoArrangementAllocations(string body, string ordinary) {
        using var context = new MermaidParserContext();
        using var control = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\n" + body);
        MermaidDocument baseline = control.ParseReused("architecture-beta\n" + ordinary);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene? last = null;
        long expected = Allocations.Measure(() => last = OrNull.Arrange(baseline, options), warmup: 256);
        long actual = Allocations.Measure(() => last = OrNull.Arrange(document, options), warmup: 256);
        Assert.Equal(expected, actual);
        GC.KeepAlive(last);
    }

    [Theory]
    [InlineData("service a(server)[Bad&#7;label]")]
    [InlineData("service a \"Bad\\blabel\"[API]")]
    public void OtherControlCharacters_AreDroppedAsMermaidDrawsThem(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\n" + body);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
        Assert.Contains(scene.Parts, part => part.Text?.Contains("Badlabel", StringComparison.Ordinal) == true);
    }
}
