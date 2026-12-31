using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Mermaid.Parsing.Configuration;

namespace Diagramma.Tests.Mermaid.Diagrams.Cynefin;

[Collection(SerialImaging.Name)]
public sealed class CynefinConfigurationTests {
    private const string Body = "cynefin-beta\ntitle Decisions\nclear \"Routine\"\ncomplicated \"Analyze\"\ncomplex \"Experiment\"\nchaotic \"Act\"\nconfusion \"Investigate\"\ncomplex --> complicated: \"Learn\"";
    private static readonly string[] Descriptions = ["Probe → Sense → Respond", "Sense → Analyse → Respond", "Sense → Categorise → Respond", "Act → Sense → Respond", "Emergent Practices", "Good Practices", "Best Practices", "Novel Practices", "Disorder"];
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string value, string body = Body) => "%%{init: {\"cynefin\": {\"showDomainDescriptions\":" + value + "}}}%%\n" + body;
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "cynefin-descriptions.json")));
    private static (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) Arrange(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme });
        Assert.True(CynefinLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray().WithoutConfigKeys());
        return (builder.Build(size.X, size.Y), builder, size);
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
    public void SourceVisibility_MatchesNativeRenderingAndPreservesSyntax(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (DiagramTheme theme in Themes) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Snapshot(document);
            JsonElement expected = entry.GetProperty("expected");
            Assert.Equal(expected.ValueKind == JsonValueKind.Null ? null : expected.GetBoolean(), CynefinConfiguration.CynefinDescriptions(document));
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(source, theme);
            Assert.Equal(entry.GetProperty("subtitles").GetInt32(), actual.Builder.Labels.Count(label => Descriptions.Contains(label.Value)));
            Assert.Equal(5, actual.Builder.Labels.Count(label => new[] { "Complex", "Complicated", "Clear", "Chaotic", "Confusion" }.Contains(label.Value)));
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
    [Fact]
    public void HiddenDescriptions_RecenterDomainNamesAndMoveBadgesIntoTheFreedSpace() {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) shown = Arrange(Init("true"), DiagramTheme.Default);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) hidden = Arrange(Init("false"), DiagramTheme.Default);
        Assert.Equal(shown.Size, hidden.Size);
        foreach ((string text, float delta) in new[] { ("Complex", 30f), ("Confusion", 10f), ("Experiment", -10f), ("Investigate", -8f) }) {
            GeometryLabel first = Assert.Single(shown.Builder.Labels, label => label.Value == text);
            GeometryLabel second = Assert.Single(hidden.Builder.Labels, label => label.Value == text);
            Assert.Equal(first.Left, second.Left);
            Assert.Equal(first.Width, second.Width);
            Assert.InRange(MathF.Abs(second.Y - first.Y - delta), 0, 0.001f);
        }
    }
    [Fact]
    public void HiddenDescriptions_KeepEveryItemInTheCompactAndOverflowLayouts() {
        string overflow = Body.Replace("confusion \"Investigate\"", "confusion \"Investigate\" \"Second\" \"Third\" \"Fourth\"", StringComparison.Ordinal);
        foreach (DiagramTheme theme in Themes) {
            foreach (string body in new[] { Body, overflow }) {
                (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) shown = Arrange(Init("true", body), theme);
                (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) hidden = Arrange(Init("false", body), theme);
                Assert.DoesNotContain(hidden.Builder.Labels, label => Descriptions.Contains(label.Value));
                foreach (string word in new[] { "Routine", "Analyze", "Experiment", "Act", "Investigate", "Learn", "Decisions" })
                    Assert.Contains(hidden.Builder.Labels, label => label.Value == word);
                Assert.Equal(5, hidden.Scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
                Assert.All(hidden.Scene.Parts.Where(part => part.Kind == ScenePartKind.Group), part => Assert.DoesNotContain("→", part.Text));
                ScenePart edge = Assert.Single(hidden.Scene.Parts, part => part.Kind == ScenePartKind.Edge);
                Assert.Equal("Learn", edge.Text);
                Assert.True(edge.Directed);
                if (body == overflow) {
                    foreach (string word in new[] { "Second", "Third", "+1 more" })
                        Assert.Contains(hidden.Builder.Labels, label => label.Value == word);
                    Assert.DoesNotContain(hidden.Builder.Labels, label => label.Value == "Fourth");
                    Assert.Contains(hidden.Scene.Parts, part => part.Kind == ScenePartKind.Node && part.Text == "+1 more\nFourth");
                }
            }
        }
    }
    [Fact]
    public void MalformedVisibility_WarnsOnceAndRecoversTheDefaultWithoutLosingItems() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"bad\\q\""));
        for (int repeat = 0; repeat < 2; repeat++) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            Assert.Contains("Emergent Practices", svg);
            Assert.Contains("Investigate", svg);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            // An invalid JSON escape drops the whole init directive, as in Mermaid 13.
            Assert.Equal(DiagnosticCode.InvalidDirective, warning.Code);
            Assert.Contains("bad\\q", document.Text(warning.Span).ToString());
        }
    }
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(8)]
    public void ConfusionOverflow_MatchesNativeSummaryAndRetainsOmittedItems(int count) {
        string source = "cynefin-beta\nconfusion " + string.Join(' ', Enumerable.Range(1, count).Select(i => $"\"Item {i}\""));
        foreach (DiagramTheme theme in Themes) {
            (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(source, theme);
            ScenePart[] nodes = actual.Scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
            Assert.Equal(Math.Min(count, 3) + (count > 3 ? 1 : 0), nodes.Length);
            for (int i = 1; i <= 3; i++)
                Assert.Contains(actual.Builder.Labels, label => label.Value == $"Item {i}");
            if (count > 3) {
                string summary = $"+{count - 3} more";
                Assert.Contains(actual.Builder.Labels, label => label.Value == summary);
                ScenePart part = Assert.Single(nodes, node => node.Text.StartsWith(summary + "\n", StringComparison.Ordinal));
                for (int i = 4; i <= count; i++) {
                    Assert.Contains($"Item {i}", part.Text.Split('\n'));
                    Assert.DoesNotContain(actual.Builder.Labels, label => label.Value == $"Item {i}");
                }
            }
            else {
                Assert.DoesNotContain(actual.Builder.Labels, label => label.Value.Contains("more", StringComparison.Ordinal));
            }
        }
    }
    [Fact]
    public void ExplicitTrue_RetainsTheDefaultAppearanceAndOtherSectionsDoNotOverrideIt() {
        foreach (DiagramTheme theme in Themes) {
            string baseline = SvgEncoder.EncodeToString(Arrange(Body, theme).Scene, new RasterOptions());
            Assert.Equal(baseline, SvgEncoder.EncodeToString(Arrange(Init("true"), theme).Scene, new RasterOptions()));
            string unrelated = "%%{init: {\"sequence\": {\"showDomainDescriptions\": false}}}%%\n" + Body;
            Assert.Equal(baseline, SvgEncoder.EncodeToString(Arrange(unrelated, theme).Scene, new RasterOptions()));
        }
    }
    [Fact]
    public void ConfiguredExports_KeepVisibleLabelsTransitionsAndCpuInk() {
        foreach (DiagramTheme theme in Themes) {
            foreach (bool visible in new[] { false, true }) {
                (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(Init(visible ? "true" : "false"), theme);
                string svg = SvgEncoder.EncodeToString(actual.Scene, new RasterOptions());
                _ = XDocument.Parse(svg);
                Assert.Contains("Experiment", svg);
                Assert.Contains("Learn", svg);
                Assert.Equal(visible, svg.Contains("Emergent Practices", StringComparison.Ordinal));
                var raster = new RgbaRaster();
                actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.InRange(raster.Width, 1, 8192);
                Assert.InRange(raster.Height, 1, 8192);
                ReadOnlySpan<byte> pixels = raster.Pixels.Span;
                bool ink = false;
                for (int i = 4; i < pixels.Length && !ink; i += 4)
                    ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
                Assert.True(ink);
            }
        }
    }
}
