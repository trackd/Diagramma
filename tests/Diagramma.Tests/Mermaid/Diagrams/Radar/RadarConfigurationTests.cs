using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Radar;

[Collection(SerialImaging.Name)]
public sealed class RadarConfigurationTests {
    private const string Axes = "radar-beta\naxis a[\"Speed\"], b[\"Quality\"], c[\"Cost\"], d[\"Safety\"], e[\"Reach\"]";
    private const string Body = Axes + "\ncurve x[\"Current\"]{4,10,2,8,6}\nmin 0, max 10, ticks 5";
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string settings, string body = Body) => "%%{init: {\"radar\": {" + settings + "}}}%%\n" + body;
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "radar-factors.json")));
    private static (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) Arrange(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme });
        Assert.True(RadarLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelCommand[] circles = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeEllipse).ToArray();
        PixelCommand outer = circles.MaxBy(command => command.B.X);
        return (builder.Build(size.X, size.Y), builder, outer.A, outer.B.X);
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
    public void SourceFactors_MatchNativePreparationAndPreserveSyntax(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Snapshot(document);
            (float? AxisScale, float? LabelScale, float? Tension) factors = RadarConfiguration.RadarFactors(document);
            JsonElement expected = entry.GetProperty("expected");
            foreach (KeyValuePair<string, float?> pair in new Dictionary<string, float?> { ["axisScaleFactor"] = factors.AxisScale, ["axisLabelFactor"] = factors.LabelScale, ["curveTension"] = factors.Tension })
                Assert.Equal(expected.TryGetProperty(pair.Key, out JsonElement number) ? number.GetSingle() : null, pair.Value);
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
    private static Vector2[] Curve(PixelSceneBuilder builder) {
        PixelCommand path = builder.Commands.Last(command => command.Kind == PixelCommandKind.StrokePolygon && (command.Width == 2 || MathF.Abs(command.Width - RadarPaint.Stroke(2)) < 0.01f));
        return builder.Points.Skip(path.First).Take(path.Count).ToArray();
    }
    [Theory]
    [InlineData(0)]
    [InlineData(0.5f)]
    [InlineData(1.8f)]
    public void AxisScale_ChangesOnlySpokeLengthsRelativeToTheData(float scale) {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) baseline = Arrange(Body, theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) actual = Arrange(Init($"\"axisScaleFactor\":{scale.ToString(System.Globalization.CultureInfo.InvariantCulture)}"), theme);
            Assert.Equal(baseline.Radius, actual.Radius);
            PixelCommand[] lines = actual.Builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine && Vector2.Distance(command.A, actual.Center) < 0.01f).ToArray();
            Assert.Equal(5, lines.Length);
            Assert.All(lines, line => Assert.InRange(MathF.Abs(Vector2.Distance(line.A, line.B) - (actual.Radius * scale)), 0, 0.02f));
            Vector2[] original = Curve(baseline.Builder);
            Vector2[] changed = Curve(actual.Builder);
            Assert.Equal(original.Length, changed.Length);
            for (int i = 0; i < original.Length; i++)
                Assert.InRange(Vector2.Distance(original[i] - baseline.Center, changed[i] - actual.Center), 0, 0.001f);
        }
    }
    [Fact]
    public void LabelScale_MovesLabelsWithoutChangingTheCurveOrGraticule() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) near = Arrange(Init("\"axisLabelFactor\":0.8"), theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) far = Arrange(Init("\"axisLabelFactor\":1.4"), theme);
            GeometryLabel nearLabel = Assert.Single(near.Builder.Labels, label => label.Value == "Speed");
            GeometryLabel farLabel = Assert.Single(far.Builder.Labels, label => label.Value == "Speed");
            float first = Vector2.Distance(new(nearLabel.Left + (nearLabel.Width / 2), nearLabel.Y), near.Center);
            float second = Vector2.Distance(new(farLabel.Left + (farLabel.Width / 2), farLabel.Y), far.Center);
            Assert.Equal(near.Radius, far.Radius);
            Assert.InRange(MathF.Abs(second - first - (near.Radius * 0.6f)), 0, 0.02f);
            Vector2[] original = Curve(near.Builder);
            Vector2[] changed = Curve(far.Builder);
            for (int i = 0; i < original.Length; i++)
                Assert.InRange(Vector2.Distance(original[i] - near.Center, changed[i] - far.Center), 0, 0.001f);
        }
    }
    [Fact]
    public void CurveTension_ChangesTheActualCircularContour() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) flat = Arrange(Init("\"curveTension\":0"), theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) round = Arrange(Init("\"curveTension\":1"), theme);
            Vector2[] first = Curve(flat.Builder);
            Vector2[] second = Curve(round.Builder);
            const int steps = 32;
            Assert.Equal(5 * steps, first.Length);
            Assert.Equal(first.Length, second.Length);
            Vector2 a = (first[1] - first[0]) / flat.Radius, b = (first[steps] - first[0]) / flat.Radius;
            Assert.InRange(MathF.Abs((a.X * b.Y) - (a.Y * b.X)), 0, 0.00001f);
            Vector2 c = (second[1] - second[0]) / round.Radius, d = (second[steps] - second[0]) / round.Radius;
            Assert.True(MathF.Abs((c.X * d.Y) - (c.Y * d.X)) > 0.0001f);
            Assert.InRange(Vector2.Distance(first[0] - flat.Center, second[0] - round.Center), 0, 0.001f);
        }
    }
    [Fact]
    public void LongSpokes_KeepIntersectedLabelBackgroundsClear() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) baseline = Arrange(Body, theme);
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) actual = Arrange(Init("\"axisScaleFactor\":2"), theme);
            Assert.DoesNotContain(baseline.Builder.Commands, command => command.Kind == PixelCommandKind.FillRectangle && command.Ink.Rgb == PixelScene.Backdrop);
            PixelCommand[] masks = actual.Builder.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle && command.Ink.Rgb == PixelScene.Backdrop).ToArray();
            Assert.Equal(5, masks.Length);
            foreach (GeometryLabel label in actual.Builder.Labels.Where(label => new[] { "Speed", "Quality", "Cost", "Safety", "Reach" }.Contains(label.Value))) {
                Assert.Contains(masks, box => box.A.X < label.Left && box.B.X > label.Left + label.Width
                    && box.A.Y < label.Y - (label.LineHeight / 2) && box.B.Y > label.Y + (label.LineHeight / 2));
            }
        }
    }
    [Fact]
    public void PolygonGraticules_KeepStraightCurvesRegardlessOfTension() {
        foreach (DiagramTheme theme in Themes) {
            string body = Body + "\ngraticule polygon";
            using var context = new MermaidParserContext();
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            PixelScene first = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init("\"curveTension\":0", body), options));
            PixelScene second = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init("\"curveTension\":1", body), options));
            Assert.Equal(SvgEncoder.EncodeToString(first, new RasterOptions()), SvgEncoder.EncodeToString(second, new RasterOptions()));
        }
    }
    [Fact]
    public void AxesOnly_ApplyFactorsAndKeepAllLabelsInTheCanvas() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) actual = Arrange(Init("\"axisScaleFactor\":2,\"axisLabelFactor\":1.4", Axes), theme);
            PixelCommand[] lines = actual.Builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine).ToArray();
            Assert.Equal(5, lines.Length);
            Assert.All(lines, line => Assert.InRange(MathF.Abs(Vector2.Distance(line.A, line.B) - (actual.Radius * 2)), 0, 0.02f));
            (int Width, int Height) size = actual.Scene.GetSize();
            Assert.All(actual.Builder.Labels, label => {
                Assert.InRange(label.Left, 0, size.Width);
                Assert.InRange(label.Left + label.Width, 0, size.Width);
                Assert.InRange(label.Y - (label.LineHeight / 2), 0, size.Height);
                Assert.InRange(label.Y + (label.LineHeight / 2), 0, size.Height);
            });
        }
    }
    [Fact]
    public void AxesOnly_WithoutSourceSettings_HasFiveLabeledSpokes() {
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) actual = Arrange(Axes, theme);
            Assert.Equal(new[] { "Speed", "Quality", "Cost", "Safety", "Reach" }, actual.Scene.Parts.Select(part => part.Text));
            Assert.All(actual.Scene.Parts, part => Assert.NotNull(part.SourceSpan));
            Assert.Equal(5, actual.Builder.Commands.Count(command => command.Kind == PixelCommandKind.StrokeLine));
            Assert.Equal(5, actual.Builder.Commands.Count(command => command.Kind == PixelCommandKind.StrokeEllipse));
            foreach (string name in new[] { "Speed", "Quality", "Cost", "Safety", "Reach" })
                Assert.Single(actual.Builder.Labels, label => label.Value == name);
        }
    }
    public static TheoryData<string, string> InvalidValues {
        get {
            var data = new TheoryData<string, string>();
            foreach (string key in new[] { "axisScaleFactor", "axisLabelFactor", "curveTension" }) {
                foreach (string value in new[] { "-1", "1e999", "true", "\"2px\"", "{}", "[]" })
                    data.Add(key, value);
            }

            data.Add("curveTension", "1.001");
            data.Add("curveTension", "11");
            return data;
        }
    }
    [Theory]
    [InlineData("axisScaleFactor", "11")]
    [InlineData("axisLabelFactor", "25")]
    public void FactorsPastTen_AreHeldToTenWithAWarning(string key, string value) {
        // Mermaid 13 draws any factor of 0 or more; past 10 the drawing reaches past the largest raster, so it is held there.
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"" + key + "\":" + value));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string held = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Init("\"" + key + "\":10"), options), new RasterOptions());
            Assert.Equal(held, SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(OrNull.Arrange(document, options)), new RasterOptions()));
            // A drawing this large also warns that its raster is past the budget.
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.ValueOutOfRange);
            Assert.Contains(value, document.Text(warning.Span).ToString());
        }
    }
    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidFactors_WarnOnceAndRetainTheDefaultRender(string key, string value) {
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
    public void FactorBoundaries_AreAcceptedWithoutLargeRasterAllocation() {
        using var context = new MermaidParserContext();
        foreach (int value in new[] { 0, 10 }) {
            MermaidDocument document = context.ParseReused(Init($"\"axisScaleFactor\":{value},\"axisLabelFactor\":{value},\"curveTension\":1"));
            (float? AxisScale, float? LabelScale, float? Tension) factors = RadarConfiguration.RadarFactors(document);
            Assert.Equal(value, factors.AxisScale);
            Assert.Equal(value, factors.LabelScale);
            Assert.Equal(1, factors.Tension);
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }
    [Fact]
    public void ConfiguredExports_ContainCurvesAxesLabelsAndCpuInk() {
        using JsonDocument corpus = Corpus();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray().Where(entry => entry.GetProperty("id").GetString() != "polygon")) {
            foreach (DiagramTheme theme in Themes) {
                (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Center, float Radius) actual = Arrange(entry.GetProperty("source").GetString()!, theme);
                _ = XDocument.Parse(SvgEncoder.EncodeToString(actual.Scene, new RasterOptions()));
                var raster = new RgbaRaster();
                actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.InRange(raster.Width, 1, 8192);
                Assert.InRange(raster.Height, 1, 8192);
                Assert.All(actual.Builder.Points, point => {
                    Assert.InRange(point.X, -0.01f, raster.Width + 0.01f);
                    Assert.InRange(point.Y, -0.01f, raster.Height + 0.01f);
                });
                Assert.All(actual.Builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine), line => {
                    Assert.InRange(line.B.X, -0.01f, raster.Width + 0.01f);
                    Assert.InRange(line.B.Y, -0.01f, raster.Height + 0.01f);
                });
                foreach (string word in new[] { "Speed", "Quality", "Cost", "Safety", "Reach" })
                    Assert.Contains(actual.Builder.Labels, label => label.Value == word);
                ReadOnlySpan<byte> pixels = raster.Pixels.Span;
                bool ink = false;
                for (int i = 4; i < pixels.Length && !ink; i += 4)
                    ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
                Assert.True(ink);
            }
        }
    }
}
