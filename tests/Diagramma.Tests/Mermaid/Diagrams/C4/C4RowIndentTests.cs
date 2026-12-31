using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4RowIndentTests {
    private const string Nodes = "System(a,\"A\")\nSystem(b,\"B\")\nSystem(c,\"C\")\nSystem(d,\"D\")\nSystem(e,\"E\")\nSystem(f,\"F\")";
    private static string Init(string settings, string body) => "%%{init:{\"c4\":{" + settings + "}}}%%\n" + body;
    private static (PixelGraph Graph, MermaidDocument Document) Draw(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title);
        Assert.NotNull(graph);
        return (graph, document);
    }
    public static TheoryData<bool, string, int> Directions() {
        var data = new TheoryData<bool, string, int>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string direction in new[] { "TB", "BT", "LR", "RL" }) {
                foreach (int indent in new[] { -75, 0, 75 })
                    data.Add(modern, direction, indent);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void LaterLines_UseOneSignedOffsetAlongTheFillAxis(bool modern, string direction, int indent) {
        using var context = new MermaidParserContext();
        string body = "C4Context\ndirection " + direction + "\n" + Nodes;
        (PixelGraph Graph, MermaidDocument Document) actual = Draw(context, Init($"\"c4ShapeInRow\":2,\"nextLinePaddingX\":{indent}", body), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        bool columns = direction is "LR" or "RL";
        float first = columns ? items[0].Top : items[0].Left;
        Assert.Equal(indent, (columns ? items[2].Top : items[2].Left) - first, 3);
        Assert.Equal(indent, (columns ? items[4].Top : items[4].Left) - first, 3);
        Assert.All(items.ToArray(), item => {
            Assert.True(item.Left >= 0 && item.Top >= 0);
            Assert.True(item.Right <= actual.Graph.Graph.Width + 0.01f && item.Bottom <= actual.Graph.Graph.Height + 0.01f);
        });
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, -10000)]
    [InlineData(false, 10000)]
    [InlineData(true, -10000)]
    [InlineData(true, 10000)]
    public void SingleLines_IgnoreIndentWithoutChangingGeometry(bool modern, int indent) {
        using var context = new MermaidParserContext();
        string body = "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")";
        LayeredGraph baseline = Draw(context, Init("\"c4ShapeInRow\":2", body), modern).Graph.Graph;
        (PixelGraph Graph, MermaidDocument Document) actual = Draw(context, Init($"\"c4ShapeInRow\":2,\"nextLinePaddingX\":{indent}", body), modern);
        Assert.Equal(baseline.Width, actual.Graph.Graph.Width);
        Assert.Equal(baseline.Height, actual.Graph.Graph.Height);
        for (int i = 0; i < 2; i++)
            Assert.Equal(baseline.Items[i].Center, actual.Graph.Graph.Items[i].Center);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NegativeIndent_KeepsNestedContentsInsideAndDoesNotIndentBoundaryRows(bool modern) {
        using var context = new MermaidParserContext();
        string body = "C4Context\nSystem_Boundary(g,\"Outer\") {\n" + Nodes + "\n}\nSystem_Boundary(h,\"Second\") {\nSystem(z,\"Z\")\n}\nSystem_Boundary(i,\"Third\") {\nSystem(y,\"Y\")\n}";
        (PixelGraph Graph, MermaidDocument Document) actual = Draw(context, Init("\"c4ShapeInRow\":2,\"c4BoundaryInRow\":1,\"nextLinePaddingX\":-80", body), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        foreach (LayeredGraph.Item item in items) {
            if (item.Parent < 0)
                continue;
            LayeredGraph.Item parent = items[item.Parent];
            Assert.True(item.Left >= parent.Left && item.Right <= parent.Right);
            Assert.True(item.Top >= parent.Top && item.Bottom <= parent.Bottom);
        }
        Assert.Equal(items[0].Left, items[7].Left, 3);
        Assert.Equal(items[0].Left, items[9].Left, 3);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("-10000", -10000)]
    [InlineData("10000", 10000)]
    [InlineData("\"-25.5\"", -25.5f)]
    [InlineData("\"1e2\"", 100)]
    public void SignedLengths_AcceptNumbersAndNumericStrings(string value, float expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"nextLinePaddingX\":" + value, "C4Context\n" + Nodes));
        C4Configuration.C4Metrics actual = C4Configuration.C4Geometry(document);
        Assert.Equal(expected, actual.NextLinePadding);
        Assert.Equal(value, document.Text(actual.NextLinePaddingSpan).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("10001")]
    [InlineData("-10001")]
    public void InvalidIndents_WarnAtTheirEffectiveSourceAndRetainTheDefault(string value) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Draw(context, Init("\"nextLinePaddingX\":" + value, "C4Context\n" + Nodes), true);
        Diagnostic warning = Assert.Single(actual.Document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(value, actual.Document.Text(warning.Span).ToString());
        Assert.Equal(actual.Graph.Graph.Items[0].Left, actual.Graph.Graph.Items[4].Left, 3);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void IndentMerge_NullPreservesValueAndOriginalSource(string newline) {
        using var context = new MermaidParserContext();
        string source = ("---\nconfig:\n  c4:\n    nextLinePaddingX: -45\n---\n" + Init("\"nextLinePaddingX\":null", "C4Context\n" + Nodes)).Replace("\n", newline, StringComparison.Ordinal);
        (PixelGraph Graph, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.Equal(-45, actual.Graph.Graph.Items[4].Left - actual.Graph.Graph.Items[0].Left, 3);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void EscapedIndentKeys_KeepTheirValueAndSource() {
        using var context = new MermaidParserContext();
        string source = Init("\"nextLinePadding\\u0058\":\"-\\u0036\\u0030\"", "C4Context\n" + Nodes);
        (PixelGraph Graph, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.Equal(-60, actual.Graph.Graph.Items[4].Left - actual.Graph.Graph.Items[0].Left, 3);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void TypedIndentWritesAndUnconfiguredReads_DoNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\n" + Nodes);
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        for (int i = 0; i < 10; i++) {
            C4Configuration.C4Geometry(document);
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.C4NextLinePadding, "-25.5", true, new(12, 5));
        }
        Assert.Equal(0, Allocations.Measure(() => {
            for (int i = 0; i < 100; i++) {
                C4Configuration.C4Geometry(document);
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.C4NextLinePadding, "-25.5", true, new(12, 5));
            }
        }));
        Assert.Equal(-25.5f, settings[(int)ConfigurationNumbers.Key.C4NextLinePadding].Value);
    }

    [Fact]
    public void SelfRelationships_KeepTheConfiguredIndent() {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, MermaidDocument Document) actual = Draw(context, Init("\"nextLinePaddingX\":30", "C4Context\nSystem(a,\"A\")\nRel(a,a,\"Again\")"), true);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        Assert.Single(actual.Graph.Graph.Edges.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IndentedScenes_KeepRelationshipsAndSvgCpuContent(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"c4ShapeInRow\":2,\"nextLinePaddingX\":-60", "C4Context\n" + Nodes + "\nRel(a,e,\"Calls\")"));
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        Assert.Equal(6, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        foreach (string value in new[] { "A", "B", "C", "D", "E", "F", "Calls" })
            Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
        bool hasSystemFill = false;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i + 3 < pixels.Length; i += 4)
            hasSystemFill |= ((pixels[i] << 16) | (pixels[i + 1] << 8) | pixels[i + 2]) == C4Palette.Fill(modern, "system", false) && pixels[i + 3] == 255;
        Assert.True(hasSystemFill);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
