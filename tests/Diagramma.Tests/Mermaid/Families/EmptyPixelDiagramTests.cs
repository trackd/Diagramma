using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Families;

[Collection(SerialImaging.Name)]
public sealed class EmptyPixelDiagramTests {
    [Theory]
    [InlineData("classDiagram")]
    [InlineData("C4Context")]
    public void HeadersThatRequireStatements_StillReportEmptyDiagram(string header) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header + "\n%% No statement\n");
        Assert.Null(OrNull.Arrange(document));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.EmptyDiagram);
    }

    [Theory]
    [InlineData("classDiagram\ndirection LR", null)]
    [InlineData("C4Context\ntitle Empty architecture", "Empty architecture")]
    [InlineData("C4Context\naccTitle: Empty architecture", null)]
    public void EmptyPixels_WithAcceptedStatementsDoNotRequireInventedNodes(string source, string? caption) {
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Empty(scene.Parts);
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            string[] labels = svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
            Assert.Equal(caption is null ? [] : new[] { caption }, labels);
            (int Width, int Height) size = scene.GetSize();
            Assert.InRange(size.Width, 1, 2000);
            Assert.InRange(size.Height, 1, 2000);
        }
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("swimlane-beta LR")]
    [InlineData("agentflow")]
    [InlineData("architecture")]
    [InlineData("stateDiagram-v2")]
    [InlineData("usecase-beta")]
    [InlineData("railroad-ebnf-beta")]
    [InlineData("treeView-beta")]
    [InlineData("venn-beta")]
    [InlineData("erDiagram")]
    [InlineData("sequenceDiagram")]
    [InlineData("pie")]
    public void EmptyPixels_WithHostColorsHaveFiniteExportDimensions(string header) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        (int Width, int Height) size = scene.GetSize();
        Assert.InRange(size.Width, 1, 2000);
        Assert.InRange(size.Height, 1, 2000);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal($"0 0 {size.Width} {size.Height}", svg.Root!.Attribute("viewBox")!.Value);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("agentflow")]
    public void EmptyPixels_StillValidateAuthoredStyleBudgets(string header) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header + "\nclassDef first fill:red\nclassDef second fill:blue");
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 1 }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.StyleLimitExceeded);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 2 }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreeViewTitle_IsTheHeadingButNotDrawn(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("treeView-beta\ntitle Project files\nroot\n  child.txt");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        // Mermaid 13 draws no tree view title (D484); it stays the scene's heading.
        Assert.Equal(new[] { "/", "child.txt", "root" }.Order(), svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).Order());
        Assert.Equal("Project files", scene.Heading);
        Assert.Equal(3, scene.Parts.Count);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IshikawaFrontMatterTitle_IsTheHeadingButNotDrawn(bool modern) {
        // e2e ishikawa/nightly-check/front-matter-title.mmd: the effect overrides the title, so Mermaid 13 draws none.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\ntitle: Front-matter title\n---\nishikawa-beta\n  Effect wins\n  Cause\n    Sub-cause");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        string[] texts = [.. svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value)];
        Assert.DoesNotContain(texts, text => text.Contains("Front-matter", StringComparison.Ordinal));
        Assert.Contains(texts, text => text.Contains("Effect", StringComparison.Ordinal));
        Assert.Equal("Front-matter title", scene.Heading);
    }

    [Fact]
    public void ReusedContext_DoesNotChangeARetainedEmptyScene() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\ntitle: Empty graph\n---\nflowchart TD");
        PixelScene empty = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        string retained = SvgEncoder.EncodeToString(empty, new RasterOptions());
        MermaidDocument next = context.ParseReused("flowchart TD\nA --> B");
        PixelScene populated = Assert.IsType<PixelScene>(OrNull.Arrange(next));
        Assert.Equal(3, populated.Parts.Count);
        Assert.Null(populated.AccessibleTitle);
        Assert.Empty(empty.Parts);
        Assert.Equal("Empty graph", empty.AccessibleTitle);
        Assert.Equal(retained, SvgEncoder.EncodeToString(empty, new RasterOptions()));
        Assert.Empty(next.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("railroad-beta", false)]
    [InlineData("railroad-beta", true)]
    [InlineData("railroad-ebnf-beta", false)]
    [InlineData("railroad-ebnf-beta", true)]
    [InlineData("railroad-abnf-beta", false)]
    [InlineData("railroad-abnf-beta", true)]
    [InlineData("railroad-peg-beta", false)]
    [InlineData("railroad-peg-beta", true)]
    public void RailroadFinalMetadata_DoesNotReadPastTheSource(string header, bool newline) {
        foreach (string metadata in new[] { "accTitle: Empty grammar", "accDescr: No rules yet", "accDescr { No rules yet }", "%%{init: {\"theme\":\"dark\"}}%%" }) {
            using var context = new MermaidParserContext();
            string source = header + "\n" + metadata + (newline ? "\n" : "");
            MermaidDocument document = context.ParseReused(source);
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(source, document.Source);
            Assert.NotNull(MermaidDiagram.Arrange(document));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    public static TheoryData<string, bool, bool> EmptySources() {
        var data = new TheoryData<string, bool, bool>();
        foreach (string header in new[] { "flowchart TD", "swimlane-beta LR", "agentflow", "architecture", "stateDiagram-v2", "usecase-beta", "railroad-ebnf-beta", "treeView-beta", "venn-beta", "erDiagram", "sequenceDiagram", "pie" }) {
            foreach (bool modern in new[] { false, true }) {
                foreach (bool titled in new[] { false, true })
                    data.Add(header, modern, titled);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EmptySources))]
    public void EmptyPixels_RenderOnlyTheirCaptionAndRequiredRoot(string header, bool modern, bool titled) {
        using var context = new MermaidParserContext();
        string source = (titled ? "---\ntitle: Empty diagram\n---\n" : "") + header + "\n%% No elements yet\n";
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 160,
        }));
        Assert.Null(scene.Cells);
        Assert.Equal(titled ? "Empty diagram" : null, scene.AccessibleTitle);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        string[] labels = svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
        // Mermaid 13 draws no architecture, railroad (D218) or tree view (D484) title.
        bool visibleCaption = titled && header is not ("architecture" or "railroad-ebnf-beta" or "treeView-beta");
        string[] expected = header == "treeView-beta" ? ["/"] : visibleCaption ? ["Empty diagram"] : [];
        Assert.Equal(expected.Order(), labels.Order());
        Assert.DoesNotContain(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        if (header == "treeView-beta") {
            ScenePart root = Assert.Single(scene.Parts);
            Assert.Equal("/", root.Text);
            Assert.Equal(ScenePartKind.Group, root.Kind);
        }
        else {
            Assert.Empty(scene.Parts);
            // Mermaid 13 draws a pie with no slices as its empty outer circle (diagram-pie render.ts), and nothing else.
            Assert.Equal(header == "pie" ? 1 : 0, svg.Descendants().Count(element => element.Name.LocalName is "path" or "line" or "ellipse" or "circle" or "polygon"));
        }
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
        Assert.InRange(raster.Width, 1, 2000);
        Assert.InRange(raster.Height, 1, 2000);
        Assert.Equal(source, document.Source);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("swimlane-beta LR")]
    [InlineData("agentflow")]
    [InlineData("architecture")]
    [InlineData("stateDiagram-v2")]
    [InlineData("usecase-beta")]
    [InlineData("railroad-ebnf-beta")]
    [InlineData("treeView-beta")]
    [InlineData("erDiagram")]
    [InlineData("sequenceDiagram")]
    public void EmptyPixels_PreserveAccessibleMetadataWithoutInventingNodes(string header) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header + "\naccTitle: Accessible empty diagram\naccDescr: No elements yet");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("Accessible empty diagram", scene.AccessibleTitle);
        Assert.Equal("No elements yet", scene.AccessibleDescription);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal("Accessible empty diagram", Assert.Single(svg.Descendants(), element => element.Name.LocalName == "title").Value);
        Assert.Equal("No elements yet", Assert.Single(svg.Descendants(), element => element.Name.LocalName == "desc").Value);
        Assert.Equal(header == "treeView-beta" ? 1 : 0, scene.Parts.Count);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("venn-beta", false)]
    [InlineData("venn-beta", true)]
    [InlineData("treeView-beta", false)]
    [InlineData("treeView-beta", true)]
    [InlineData("railroad-ebnf-beta", false)]
    [InlineData("railroad-ebnf-beta", true)]
    public void EmptyPixels_KeepTheirAuthoredLocalTitleAsHeading(string header, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header + "\ntitle No entries yet");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        // Mermaid 13 draws no railroad (D218) or tree view (D484) title: there it stays the heading only.
        bool drawn = header == "venn-beta";
        Assert.Equal(drawn, svg.Descendants().Any(element => element.Name.LocalName == "text" && element.Value == "No entries yet"));
        Assert.Equal("No entries yet", scene.Heading);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart TD\nA -->")]
    [InlineData("swimlane-beta LR\nA -->")]
    [InlineData("agentflow\nA -->")]
    [InlineData("architecture\nservice")]
    [InlineData("stateDiagram-v2\nA -->")]
    [InlineData("usecase-beta\nactor")]
    [InlineData("railroad-ebnf-beta\nrule =")]
    [InlineData("treeView-beta Root\n  Child")]
    [InlineData("venn-beta\nset A: nope")]
    public void MalformedContent_IsNotReplacedByABlankScene(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("stateDiagram-v2")]
    public void EmptyCells_KeepTheirExistingDiagnostic(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.ArrangeText(document));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.EmptyDiagram);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }
}
