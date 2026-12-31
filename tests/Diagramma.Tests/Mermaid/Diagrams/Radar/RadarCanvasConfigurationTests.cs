using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Radar;

[Collection(SerialImaging.Name)]
public sealed class RadarCanvasConfigurationTests {
    private const string Axes = "radar-beta\naxis a[\"Speed\"], b[\"Quality\"], c[\"Cost\"], d[\"Safety\"], e[\"Reach\"]";
    private const string Body = Axes + "\ncurve x[\"Current\"]{4,10,2,8,6}\nmin 0, max 10, ticks 5";
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string settings, string body = Body) => "%%{init: {\"radar\": {" + settings + "}}}%%\n" + body;
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "radar-canvas.json")));
    private static (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) Arrange(string source, DiagramTheme theme, string? caption = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme });
        Assert.True(RadarLayout.Arrange(document, options, caption, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelCommand outer = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeEllipse).MaxBy(command => command.B.X);
        return (builder.Build(size.X, size.Y), builder, size, outer.A, outer.B.X);
    }
    public static TheoryData<string, bool> ReferenceCases {
        get {
            var result = new TheoryData<string, bool>();
            using JsonDocument corpus = Corpus();
            foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
                foreach (bool crlf in new[] { false, true })
                    result.Add(entry.GetProperty("id").GetString()!, crlf);
            }

            return result;
        }
    }
    [Theory]
    [MemberData(nameof(ReferenceCases))]
    public void SourceCanvas_MatchesNativeValuesAndPreservesSyntax(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Snapshot(document);
            RadarCanvas? canvas = RadarConfiguration.RadarCanvas(document);
            JsonElement expected = entry.GetProperty("expected");
            if (expected.ValueKind == JsonValueKind.Null) {
                Assert.Null(canvas);
            }
            else {
                Assert.True(canvas.HasValue);
                foreach (KeyValuePair<string, float> pair in new Dictionary<string, float> { ["width"] = canvas.Value.Width, ["height"] = canvas.Value.Height, ["marginTop"] = canvas.Value.Top, ["marginRight"] = canvas.Value.Right, ["marginBottom"] = canvas.Value.Bottom, ["marginLeft"] = canvas.Value.Left })
                    Assert.Equal(expected.GetProperty(pair.Key).GetSingle(), pair.Value);
            }
            Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Snapshot(document));
        }
    }
    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
    [Theory]
    [InlineData(320, 320, 160)]
    [InlineData(800, 240, 120)]
    [InlineData(240, 800, 120)]
    public void PlotDimensions_ControlTheActualRadiusInsteadOfTheWholeCanvas(int width, int height, int radius) {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) actual = Arrange(Init($"\"width\":{width},\"height\":{height},\"marginTop\":150,\"marginRight\":150,\"marginBottom\":150,\"marginLeft\":150", Body + "\nshowLegend false"), theme);
            Assert.Equal(radius, actual.Radius);
            Assert.Equal(new Vector2((width / 2f) + 150, (height / 2f) + 150), actual.Center);
            Assert.Equal(new Vector2(width + 300, height + 300), actual.Size);
        }
    }
    [Fact]
    public void ModernAxesOnly_UseTheSameDefaultPlotRadiusAsCurves() {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) empty = Arrange(Axes, DiagramTheme.Default);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) populated = Arrange(Body, DiagramTheme.Default);
        Assert.Equal(300, empty.Radius);
        Assert.Equal(populated.Radius, empty.Radius);
        Assert.Equal(populated.Center, empty.Center);
        Assert.Equal(5, empty.Builder.Commands.Count(command => command.Kind == PixelCommandKind.FillEllipse));
        Assert.Equal(new[] { "Cost", "Quality", "Reach", "Safety", "Speed" }, empty.Builder.Labels.Select(label => label.Value).Order(StringComparer.Ordinal).ToArray());
    }
    [Theory]
    [InlineData("marginTop", 0, 40)]
    [InlineData("marginRight", 0, 0)]
    [InlineData("marginBottom", 0, 0)]
    [InlineData("marginLeft", 40, 0)]
    public void IndependentMargins_MoveOnlyTheirOwnOriginAndCanvasEdge(string key, float x, float y) {
        const string settings = "\"width\":320,\"height\":320,\"marginTop\":150,\"marginRight\":150,\"marginBottom\":150,\"marginLeft\":150";
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) baseline = Arrange(Init(settings, Body + "\nshowLegend false"), theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) actual = Arrange(Init(settings + ",\"" + key + "\":190", Body + "\nshowLegend false"), theme);
            Assert.Equal(baseline.Radius, actual.Radius);
            Assert.Equal(new Vector2(x, y), actual.Center - baseline.Center);
            Assert.Equal(key is "marginLeft" or "marginRight" ? new Vector2(40, 0) : new Vector2(0, 40), actual.Size - baseline.Size);
            Assert.Equal(baseline.Builder.Points.Count, actual.Builder.Points.Count);
            for (int i = 0; i < actual.Builder.Points.Count; i++)
                Assert.InRange(Vector2.Distance(actual.Builder.Points[i] - actual.Center, baseline.Builder.Points[i] - baseline.Center), 0, 0.002f);
        }
    }
    [Fact]
    public void AxesOnlyAndCurves_UseTheSameAuthoredPlotAndMargins() {
        foreach (DiagramTheme theme in Themes) {
            const string settings = "\"width\":400,\"height\":200,\"marginTop\":150,\"marginRight\":150,\"marginBottom\":150,\"marginLeft\":150";
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) axes = Arrange(Init(settings, Axes), theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) curves = Arrange(Init(settings, Body + "\nshowLegend false"), theme);
            Assert.Equal(curves.Radius, axes.Radius);
            Assert.Equal(curves.Center, axes.Center);
            Assert.Equal(curves.Size, axes.Size);
        }
    }
    public static TheoryData<string, string> InvalidValues {
        get {
            var result = new TheoryData<string, string>();
            foreach (string key in new[] { "width", "height", "marginTop", "marginRight", "marginBottom", "marginLeft" }) {
                foreach (string value in new[] { "-1", "true", "false", "\"wide\"", "\"NaN\"", "\"Infinity\"", "[]", "{}", "\"\"" })
                    result.Add(key, value);
            }

            result.Add("width", "0");
            result.Add("height", "0");
            return result;
        }
    }
    [Theory]
    [InlineData("width")]
    [InlineData("marginBottom")]
    public void CanvasPastTheLargestRaster_IsHeldToItWithAWarning(string key) {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"" + key + "\":20000"));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string held = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Init("\"" + key + "\":16384"), options), new RasterOptions());
            Assert.Equal(held, SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(OrNull.Arrange(document, options)), new RasterOptions()));
            // A drawing this large also warns that its raster is past the budget.
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.ValueOutOfRange);
            Assert.Contains("20000", document.Text(warning.Span).ToString());
        }
    }
    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidCanvas_WarnsOnceAndRetainsTheAppearanceDefault(string key, string value) {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"" + key + "\":" + value));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string baseline = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Body, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(baseline, SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Fact]
    public void AxesOnlyCanvas_AnchorsLabelsAsMermaid13() {
        // layout.ts: each label is anchored radius · 1.05 + 4 out along its spoke; it starts there on the right, ends there
        // on the left and is centred on it at the top and bottom; it hangs from it below the centre and stands on it above.
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) actual = Arrange(Init("\"width\":400,\"height\":200", Axes), theme);
            string[] names = ["Speed", "Quality", "Cost", "Safety", "Reach"];
            for (int i = 0; i < names.Length; i++) {
                GeometryLabel label = Assert.Single(actual.Builder.Labels, label => label.Value == names[i]);
                float angle = (MathF.Tau * i / names.Length) - (MathF.PI / 2);
                Vector2 anchor = actual.Center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * ((actual.Radius * 1.05f) + 4));
                float x = MathF.Cos(angle) switch { > 0.01f => label.Left, < -0.01f => label.Left + label.Width, _ => label.Left + (label.Width / 2) };
                float ascent = label.FontSize * 0.905f, top = label.Y - (label.LineHeight / 2);
                float y = MathF.Sin(angle) switch { > 0.01f => top, < -0.01f => top + ascent, _ => label.Y };
                Assert.InRange(Vector2.Distance(new Vector2(x, y), anchor), 0, 0.01f);
            }
        }
    }
    [Theory]
    [MemberData(nameof(ReferenceCases))]
    public void SourceCanvas_DrawsMermaid13sViewBox(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        float[] box = entry.GetProperty("viewBox").EnumerateArray().Select(value => value.GetSingle()).ToArray();
        JsonElement spoke = entry.GetProperty("axes")[0].GetProperty("center");
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) actual = Arrange(source, theme);
            // Mermaid 13 writes its view box rounded to the pixel; the drawing is the same union of what is drawn.
            Assert.InRange(MathF.Abs(actual.Size.X - box[2]), 0, 1);
            Assert.InRange(MathF.Abs(actual.Size.Y - box[3]), 0, 1);
            Assert.InRange(Vector2.Distance(actual.Center, new Vector2(spoke[0].GetSingle() - box[0], spoke[1].GetSingle() - box[1])), 0, 1);
        }
    }
    [Fact]
    public void PlotSizing_PreservesTheNormalizedDataContourAndPeak() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) small = Arrange(Init("\"width\":320,\"height\":320"), theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) large = Arrange(Init("\"width\":600,\"height\":600"), theme);
            PixelCommand first = small.Builder.Commands.Last(command => command.Kind == PixelCommandKind.StrokePolygon && (command.Width == 2 || MathF.Abs(command.Width - RadarPaint.Stroke(2)) < 0.01f));
            PixelCommand second = large.Builder.Commands.Last(command => command.Kind == PixelCommandKind.StrokePolygon && (command.Width == 2 || MathF.Abs(command.Width - RadarPaint.Stroke(2)) < 0.01f));
            Assert.Equal(first.Count, second.Count);
            Vector2[] points = small.Builder.Points.Skip(first.First).Take(first.Count).Select(point => (point - small.Center) / small.Radius).ToArray();
            for (int i = 0; i < first.Count; i++)
                Assert.InRange(Vector2.Distance(points[i], (large.Builder.Points[second.First + i] - large.Center) / large.Radius), 0, 0.001f);
            float angle = (-MathF.PI / 2) + (MathF.Tau / 5);
            Assert.Contains(points, point => Vector2.Distance(point, new Vector2(MathF.Cos(angle), MathF.Sin(angle))) < 0.001f);
        }
    }
    [Fact]
    public void MaximumCanvasMetrics_AreAcceptedWithoutAllocatingTheRaster() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"width\":10000,\"height\":10000,\"marginLeft\":10000"));
        RadarCanvas? canvas = RadarConfiguration.RadarCanvas(document);
        Assert.Equal(10000, canvas!.Value.Width);
        Assert.Equal(10000, canvas.Value.Height);
        Assert.Equal(10000, canvas.Value.Left);
        Assert.Empty(document.Diagnostics.ToArray());
    }
    [Fact]
    public void TinyPlots_KeepReadableLabelsAndBothKindsOfGeometry() {
        foreach (DiagramTheme theme in Themes) {
            foreach (string body in new[] { Axes, Body }) {
                (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) actual = Arrange(Init("\"width\":1,\"height\":1,\"marginTop\":0,\"marginRight\":0,\"marginBottom\":0,\"marginLeft\":0", body), theme);
                // A one-pixel plot is what the source asks for, as in Mermaid 13; its labels keep their size around it.
                Assert.Equal(0.5f, actual.Radius);
                Assert.True(actual.Size.X > 64);
                Assert.True(actual.Size.Y > 32);
                foreach (string text in new[] { "Speed", "Quality", "Cost", "Safety", "Reach" })
                    Assert.Contains(actual.Builder.Labels, label => label.Value == text);
                Assert.All(actual.Builder.Labels, label => {
                    Assert.InRange(label.Left, 0, actual.Size.X);
                    Assert.InRange(label.Left + label.Width, 0, actual.Size.X);
                    Assert.InRange(label.Y - (label.LineHeight / 2), -0.01f, actual.Size.Y);
                    Assert.InRange(label.Y + (label.LineHeight / 2), 0, actual.Size.Y + 0.01f);
                });
            }
        }
    }
    [Fact]
    public void CaptionsAndLegends_StayInsideTheCanvasWithExtendedCurves() {
        foreach (DiagramTheme theme in Themes) {
            foreach (string body in new[] { Axes, Body.Replace("Current", "Current delivery capability with a long legend", StringComparison.Ordinal) }) {
                const string heading = "Delivery capabilities\nAcross multiple departments";
                (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) actual = Arrange(Init("\"width\":240,\"height\":200,\"marginTop\":0,\"marginLeft\":0,\"axisScaleFactor\":2,\"axisLabelFactor\":1.8,\"curveTension\":1", body), theme, heading);
                Assert.Contains(actual.Builder.Labels, label => label.Value == "Delivery capabilities");
                Assert.Contains(actual.Builder.Labels, label => label.Value == "Across multiple departments");
                Assert.All(actual.Builder.Points, point => {
                    Assert.InRange(point.X, -0.01f, actual.Size.X + 0.01f);
                    Assert.InRange(point.Y, -0.01f, actual.Size.Y + 0.01f);
                });
                Assert.All(actual.Builder.Labels, label => {
                    Assert.InRange(label.Left, -0.01f, actual.Size.X);
                    Assert.InRange(label.Left + label.Width, 0, actual.Size.X + 0.01f);
                    Assert.InRange(label.Y - (label.LineHeight / 2), -0.01f, actual.Size.Y);
                    Assert.InRange(label.Y + (label.LineHeight / 2), 0, actual.Size.Y + 0.01f);
                });
            }
        }
    }
    [Fact]
    public void ConfiguredCanvasExports_ContainLabelsCurvesAndCpuInk() {
        using JsonDocument corpus = Corpus();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            foreach (DiagramTheme theme in Themes) {
                (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) actual = Arrange(entry.GetProperty("source").GetString()!, theme);
                _ = XDocument.Parse(SvgEncoder.EncodeToString(actual.Scene, new RasterOptions()));
                var raster = new RgbaRaster();
                actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.InRange(raster.Width, 1, 8192);
                Assert.InRange(raster.Height, 1, 8192);
                ReadOnlySpan<byte> pixels = raster.Pixels.Span;
                bool ink = false;
                for (int i = 4; i < pixels.Length && !ink; i += 4)
                    ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
                Assert.True(ink);
                Assert.Equal(5, actual.Builder.Labels.Count(label => new[] { "Speed", "Quality", "Cost", "Safety", "Reach" }.Contains(label.Value)));
            }
        }
    }

    [Theory]
    [InlineData("radar-beta", 5)]
    [InlineData("radar-beta\nticks 3", 3)]
    public void RadarWithoutAxes_DrawsItsRings(string source, int rings) {
        // Mermaid 13.0.0 draws the graticule on the full 700 px canvas.
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size, Vector2 Center, float Radius) actual = Arrange(source, theme);
            Assert.Equal(new Vector2(700), actual.Size);
            Assert.Equal(rings, actual.Builder.Commands.Count(command => command.Kind == PixelCommandKind.StrokeEllipse));
        }
    }

    /// <summary>An axis label with an emoji, which a reader's own font may draw wider than it is measured, is held at its middle as in Mermaid 13.</summary>
    [Fact]
    public void AnAxisLabelWithAnEmoji_IsAnchoredInTheMiddle() {
        GeometryLabel[] labels = [.. Arrange("radar-beta\naxis a[\"Billing\"], b[\"\U0001F469 family\"], c[\"Cache\"]\ncurve d{1,2,3}", DiagramTheme.Default, null).Builder.Labels];
        Assert.Equal(GeometryAnchor.Middle, Assert.Single(labels, label => label.Value.EndsWith("family", StringComparison.Ordinal)).Anchor);
        Assert.Equal(GeometryAnchor.Start, Assert.Single(labels, label => label.Value == "Cache").Anchor);
    }
}
