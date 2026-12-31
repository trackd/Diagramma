using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Cartesian;
using Diagramma.Mermaid.Diagrams.Sankey;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

[Collection(SerialImaging.Name)]
public sealed class ChartConfigurationTests {
    private const string XY = "xychart\nx-axis [Jan,Feb,Mar]\ny-axis \"Orders\" 0 --> 100\nbar [20,60,80]\nline [30,50,90]";
    private const string Sankey = "sankey-beta\nSource,First,8\nSource,Second,4\nFirst,Finish,8\nSecond,Finish,4";
    private static JsonDocument Corpus(string type) => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", type + "-configuration.json")));
    private static IEnumerable<DiagramTheme> Themes => [DiagramTheme.Classic, DiagramTheme.Default];
    private static string Init(string type, string settings, string? body = null) => "%%{init: {\"" + (type == "xychart" ? "xyChart" : type) + "\": {" + settings + "}}}%%\n" + (body ?? (type == "xychart" ? XY : Sankey));
    private static object[] Syntax(MermaidDocument document) {
        var result = new List<object>();
        foreach (var node in document.Descendants<SyntaxNode>())
            result.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return result.ToArray();
    }
    private static XDocument Svg(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
    private static double[] Values(ChartData data) {
        double[] x = [], y = [];
        int count = data.CopyTo(ref x, ref y);
        return y[..count];
    }
    private static float Number(XElement element, string key) => float.Parse(element.Attribute(key)!.Value, CultureInfo.InvariantCulture);
    private static XElement[] Nodes(PixelScene scene) => Svg(scene).Descendants().Where(element => element.Name.LocalName == "rect"
        && (string?)element.Attribute("fill") is "#4e79a7" or "#f28e2c" or "#e15759" or "#76b7b2").ToArray();
    public static TheoryData<string, string, bool> ReferenceCases {
        get {
            var result = new TheoryData<string, string, bool>();
            foreach (string type in new[] { "xychart", "sankey" }) {
                using var corpus = Corpus(type);
                foreach (var entry in corpus.RootElement.GetProperty("cases").EnumerateArray())
                    foreach (bool crlf in new[] { false, true })
                        result.Add(type, entry.GetProperty("id").GetString()!, crlf);
            }
            return result;
        }
    }
    [Theory]
    [MemberData(nameof(ReferenceCases))]
    public void SourceMerge_MatchesReferenceAndRetainsChartData(string type, string id, bool crlf) {
        using var corpus = Corpus(type);
        var entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        bool Authored(string key) => source.Contains("\"" + key + "\":", StringComparison.Ordinal) || source.Contains(key + ":", StringComparison.Ordinal);
        foreach (var theme in Themes) {
            using var context = new MermaidParserContext();
            var document = context.ParseReused(source);
            var before = Syntax(document);
            var expected = entry.GetProperty("config");
            var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(before, Syntax(document));
            if (Authored("width") && expected.TryGetProperty("width", out var width))
                Assert.Equal(width.GetInt32(), scene.GetSize().Width);
            if (Authored("height") && expected.TryGetProperty("height", out var height))
                Assert.Equal(height.GetInt32(), scene.GetSize().Height);
            if (id == "scopedTheme")
                Assert.Equal((theme.Tokens.Family != ThemeFamily.Classic ? DiagramTheme.Dark : DiagramTheme.ClassicDark).Background, scene.Theme!.Background);
            var model = scene.Chart!.Model;
            if (type == "xychart") {
                Assert.Equal([20d, 60d, 80d], Values(model.Series[0].Data));
                Assert.Equal([30d, 50d, 90d], Values(model.Series[1].Data));
                Assert.Equal(["Jan", "Feb", "Mar"], model.XAxis.Categories!);
                Assert.Equal(id == "horizontal", model.Horizontal);
            }
            else {
                var content = Assert.IsType<FlowContent>(model.Content);
                Assert.Equal(["Source", "First", "Second", "Finish"], content.Places);
                Assert.Equal([new ChartFlow(0, 1, 8), new ChartFlow(0, 2, 4), new ChartFlow(1, 3, 8), new ChartFlow(2, 3, 4)], content.Flows);
                if (Authored("nodeWidth") && expected.TryGetProperty("nodeWidth", out var nodeWidth))
                    Assert.Equal(nodeWidth.GetSingle(), content.Look!.NodeWidth);
                if (Authored("nodePadding") && expected.TryGetProperty("nodePadding", out var padding))
                    Assert.Equal(padding.GetSingle(), content.Look!.NodePadding);
                if (Authored("showValues") && expected.TryGetProperty("showValues", out var show))
                    Assert.Equal(show.GetBoolean(), content.Look!.ShowValues);
                if (Authored("prefix") && expected.TryGetProperty("prefix", out var prefix))
                    Assert.Equal(prefix.GetString(), content.Look!.Prefix);
                if (Authored("suffix") && expected.TryGetProperty("suffix", out var suffix))
                    Assert.Equal(suffix.GetString(), content.Look!.Suffix);
                if (Authored("nodeAlignment") && expected.TryGetProperty("nodeAlignment", out var alignment))
                    Assert.Equal(alignment.GetString(), content.Look!.Alignment);
            }
        }
    }
    [Theory]
    [InlineData("horizontal", "xychart", true)]
    [InlineData("horizontal", "xychart vertical", false)]
    [InlineData("vertical", "xychart horizontal", true)]
    public void CartesianOrientation_ControlsActualBarsAndHonorsHeader(string configured, string header, bool horizontal) {
        foreach (var theme in Themes) {
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init("xychart", "\"chartOrientation\": \"" + configured + "\", \"width\":520, \"height\":360",
                header + "\nx-axis [A,B]\ny-axis 0 --> 100\nbar [20,80]"), new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Equal(horizontal, scene.Chart!.Model.Horizontal);
            Assert.Equal((520, 360), scene.GetSize());
            var bars = Svg(scene).Descendants().Where(element => element.Name.LocalName == "rect" && element.Attribute("x") is not null
                && element.Attribute("fill") is { Value: not "none" }).ToArray();
            Assert.Equal(2, bars.Length);
            Assert.Equal(horizontal, Number(bars[0], "x") == Number(bars[1], "x") && Number(bars[0], "y") != Number(bars[1], "y"));
        }
    }
    [Fact]
    public void SankeyMetricsAndLabels_ChangeNodeWidthsGapsAndVisibleText() {
        foreach (var theme in Themes) {
            PixelScene Arrange(int padding, bool values) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init("sankey", $"\"width\":700, \"height\":400, \"nodeWidth\":24, \"nodePadding\":{padding}, \"showValues\":{values.ToString().ToLowerInvariant()}, \"prefix\":\"$\", \"suffix\":\" units\""), new PixelLayoutOptions { DefaultTheme = theme }));
            var small = Arrange(2, true);
            var large = Arrange(40, true);
            var hidden = Arrange(40, false);
            var nodes = Nodes(small);
            Assert.Equal(4, nodes.Length);
            Assert.All(nodes, node => Assert.Equal(24, Number(node, "width"), 2));
            float Gap(XElement[] all) {
                var first = all.Single(node => node.Attribute("fill")!.Value == "#f28e2c");
                var second = all.Single(node => node.Attribute("fill")!.Value == "#e15759");
                return Number(second, "y") - Number(first, "y") - Number(first, "height");
            }
            Assert.Equal(38, Gap(Nodes(large)) - Gap(nodes), 2);
            string[] Labels(PixelScene scene) => Svg(scene).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
            Assert.Contains(Labels(small), label => label.Contains("$12 units", StringComparison.Ordinal));
            Assert.Contains("Source", Labels(hidden));
            Assert.DoesNotContain(Labels(hidden), label => label.Contains('$') || label.Contains(" units", StringComparison.Ordinal));
        }
    }
    public static TheoryData<string, string, string> InvalidValues {
        get {
            var result = new TheoryData<string, string, string>();
            foreach (string type in new[] { "xychart", "sankey" })
                foreach (string key in new[] { "width", "height" })
                    foreach (string value in new[] { "-1", "0", "16385", "1e999", "true", "{}", "[]" })
                        result.Add(type, key, value);
            foreach (string key in new[] { "nodeWidth", "nodePadding" })
                foreach (string value in new[] { "-1", "16385", "1e999", "true", "{}", "[]" })
                    result.Add("sankey", key, value);
            foreach (string value in new[] { "\"false\"", "1", "{}", "[]" })
                result.Add("sankey", "showValues", value);
            result.Add("sankey", "nodeAlignment", "\"unknown\"");
            result.Add("xychart", "chartOrientation", "\"unknown\"");
            result.Add("sankey", "prefix", "1");
            result.Add("sankey", "suffix", "false");
            return result;
        }
    }
    [Fact]
    public void SankeyAlignment_MovesShortBranchesWithoutChangingFlows() {
        const string body = "sankey-beta\nA,B,4\nB,C,4\nA,D,2\nE,C,1";
        foreach (var theme in Themes) {
            PixelScene Arrange(string alignment) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init("sankey", $"\"width\":800, \"height\":500, \"nodeAlignment\":\"{alignment}\"", body), new PixelLayoutOptions { DefaultTheme = theme }));
            float X(PixelScene scene, string color) => Number(Svg(scene).Descendants().Single(element => element.Name.LocalName == "rect" && element.Attribute("fill")?.Value == color), "x");
            var left = Arrange("left");
            var right = Arrange("right");
            var center = Arrange("center");
            var justify = Arrange("justify");
            Assert.True(X(right, "#59a14f") > X(left, "#59a14f"));
            Assert.True(X(center, "#59a14f") > X(left, "#59a14f"));
            Assert.True(X(justify, "#76b7b2") > X(left, "#76b7b2"));
            var expected = Assert.IsType<FlowContent>(left.Chart!.Model.Content).Flows;
            foreach (var scene in new[] { right, center, justify })
                Assert.Equal(expected, Assert.IsType<FlowContent>(scene.Chart!.Model.Content).Flows);
        }
    }
    [Fact]
    public void NumericLimitsAndNumericStrings_AreExplicitAndFinite() {
        using var context = new MermaidParserContext();
        var maximum = context.ParseReused(Init("sankey", "\"width\":16384, \"height\":16384, \"nodeWidth\":0, \"nodePadding\":0"));
        var size = SankeyConfiguration.SankeySize(maximum);
        Assert.Equal(16384, size.Width);
        Assert.Equal(16384, size.Height);
        Assert.Equal(0, size.NodeWidth);
        Assert.Equal(0, size.NodePadding);
        Assert.Empty(maximum.Diagnostics.ToArray());
        var quoted = context.ParseReused(Init("xychart", "\"width\":\"520.5\", \"height\":\"360\""));
        Assert.Equal((521, 360), CartesianConfiguration.CartesianSize(quoted));
        Assert.Empty(quoted.Diagnostics.ToArray());
    }
    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void InvalidSettings_WarnOnceAndUseAppearanceFallbacks(string type, string key, string value) {
        foreach (var theme in Themes) {
            using var context = new MermaidParserContext();
            var document = context.ParseReused(Init(type, "\"" + key + "\":" + value));
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            var baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(type == "xychart" ? XY : Sankey, options));
            for (int repeat = 0; repeat < 2; repeat++) {
                var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(baseline.GetSize(), scene.GetSize());
                var warning = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                Assert.Contains(value, document.Text(warning.Span).ToString());
            }
        }
    }
    [Fact]
    public void ConfiguredExports_RetainLabelsAndCpuInk() {
        foreach (string type in new[] { "xychart", "sankey" }) {
            foreach (var theme in Themes) {
                var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Init(type, "\"width\":520, \"height\":360"), new PixelLayoutOptions { DefaultTheme = theme }));
                string text = string.Join(" ", Svg(scene).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
                foreach (string label in type == "xychart" ? new[] { "Jan", "Feb", "Mar", "Orders" } : new[] { "Source", "First", "Second", "Finish" })
                    Assert.Contains(label, text);
                var raster = new RgbaRaster();
                scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
                Assert.Equal((520, 360), (raster.Width, raster.Height));
                var pixels = raster.Pixels.Span;
                bool ink = false;
                for (int i = 4; i < pixels.Length && !ink; i += 4)
                    ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
                Assert.True(ink);
            }
        }
    }
}
