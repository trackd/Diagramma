using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4ConfigurationTests {
    private const string Body = "C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\nSystem(c, \"C\")\nRel(a, b, \"Calls\")\nRel(b, c, \"Uses\")";
    private const string Groups = "C4Context\nSystem_Boundary(x, \"X\") {\nSystem(a, \"A\")\n}\nSystem_Boundary(y, \"Y\") {\nSystem(b, \"B\")\n}\nSystem_Boundary(z, \"Z\") {\nSystem(c, \"C\")\n}";
    private static string Init(string settings, string body = Body) => "%%{init:{\"c4\":{" + settings + "}}}%%\n" + body;
    private static (PixelGraph Graph, MermaidDocument Document) Arrange(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title);
        Assert.NotNull(graph);
        return (graph, document);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShapesPerRow_KeepsStatementOrderAndConnectionsAcrossRows(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4ShapeInRow\":2"), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        Assert.Equal(items[0].Top, items[1].Top, 2);
        Assert.True(items[0].Right < items[1].Left);
        Assert.True(items[2].Top > items[0].Bottom);
        Assert.Equal(items[0].Left, items[2].Left, 2);
        Assert.Equal(2, actual.Graph.Graph.Edges.Length);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundariesPerRow_PlacesOneGroupPerRowAndKeepsChildrenInside(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4BoundaryInRow\":1", Groups), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        Assert.True(items[2].Top > items[0].Bottom);
        Assert.True(items[4].Top > items[2].Bottom);
        foreach (int group in new[] { 0, 2, 4 }) {
            Assert.True(items[group + 1].Left >= items[group].Left);
            Assert.True(items[group + 1].Right <= items[group].Right);
            Assert.True(items[group + 1].Top >= items[group].Top);
            Assert.True(items[group + 1].Bottom <= items[group].Bottom);
        }
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateLayoutConfig_OverridesConfiguredRowDefaults(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4ShapeInRow\":1", Body + "\nUpdateLayoutConfig($c4ShapeInRow=\"2\")"), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        Assert.Equal(items[0].Top, items[1].Top, 2);
        Assert.True(items[2].Top > items[0].Bottom);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundaryLayoutMacro_OverridesTheBoundaryDefault(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4BoundaryInRow\":2", Groups + "\nUpdateLayoutConfig($c4BoundaryInRow=\"1\")"), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        Assert.True(items[2].Top > items[0].Bottom);
        Assert.True(items[4].Top > items[2].Bottom);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidMacro_KeepsTheAuthoredConfigurationInsteadOfHardcodedDefaults(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4ShapeInRow\":1", Body + "\nUpdateLayoutConfig($c4ShapeInRow=\"0\")"), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        Assert.True(items[1].Top > items[0].Bottom);
        Assert.True(items[2].Top > items[1].Bottom);
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(actual.Document.Diagnostics.ToArray()).Severity);
    }

    [Fact]
    public void SelfRelationships_KeepTheConfiguredRows() {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4ShapeInRow\":1,\"c4BoundaryInRow\":2", Body + "\nRel(a, a, \"Self\")"), true);
        (PixelGraph Graph, MermaidDocument Document) plain = Arrange(context, Init("\"c4ShapeInRow\":1,\"c4BoundaryInRow\":2", Body), true);
        Assert.Equal(3, actual.Graph.Graph.Edges.Length);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        Assert.Equal(plain.Graph.Graph.Items[0].Center - plain.Graph.Graph.Items[1].Center, actual.Graph.Graph.Items[0].Center - actual.Graph.Graph.Items[1].Center);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitDirection_AndConfiguredRowsAreIndependent(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4ShapeInRow\":2", "C4Context\ndirection LR\nSystem(a, \"A\")\nSystem(b, \"B\")\nSystem(c, \"C\")"), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        Assert.Equal(items[0].Left, items[1].Left, 2);
        Assert.True(items[1].Top > items[0].Bottom);
        Assert.True(items[2].Left > items[0].Right);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("\"wide\"")]
    public void InvalidRowCounts_WarnAtBothSourcesAndPreserveDefaults(string value) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4ShapeInRow\":" + value + ",\"c4BoundaryInRow\":" + value), true);
        Assert.Equal(actual.Graph.Graph.Items[0].Top, actual.Graph.Graph.Items[2].Top, 2);
        Assert.Equal(2, actual.Document.Diagnostics.Length);
        Assert.All(actual.Document.Diagnostics.ToArray(), diagnostic => Assert.Equal(value, actual.Document.Text(diagnostic.Span).ToString()));
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("\"2\"", 2)]
    [InlineData("64", 64)]
    [InlineData("1000000", 1000000)]
    [InlineData("2147483648", int.MaxValue)]
    public void PositiveIntegerRows_AcceptNumericStringsAndLargerThanTheDiagram(string value, int expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"c4ShapeInRow\":" + value));
        Assert.Equal(expected, C4Configuration.C4Geometry(document).ShapesPerRow);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void RowConfiguration_MergesIndependentlyAndPreservesNullAndSource(string newline) {
        using var context = new MermaidParserContext();
        string source = ("---\nconfig:\n  c4:\n    c4ShapeInRow: 2\n    c4BoundaryInRow: 1\n---\n" + Init("\"c4ShapeInRow\":null,\"c4BoundaryInRow\":\"3\"")).Replace("\n", newline, StringComparison.Ordinal);
        MermaidDocument document = context.ParseReused(source);
        C4Configuration.C4Metrics metrics = C4Configuration.C4Geometry(document);
        Assert.Equal(2, metrics.ShapesPerRow);
        Assert.Equal(3, metrics.BoundariesPerRow);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void OmittedC4Configuration_AndTypedRowWritesDoNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        for (int i = 0; i < 10; i++) {
            C4Configuration.C4Geometry(document);
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.C4ShapesPerRow, "2", true, new(12, 3));
        }
        Assert.Equal(0, Allocations.Measure(() => {
            C4Configuration.C4Geometry(document);
            for (int i = 0; i < 100; i++)
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.C4ShapesPerRow, "2", true, new(12, 3));
        }));
        Assert.Equal(default, C4Configuration.C4Geometry(document));
        Assert.Equal(2, settings[(int)ConfigurationNumbers.Key.C4ShapesPerRow].Value);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ConfiguredRows_KeepNodeAndRelationshipContentThroughSvgAndCpuRendering(bool modern, bool boundaries) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(boundaries ? Init("\"c4BoundaryInRow\":1", Groups) : Init("\"c4ShapeInRow\":1"));
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(boundaries ? 0 : 2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.Equal(boundaries ? 3 : 0, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        foreach (string value in boundaries ? new[] { "A", "B", "C", "X", "Y", "Z" } : new[] { "A", "B", "C", "Calls", "Uses" })
            Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        bool found = false;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i + 3 < pixels.Length; i += 4)
            found |= ((pixels[i] << 16) | (pixels[i + 1] << 8) | pixels[i + 2]) == C4Palette.Fill(modern, "system", false) && pixels[i + 3] == 255;
        Assert.True(found);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
