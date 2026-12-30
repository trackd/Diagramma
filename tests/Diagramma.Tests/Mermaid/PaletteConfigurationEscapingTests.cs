using System.Globalization;
using System.Text.Json;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using Diagramma.Mermaid.Diagrams.Cartesian;
using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Tests.Mermaid;

[Collection(SerialImaging.Name)]
public sealed class PaletteConfigurationEscapingTests {
    private const string Agent = "agentflow-beta LR\nA@{shape: tool, label: Start}\nB@{shape: task, label: Finish}\nA --> B";
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string palette) => "%%{init: {\"agentflow\":{\"theme\":\"redux-color\"},\"themeVariables\":{\"borderColorArray\":" + palette + "}}}%%\n" + Agent;
    private static JsonDocument Corpus() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "palette-escaping.json")));
    private sealed class Capture : IThemeValueResolver {
        internal readonly List<(string Name, string Value, SourceSpan Span)> Calls = [];
        internal bool Override;
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            Calls.Add((name, value, span));
            resolved = "[\"\\u0023654321\",\"\\u0023fedcba\"]";
            return Override && name == "borderColorArray";
        }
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
    public void ReferencePalettes_PaintNativeColorsAndRetainRawSyntax(string id, bool crlf) {
        using var corpus = Corpus();
        var entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        foreach (var theme in Themes) {
            using var context = new MermaidParserContext();
            var document = context.Parse(source);
            var before = Snapshot(document);
            var options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = theme });
            var expected = entry.GetProperty("expected").EnumerateArray().ToArray();
            PixelScene scene;
            if (entry.GetProperty("type").GetString() == "agentflow") {
                Assert.True(FlowchartPixelLowering.Lower(document, options, null, false, out var builder, out var size, out var chart));
                Assert.Equal(expected.Length, chart.Boxes.Count);
                foreach (var node in expected) {
                    var box = Assert.Single(chart.Boxes, box => new FlowchartNode(new SyntaxNode(document, box.Row)).Id.SequenceEqual(node.GetProperty("id").GetString()));
                    Assert.Equal(node.GetProperty("fill").GetString(), box.Fill is { } fill ? $"#{fill:x6}" : null);
                    Assert.Equal(node.GetProperty("stroke").GetString(), $"#{box.Stroke:x6}");
                }
                scene = builder.Build(size.X, size.Y);
            }
            else {
                Assert.True(CartesianLowering.Lower(document, options, null, out var builder, out var size));
                var bars = builder.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
                Assert.Equal(expected.Length * 2, bars.Length);
                Assert.Equal(expected.SelectMany(item => new[] { item.GetProperty("fill").GetString(), item.GetProperty("fill").GetString() }), bars.Select(bar => $"#{bar.Ink.Rgb:x6}"));
                scene = builder.Build(size.X, size.Y);
            }
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Snapshot(document));
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            foreach (var value in expected)
                Assert.Contains(value.GetProperty("fill").GetString()!, svg);
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
            foreach (var value in expected)
                Assert.True(ContainsColor(raster, value.GetProperty("fill").GetString()!));
        }
    }
    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (var node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }
    private static bool ContainsColor(RgbaRaster raster, string value) {
        int rgb = int.Parse(value.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var pixels = raster.Pixels.Span;
        for (int i = 0; i < pixels.Length; i += 4)
            if (pixels[i] == (byte)(rgb >> 16) && pixels[i + 1] == (byte)(rgb >> 8) && pixels[i + 2] == (byte)rgb && pixels[i + 3] == 255)
                return true;
        return false;
    }
    [Theory]
    [InlineData(false, "#123456")]
    [InlineData(true, "#654321")]
    public void HostResolver_ReceivesRawListsAndOriginalSpansBeforePaletteConsumption(bool replace, string color) {
        const string palette = "[\"\\u0023123456\",\"\\u0023abcdef\"]";
        using var context = new MermaidParserContext();
        var document = context.Parse(Init(palette));
        var capture = new Capture { Override = replace };
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { ThemeValueResolver = capture }));
        var call = Assert.Single(capture.Calls);
        Assert.Equal("borderColorArray", call.Name);
        Assert.Equal(palette, call.Value);
        Assert.Equal(palette, document.Text(call.Span).ToString());
        Assert.Contains(color, SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }
    [Theory]
    [InlineData("[\"\\u0023123456\",\"unrecognized\"]")]
    [InlineData("[\"\\\\u0023123456\"]")]
    public void InvalidDecodedPalettes_FallBackAtomicallyWithoutDoubleDecoding(string palette) {
        using var context = new MermaidParserContext();
        var document = context.Parse(Init(palette));
        var options = new PixelLayoutOptions();
        var baseline = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("%%{init: {\"agentflow\":{\"theme\":\"redux-color\"}}}%%\n" + Agent, options), new RasterOptions());
        for (int repeat = 0; repeat < 2; repeat++) {
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
            Assert.Equal(baseline, SvgEncoder.EncodeToString(scene, new RasterOptions()));
            var warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.AgentflowConfigInvalid, warning.Code);
            Assert.Equal(palette, document.Text(warning.Span).ToString());
        }
    }
    [Fact]
    public void YamlSingleQuotedArrayEntries_KeepLiteralBackslashes() {
        string source = "---\nconfig:\n  agentflow: {theme: redux-color}\n  themeVariables:\n    borderColorArray: ['\\u0023123456']\n---\n" + Agent;
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        var warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.AgentflowConfigInvalid, warning.Code);
        Assert.Equal("['\\u0023123456']", document.Text(warning.Span).ToString());
        Assert.DoesNotContain("#123456", SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }
    [Theory]
    [InlineData("[\"#123456\",\"unrecognized\"]")]
    [InlineData("[\"#123456\",\"\\\\u0023abcdef\"]")]
    [InlineData("[\"\\\"#123456\\\"\"]")]
    public void InvalidXyPalettes_KeepAllDefaultSeriesColors(string palette) {
        const string body = "xychart\nx-axis [A,B]\ny-axis 0 --> 10\nbar [2,8]\nbar [4,6]";
        foreach (var theme in Themes) {
            using var context = new MermaidParserContext();
            var document = context.Parse("%%{init: {\"theme\":\"base\",\"themeVariables\":{\"xyChartPlotColorPalette\":" + palette + "}}}%%\n" + body);
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string baseline = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("%%{init: {\"theme\":\"base\"}}%%\n" + body, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
                Assert.Equal(baseline, SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Assert.Equal(DiagnosticCode.ThemeVariableDropped, Assert.Single(document.Diagnostics.ToArray()).Code);
            }
        }
    }
    [Fact]
    public void DisablingSourceTheme_PreservesHostPalettesAndSkipsPaletteResolvers() {
        using var context = new MermaidParserContext();
        var document = context.Parse(Init("[\"\\u0023123456\"]"));
        var capture = new Capture();
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Default, ThemeValueResolver = capture };
        var actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        var baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Agent, options));
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        Assert.Empty(capture.Calls);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
