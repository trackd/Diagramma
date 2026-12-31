using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Mermaid.Parsing.Configuration;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

[Collection(SerialImaging.Name)]
public sealed class FlowchartConfigurationTests {
    private const string Graph = "flowchart TD\nA[Read record] --> B[Validate record]\nA --> C[Store record]";
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "configuration.json")));
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string settings, string body = Graph) => "%%{init: {\"flowchart\": {" + settings + "}}}%%\n" + body;
    private static object[] Syntax(MermaidDocument document) {
        var result = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            result.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return result.ToArray();
    }
    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string id) =>
        scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == id && part.Kind == ScenePartKind.Node));
    private static PixelScene Arrange(string source, DiagramTheme theme) =>
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }));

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
    public void SourceMerge_MatchesPinnedConfigurationAndRetainsSyntax(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Syntax(document);
            (float? WrapWidth, float? MinWidth, float? Padding, float? NodeSpacing, float? RankSpacing, float? DiagramPadding, float? TitleMargin, bool? UseMaxWidth) config = FlowchartConfiguration.FlowchartGeometry(document);
            JsonElement expected = entry.GetProperty("flowchart");
            var actual = new Dictionary<string, float?> {
                ["nodeSpacing"] = config.NodeSpacing,
                ["rankSpacing"] = config.RankSpacing,
                ["diagramPadding"] = config.DiagramPadding,
                ["titleTopMargin"] = config.TitleMargin,
                ["wrappingWidth"] = config.WrapWidth,
                ["minNodeWidth"] = config.MinWidth,
                ["padding"] = config.Padding,
            };
            foreach (KeyValuePair<string, float?> setting in actual) {
                if (setting.Value.HasValue)
                    Assert.Equal(expected.GetProperty(setting.Key).GetSingle(), setting.Value.Value);
            }

            if (id is "json" or "yaml")
                Assert.All(actual.Values, value => Assert.True(value.HasValue));
            // These are authored overrides, not a match of Diagramma's default appearance to Mermaid's defaults.
            if (id is "json" or "yaml" or "inline" or "precedence" or "nullOmitted" or "unknownSection" or "lanes")
                Assert.Equal(85, config.NodeSpacing);
            if (id is "json" or "yaml" or "inline" or "precedence" or "nullOmitted" or "lanes")
                Assert.False(config.UseMaxWidth);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray().WithoutConfigKeys());
            Assert.Equal(before, Syntax(document));
            Assert.Equal(id == "lanes" ? 2 : 3, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            Assert.Equal(id == "lanes" ? 1 : 2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
            if (id is "scopedTheme" or "mergedTheme")
                Assert.Equal(theme.Tokens.Family != ThemeFamily.Classic ? DiagramTheme.Dark.Background : DiagramTheme.ClassicDark.Background, scene.Theme!.Background);
            if (config.UseMaxWidth.HasValue) {
                Assert.Equal(expected.GetProperty("useMaxWidth").GetBoolean(), scene.UseMaxWidth);
                var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Assert.Equal(config.UseMaxWidth == true, svg.Root!.Attribute("style")?.Value.Contains("width:100%", StringComparison.Ordinal) == true);
            }
        }
    }

    [Theory]
    [InlineData("json", 240)]
    [InlineData("yaml", 1000)]
    [InlineData("lanes", 240)]
    [InlineData("zero", 1000)]
    public void ConfiguredExports_RetainReadableContentAndFiniteBounds(string id, int width) {
        using JsonDocument corpus = Corpus();
        string source = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id).GetProperty("source").GetString()!;
        foreach (DiagramTheme theme in Themes) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme, Width = width }));
            string text = string.Join(" ", XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants()
                .Where(element => element.Name.LocalName == "text").Select(element => element.Value));
            foreach (ScenePart? node in scene.Parts.Where(part => part.Kind == ScenePartKind.Node)) {
                foreach (string word in node.Text.Split(' '))
                    Assert.Contains(word, text);
            }

            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.InRange(raster.Width, 1, 16384);
            Assert.InRange(raster.Height, 1, 16384);
            bool ink = false;
            ReadOnlySpan<byte> pixels = raster.Pixels.Span;
            for (int i = 4; i < pixels.Length && !ink; i += 4)
                ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
            Assert.True(ink);
            for (int i = 0; i < scene.Parts.Count; i++) {
                (Vector2 min, Vector2 max) = scene.PartBounds(i);
                // Zero authored padding can place outlines on the boundary, with float roundoff.
                Assert.InRange(min.X, -0.001f, raster.Width);
                Assert.InRange(min.Y, -0.001f, raster.Height);
                Assert.InRange(max.X, min.X, raster.Width);
                Assert.InRange(max.Y, min.Y, raster.Height);
            }
        }
    }

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("flowchart LR")]
    public void SpacingAndOuterPadding_ChangeActualNodePositions(string header) {
        string body = header + "\nA[First] --> B[Second]\nA --> C[Third]";
        foreach (DiagramTheme theme in Themes) {
            PixelScene normal = Arrange(Init("\"nodeSpacing\": 20, \"rankSpacing\": 40, \"diagramPadding\": 8", body), theme);
            PixelScene spaced = Arrange(Init("\"nodeSpacing\": 140, \"rankSpacing\": 160, \"diagramPadding\": 32", body), theme);
            (Vector2 a, Vector2 _) = Bounds(normal, "A");
            (Vector2 b, Vector2 _) = Bounds(normal, "B");
            (Vector2 c, Vector2 _) = Bounds(normal, "C");
            (Vector2 wideA, Vector2 _) = Bounds(spaced, "A");
            (Vector2 wideB, Vector2 _) = Bounds(spaced, "B");
            (Vector2 wideC, Vector2 _) = Bounds(spaced, "C");
            bool vertical = header.EndsWith("TD", StringComparison.Ordinal);
            Assert.True((vertical ? MathF.Abs(wideB.X - wideC.X) - MathF.Abs(b.X - c.X)
                : MathF.Abs(wideB.Y - wideC.Y) - MathF.Abs(b.Y - c.Y)) >= 100);
            Assert.True((vertical ? wideB.Y - wideA.Y - (b.Y - a.Y) : wideB.X - wideA.X - (b.X - a.X)) >= 100);
            PixelScene plain = Arrange(Init("\"diagramPadding\": 8", header + "\nA[Work]"), theme);
            PixelScene padded = Arrange(Init("\"diagramPadding\": 32", header + "\nA[Work]"), theme);
            Assert.Equal(new Vector2(24), Bounds(padded, "A").Min - Bounds(plain, "A").Min);
            Assert.Equal(48, padded.GetSize().Width - plain.GetSize().Width);
            Assert.Equal(48, padded.GetSize().Height - plain.GetSize().Height);
        }
    }

    [Theory]
    [InlineData("flowchart TD\nA[Work]")]
    [InlineData("swimlane-beta LR\nsubgraph Client\nA[Work]\nend")]
    public void TitleMargin_SeparatesTitleFromDiagram(string body) {
        foreach (DiagramTheme theme in Themes) {
            string source = "---\ntitle: Processing\n---\n";
            PixelScene close = Arrange(source + Init("\"titleTopMargin\": 0", body), theme);
            PixelScene spaced = Arrange(source + Init("\"titleTopMargin\": 40", body), theme);
            Assert.Equal(40, Bounds(spaced, "A").Min.Y - Bounds(close, "A").Min.Y, 3);
            Assert.Equal(40, spaced.GetSize().Height - close.GetSize().Height);
        }
    }

    [Fact]
    public void ZeroRankSpacing_KeepsLabelsApartAndConnectorsVisible() {
        foreach (DiagramTheme theme in Themes) {
            PixelScene scene = Arrange(Init("\"nodeSpacing\": 0, \"rankSpacing\": 0, \"padding\": 0, \"diagramPadding\": 0"), theme);
            (Vector2 Min, Vector2 Max) a = Bounds(scene, "A");
            (Vector2 Min, Vector2 Max) b = Bounds(scene, "B");
            Assert.True(b.Min.Y - a.Max.Y >= 23.99f);
            for (int i = 0; i < scene.Parts.Count; i++) {
                if (scene.Parts[i].Kind != ScenePartKind.Edge)
                    continue;
                (Vector2 min, Vector2 max) = scene.PartBounds(i);
                Assert.True((max - min).Length() >= 16);
            }
        }
    }

    [Fact]
    public void SourceNodeSizing_AffectsBothAppearances() {
        foreach (DiagramTheme theme in Themes) {
            PixelScene small = Arrange(Init("\"minNodeWidth\": 40, \"padding\": 4", "flowchart TD\nA[Work]"), theme);
            PixelScene large = Arrange(Init("\"minNodeWidth\": 180, \"padding\": 24", "flowchart TD\nA[Work]"), theme);
            Assert.True(Bounds(large, "A").Max.X - Bounds(large, "A").Min.X > Bounds(small, "A").Max.X - Bounds(small, "A").Min.X + 100);
            // padding is the classic family's node padding; a redux rectangle keeps its own (72 by 40.1 at 4 and 24 in 13.0.0, verify-16).
            static float tallness(PixelScene scene) {
                return Bounds(scene, "A").Max.Y - Bounds(scene, "A").Min.Y;
            }

            if (theme == DiagramTheme.Classic)
                Assert.True(tallness(large) > tallness(small) + 20);
            else
                Assert.Equal(tallness(small), tallness(large), 0.01f);
            const string body = "flowchart TD\nA[Read a record from the external archive]";
            PixelScene narrow = Arrange(Init("\"wrappingWidth\": 50", body), theme);
            PixelScene wide = Arrange(Init("\"wrappingWidth\": 180", body), theme);
            Assert.True(Bounds(narrow, "A").Max.Y - Bounds(narrow, "A").Min.Y > Bounds(wide, "A").Max.Y - Bounds(wide, "A").Min.Y);
            Assert.Equal("Read a record from the external archive", Assert.Single(narrow.Parts).Text);
        }
    }

    public static TheoryData<string, string> InvalidValues {
        get {
            var result = new TheoryData<string, string>();
            foreach (string key in new[] { "nodeSpacing", "rankSpacing", "diagramPadding", "titleTopMargin", "padding", "wrappingWidth", "minNodeWidth" }) {
                foreach (string value in new[] { "-1", "1e999", "10001", "true", "\"wide\"", "{}", "[]" })
                    result.Add(key, value);
            }

            foreach (string value in new[] { "\"false\"", "1", "{}", "[]" })
                result.Add("useMaxWidth", value);
            return result;
        }
    }

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidSettings_WarnOnceAndUseHostFallback(string key, string value) {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"" + key + "\": " + value));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            PixelScene normal = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Graph, options));
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(normal.GetSize(), scene.GetSize());
                Assert.Equal(Bounds(normal, "A"), Bounds(scene, "A"));
                Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }

    [Fact]
    public void YamlInvalidSettings_PreserveSourceAndUseFallbacks() {
        const string prefix = "---\nconfig:\n  flowchart:\n    nodeSpacing: -1\n    rankSpacing: 'wide'\n    padding: {}\n    useMaxWidth: 'false'\n---\n";
        foreach (bool crlf in new[] { false, true }) {
            using var context = new MermaidParserContext();
            string source = prefix + Graph;
            if (crlf)
                source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
            MermaidDocument document = context.ParseReused(source);
            object[] before = Syntax(document);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
            Assert.Equal(Arrange(Graph, DiagramTheme.Classic).GetSize(), scene.GetSize());
            Diagnostic[] warnings = document.Diagnostics.ToArray();
            Assert.Equal(4, warnings.Length);
            Assert.All(warnings, warning => Assert.Equal(DiagnosticCode.NotRendered, warning.Code));
            Assert.Equal(before, Syntax(document));
        }
    }

    [Fact]
    public void NumericBoundaries_PreserveZeroAndMaximumWithoutAllocatingLargeScenes() {
        foreach (int value in new[] { 0, 10000 }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init(string.Join(",", new[] { "nodeSpacing", "rankSpacing", "diagramPadding", "titleTopMargin", "padding", "wrappingWidth", "minNodeWidth" }
                .Select(key => $"\"{key}\": {value}"))));
            (float? WrapWidth, float? MinWidth, float? Padding, float? NodeSpacing, float? RankSpacing, float? DiagramPadding, float? TitleMargin, bool? UseMaxWidth) actual = FlowchartConfiguration.FlowchartGeometry(document);
            Assert.All(new[] { actual.NodeSpacing, actual.RankSpacing, actual.DiagramPadding, actual.TitleMargin, actual.Padding, actual.WrapWidth, actual.MinWidth },
                setting => Assert.Equal(value, setting));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Fact]
    public void CompoundSettings_IdentifyEachInvalidValueSeparately() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"nodeSpacing\": {}, \"rankSpacing\": [], \"useMaxWidth\": {}"));
        for (int repeat = 0; repeat < 2; repeat++) {
            Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
            Diagnostic[] warnings = document.Diagnostics.ToArray();
            Assert.Equal(3, warnings.Length);
            Assert.Equal(new[] { "[]", "{}", "{}" }, warnings.Select(warning => document.Text(warning.Span).ToString()).Order(StringComparer.Ordinal));
            Assert.Equal(3, warnings.Select(warning => warning.Span).Distinct().Count());
        }
    }

    [Fact]
    public void RefusingSourceTheme_KeepsLayoutConfiguration() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init("\"theme\": \"dark\", \"useMaxWidth\": false, \"diagramPadding\": 32", "flowchart TD\nA[Work]"),
            new PixelLayoutOptions { Theme = DiagramTheme.Forest }));
        Assert.Equal(DiagramTheme.Forest, scene.Theme);
        Assert.False(scene.UseMaxWidth);
        Assert.Equal(32, Bounds(scene, "A").Min.X, 3);
    }
}
