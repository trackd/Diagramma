using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

[Collection(SerialImaging.Name)]
public sealed class SequenceConfigurationTests {
    private const string Body = "sequenceDiagram\nparticipant A\nparticipant B\nA->>B: Hello";
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "sequence-configuration.json")));
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string settings, string body = Body) => "%%{init: {\"sequence\": {" + settings + "}}}%%\n" + body;
    private static object[] Syntax(MermaidDocument document) {
        var result = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            result.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return result.ToArray();
    }
    private static SequencePixelLayout Arrange(string source, DiagramTheme theme, out PixelScene scene) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder? builder, out Vector2 size, out SequencePixelLayout? layout));
        Assert.Empty(document.Diagnostics.ToArray());
        scene = builder.Build(size.X, size.Y);
        return layout;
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
    public void SourceMerge_MatchesReferenceAndPreservesAuthoredSyntax(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Syntax(document);
            (float? Width, float? Height, float? Margin, float? WrapPadding, SourceSpan Span) config = SequenceConfiguration.SequenceGeometry(document);
            (float? MarginX, float? MarginY, float? BottomMargin, bool? UseMaxWidth) presentation = SequenceConfiguration.SequencePresentation(document);
            JsonElement expected = entry.GetProperty("sequence");
            var actual = new Dictionary<string, float?> {
                ["width"] = config.Width,
                ["height"] = config.Height,
                ["actorMargin"] = config.Margin,
                ["wrapPadding"] = config.WrapPadding,
                ["diagramMarginX"] = presentation.MarginX,
                ["diagramMarginY"] = presentation.MarginY,
                ["bottomMarginAdj"] = presentation.BottomMargin,
            };
            foreach (KeyValuePair<string, float?> pair in actual)
                Assert.Equal(expected.TryGetProperty(pair.Key, out JsonElement value) ? value.GetSingle() : null, pair.Value);
            Assert.Equal(expected.TryGetProperty("useMaxWidth", out JsonElement responsive) ? responsive.GetBoolean() : null, presentation.UseMaxWidth);
            if (expected.TryGetProperty("wrap", out JsonElement scopedWrap) || entry.TryGetProperty("wrap", out _)) {
                bool wrap = scopedWrap.ValueKind == JsonValueKind.True || (entry.TryGetProperty("wrap", out JsonElement globalWrap) && globalWrap.ValueKind == JsonValueKind.True);
                Assert.Equal(wrap, SequenceConfiguration.SequenceWrap(document).Value);
            }
            if (expected.TryGetProperty("mirrorActors", out JsonElement mirror))
                Assert.Equal(mirror.GetBoolean(), SequenceConfiguration.SequenceMirrorActors(document));
            if (expected.TryGetProperty("showSequenceNumbers", out JsonElement numbers))
                Assert.Equal(numbers.GetBoolean(), SequenceConfiguration.SequenceShowNumbers(document));
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Syntax(document));
            Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
            if (id == "scopedTheme")
                Assert.Equal(theme.Tokens.Family != ThemeFamily.Classic ? DiagramTheme.Dark.Background : DiagramTheme.ClassicDark.Background, scene.Theme!.Background);
            if (presentation.UseMaxWidth.HasValue) {
                var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Assert.Equal(presentation.UseMaxWidth.Value, svg.Root!.Attribute("style")?.Value.Contains("width:100%", StringComparison.Ordinal) == true);
            }
        }
    }
    [Fact]
    public void ParticipantDimensionsAndSpacing_WorkInBothAppearances() {
        foreach (DiagramTheme theme in Themes) {
            SequencePixelLayout chart = Arrange(Init("\"width\": 220, \"height\": 85, \"actorMargin\": 90, \"wrapPadding\": 20"), theme, out _);
            Assert.All(chart.Columns, column => Assert.Equal(new Vector2(220, 85), column.Size));
            Assert.Equal(310, chart.Columns[1].X - chart.Columns[0].X, 2);
            SequencePixelLayout wrapped = Arrange(Init("\"width\": 100, \"wrapPadding\": 20, \"wrap\": true", "sequenceDiagram\nparticipant A as one two three four five\nA->>A: hi"), theme, out _);
            Assert.True(wrapped.Columns[0].Text.Lines.Count > 1);
            Assert.All(wrapped.Columns[0].Text.Lines.ToArray(), line => Assert.InRange(line.Width, 0, 60));
        }
    }
    [Fact]
    public void SourceMargins_MoveContentAndExpandCanvas() {
        foreach (DiagramTheme theme in Themes) {
            SequencePixelLayout small = Arrange(Init("\"diagramMarginX\": 10, \"diagramMarginY\": 10, \"bottomMarginAdj\": 0"), theme, out PixelScene? smallScene);
            SequencePixelLayout large = Arrange(Init("\"diagramMarginX\": 40, \"diagramMarginY\": 30, \"bottomMarginAdj\": 17"), theme, out PixelScene? largeScene);
            Assert.Equal(30, large.Columns[0].X - small.Columns[0].X, 2);
            Assert.Equal(20, large.Columns[0].HeadY - small.Columns[0].HeadY, 2);
            Assert.Equal(60, largeScene.GetSize().Width - smallScene.GetSize().Width);
            Assert.Equal(57, largeScene.GetSize().Height - smallScene.GetSize().Height);
        }
    }
    [Fact]
    public void BooleanConfiguration_ControlsMirroringNumberingAndWrap() {
        const string body = "sequenceDiagram\nparticipant A as one two three four five\nparticipant B\nA->>B: a long message that wraps across multiple lines\nB-->>A: reply";
        foreach (DiagramTheme theme in Themes) {
            SequencePixelLayout disabled = Arrange(Init("\"wrap\": false, \"mirrorActors\": false, \"showSequenceNumbers\": false", body), theme, out PixelScene? one);
            SequencePixelLayout enabled = Arrange(Init("\"width\": 100, \"wrapPadding\": 20, \"wrap\": true, \"mirrorActors\": true, \"showSequenceNumbers\": true", body), theme, out PixelScene? two);
            Assert.Single(disabled.Columns[0].Text.Lines.ToArray());
            Assert.True(enabled.Columns[0].Text.Lines.Count > 1);
            Assert.All(disabled.Items, item => Assert.Null(item.Number));
            // Mermaid 13 draws a number in its own badge in every theme (diagram-sequence render/arrows.ts `sequenceNumber`).
            Assert.Equal(["1", "2"], enabled.Items.Select(item => item.Number));
            int firstLabels = XDocument.Parse(SvgEncoder.EncodeToString(one, new RasterOptions())).Descendants().Count(element => element.Name.LocalName == "text" && element.Value == "one two three four five");
            Assert.Equal(1, firstLabels);
            Assert.True(two.GetSize().Height > one.GetSize().Height);
        }
    }
    private const string Notes = "sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\n";
    private const string Long = "A rather long note text that goes on and on for a while";

    /// <summary>
    /// A length is a number, quoted or not and in any form JavaScript's <c>Number</c> reads, a blank string is 0, and one above 10000
    /// is 10000 (Mermaid 13's <c>configNumber</c>): the drawing has 13.0.0's size.
    /// </summary>
    [Theory]
    [InlineData("actorMargin", "\"90\"", 730, 401)]
    [InlineData("actorMargin", "\" 90 \"", 730, 401)]
    [InlineData("actorMargin", "\"0x20\"", 614, 401)]
    [InlineData("actorMargin", "\"1e2\"", 750, 401)]
    [InlineData("actorMargin", "20000", 20550, 401)]
    [InlineData("width", "\"250\"", 950, 401)]
    [InlineData("width", "\"\"", 377, 401)]
    [InlineData("width", "0", 377, 401)]
    [InlineData("width", "40", 387, 401)]
    [InlineData("height", "\"90\"", 650, 437)]
    [InlineData("diagramMarginX", "\"\"", 550, 401)]
    [InlineData("diagramMarginY", "\"90\"", 650, 561)]
    [InlineData("bottomMarginAdj", "\"40\"", 650, 440)]
    [InlineData("bottomMarginAdj", "20000", 650, 10400)]
    [InlineData("boxMargin", "\"30\"", 650, 561)]
    [InlineData("boxTextMargin", "\"30\"", 650, 426)]
    [InlineData("noteMargin", "\"30\"", 650, 441)]
    [InlineData("labelBoxHeight", "\"60\"", 650, 441)]
    public void Lengths_AreReadAsMermaidReadsThem(string key, string value, int width, int height) => AssertSize(
        "%%{init: {\"sequence\": {\"" + key + "\": " + value + "}}}%%\n" + Notes + "A->>+B: Hello there\nNote right of B: a note\nloop Every\nB-->>-A: Back\nend\n", width, height);

    /// <summary>A note widens the gap it stands in by its text, <c>wrapPadding</c> and <c>actorMargin</c>, as in 13.0.0.</summary>
    [Theory]
    [InlineData("", "Note right of B", 854, 304)]
    [InlineData("", "Note left of B", 854, 304)]
    [InlineData("", "Note over B", 704, 304)]
    [InlineData("", "Note over A,B", 677, 304)]
    [InlineData("", "Note right of C", 954, 304)]
    [InlineData("\"wrapPadding\": 30", "Note right of B", 894, 304)]
    [InlineData("\"wrapPadding\": 30", "Note over B", 744, 304)]
    [InlineData("\"noteMargin\": 30", "Note over B", 704, 344)]
    [InlineData("\"noteMargin\": 30", "Note over A,B", 677, 344)]
    public void Notes_WidenTheirGap(string setting, string note, int width, int height) => AssertSize(
        "%%{init: {\"sequence\": {" + setting + "}}}%%\n" + Notes + note + ": " + Long + "\nA->>B: Hi\n", width, height);

    /// <summary><c>%%{wrap}%%</c> is <c>wrap: true</c> in its place among the init directives, whatever follows the name.</summary>
    [Theory]
    [InlineData("%%{wrap}%%\n", true)]
    [InlineData("%%{wrap: false}%%\n", true)]
    [InlineData("%%{init: {\"wrap\": false}}%%\n%%{wrap}%%\n", true)]
    [InlineData("%%{init: {\"sequence\": {\"wrap\": false}}}%%\n%%{wrap}%%\n", true)]
    [InlineData("---\nconfig:\n  wrap: false\n---\n%%{wrap}%%\n", true)]
    [InlineData("%%{wrap}%%\n%%{init: {\"wrap\": false}}%%\n", false)]
    [InlineData("%%{WRAP}%%\n", false)]
    public void WrapDirective_WrapsTheTexts(string head, bool wrapped) {
        const string body = "sequenceDiagram\nparticipant A\nparticipant B\nA->>B: " + Long + "\n";
        AssertSize(head + body, wrapped ? 450 : 654, wrapped ? 274 : 258);
    }

    private static void AssertSize(string source, int width, int height) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        (int actualWidth, int actualHeight) = scene.GetSize();
        Assert.InRange(actualWidth, width - 1, width + 1);
        Assert.InRange(actualHeight, height - 1, height + 1);
    }

    public static TheoryData<string, string> InvalidValues {
        get {
            var result = new TheoryData<string, string>();
            foreach (string key in new[] { "width", "height", "actorMargin", "wrapPadding", "diagramMarginX", "diagramMarginY", "bottomMarginAdj" }) {
                foreach (string value in new[] { "-1", "\"-1\"", "1e999", "true", "\"85px\"", "{}", "[]" })
                    result.Add(key, value);
            }

            foreach (string key in new[] { "wrap", "mirrorActors", "showSequenceNumbers", "useMaxWidth" }) {
                foreach (string value in new[] { "\"false\"", "1", "{}", "[]" })
                    result.Add(key, value);
            }

            return result;
        }
    }
    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidSettings_WarnOnceAndRetainFallback(string key, string value) {
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init("\"" + key + "\": " + value));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Body, options));
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(baseline.GetSize(), scene.GetSize());
                Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Fact]
    public void ZeroMinimumWidth_DoesNotForceOneWordWrapping() {
        const string body = "sequenceDiagram\nparticipant A as Request client\nparticipant B as Processing service\nA->>B: Read the requested record from storage";
        foreach (DiagramTheme theme in Themes) {
            SequencePixelLayout chart = Arrange(Init("\"width\": 0, \"wrapPadding\": 0, \"actorMargin\": 0", body), theme, out _);
            Assert.All(chart.Columns, column => Assert.Single(column.Text.Lines.ToArray()));
            Assert.InRange(chart.Items[0].Text!.Lines.Count, 1, 2);
        }
    }
    [Fact]
    public void NumericBoundaries_PreserveZeroAndMaximumWithoutHugeScenes() {
        foreach (int value in new[] { 0, 10000 }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(Init(string.Join(",", new[] { "width", "height", "actorMargin", "wrapPadding", "diagramMarginX", "diagramMarginY", "bottomMarginAdj" }
                .Select(key => $"\"{key}\": {value}"))));
            (float? Width, float? Height, float? Margin, float? WrapPadding, SourceSpan Span) dimensions = SequenceConfiguration.SequenceGeometry(document);
            (float? MarginX, float? MarginY, float? BottomMargin, bool? UseMaxWidth) presentation = SequenceConfiguration.SequencePresentation(document);
            Assert.All(new[] { dimensions.Width, dimensions.Height, dimensions.Margin, dimensions.WrapPadding, presentation.MarginX, presentation.MarginY, presentation.BottomMargin },
                setting => Assert.Equal(value, setting));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }
    [Fact]
    public void Mirroring_ChangesFooterLabelsAndRefusingThemeKeepsLayout() {
        foreach (DiagramTheme theme in Themes) {
            foreach (bool mirror in new[] { false, true }) {
                PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init($"\"theme\": \"dark\", \"mirrorActors\": {mirror.ToString().ToLowerInvariant()}, \"width\": 220, \"useMaxWidth\": false"),
                    new PixelLayoutOptions { Theme = theme }));
                Assert.Equal(theme, scene.Theme);
                Assert.False(scene.UseMaxWidth);
                string[] labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
                Assert.Equal(mirror ? 2 : 1, labels.Count(label => label == "A"));
                int node = scene.Parts.ToList().FindIndex(part => part.Id == "A");
                (Vector2 min, Vector2 max) = scene.PartBounds(node);
                Assert.Equal(220, max.X - min.X, 2);
            }
        }
    }
    [Fact]
    public void ConfiguredExports_RetainLabelsFiniteBoundsAndCpuInk() {
        using JsonDocument corpus = Corpus();
        foreach (string id in new[] { "dimensions", "presentation", "yaml", "enabled", "disabled", "zero" }) {
            string source = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id).GetProperty("source").GetString()!;
            foreach (DiagramTheme theme in Themes) {
                PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }));
                string text = string.Join(" ", XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
                foreach (string word in new[] { "Request", "client", "Processing", "service", "record", "Waiting", "response" })
                    Assert.Contains(word, text);
                var raster = new RgbaRaster();
                scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.InRange(raster.Width, 1, 16384);
                Assert.InRange(raster.Height, 1, 16384);
                ReadOnlySpan<byte> pixels = raster.Pixels.Span;
                bool ink = false;
                for (int i = 4; i < pixels.Length && !ink; i += 4)
                    ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
                Assert.True(ink);
                for (int i = 0; i < scene.Parts.Count; i++) {
                    (Vector2 min, Vector2 max) = scene.PartBounds(i);
                    Assert.InRange(min.X, -0.001f, raster.Width);
                    Assert.InRange(min.Y, -0.001f, raster.Height);
                    Assert.InRange(max.X, min.X, raster.Width);
                    Assert.InRange(max.Y, min.Y, raster.Height);
                }
            }
        }
    }
}
