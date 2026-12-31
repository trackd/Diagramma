using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureLabelFormTests {
    [Fact]
    public void ReusedContext_LabelFormsAndSpanTraversalDoNotAllocateOrLeakToPlainText() {
        const string source = "architecture-beta\nservice a \"`**Icon**`\"[\"`**Title**`\"]\nservice b(server)[B]\na:R -[\"`**Edge**`\"]- L:b";
        using var context = new MermaidParserContext();
        int length = 0;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            length = 0;
            foreach (ArchitectureService service in document.Descendants<ArchitectureService>())
                length += service.TitleSpan.Length + service.IconSpan.Length;
            foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>())
                length += edge.TitleSpan.Length;
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal(32, length);
        MermaidDocument plain = context.ParseReused("architecture-beta\nservice a \"`literal`\"[**plain**]");
        foreach (ArchitectureService service in plain.Descendants<ArchitectureService>()) {
            Assert.Equal(TextForm.Quoted | TextForm.Markdown, service.IconForm);
            Assert.Equal(TextForm.Plain, service.TitleForm);
            Assert.Equal("literal", service.Icon.ToString());
        }
        Assert.Empty(plain.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("service a(server)[\"`**Bold**`\"]", "Bold", true)]
    [InlineData("service a(server)[`**Literal**`]", "**Literal**", false)]
    [InlineData("group g(cloud)[\"`**Group**`\"]\nservice a(server) in g", "Group", true)]
    [InlineData("group g(cloud)[`**Literal**`]\nservice a(server) in g", "**Literal**", false)]
    [InlineData("service a \"`**Icon**`\"[Label]", "Icon", true)]
    [InlineData("service a \"`literal`\"[Label]", "literal", false)]
    [InlineData("service a(server)[A]\nservice b(server)[B]\na:R -[\"`**Edge**`\"]- L:b", "Edge", true)]
    [InlineData("service a(server)[A]\nservice b(server)[B]\na:R -[`**Literal**`]- L:b", "**Literal**", false)]
    [InlineData("service a(server)['`**Literal**`']", "**Literal**", false)]
    [InlineData("service a(server)[**Bold**]", "Bold", true)]
    [InlineData("service a \"Plain icon\"[\"`**Title**`\"]", "Title", true)]
    public void AuthoredLabelForms_PreserveLiteralTextAndRenderMarkedEmphasis(string body, string expected, bool bold) {
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("architecture-beta\n" + body);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            XElement label = Assert.Single(svg.Descendants().Where(element => element.Name.LocalName == "text" && element.Value == expected));
            if (bold)
                Assert.Equal("bold", label.Attribute("font-weight")?.Value);
            Assert.Empty(document.Diagnostics.ToArray());
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.InRange(raster.Width, 1, 2000);
            Assert.InRange(raster.Height, 1, 2000);
        }
    }

    [Fact]
    public void SourceForms_ExposeInnerSpansWithoutDecodingOrCopyingText() {
        const string source = "architecture-beta\ngroup g(cloud)[\"`**Group**`\"]\nservice a \"`**Icon**`\"[\"`**Title**`\"] in g\nservice b(server)[`**Literal**`] in g\na:R -[\"`**Edge**`\"]- L:b";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        foreach (ArchitectureGroup group in document.Descendants<ArchitectureGroup>()) {
            Assert.Equal(TextForm.Quoted | TextForm.Markdown, group.TitleForm);
            Assert.Equal("**Group**", document.Text(group.TitleSpan).ToString());
        }
        var services = new List<ArchitectureService>();
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>())
            services.Add(service);
        Assert.Equal(2, services.Count);
        Assert.Equal(TextForm.Quoted | TextForm.Markdown, services[0].TitleForm);
        Assert.Equal(TextForm.Quoted | TextForm.Markdown, services[0].IconForm);
        Assert.Equal("**Title**", document.Text(services[0].TitleSpan).ToString());
        Assert.Equal("**Icon**", document.Text(services[0].IconSpan).ToString());
        Assert.Equal(TextForm.Plain, services[1].TitleForm);
        Assert.Equal("`**Literal**`", services[1].Title.ToString());
        foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>()) {
            Assert.Equal(TextForm.Quoted | TextForm.Markdown, edge.TitleForm);
            Assert.Equal("**Edge**", document.Text(edge.TitleSpan).ToString());
        }
    }
}
