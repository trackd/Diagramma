using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams.Ishikawa;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.Ishikawa;

[Collection(SerialImaging.Name)]
public sealed class IshikawaConfigurationTests {
    private const string Body = "ishikawa-beta\nSlow delivery\n  People\n    Training\n    Capacity\n  Process\n    Review";
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string value) => "%%{init: {\"ishikawa\": {\"diagramPadding\":" + value + "}}}%%\n" + Body;
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "ishikawa-padding.json")));
    private static (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) Lower(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme });
        Assert.True(IshikawaLowering.Lower(document, options, null, out var builder, out var size));
        Assert.Empty(document.Diagnostics.ToArray());
        return (builder.Build(size.X, size.Y), builder, size);
    }
    public static TheoryData<string, bool> ReferenceCases {
        get {
            var result = new TheoryData<string, bool>();
            using var corpus = Corpus();
            foreach (var entry in corpus.RootElement.GetProperty("cases").EnumerateArray())
                foreach (bool crlf in new[] { false, true })
                    result.Add(entry.GetProperty("id").GetString()!, crlf);
            return result;
        }
    }
    [Theory]
    [MemberData(nameof(ReferenceCases))]
    public void SourcePadding_MatchesNativePreparationAndPreservesSyntax(string id, bool crlf) {
        using var corpus = Corpus();
        var entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (var theme in Themes) {
            using var context = new MermaidParserContext();
            var document = context.Parse(source);
            var before = Snapshot(document);
            var expected = entry.GetProperty("expected");
            Assert.Equal(expected.ValueKind == JsonValueKind.Null ? (float?)null : expected.GetSingle(), IshikawaConfiguration.IshikawaPadding(document));
            Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Snapshot(document));
        }
    }
    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (var node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
    [Theory]
    [InlineData(0, 32)]
    [InlineData(5, 64)]
    [InlineData(12.5f, 20)]
    public void Padding_TranslatesEveryShapeAndLabelWithoutChangingTheirSizes(float first, float second) {
        foreach (var theme in Themes) {
            var a = Lower(Init(first.ToString(System.Globalization.CultureInfo.InvariantCulture)), theme);
            var b = Lower(Init(second.ToString(System.Globalization.CultureInfo.InvariantCulture)), theme);
            float delta = second - first;
            Assert.InRange(Vector2.Distance(b.Size - a.Size, new Vector2(delta * 2)), 0, 0.002f);
            Assert.Equal(a.Builder.Points.Count, b.Builder.Points.Count);
            for (int i = 0; i < a.Builder.Points.Count; i++)
                Assert.InRange(Vector2.Distance(b.Builder.Points[i] - a.Builder.Points[i], new Vector2(delta)), 0, 0.002f);
            Assert.Equal(a.Builder.Labels.Count, b.Builder.Labels.Count);
            for (int i = 0; i < a.Builder.Labels.Count; i++) {
                var x = a.Builder.Labels[i];
                var y = b.Builder.Labels[i];
                Assert.Equal(x.Value, y.Value);
                Assert.Equal(x.Width, y.Width);
                Assert.InRange(MathF.Abs(y.Left - x.Left - delta), 0, 0.002f);
                Assert.InRange(MathF.Abs(y.Y - x.Y - delta), 0, 0.002f);
            }
        }
    }
    [Theory]
    [InlineData("-1")]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("\"wide\"")]
    [InlineData("\"NaN\"")]
    [InlineData("\"Infinity\"")]
    [InlineData("10001")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void InvalidPadding_WarnsOnceAndKeepsTheAppearanceDefault(string value) {
        foreach (var theme in Themes) {
            using var context = new MermaidParserContext();
            var document = context.Parse(Init(value));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string baseline = FlatSvg.EncodeToString(MermaidDiagram.Arrange(Body, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
                Assert.Equal(baseline, FlatSvg.EncodeToString(scene, new RasterOptions()));
                var warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Fact]
    public void ZeroPadding_ContainsStrokePointsAndAllNestedLabels() {
        foreach (var theme in Themes) {
            var actual = Lower(Init("0"), theme);
            Assert.All(actual.Builder.Points, point => {
                Assert.InRange(point.X, 0.79f, actual.Size.X - 0.79f);
                Assert.InRange(point.Y, 0.79f, actual.Size.Y - 0.79f);
            });
            foreach (string word in new[] { "People", "Training", "Capacity", "Process", "Review" })
                Assert.Contains(actual.Builder.Labels, label => label.Value == word);
        }
    }
    [Fact]
    public void ConfiguredExports_KeepTitlesNestedCausesAndCpuInk() {
        using var corpus = Corpus();
        foreach (var entry in corpus.RootElement.GetProperty("cases").EnumerateArray())
            foreach (var theme in Themes) {
                string source = entry.GetProperty("source").GetString()!;
                var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }));
                string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
                _ = XDocument.Parse(svg);
                Assert.Contains(entry.GetProperty("id").GetString() == "effect-only" ? "Single effect" : "Slow delivery", svg);
                if (entry.GetProperty("id").GetString() == "caption")
                    Assert.Contains("Delivery analysis", svg);
                var raster = new RgbaRaster();
                scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.InRange(raster.Width, 1, 8192);
                Assert.InRange(raster.Height, 1, 8192);
                var pixels = raster.Pixels.Span;
                bool ink = false;
                for (int i = 4; i < pixels.Length && !ink; i += 4)
                    ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
                Assert.True(ink);
            }
    }

    [Fact]
    public void SubCauses_EndAtTheirBoneAndTheSpineAtTheLeftmostLabel() {
        // 13.0.0 layout/layout.ts `placeLabel` and `spineX`, render/render.ts `endAligned`; strokes are 2 px, a sub-cause's 1 px.
        const string source = "ishikawa\n Outage\n  Process\n   Shutter speed too slow\n   Lens\n    Dirty\n  People\n   Tools\n    Old";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XDocument svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        XElement[] texts = svg.Descendants(ns + "text").ToArray(), lines = svg.Descendants(ns + "line").ToArray();
        XElement Text(string value) => Assert.Single(texts, text => text.Value == value);
        Assert.Equal(["2", "2", "1", "1", "1", "2", "1", "1"], lines.Select(line => line.Attribute("stroke-width")!.Value));
        Assert.Equal("end", Text("slow").Attribute("text-anchor")!.Value);
        Assert.Equal(Text("Shutter speed too").Attribute("x")!.Value, Text("slow").Attribute("x")!.Value);
        // The text over a bone that goes up has its baseline at the bone's end, the text under one that goes down its top.
        Assert.Contains(lines, line => MathF.Abs(Number(line, "x2") - Number(Text("Dirty"), "x")) < 0.02f && Number(line, "y2") - Number(Text("Dirty"), "y") is > 4 and < 5);
        Assert.Contains(lines, line => MathF.Abs(Number(line, "x2") - Number(Text("Old"), "x")) < 0.02f && Number(line, "y2") - Number(Text("Old"), "y") is > -8.1f and < -8);
        // The box of the leftmost cause is 20 px wider than its label on each side; the spine stops at the label.
        scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("ishikawa\n P\n  Alone", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(41, Number(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(ns + "line").First(), "x1"), 0.01f);
    }
}
