using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

[Collection(SerialImaging.Name)]
public sealed class SvgConfigurationTests {
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "svg-configuration.json")));
    private static string Body(string type) {
        using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", type + ".json")));
        return corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == "basic").GetProperty("source").GetString()!;
    }
    private static object[] Syntax(MermaidDocument document) {
        var result = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            result.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return result.ToArray();
    }
    private static PixelLayoutOptions Options(DiagramTheme theme) => new() { DefaultTheme = theme, Now = new DateTime(2026, 1, 7) };
    private static (bool Responsive, string? Style) Root(PixelScene scene) {
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        return (svg.Root!.Attribute("style")?.Value.Contains("width:100%", StringComparison.Ordinal) == true, svg.Root.Attribute("style")?.Value);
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
    public void ResponsiveSvg_MatchesReferenceWithoutChangingGeometryOrPixels(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        string type = entry.GetProperty("type").GetString()!;
        bool expected = entry.GetProperty("responsive").GetBoolean();
        Assert.Equal(expected, entry.GetProperty("effective").GetBoolean());
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Syntax(document);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(theme)));
            PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Body(type), Options(theme)));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Syntax(document));
            Assert.Equal(expected, scene.UseMaxWidth);
            (bool Responsive, string? Style) root = Root(scene);
            Assert.Equal(expected, root.Responsive);
            if (expected)
                Assert.Contains("max-width:", root.Style!);
            Assert.Equal(baseline.GetSize(), scene.GetSize());
            Assert.Equal(baseline.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To)), scene.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To)));
            var plain = new RgbaRaster();
            var configured = new RgbaRaster();
            baseline.Rasterize(plain, new RasterOptions { Labels = RasterLabels.Bake });
            scene.Rasterize(configured, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.True(plain.Pixels.Span.SequenceEqual(configured.Pixels.Span));
        }
    }
    public static TheoryData<string, string, string> InvalidValues {
        get {
            var result = new TheoryData<string, string, string>();
            using JsonDocument corpus = Corpus();
            foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray().DistinctBy(item => item.GetProperty("type").GetString())) {
                foreach (string value in new[] { "\"false\"", "0", "{}", "[]", "\"no\"" })
                    result.Add(entry.GetProperty("type").GetString()!, entry.GetProperty("section").GetString()!, value);
            }

            return result;
        }
    }
    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidResponsiveSettings_WarnOnceAndAreTheDefault(string type, string section, string value) {
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("%%{init: {\"" + section + "\":{\"useMaxWidth\":" + value + "}}}%%\n" + Body(type));
            PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Body(type), Options(theme)));
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(theme)));
                // 13.0.0 writes width="100%" for each of them; three types take the number 0 for false.
                Assert.Equal(!(value == "0" && (section is "treemap" or "treeView" or "wardley-beta")), scene.UseMaxWidth);
                Assert.Equal(baseline.GetSize(), scene.GetSize());
                Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Fact]
    public void ResponsiveMerge_NullsPreserveValuesAndSectionsStayIndependent() {
        using JsonDocument corpus = Corpus();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray().DistinctBy(item => item.GetProperty("type").GetString())) {
            string type = entry.GetProperty("type").GetString()!, section = entry.GetProperty("section").GetString()!;
            string source = "---\nconfig:\n  " + section + ": {useMaxWidth: false}\n---\n"
                + "%%{init: {\"" + section + "\":{\"useMaxWidth\":null},\"unrelated\":{\"useMaxWidth\":true}}}%%\n" + Body(type);
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, Options(DiagramTheme.Classic) with { Theme = DiagramTheme.Classic }));
            Assert.False(scene.UseMaxWidth);
            Assert.False(Root(scene).Responsive);
            PixelScene other = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {\"unrelated\":{\"useMaxWidth\":false}}}%%\n" + Body(type), Options(DiagramTheme.Classic)));
            PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Body(type), Options(DiagramTheme.Classic)));
            Assert.Equal(baseline.UseMaxWidth, other.UseMaxWidth);
        }
    }
}
