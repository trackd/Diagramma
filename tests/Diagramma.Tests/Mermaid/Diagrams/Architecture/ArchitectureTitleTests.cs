using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureTitleTests {
    private const string Service = "service api(server)[API]";
    private const string Control = "architecture-beta\n" + Service;

    public static TheoryData<string, string, string> Titles => new() {
        { "architecture-beta\ntitle Shop\n" + Service, "Shop", "Shop" },
        { "architecture-beta\ntitle\tShop\n" + Service, "Shop", "Shop" },
        { "architecture-beta\ntitle Old\ntitle Shop\n" + Service, "Shop", "Shop" },
        { "architecture-beta\ntitle Shop\naccTitle: Accessible shop\naccDescr: Accessible description\n" + Service, "Accessible shop", "Shop" },
        { "---\ntitle: Front shop\n---\n" + Control, "Front shop", "Front shop" },
        { "---\ntitle: Front shop\n---\narchitecture-beta\ntitle Body shop\n" + Service, "Body shop", "Body shop" },
        { "architecture\ntitle Shop\n" + Service, "Shop", "Shop" },
        { "architecture-beta\ntitle Tom &amp; Jerry\n" + Service, "Tom & Jerry", "Tom &amp; Jerry" },
        { "architecture-beta\ntitle &lt;b&gt;Literal&lt;/b&gt;\n" + Service, "<b>Literal</b>", "&lt;b&gt;Literal&lt;/b&gt;" },
        { "architecture-beta\ntitle \"Shop\"\n" + Service, "\"Shop\"", "\"Shop\"" },
        { "---\ntitle: Front shop\n---\narchitecture-beta\ntitle Old\ntitle \n" + Service, "", "" },
        { "---\ntitle: Front shop\n---\narchitecture-beta\ntitle Shop\naccTitle: Old accessible\naccTitle:\n" + Service, "", "Shop" },
    };

    [Theory]
    [InlineData("titlex Shop")]
    [InlineData("title\u00a0Shop")]
    [InlineData("Title Shop")]
    public void InvalidTitleBoundaries_PreserveThePriorTitleAndFollowingService(string declaration) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\ntitle Old\n" + declaration + "\n" + Service);
        Assert.True(document.HasErrors);
        var titles = new List<string>();
        foreach (Title title in document.Descendants<Title>())
            titles.Add(title.Text.ToString());
        Assert.Equal(new[] { "Old" }, titles);
        int services = 0;
        for (int row = 0; row < document.NodeCount; row++) {
            if (document.Row(row).Kind != SyntaxKind.ArchitectureService)
                continue;
            services++;
            Assert.Equal(Service, document.Text(document.Row(row).Span).ToString());
        }
        Assert.Equal(1, services);
    }

    [Theory]
    [MemberData(nameof(Titles))]
    public void Titles_AreMetadataOnlyAndLeaveServicePaintAndSourceOwnershipIntact(string source, string expected, string raw) {
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            Assert.Equal(expected, scene.AccessibleTitle ?? string.Empty);
            Assert.True(document.TryGetTitle(out SourceSpan span));
            Assert.Equal(raw, document.Text(span).ToString());
            ScenePart node = Assert.Single(scene.Parts);
            Assert.Equal("api", node.Id);
            Assert.Equal(Service, document.Text(node.SourceSpan!.Value).ToString());
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            Assert.Equal(new[] { "API" }, svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
            if (expected.Length == 0)
                Assert.DoesNotContain(svg.Descendants(), element => element.Name.LocalName == "title");
            else
                Assert.Equal(expected, Assert.Single(svg.Descendants(), element => element.Name.LocalName == "title").Value);
            PixelScene control = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Control, options));
            Assert.Equal(control.GetSize(), scene.GetSize());
            var renderer = new ImageRenderer();
            var image = new ImageOptions { Raster = new RasterOptions { Labels = RasterLabels.Bake } };
            Assert.Equal(renderer.RenderPng(control, image), renderer.RenderPng(scene, image));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TitleOnlyDiagrams_KeepMetadataWithoutAddingVisibleHeadingSpace(bool modern) {
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("architecture-beta\ntitle Empty shop", options));
        PixelScene control = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("architecture-beta", options));
        Assert.Equal("Empty shop", scene.AccessibleTitle);
        Assert.Empty(scene.Parts);
        Assert.Equal(control.GetSize(), scene.GetSize());
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.DoesNotContain(svg.Descendants(), element => element.Name.LocalName == "text");
    }

    [Fact]
    public void RetainedTitles_UseOneDecodeAndSurviveParserContextReuse() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\ntitle &amp;lt;Literal&amp;gt;\n" + Service);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        context.ParseReused("architecture-beta\ntitle Different\nservice other[Other]");
        Assert.Equal("&lt;Literal&gt;", scene.AccessibleTitle);
        var root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal("&lt;Literal&gt;", Assert.Single(root.Descendants(), element => element.Name.LocalName == "title").Value);
    }

    [Fact]
    public void BodyTitleMetadata_UsesTheMetadataBudgetAndOriginalDiagnosticSpan() {
        string title = new('x', SceneParser.MaxMetadataLength);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\ntitle " + title + "\n" + Service);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        document = context.ParseReused("architecture-beta\ntitle " + title + "x\n" + Service);
        Assert.Null(OrNull.Arrange(document));
        Assert.Null(OrNull.Arrange(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.MetadataTooLong, diagnostic.Code);
        Assert.Equal(title + "x", document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void ExplicitAccessibility_OverridesTheUnusedBodyTitleAndKeepsDescription() {
        string title = new('x', SceneParser.MaxMetadataLength + 1);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\ntitle " + title + "\naccTitle: Safe\naccDescr {\n First\n Second\n}\n" + Service);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("Safe", scene.AccessibleTitle);
        Assert.Equal("First\nSecond", scene.AccessibleDescription);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ControlsInTheTitle_AreDroppedAsMermaidDrawsThem() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\ntitle Bad &#0; title\n" + Service);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
    }

    [Theory]
    [InlineData("pie\ntitle Visible\n\"A\": 1")]
    [InlineData("sequenceDiagram\ntitle Visible\nA->>B: Read")]
    public void OtherFamilies_KeepTheirVisibleTitles(string source) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Visible");
    }
}
