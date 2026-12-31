using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Info;

[Collection(SerialImaging.Name)]
public sealed class InfoTests {
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void BodyYamlScalarFences_DoNotExposeMetadataOrShowInfo(string newline) {
        string source = "info\n  ---\ndescription: |\n  ---\n  showInfo\naccTitle: Hidden\n---\nshowInfo".Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int titles = 0;
        foreach (AccessibleTitle title in document.Descendants<AccessibleTitle>())
            titles++;
        Assert.Equal(0, titles);
        foreach (InfoDiagram diagram in document.Descendants<InfoDiagram>())
            Assert.True(diagram.HasShowInfo);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        PixelScene control = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("info\nshowInfo"));
        Assert.Equal(SvgEncoder.EncodeToString(control, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void IndentedBodyYamlCloser_RemainsDataAndReportsTheOpenFence() {
        const string source = "info\n---\nx: 1\n  ---\nshowInfo";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        // As in Mermaid, an unclosed `---` is not YAML but stray text, reported where it starts.
        Diagnostic diagnostic = document.Diagnostics.ToArray()[0];
        Assert.Equal(DiagnosticCode.UnexpectedToken, diagnostic.Code);
        Assert.Equal(source.IndexOf("---", StringComparison.Ordinal), diagnostic.Span.Start);
        Assert.Null(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData("info", false)]
    [InlineData("info\nshowInfo", true)]
    [InlineData("info showInfo", true)]
    [InlineData("info showInfo title Example", true)]
    [InlineData("info\nshowInfo title Example\n---\nx: 1\n---", true)]
    [InlineData("info\n---\naccTitle: Not an accessibility statement\n---\nshowInfo", true)]
    [InlineData("info\nshowInfo\ntitle Ignored\naccTitle: Version\naccDescr: Renderer version", true)]
    public void Info_ParsesAndRendersRendererVersion(string source, bool showInfo) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        var diagrams = new List<InfoDiagram>();
        foreach (InfoDiagram diagram in document.Descendants<InfoDiagram>())
            diagrams.Add(diagram);
        Assert.Equal(showInfo, Assert.Single(diagrams).HasShowInfo);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal((400, 100), scene.GetSize());
        ScenePart part = Assert.Single(scene.Parts);
        Assert.Equal("info", part.Id);
        Assert.Equal("info", source.Substring(part.SourceSpan!.Value.Start, part.SourceSpan.Value.Length));
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement text = Assert.Single(root.Descendants(svg + "text"));
        Assert.Equal("v" + typeof(MermaidDiagram).Assembly.GetName().Version!.ToString(3), text.Value);
    }

    [Theory]
    [InlineData("info\ntitle Text\nshowInfo")]
    [InlineData("info\naccTitle: Version\nshowInfo")]
    [InlineData("info\nother")]
    [InlineData("info\n---\nx: 1")]
    public void Info_InvalidInputReportsError(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
    }

    [Fact]
    public void Info_CanBeRegisteredSeparately() {
        var pipeline = new MermaidPipeline([InfoParser.Instance]);
        using var context = new MermaidParserContext(pipeline);
        Assert.False(context.ParseReused("info").HasErrors);
        Assert.True(context.ParseReused("flowchart LR\nA --> B").HasErrors);
    }
}
