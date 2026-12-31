using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

[Collection(SerialImaging.Name)]
public sealed class ConfigurationEscapingTests {
    private sealed class CaptureValues : IThemeValueResolver {
        internal Dictionary<string, (string Value, SourceSpan Span)> Values { get; } = [];
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            Values[name] = (value, span);
            resolved = value;
            return false;
        }
    }
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "configuration-escaping.json")));
    private static object[] Syntax(MermaidDocument document) {
        var result = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            result.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return result.ToArray();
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
    public void EscapedSettings_MatchNativeValuesAndRetainRawSyntax(string id, bool crlf) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            object[] before = Syntax(document);
            JsonElement expected = entry.GetProperty("expected");
            string?[] path = entry.GetProperty("path").EnumerateArray().Select(item => item.GetString()).ToArray();
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Syntax(document));
            if (path[0] == "theme") {
                Assert.Equal("dark", expected.GetString());
                Assert.Equal((theme.Tokens.Family != ThemeFamily.Classic ? DiagramTheme.Dark : DiagramTheme.ClassicDark).Background, scene.Theme!.Background);
            }
            else if (path[0] == "flowchart") {
                Assert.Equal(expected.GetSingle(), FlowchartConfiguration.FlowchartGeometry(document).NodeSpacing);
            }
            else if (path[0] == "themeVariables") {
                Assert.Equal("#123456", expected.GetString());
                Assert.Equal(0x123456, scene.Theme!.NodeFill);
            }
            else if (path[0] == "sankey") {
                Assert.Equal(expected.GetString(), SankeyConfiguration.SankeyLabels(document).Prefix);
                string text = string.Join(" ", XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
                Assert.Contains(expected.GetString()!.Trim().Replace('\n', ' '), text);
                var raster = new RgbaRaster();
                scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.True(raster.Width > 0 && raster.Height > 0);
            }
            else if (path[0] == "pie") {
                Assert.False(expected.GetBoolean());
                Assert.False(scene.UseMaxWidth);
            }
            else if (path[0] == "xyChart") {
                Assert.Equal("520", expected.GetString());
                Assert.Equal((520, 360), scene.GetSize());
            }
            else {
                Assert.Fail("Unasserted configuration path.");
            }
        }
    }
    // Mermaid 13 parses init arguments as strict JSON, so an invalid escape drops the whole directive.
    [Theory]
    [InlineData(@"\q")]
    [InlineData(@"\x41")]
    [InlineData(@"\u12ZZ")]
    [InlineData(@"\u001")]
    public void InvalidJsonEscapes_IgnoreTheDirectiveAndKeepEarlierSettings(string invalid) {
        string arguments = "{\"theme\":\"" + invalid + "\",\"flowchart\":{\"nodeSpacing\":90}}";
        string source = "---\nconfig: {theme: dark}\n---\n%%{init: " + arguments + "}%%\nflowchart TD\nA-->B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        for (int repeat = 0; repeat < 2; repeat++) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
            Assert.Equal(DiagramTheme.ClassicDark.Background, scene.Theme!.Background);
            Assert.Null(FlowchartConfiguration.FlowchartGeometry(document).NodeSpacing);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.InvalidDirective, warning.Code);
            Assert.Equal(arguments, document.Text(warning.Span).ToString());
        }
    }
    [Theory]
    [InlineData(@"\uD800")]
    [InlineData(@"\uDC00")]
    public void InvalidEscapes_WarnOncePreserveEarlierValuesAndReadValidSiblings(string invalid) {
        string source = "---\nconfig: {theme: dark}\n---\n%%{init: {\"theme\":\"" + invalid + "\",\"flowchart\":{\"nodeSpacing\":90}}}%%\nflowchart TD\nA-->B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        object[] before = Syntax(document);
        for (int repeat = 0; repeat < 2; repeat++) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
            Assert.Equal(DiagramTheme.ClassicDark.Background, scene.Theme!.Background);
            Assert.Equal(90, FlowchartConfiguration.FlowchartGeometry(document).NodeSpacing);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
            Assert.Equal("\"" + invalid + "\"", document.Text(warning.Span).ToString());
            Assert.Equal(before, Syntax(document));
        }
    }
    [Fact]
    public void InvalidEscapedKeys_IgnoreTheDirective() {
        const string source = """
            %%{init: {"flow\u00ZZchart":{"nodeSpacing":90},"flowchart":{"rankSpacing":130}}}%%
            flowchart TD
            A-->B
            """;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        (float? WrapWidth, float? MinWidth, float? Padding, float? NodeSpacing, float? RankSpacing, float? DiagramPadding, float? TitleMargin, bool? UseMaxWidth) geometry = FlowchartConfiguration.FlowchartGeometry(document);
        Assert.Null(geometry.NodeSpacing);
        Assert.Null(geometry.RankSpacing);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidDirective, warning.Code);
    }
    [Theory]
    [InlineData("\"broken\\q\"")]
    [InlineData("\"unterminated")]
    public void MalformedYamlQuotedValues_WarnAndKeepFollowingSettings(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  sankey:\n    prefix: " + value + "\n    height: 360\n---\nsankey-beta\nSource,Target,12");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(360, scene.GetSize().Height);
        Assert.Null(SankeyConfiguration.SankeyLabels(document).Prefix);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Contains(value, document.Text(warning.Span).ToString());
    }
    [Fact]
    public void HostResolver_ReceivesDecodedScalarsOriginalSpansAndRawLists() {
        const string source = """
            %%{init: {"theme":"base","themeVariables":{"mainBkg":"\u0023123456","plotColorArray":["#123456","#abcdef"]}}}%%
            flowchart TD
            A[Work]
            """;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var capture = new CaptureValues();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = capture }));
        Assert.Equal(0x123456, scene.Theme!.NodeFill);
        Assert.Equal("#123456", capture.Values["mainBkg"].Value);
        Assert.Equal("\"\\u0023123456\"", document.Text(capture.Values["mainBkg"].Span).ToString());
        Assert.Equal("[\"#123456\",\"#abcdef\"]", capture.Values["plotColorArray"].Value);
        Assert.Equal(capture.Values["plotColorArray"].Value, document.Text(capture.Values["plotColorArray"].Span).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }
    [Fact]
    public void UnterminatedQuotedKey_DiagnosesWithoutThrowingOrErasingEarlierTheme() {
        const string source = "---\nconfig: {theme: dark}\n---\n%%{init: {\"flowchart: 90}}%%\nflowchart TD\nA-->B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(DiagramTheme.ClassicDark.Background, scene.Theme!.Background);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidDirective, warning.Code);
    }
    [Fact]
    public void EscapedUnrenderableControls_WarnAndKeepSvgValid() {
        foreach (string escape in new[] { @"\b", @"\f", @"\u0000", @"\ufffe" }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("%%{init: {\"sankey\":{\"prefix\":\"" + escape + "\"}}}%%\nsankey-beta\nSource,Target,12");
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
                var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value.Contains("Source 12", StringComparison.Ordinal));
                Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Contains(escape, document.Text(warning.Span).ToString());
            }
        }
    }
    [Fact]
    public void LegacySingleQuotedDirectives_DecodeEscapesWithoutChangingSyntax() {
        const string source = """
            %%{init: {'sankey': {'prefix': 'it\'s ', 'suffix': ' path\\'}}}%%
            sankey-beta
            Source,Target,12
            """;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        object[] before = Syntax(document);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        (bool? ShowValues, string? Prefix, string? Suffix) labels = SankeyConfiguration.SankeyLabels(document);
        Assert.Equal("it's ", labels.Prefix);
        Assert.Equal(" path\\", labels.Suffix);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(before, Syntax(document));
    }
}
