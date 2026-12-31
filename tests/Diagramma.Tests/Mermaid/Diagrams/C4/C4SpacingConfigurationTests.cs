using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4SpacingConfigurationTests {
    private const string Body = "C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\nSystem(c, \"C\")";
    private const string Groups = "C4Context\nSystem_Boundary(x, \"X\") {\nSystem(a, \"A\")\n}\nSystem_Boundary(y, \"Y\") {\nSystem(b, \"B\")\n}\nSystem_Boundary(z, \"Z\") {\nSystem(c, \"C\")\n}";
    private static string Init(string settings, string body = Body) => "%%{init:{\"c4\":{\"c4ShapeInRow\":2," + settings + "}}}%%\n" + body;
    private static (PixelGraph Graph, MermaidDocument Document) Arrange(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title);
        Assert.NotNull(graph);
        return (graph, document);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void OuterMargins_ChangeOnlyTheirOwnAxis(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) baseline = Arrange(context, Init("\"c4ShapeMargin\":50"), modern);
        LayeredGraph.Item original = baseline.Graph.Graph.Items[0];
        string settings = horizontal ? "\"diagramMarginX\":100" : "\"diagramMarginY\":75";
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init(settings), modern);
        LayeredGraph.Item item = actual.Graph.Graph.Items[0];
        Assert.Equal(horizontal ? 100 : original.Left, item.Left, 2);
        Assert.Equal(horizontal ? original.Top : 75, item.Top, 2);
        Assert.Equal(original.Width, item.Width, 2);
        Assert.Equal(original.Height, item.Height, 2);
        Assert.Equal(baseline.Graph.Graph.Width + (horizontal ? 2 * (100 - original.Left) : 0), actual.Graph.Graph.Width, 2);
        Assert.Equal(baseline.Graph.Graph.Height + (horizontal ? 0 : 2 * (75 - original.Top)), actual.Graph.Graph.Height, 2);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShapeMargin_ControlsHorizontalAndVerticalElementGaps(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4ShapeMargin\":60"), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        Assert.Equal(120, items[1].Left - items[0].Right, 2);
        Assert.Equal(120, items[2].Top - items[0].Bottom, 2);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShapeMargin_ReservesBoundaryPaddingAndGroupGaps(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4ShapeMargin\":60,\"c4BoundaryInRow\":1,\"diagramMarginY\":10", Groups), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        Assert.Equal(60, items[1].Left - items[0].Left, 2);
        Assert.True(items[0].Right - items[1].Right >= 60);
        Assert.Equal(60, items[0].Bottom - items[1].Bottom, 2);
        Assert.Equal(70, items[2].Top - items[0].Bottom, 2);
        Assert.Equal(70, items[4].Top - items[2].Bottom, 2);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroShapeMargin_KeepsSmallReadableGapsAndBoundaryContainment(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"c4ShapeMargin\":0"), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        Assert.True(items[1].Left - items[0].Right >= 8);
        Assert.True(items[2].Top - items[0].Bottom >= 8);
        (PixelGraph Graph, MermaidDocument Document) grouped = Arrange(context, Init("\"c4ShapeMargin\":0,\"diagramMarginY\":0", Groups), modern);
        ReadOnlySpan<LayeredGraph.Item> nested = grouped.Graph.Graph.Items;
        Assert.True(nested[1].Left - nested[0].Left >= 8);
        Assert.True(nested[0].Bottom - nested[1].Bottom >= 8);
        Assert.True(nested[2].Left - nested[0].Right >= 8);
        Assert.Empty(grouped.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("10001")]
    [InlineData("{}")]
    public void InvalidLengths_WarnAtEachEffectiveSourceAndRetainFallback(string value) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"diagramMarginX\":" + value + ",\"diagramMarginY\":" + value + ",\"c4ShapeMargin\":" + value), true);
        Assert.Equal(3, actual.Document.Diagnostics.Length);
        Assert.All(actual.Document.Diagnostics.ToArray(), diagnostic => Assert.Equal(value, actual.Document.Text(diagnostic.Span).ToString()));
        Assert.Equal(50, actual.Graph.Graph.Items[0].Left, 2);
        Assert.Equal(100, actual.Graph.Graph.Items[1].Left - actual.Graph.Graph.Items[0].Right, 2);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("10000", 10000)]
    [InlineData("\"40.5\"", 40.5f)]
    public void LengthBoundaries_AndNumericStringsAreAccepted(string value, float expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"diagramMarginX\":" + value + ",\"diagramMarginY\":" + value + ",\"c4ShapeMargin\":" + value));
        C4Configuration.C4Metrics metrics = C4Configuration.C4Geometry(document);
        Assert.Equal(expected, metrics.MarginX);
        Assert.Equal(expected, metrics.MarginY);
        Assert.Equal(expected, metrics.ShapeMargin);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Lengths_MergeIndependentlyAndPreserveSourceAndNull(string newline) {
        using var context = new MermaidParserContext();
        string source = ("---\nconfig:\n  c4:\n    diagramMarginX: 80\n    diagramMarginY: 30\n    c4ShapeMargin: 20\n---\n" + Init("\"diagramMarginX\":null,\"diagramMarginY\":\"45\"")).Replace("\n", newline, StringComparison.Ordinal);
        MermaidDocument document = context.ParseReused(source);
        C4Configuration.C4Metrics metrics = C4Configuration.C4Geometry(document);
        Assert.Equal(80, metrics.MarginX);
        Assert.Equal(45, metrics.MarginY);
        Assert.Equal(20, metrics.ShapeMargin);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void SelfRelationships_KeepTheConfiguredSpacing() {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, "%%{init:{\"c4\":{\"diagramMarginX\":80,\"diagramMarginY\":30,\"c4ShapeMargin\":20}}}%%\n" + Body + "\nRel(a, a, \"Self\")", true);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        Assert.Equal(80, actual.Graph.Graph.Items[0].Left, 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Spacing_KeepsCaptionsRelationshipsAndCpuRenderingInsideTheCanvas(bool modern) {
        using var context = new MermaidParserContext();
        string body = Body.Replace("C4Context", "C4Context\ntitle Spacing", StringComparison.Ordinal) + "\nRel(a, b, \"Calls\")\nRel(b, c, \"Uses\")";
        MermaidDocument document = context.ParseReused(Init("\"diagramMarginX\":75,\"diagramMarginY\":45,\"c4ShapeMargin\":0", body));
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        foreach (string value in new[] { "Spacing", "A", "B", "C", "Calls", "Uses" })
            Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
        XElement[] boxes = svg.Descendants().Where(element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "#1168bd").ToArray();
        XElement[] labels = svg.Descendants().Where(element => element.Name.LocalName == "rect" && element.Attribute("x") is not null && (string?)element.Attribute("fill") == "#ffffff").ToArray();
        Assert.Equal(2, labels.Length);
        static float N(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }

        string[] view = svg.Root!.Attribute("viewBox")!.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        float width = float.Parse(view[2], CultureInfo.InvariantCulture), height = float.Parse(view[3], CultureInfo.InvariantCulture);
        foreach (XElement? rectangle in boxes.Concat(labels)) {
            Assert.InRange(N(rectangle, "x"), 0, width);
            Assert.InRange(N(rectangle, "y"), 0, height);
            Assert.True(N(rectangle, "x") + N(rectangle, "width") <= width + 0.01f);
            Assert.True(N(rectangle, "y") + N(rectangle, "height") <= height + 0.01f);
        }
        foreach (XElement? label in labels) {
            foreach (XElement? box in boxes) {
                Assert.True(N(label, "x") + N(label, "width") <= N(box, "x") || N(label, "x") >= N(box, "x") + N(box, "width")
                    || N(label, "y") + N(label, "height") <= N(box, "y") || N(label, "y") >= N(box, "y") + N(box, "height"));
            }
        }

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
