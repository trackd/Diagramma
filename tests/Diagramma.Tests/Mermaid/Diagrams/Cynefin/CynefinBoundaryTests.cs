using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Cynefin;

[Collection(SerialImaging.Name)]
public sealed partial class CynefinBoundaryTests {
    [GeneratedRegex(@"-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex NumberPattern();
    private const string Empty = "cynefin-beta\ncomplex\ncomplicated\nclear\nchaotic\nconfusion";
    private const string Body = "cynefin-beta\ntitle Decisions\ncomplex \"Experiment\"\ncomplicated \"Analyze\"\nclear \"Routine\"\nchaotic \"Act\"\nconfusion \"Investigate\"\ncomplex --> complicated: \"Learn\"";
    private static string Init(string settings, string body = Empty) => "%%{init: {\"cynefin\": {" + settings + "}}}%%\n" + body;
    private static (PixelScene Scene, PixelSceneBuilder Builder, string Svg) Arrange(string source, bool modern, int warnings = 0, float? fontSize = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        if (fontSize.HasValue)
            options = options with { Font = options.Font with { Size = fontSize.Value } };
        Assert.True(CynefinLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Equal(warnings, document.Diagnostics.Length);
        Assert.All(document.Diagnostics.ToArray(), warning => Assert.Equal(DiagnosticCode.NotRendered, warning.Code));
        PixelScene scene = builder.Build(size.X, size.Y);
        return (scene, builder, SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }
    // Every theme draws the boundaries dashed (Mermaid 13's one cynefin layout).
    private static XElement[] Paths(string svg, bool _) => XDocument.Parse(svg).Descendants().Where(element => element.Name.LocalName == "path" && (element.Attribute("stroke-dasharray") is not null)).ToArray();
    private static Vector2[] Points(XElement path) {
        string data = path.Attribute("d")!.Value;
        Assert.DoesNotContain("NaN", data, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Infinity", data, StringComparison.OrdinalIgnoreCase);
        float[] values = NumberPattern().Matches(data).Select(match => float.Parse(match.Value, CultureInfo.InvariantCulture)).ToArray();
        Assert.True(values.Length >= 4, "Expected numeric SVG boundary coordinates.");
        Assert.Equal(0, values.Length % 2);
        return Enumerable.Range(0, values.Length / 2).Select(index => new Vector2(values[index * 2], values[(index * 2) + 1])).ToArray();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroAmplitude_PaintsStraightDomainBoundariesIndependentOfSeed(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) first = Arrange(Init("\"boundaryAmplitude\":0,\"seed\":42"), modern);
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) second = Arrange(Init("\"boundaryAmplitude\":0,\"seed\":99"), modern);
        Assert.Equal(first.Svg, second.Svg);
        XElement[] paths = Paths(first.Svg, modern);
        Assert.NotEmpty(paths);
        foreach (XElement path in paths) {
            Vector2[] points = Points(path);
            Assert.True(points.All(point => MathF.Abs(point.X - points[0].X) < 0.01f) || points.All(point => MathF.Abs(point.Y - points[0].Y) < 0.01f));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonzeroSeeds_RepeatTheirWavesAndChangeNoDomainOrLabelPlacement(bool modern) {
        string source = Init("\"boundaryAmplitude\":20,\"seed\":42", Body);
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) first = Arrange(source, modern);
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) repeated = Arrange(source, modern);
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) other = Arrange(Init("\"boundaryAmplitude\":20,\"seed\":43", Body), modern);
        Assert.Equal(first.Svg, repeated.Svg);
        Assert.NotEqual(first.Svg, other.Svg);
        Assert.Equal(first.Scene.Parts, other.Scene.Parts);
        Assert.Equal(first.Builder.Labels, other.Builder.Labels);
        for (int i = 0; i < first.Scene.Parts.Count; i++)
            Assert.Equal(first.Scene.PartBounds(i), other.Scene.PartBounds(i));
        Assert.Contains(Paths(first.Svg, modern), path => {
            Vector2[] points = Points(path);
            return points.Any(point => MathF.Abs(point.X - points[0].X) > 0.01f) && points.Any(point => MathF.Abs(point.Y - points[0].Y) > 0.01f);
        });
    }

    [Theory]
    [InlineData("-1", 0, true)]
    [InlineData("0", 0, false)]
    [InlineData("0.1", 0.1f, false)]
    [InlineData("20", 20, false)]
    [InlineData("50", 50, false)]
    [InlineData("50.0001", 50, true)]
    [InlineData("51", 50, true)]
    [InlineData("1e1000", 50, true)]
    [InlineData("-1e1000", 0, true)]
    public void AmplitudeValues_ClampToTheNativeRangeWithSourceWarnings(string value, float expected, bool warning) {
        string source = Init("\"boundaryAmplitude\":" + value);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(expected, CynefinConfiguration.CynefinBoundaries(document).Amplitude);
        Assert.Equal(warning ? 1 : 0, document.Diagnostics.Length);
        if (warning) {
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
            Assert.Equal(value, source[diagnostic.Span.Start..diagnostic.Span.End]);
        }
    }

    [Theory]
    [InlineData("0", 0d)]
    [InlineData("42", 42d)]
    [InlineData("-1", -1d)]
    [InlineData("1.5", 1.5d)]
    [InlineData("-1.5", -1.5d)]
    [InlineData("4294967297", 4294967297d)]
    [InlineData("1e20", 1e20)]
    [InlineData("1e308", 1e308)]
    public void FiniteSeeds_RetainTheirNumericValueUntilTheRandomMixingStep(string value, double expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"seed\":" + value));
        Assert.Equal(expected, CynefinConfiguration.CynefinBoundaries(document).Seed);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("1", "4294967297")]
    [InlineData("-1", "4294967295")]
    [InlineData("1.5", "1")]
    [InlineData("-1.5", "-2")]
    public void SeedWrapping_MatchesNativeIntegerAndFractionalEquivalence(string first, string equivalent) {
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) expected = Arrange(Init("\"boundaryAmplitude\":20,\"seed\":" + first), true);
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) actual = Arrange(Init("\"boundaryAmplitude\":20,\"seed\":" + equivalent), true);
        Assert.Equal(expected.Svg, actual.Svg);
    }

    [Theory]
    [InlineData("negative", "-1", "0")]
    [InlineData("over-range", "51", "50")]
    [InlineData("overflow", "1e1000", "50")]
    public void ClampedAmplitude_PaintsTheSameCurveAsItsLimit(string id, string value, string limit) {
        Assert.NotEmpty(id);
        foreach (bool modern in new[] { false, true }) {
            (PixelScene Scene, PixelSceneBuilder Builder, string Svg) actual = Arrange(Init("\"boundaryAmplitude\":" + value + ",\"seed\":42"), modern, warnings: 1);
            (PixelScene Scene, PixelSceneBuilder Builder, string Svg) expected = Arrange(Init("\"boundaryAmplitude\":" + limit + ",\"seed\":42"), modern);
            Assert.Equal(expected.Svg, actual.Svg);
        }
    }

    [Theory]
    [InlineData("string", "\"20\"")]
    [InlineData("boolean", "true")]
    [InlineData("list", "[]")]
    [InlineData("map", "{}")]
    public void InvalidTypes_WarnOncePerSettingAndLeaveTheAppearanceDefault(string id, string value) {
        Assert.NotEmpty(id);
        foreach (bool modern in new[] { false, true }) {
            string source = Init("\"boundaryAmplitude\":" + value + ",\"seed\":" + value);
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
            string baseline = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Empty, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(baseline, SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Diagnostic[] warnings = document.Diagnostics.ToArray();
                Assert.Equal(2, warnings.Length);
                Assert.All(warnings, warning => {
                    Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                    Assert.Equal(value, source[warning.Span.Start..warning.Span.End]);
                });
            }
        }
    }

    [Fact]
    public void InfiniteSeed_FallsBackWhileAnIndependentAmplitudeRemainsEffective() {
        string source = Init("\"boundaryAmplitude\":20,\"seed\":1e1000");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        (float? Amplitude, double? Seed) settings = CynefinConfiguration.CynefinBoundaries(document);
        Assert.Equal(20, settings.Amplitude);
        Assert.Null(settings.Seed);
        Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(Arrange(Init("\"boundaryAmplitude\":20,\"seed\":0"), true).Svg, Arrange(source, true, warnings: 1).Svg);
    }

    // Mermaid 13.0.0's fold for these settings, one pixel in (boundaries.ts, random.ts): `M403.04,0C406.49,42.86 398.49,42.86 401.95,85.71`
    // and `M406.9,0C444.9,42.86 342.74,42.86 380.74,85.71`.
    [Theory]
    [InlineData("\"seed\":5,\"padding\":0", "M404.04,1 C407.49,43.86 399.49,43.86 402.95,86.71 ")]
    [InlineData("\"seed\":112,\"padding\":0,\"boundaryAmplitude\":30", "M407.9,1 C445.9,43.86 343.74,43.86 381.74,86.71 ")]
    public void Seeds_DrawMermaid13sWaves(string settings, string fold) => Assert.StartsWith(fold, Paths(Arrange(Init(settings), true).Svg, true)[0].Attribute("d")!.Value, StringComparison.Ordinal);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedScenes_UseAStableAutomaticSeedWithoutAnSvgElementIdentity(bool modern) => Assert.Equal(Arrange(Empty, modern).Svg, Arrange(Init("\"seed\":0"), modern).Svg);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MaximumAmplitude_StaysInsideATinyPaddedCanvasAndKeepsDomainIdentities(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) actual = Arrange(Init("\"width\":80,\"height\":60,\"padding\":0,\"boundaryAmplitude\":50,\"seed\":42"), modern);
        XElement root = XDocument.Parse(actual.Svg).Root!;
        float width = float.Parse(root.Attribute("width")!.Value, CultureInfo.InvariantCulture);
        float height = float.Parse(root.Attribute("height")!.Value, CultureInfo.InvariantCulture);
        foreach (XElement path in Paths(actual.Svg, modern)) {
            foreach (Vector2 point in Points(path)) {
                Assert.InRange(point.X, 0, width);
                Assert.InRange(point.Y, 0, height);
            }
        }

        Assert.Equal(new[] { "complex", "complicated", "clear", "chaotic", "confusion" }, actual.Scene.Parts.Select(part => part.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfiguredWavePixels_AreRepeatableAndDifferBetweenDistinctSeeds(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) first = Arrange(Init("\"boundaryAmplitude\":20,\"seed\":42"), modern);
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) repeated = Arrange(Init("\"boundaryAmplitude\":20,\"seed\":42"), modern);
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) different = Arrange(Init("\"boundaryAmplitude\":20,\"seed\":43"), modern);
        var raster = new RgbaRaster();
        first.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        byte[] expected = raster.Pixels.ToArray();
        repeated.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(expected.AsSpan().SequenceEqual(raster.Pixels.Span));
        different.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.False(expected.AsSpan().SequenceEqual(raster.Pixels.Span));
    }

    [Fact]
    public void AuthoredAmplitude_UsesPixelsIndependentlyOfTheHostFontSize() {
        string source = Init("\"width\":1600,\"height\":1000,\"boundaryAmplitude\":20,\"seed\":42");
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) small = Arrange(source, false, fontSize: 16);
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) large = Arrange(source, false, fontSize: 32);
        static float Deviation((PixelScene Scene, PixelSceneBuilder Builder, string Svg) actual) {
            (Vector2 Min, Vector2 Max) center = actual.Scene.PartBounds(4);
            float middle = (center.Min.Y + center.Max.Y) / 2;
            return Points(Paths(actual.Svg, false)[0]).Max(point => MathF.Abs(point.Y - middle));
        }
        Assert.Equal(Deviation(small), Deviation(large), 2);
        Assert.NotEqual(small.Builder.Labels[0].FontSize, large.Builder.Labels[0].FontSize);
    }

    [Theory]
    [InlineData(false, "1e308")]
    [InlineData(false, "-1e308")]
    [InlineData(true, "1e308")]
    [InlineData(true, "-1e308")]
    public void HugeFiniteSeeds_ProduceFiniteBoundaryGeometry(bool modern, string seed) {
        (PixelScene Scene, PixelSceneBuilder Builder, string Svg) actual = Arrange(Init("\"boundaryAmplitude\":20,\"seed\":" + seed), modern);
        XElement[] paths = Paths(actual.Svg, modern);
        Assert.NotEmpty(paths);
        foreach (XElement path in paths)
            Assert.All(Points(path), point => Assert.True(float.IsFinite(point.X) && float.IsFinite(point.Y)));
    }

    [Fact]
    public void FrontMatterAndDirectives_MergeWaveOptionsAndPreserveSourceRows() {
        const string prefix = "---\nconfig:\n  cynefin:\n    boundaryAmplitude: 10\n    seed: -1.5\n---\n";
        foreach (bool crlf in new[] { false, true }) {
            using var context = new MermaidParserContext();
            string source = prefix + Init("\"boundaryAmplitude\":0,\"seed\":null");
            if (crlf)
                source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
            MermaidDocument document = context.ParseReused(source);
            object[] before = Snapshot(document);
            (float? Amplitude, double? Seed) settings = CynefinConfiguration.CynefinBoundaries(document);
            Assert.Equal(0, settings.Amplitude);
            Assert.Equal(-1.5, settings.Seed);
            foreach (bool modern in new[] { false, true })
                Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
            Assert.Equal(before, Snapshot(document));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Fact]
    public void OmittedAndNullWaveOptions_LeaveBothAppearanceDefaultsUnchanged() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"boundaryAmplitude\":null,\"seed\":null"));
        (float? Amplitude, double? Seed) settings = CynefinConfiguration.CynefinBoundaries(document);
        Assert.Null(settings.Amplitude);
        Assert.Null(settings.Seed);
        foreach (bool modern in new[] { false, true })
            Assert.Equal(Arrange(Empty, modern).Svg, Arrange(Init("\"boundaryAmplitude\":null,\"seed\":null"), modern).Svg);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
}
