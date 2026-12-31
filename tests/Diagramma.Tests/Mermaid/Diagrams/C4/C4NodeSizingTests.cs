using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4NodeSizingTests {
    private static string Init(string settings, string body) => "%%{init:{\"c4\":{" + settings + "}}}%%\n" + body;
    private static (PixelGraph Graph, MermaidDocument Document) Arrange(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title);
        Assert.NotNull(graph);
        return (graph, document);
    }
    public static TheoryData<bool, string> Shapes() {
        var data = new TheoryData<bool, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string macro in new[] { "System", "Person", "SystemDb", "SystemQueue" })
                data.Add(modern, macro);
        }

        return data;
    }

    /// <summary>Element sizes measured in Mermaid 13.0.0: the neo themes pad a cylinder by 24 px, a queue by half of it, the classic ones by twice the padding.</summary>
    [Theory]
    [InlineData("SystemDb", true, 417, 108)]
    [InlineData("SystemQueue", true, 429, 60)]
    [InlineData("SystemDb", false, 433, 124)]
    [InlineData("SystemQueue", false, 457, 88)]
    public void Mermaid13_CylinderAndQueueRoom(string macro, bool modern, float width, float height) {
        using var context = new MermaidParserContext();
        LayeredGraph.Item item = Assert.Single(Arrange(context, $"C4Context\n{macro}(a, \"Averyveryverylongwordwithoutanyplacetobreakitanywhere\", \"title\")", modern).Graph.Graph.Items.ToArray());
        Assert.Equal(width, item.Width, 1.5f);
        Assert.Equal(height, item.Height, 1.5f);
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void AuthoredWidth_CanProduceCompactNodesWhileKeepingTheirContents(bool modern, string macro) {
        using var context = new MermaidParserContext();
        string body = $"C4Context\n{macro}(a, \"A\")";
        (PixelGraph Graph, MermaidDocument Document) baseline = Arrange(context, body, modern);
        float oldWidth = baseline.Graph.Graph.Items[0].Width;
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"width\":120", body), modern);
        LayeredGraph.Item item = Assert.Single(actual.Graph.Graph.Items.ToArray());
        Assert.True(item.Width >= 120);
        Assert.True(item.Width < oldWidth);
        var builder = new PixelSceneBuilder();
        actual.Graph.Draw(builder, null);
        Assert.Contains(builder.Labels, label => label.Value == "A");
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Padding_GrowsNodeBodiesAndKeepsLabelsInside(bool modern, string macro) {
        using var context = new MermaidParserContext();
        string body = $"C4Context\n{macro}(a, \"A\")";
        (PixelGraph Graph, MermaidDocument Document) baseline = Arrange(context, Init("\"width\":240,\"c4ShapePadding\":10", body), modern);
        float oldHeight = baseline.Graph.Graph.Items[0].Height;
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"width\":240,\"c4ShapePadding\":80", body), modern);
        LayeredGraph.Item item = actual.Graph.Graph.Items[0];
        Assert.True(item.Height > oldHeight);
        var builder = new PixelSceneBuilder();
        actual.Graph.Draw(builder, null);
        foreach (GeometryLabel label in builder.Labels) {
            Assert.True(label.Left >= item.Left);
            Assert.True(label.Left + label.Width <= item.Right + 0.01f);
            Assert.True(label.Y >= item.Top);
            Assert.True(label.Y <= item.Bottom);
        }
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void TinyRequests_ReserveReadableTextAndIntrinsicShapeRoom(bool modern, string macro) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"width\":0,\"c4ShapePadding\":0", $"C4Context\n{macro}(a, \"A\")"), modern);
        LayeredGraph.Item item = actual.Graph.Graph.Items[0];
        Assert.True(item.Width > 0 && item.Height > 0);
        if (macro == "Person")
            Assert.True(item.Width >= 99.36f);
        var builder = new PixelSceneBuilder();
        actual.Graph.Draw(builder, null);
        foreach (GeometryLabel label in builder.Labels) {
            Assert.True(label.Left >= item.Left);
            Assert.True(label.Left + label.Width <= item.Right + 0.01f);
            Assert.True(label.Y >= item.Top && label.Y <= item.Bottom);
        }
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("10001")]
    [InlineData("{}")]
    public void InvalidSizes_WarnAtTheirEffectiveSourceAndRetainDefaults(string value) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"width\":" + value + ",\"c4ShapePadding\":" + value, "C4Context\nSystem(a, \"A\")"), true);
        Assert.Equal(216, actual.Graph.Graph.Items[0].Width, 2);
        Assert.Equal(2, actual.Document.Diagnostics.Length);
        Assert.All(actual.Document.Diagnostics.ToArray(), diagnostic => Assert.Equal(value, actual.Document.Text(diagnostic.Span).ToString()));
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("10000", 10000)]
    [InlineData("\"40.5\"", 40.5f)]
    public void SizeBoundaries_AcceptNumbersAndNumericStrings(string value, float expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"width\":" + value + ",\"c4ShapePadding\":" + value, "C4Context\nSystem(a, \"A\")"));
        C4Configuration.C4Metrics metrics = C4Configuration.C4Geometry(document);
        Assert.Equal(expected, metrics.Width);
        Assert.Equal(expected, metrics.ShapePadding);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 20)]
    [InlineData(true, 20)]
    [InlineData(false, 40)]
    [InlineData(true, 40)]
    public void QueueLabels_StayBetweenTheCurvedEnds(bool modern, int padding) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init($"\"width\":120,\"c4ShapePadding\":{padding}", "C4Context\nSystemQueue(a, \"A long queue name\")"), modern);
        LayeredGraph.Item item = actual.Graph.Graph.Items[0];
        var builder = new PixelSceneBuilder();
        actual.Graph.Draw(builder, null);
        float cap = MathF.Min(12, item.Height / 4);
        Assert.NotEmpty(builder.Labels);
        foreach (GeometryLabel label in builder.Labels) {
            // Centred on what the near half of the open end leaves, as in Mermaid 13.
            Assert.True(label.Left >= item.Left + (cap / 2) - 0.01f);
            Assert.True(label.Left + label.Width <= item.Right - (cap * 1.5f) + 0.01f);
            Assert.True(label.Y >= item.Top && label.Y <= item.Bottom);
        }
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowWidths_WrapTextAndGrowCardsInsteadOfDroppingContent(bool modern) {
        using var context = new MermaidParserContext();
        const string body = "C4Context\nSystem(a, \"Several readable words in this long title\", \"A detailed description stays visible\")";
        (PixelGraph Graph, MermaidDocument Document) wide = Arrange(context, Init("\"width\":400,\"c4ShapePadding\":20", body), modern);
        float height = wide.Graph.Graph.Items[0].Height;
        (PixelGraph Graph, MermaidDocument Document) narrow = Arrange(context, Init("\"width\":120,\"c4ShapePadding\":20", body), modern);
        Assert.True(narrow.Graph.Graph.Items[0].Height > height);
        var builder = new PixelSceneBuilder();
        narrow.Graph.Draw(builder, null);
        string text = string.Join(' ', builder.Labels.Select(label => label.Value));
        foreach (string word in new[] { "Several", "readable", "words", "long", "title", "detailed", "description", "visible" })
            Assert.Contains(word, text, StringComparison.Ordinal);
        Assert.Empty(narrow.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sizing_StillAppliesWhenSelfRelationshipsUseNonGridLayout(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Arrange(context, Init("\"width\":120,\"c4ShapePadding\":8", "C4Context\nSystem(a, \"A\")\nRel(a, a, \"Self\")"), modern);
        Assert.True(actual.Graph.Graph.Items[0].Width < 216);
        Assert.Single(actual.Graph.Graph.Edges.ToArray());
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Sizing_MergesIndependentlyAndPreservesSourceAndNull(string newline) {
        using var context = new MermaidParserContext();
        string source = ("---\nconfig:\n  c4:\n    width: 140\n    c4ShapePadding: 8\n---\n" + Init("\"width\":null,\"c4ShapePadding\":\"20\"", "C4Context\nSystem(a, \"A\")")).Replace("\n", newline, StringComparison.Ordinal);
        MermaidDocument document = context.ParseReused(source);
        C4Configuration.C4Metrics metrics = C4Configuration.C4Geometry(document);
        Assert.Equal(140, metrics.Width);
        Assert.Equal(20, metrics.ShapePadding);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SizedNodes_KeepRelationshipsAndCpuPaint(bool modern) {
        using var context = new MermaidParserContext();
        string source = Init("\"width\":120,\"c4ShapePadding\":8", "C4Context\nPerson(p, \"P\")\nSystem(a, \"A\")\nSystemDb(d, \"DB\")\nSystemQueue(q, \"Q\")\nRel(p, a, \"Uses\")\nRel(a, d, \"Reads\")\nRel(a, q, \"Sends\")");
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        Assert.Equal(4, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        foreach (string value in new[] { "P", "A", "DB", "Q", "Uses", "Reads", "Sends" })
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WiderPerson_HasABiggerHeadAndATallerBody(bool modern) {
        // Mermaid 13 shared shapes/kit.ts personHead/personSize: the head's radius is 0.23 × the width (16 to 80), and the
        // body under it is at least 0.6 × the width; the default 216 px keeps the 49.68 px head and the 215.55 px figure.
        using var context = new MermaidParserContext();
        const string body = "C4Context\nPerson(a, \"A\")";
        LayeredGraph.Item standard = Assert.Single(Arrange(context, body, modern).Graph.Graph.Items.ToArray());
        Assert.Equal(215.55f, standard.Height, 0.01f);
        Assert.Equal(PixelShapes.PersonRadius, PixelShapes.C4PersonHead(standard.Width), 0.01f);
        LayeredGraph.Item wide = Assert.Single(Arrange(context, Init("\"width\":320", body), modern).Graph.Graph.Items.ToArray());
        Assert.Equal(320, wide.Width, 0.01f);
        Assert.Equal(73.6f, PixelShapes.C4PersonHead(wide.Width), 0.01f);
        Assert.True(wide.Height >= (0.6f * 320) + (1.73f * 73.6f) - 0.01f);
        Assert.Equal(80, PixelShapes.C4PersonHead(1000));
    }

    [Theory]
    [InlineData(true, "Container(a, \"\", \"\", \"D\")", 68.28f)]
    [InlineData(true, "ContainerDb(a, \"\", \"\", \"D\")", 88.28f)]
    [InlineData(true, "ContainerDb(a, \"N\", \"\", \"D\")", 107.38f)]
    [InlineData(false, "ContainerDb(a, \"N\", \"\", \"D\")", 123.38f)]
    public void EmptyNameAndCylinderPadding_AreMermaids(bool modern, string element, float height) {
        // Mermaid 13.0.0: an empty name has no line, and a cylinder's text has cylinderPaddingY (24 px; 40 in the classic
        // themes) between caps of 12 px.
        using var context = new MermaidParserContext();
        LayeredGraph.Item item = Assert.Single(Arrange(context, "C4Context\n" + element, modern).Graph.Graph.Items.ToArray());
        Assert.Equal(height, item.Height, 0.02f);
    }
}
