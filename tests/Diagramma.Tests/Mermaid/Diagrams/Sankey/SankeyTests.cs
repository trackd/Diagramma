using System.Numerics;
using System.Xml.Linq;
using Diagramma.Charts;
namespace Diagramma.Tests.Mermaid.Diagrams.Sankey;

public sealed class SankeyTests {
    [Theory]
    // Mermaid trims a quoted name, removes directives and comment lines first, and drops a classDef line's last `;`.
    [InlineData("sankey\na,b,1\n a ,c,2\n\" a \",d,3", "a|b|c|d")]
    [InlineData("sankey\n\"a\n%% c\nb\",d,1\na,%%{init: {}}%%e,1", "a\nb|d|a|e")]
    [InlineData("sankey\nclassDef a:#f;b,c,1", "classDef a:#fb|c")]
    public void NodeNames_ReadAsMermaid13Does(string source, string names) =>
        Assert.Equal(names.Split('|'), Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })).Parts
            .Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Text ?? ""));

    [Theory]
    [InlineData("A,B,0\nA,C,0\nB,D,0\nC,D,0")]
    [InlineData("A,B,4\nA,C,0\nB,D,4\nC,D,0")]
    public void PixelSankey_ZeroNodeLabelsRemainInsideTheRequestedCanvas(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sankey-beta\n" + body);
        Assert.True(SankeyLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Equal(4, builder.Labels.Count);
        foreach (GeometryLabel label in builder.Labels) {
            Assert.InRange(label.Left, 0, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X);
            Assert.InRange(label.Y - (label.LineHeight / 2), 0, size.Y);
            Assert.InRange(label.Y + (label.LineHeight / 2), 0, size.Y);
        }
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PixelSankey_ZeroFlowsKeepLabelsAndZeroHitValues(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sankey-beta\nA,B,0");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        Assert.Empty(document.Diagnostics.ToArray());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(new[] { "A 0", "B 0" }, root.Descendants(ns + "text").Select(label => label.Value).ToArray());
        XElement ribbon = Assert.Single(root.Descendants(ns + "polygon"));
        Vector2[] points = ribbon.Attribute("points")!.Value.Split(' ').Select(pair => pair.Split(',').Select(value => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).Select(pair => new Vector2(pair[0], pair[1])).ToArray();
        Assert.All(points, point => Assert.True(float.IsFinite(point.X) && float.IsFinite(point.Y)));
        Vector2 center = (points[16] + points[^17]) / 2;
        ChartHit hit = scene.Chart!.HitTest(center)!.Value;
        Assert.Equal(0, hit.Series);
        Assert.Equal(0, hit.Index);
        Assert.Equal(0, hit.Y);
        Assert.Equal("A → B", scene.Chart.DescribeX(hit));
        Assert.InRange(points.Max(point => point.Y) - points.Min(point => point.Y), 0.99f, 1.01f);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.InRange(raster.Width, 1, 2048);
        Assert.InRange(raster.Height, 1, 2048);
        int pixel = (((int)center.Y * raster.Width) + (int)center.X) * 4;
        Assert.False(raster.Pixels.Span.Slice(pixel, 4).SequenceEqual(raster.Pixels.Span[..4]));
    }
    [Theory]
    [InlineData("source", "#4e79a7", "#4e79a7")]
    [InlineData("target", "#f28e2c", "#e15759")]
    [InlineData("#123456", "#123456", "#123456")]
    [InlineData("red", "#ff0000", "#ff0000")]
    public void PixelSankey_LinkColorConfigurationControlsLinkPaint(string value, string first, string second) {
        string source = $"---\nconfig:\n  sankey:\n    linkColor: '{value}'\n---\nsankey-beta\nA,B,4\nA,C,2";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement[] links = root.Descendants(svg + "polygon").ToArray();
        Assert.Equal(2, links.Length);
        Assert.Equal([first, second], links.Select(link => (string)link.Attribute("fill")!).ToArray());
        Assert.All(links, link => Assert.Equal("0.5", (string?)link.Attribute("fill-opacity")));
        Assert.Empty(root.Descendants(svg + "linearGradient"));
    }

    [Fact]
    public void PixelSankey_NodeColorsAffectNodesAndGradientStops() {
        const string source = "%%{init: {'sankey': {'nodeColors': {'A': '#112233', 'B': '#abcdef'}}}}%%\nsankey-beta\nA,B,4";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement gradient = Assert.Single(root.Descendants(svg + "linearGradient"));
        Assert.Equal(["#112233", "#abcdef"], gradient.Elements(svg + "stop").Select(stop => (string)stop.Attribute("stop-color")!).ToArray());
        Assert.Contains(root.Descendants(svg + "rect"), node => (string?)node.Attribute("fill") == "#112233");
        Assert.Contains(root.Descendants(svg + "rect"), node => (string?)node.Attribute("fill") == "#abcdef");
    }

    [Fact]
    public void PixelSankey_CustomNodeColorsDoNotConsumeDefaultPalette() {
        const string source = "%%{init: {'sankey': {'nodeColors': {'A': '#112233', 'B': '#abcdef'}}}}%%\nsankey-beta\nA,B,4\nA,C,2\nB,D,4";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        string[] colors = root.Descendants(svg + "rect").Where(node => node.Attribute("x") is not null)
            .Select(node => (string)node.Attribute("fill")!).ToArray();
        Assert.Equal(["#112233", "#abcdef", "#4e79a7", "#f28e2c"], colors);
    }

    [Fact]
    public void PixelSankey_InvalidLinkColorWarnsAndUsesGradient() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'sankey': {'linkColor': 'not-a-color'}}}%%\nsankey-beta\nA,B,4");
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Severity == DiagnosticSeverity.Warning);
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Single(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "linearGradient"));
    }

    [Fact]
    public void PixelSankey_UsesTableauColorsAndGradientsBetweenNodes() {
        PixelScene scene = MermaidDiagram.Arrange("sankey-beta\nA,B,4\nA,C,2\nB,C,1", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { Scale = 2 })).Root!;
        XElement[] gradients = root.Descendants(svg + "linearGradient").ToArray();
        Assert.Equal(3, gradients.Length);
        Assert.Equal(3, gradients.Select(g => (string?)g.Attribute("id")).Distinct().Count());
        Assert.Equal(["#4e79a7", "#f28e2c"], gradients[0].Elements(svg + "stop").Select(s => (string)s.Attribute("stop-color")!).ToArray());
        Assert.Equal(["#4e79a7", "#e15759"], gradients[1].Elements(svg + "stop").Select(s => (string)s.Attribute("stop-color")!).ToArray());
        Assert.Equal("0.5", (string?)gradients[0].Elements(svg + "stop").First().Attribute("stop-opacity"));
        Assert.Equal("userSpaceOnUse", (string?)gradients[0].Attribute("gradientUnits"));
        Assert.Contains(root.Descendants(svg + "rect"), r => (string?)r.Attribute("fill") == "#4e79a7");
        Assert.Contains(root.Descendants(svg + "rect"), r => (string?)r.Attribute("fill") == "#f28e2c");
    }

    [Fact]
    public void PixelSankey_TableauPaletteWrapsInNodeOrder() {
        string source = "sankey-beta\n" + string.Join('\n', Enumerable.Range(1, 10).Select(i => $"A,N{i},1"));
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement[] gradients = root.Descendants(svg + "linearGradient").ToArray();
        Assert.Equal("#bab0ab", (string?)gradients[8].Elements(svg + "stop").Last().Attribute("stop-color"));
        Assert.Equal("#4e79a7", (string?)gradients[9].Elements(svg + "stop").Last().Attribute("stop-color"));
    }

    [Fact]
    public void PixelSankey_UsesInlineValuesAndPlacesFinalLabelBeforeNode() {
        PixelScene scene = MermaidDiagram.Arrange("sankey-beta\nSource,Destination,9", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement source = Assert.Single(root.Descendants(svg + "text"), e => e.Value == "Source 9");
        XElement destination = Assert.Single(root.Descendants(svg + "text"), e => e.Value == "Destination 9");
        XElement[] nodes = root.Descendants(svg + "rect").Where(e => e.Attribute("x") is not null).ToArray();
        Assert.Equal(2, nodes.Length);
        Assert.True(float.Parse((string)source.Attribute("x")!, System.Globalization.CultureInfo.InvariantCulture)
            > float.Parse((string)nodes[0].Attribute("x")!, System.Globalization.CultureInfo.InvariantCulture));
        Assert.True(float.Parse((string)destination.Attribute("x")!, System.Globalization.CultureInfo.InvariantCulture)
            < float.Parse((string)nodes[1].Attribute("x")!, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void PixelSankey_UsesMermaidNodePadding() {
        PixelScene scene = MermaidDiagram.Arrange("sankey-beta\nA,B,6\nA,C,3", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement b = Assert.Single(root.Descendants(svg + "rect"), e => (string?)e.Attribute("fill") == "#f28e2c");
        XElement c = Assert.Single(root.Descendants(svg + "rect"), e => (string?)e.Attribute("fill") == "#e15759");
        static float Number(XElement element, string name) {
            return float.Parse((string)element.Attribute(name)!, System.Globalization.CultureInfo.InvariantCulture);
        }
        // Mermaid 13 adds 15 to the node padding of 12 while values are shown (the default), in every theme.
        Assert.InRange(Number(c, "y") - Number(b, "y") - Number(b, "height"), 26.98f, 27.02f);
    }

    [Fact]
    public void Mermaid13_UsesReferenceCanvasAndNodeGeometry() {
        const string source = "sankey-beta\nSource,Build,6\nSource,Test,3\nBuild,Release,6\nTest,Release,3";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(600, scene.GetSize().Width);
        Assert.Equal(400, scene.GetSize().Height);
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement[] nodes = root.Descendants(svg + "rect").Where(rect => rect.Attribute("x") is not null).ToArray();
        Assert.Equal(["0", "295", "295", "590"], nodes.Select(node => node.Attribute("x")!.Value));
        Assert.All(nodes, node => Assert.Equal("10", node.Attribute("width")!.Value));
        float bottomOfBuild = float.Parse(nodes[1].Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture)
            + float.Parse(nodes[1].Attribute("height")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        float topOfTest = float.Parse(nodes[2].Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(topOfTest - bottomOfBuild, 26.98f, 27.02f);
        Assert.All(root.Descendants(svg + "text"), label => Assert.Equal("14", label.Attribute("font-size")!.Value));
        Assert.NotNull(scene.Chart!.HitTest(new Vector2(5, 200)));
        Assert.Equal(320, MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 320 }).GetSize().Width);
        Assert.Equal(600, MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).GetSize().Width);
    }

    // Mermaid 13 orders and places nodes by its d3-sankey port's relaxation (diagram-sankey layout/d3-sankey.ts:257-455); the
    // docs' energy sample's sources then run top to bottom in this order, as Mermaid 13 draws them.
    [Fact]
    public void Mermaid13_EnergySampleKeepsMermaidsSourceOrder() {
        string directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance");
        using var corpus = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "mermaid13-corpus.json")));
        string source = corpus.RootElement.GetProperty("cases").EnumerateArray()
            .First(item => item.GetProperty("id").GetString() == "sankey-v12-specs/v12-docs/sankey.md#1").GetProperty("source").GetString()!;
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        static float Number(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, System.Globalization.CultureInfo.InvariantCulture);
        }
        // The first column's labels, right of its bars (x 0, 10 wide, then a gap of 6), top to bottom.
        string[] order = root.Descendants(svg + "text").Where(text => text.Attribute("x")?.Value == "16")
            .OrderBy(text => Number(text, "y")).Select(text => text.Value).ToArray();
        string[] expected = ["Nuclear", "Agricultural 'waste'", "Marine algae", "UK land based bioenergy", "Coal imports", "Biomass imports", "Coal reserves",
            "Other waste", "Gas reserves", "Gas imports", "Hydro", "Geothermal", "Pumped heat", "Solar", "Tidal", "Wave", "Wind", "Biofuel imports",
            "Oil reserves", "Oil imports"];
        Assert.Equal(expected.Length, order.Length);
        Assert.Equal(expected, order.Select(text => expected.First(name => text.StartsWith(name, StringComparison.Ordinal))));
    }

    [Fact]
    public void Mermaid13_ManyNodesStayWithinPlotHeight() {
        string source = "sankey-beta\n" + string.Join('\n', Enumerable.Range(1, 25).Select(i => $"A,N{i},1"));
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement[] nodes = root.Descendants(svg + "rect").Where(rect => rect.Attribute("x") is not null).ToArray();
        Assert.Equal(26, nodes.Length);
        // The first node's label stands over the plot, for which 13.0.0 makes the canvas 416 px tall and starts the plot that much lower.
        Assert.Equal("0 0 600 416", (string?)root.Attribute("viewBox"));
        float top = nodes.Min(node => float.Parse(node.Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture));
        Assert.InRange(top, 0, 16);
        Assert.All(nodes, node => {
            float y = float.Parse(node.Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture);
            float height = float.Parse(node.Attribute("height")!.Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.InRange(y - top + height, 0, 400.02f);
        });
    }

    [Fact]
    public void Mermaid13_SourceDimensionsRespectOverridesAndHostWidth() {
        const string source = "---\nconfig:\n  sankey:\n    width: 420\n    height: 260\n    nodeWidth: 18\n    nodePadding: 5\n---\n"
            + "%%{init: {'sankey': {'width': 500.1, 'nodePadding': 9}}}%%\nsankey-beta\nA,B,6\nA,C,3";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene scene = MermaidDiagram.Arrange(source, options);
        Assert.Equal(501, scene.GetSize().Width);
        Assert.Equal(260, scene.GetSize().Height);
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement[] nodes = root.Descendants(svg + "rect").Where(rect => rect.Attribute("x") is not null).ToArray();
        Assert.All(nodes, node => Assert.Equal("18", node.Attribute("width")!.Value));
        float bottom = float.Parse(nodes[1].Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture)
            + float.Parse(nodes[1].Attribute("height")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        float next = float.Parse(nodes[2].Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(next - bottom, 23.98f, 24.02f);
        Assert.Equal(320, MermaidDiagram.Arrange(source, options with { Width = 320 }).GetSize().Width);
    }

    [Fact]
    public void Mermaid13_InvalidSourceDimensionsWarnAndUseDefaults() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'sankey': {'width': -1, 'height': 'bad', 'nodeWidth': {}, 'nodePadding': -2}}}%%\nsankey-beta\nA,B,1");
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(600, scene.GetSize().Width);
        Assert.Equal(400, scene.GetSize().Height);
        Assert.Equal(4, document.Diagnostics.ToArray().Count(diagnostic => diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Severity == DiagnosticSeverity.Warning));
    }

    [Fact]
    public void Mermaid13_SourceValueLabelsCanBeFormattedOrHidden() {
        const string body = "sankey-beta\nA,B,1.234\nA,C,2";
        const string format = "---\nconfig:\n  sankey:\n    prefix: '$'\n    suffix: ' units'\n---\n";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        XNamespace svg = "http://www.w3.org/2000/svg";
        static XElement[] Labels(string source, PixelLayoutOptions options) {
            XNamespace ns = "http://www.w3.org/2000/svg";
            return XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions())).Descendants(ns + "text").ToArray();
        }
        Assert.Contains(Labels(format + body, options), label => label.Value == "B $1.23 units");
        XElement[] hidden = Labels(format + "%%{init: {'sankey': {'showValues': false}}}%%\n" + body, options);
        Assert.Equal(["A", "B", "C"], hidden.Select(label => label.Value));
        PixelScene hiddenScene = MermaidDiagram.Arrange(format + "%%{init: {'sankey': {'showValues': false}}}%%\n" + body, options);
        XElement[] nodes = XDocument.Parse(FlatSvg.EncodeToString(hiddenScene, new RasterOptions())).Descendants(svg + "rect").Where(rect => rect.Attribute("x") is not null).ToArray();
        float bottom = float.Parse(nodes[1].Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture)
            + float.Parse(nodes[1].Attribute("height")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        float next = float.Parse(nodes[2].Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(next - bottom, 11.98f, 12.02f);
    }

    [Fact]
    public void Mermaid13_InvalidValueLabelSettingsWarnAndUseDefaults() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'sankey': {'showValues': 'false', 'prefix': 10, 'suffix': {}}}}%%\nsankey-beta\nA,B,1");
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "text"), label => label.Value == "A 1");
        Assert.Equal(3, document.Diagnostics.ToArray().Count(diagnostic => diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Severity == DiagnosticSeverity.Warning));
    }

    [Theory]
    [InlineData("justify", "590", "0")]
    [InlineData("left", "295", "0")]
    [InlineData("right", "590", "295")]
    [InlineData("center", "295", "295")]
    public void Mermaid13_NodeAlignmentPositionsShortBranches(string alignment, string leafX, string sourceX) {
        string source = $"%%{{init: {{'sankey': {{'nodeAlignment': '{alignment}'}}}}}}%%\nsankey-beta\nA,B,1\nA,C,1\nC,D,1\nE,D,1";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] nodes = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "rect").Where(rect => rect.Attribute("x") is not null).ToArray();
        Assert.Equal(leafX, nodes[1].Attribute("x")!.Value);
        Assert.Equal(sourceX, nodes[4].Attribute("x")!.Value);
    }

    [Fact]
    public void Mermaid13_InvalidAlignmentWarnsAndUsesJustify() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'sankey': {'nodeAlignment': 'diagonal'}}}%%\nsankey-beta\nA,B,1\nA,C,1\nC,D,1");
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement leaf = Assert.Single(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "rect"),
            rect => (string?)rect.Attribute("fill") == "#f28e2c");
        Assert.Equal("590", leaf.Attribute("x")!.Value);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Mermaid13_OrdersLinkAttachmentsByOtherNodePosition() {
        const string source = "sankey-beta\nA,X,1\nB,X,1\nB,Y,1\nA,Y,1";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] links = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "polygon").ToArray();
        Assert.Equal(4, links.Length);
        static float DestinationTop(XElement link) {
            string[] points = link.Attribute("points")!.Value.Split(' ');
            return float.Parse(points[32].Split(',')[1], System.Globalization.CultureInfo.InvariantCulture);
        }
        Assert.True(DestinationTop(links[3]) < DestinationTop(links[2]));
    }

    [Fact]
    public void Mermaid13_UnbalancedNodeAttachesIncomingLinksAtTop() {
        PixelScene scene = MermaidDiagram.Arrange("sankey-beta\nA,X,1\nX,B,2", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement node = Assert.Single(root.Descendants(svg + "rect"), rect => (string?)rect.Attribute("fill") == "#f28e2c");
        XElement first = root.Descendants(svg + "polygon").First();
        string destination = first.Attribute("points")!.Value.Split(' ')[32].Split(',')[1];
        Assert.Equal(node.Attribute("y")!.Value, destination);
    }

    /// <summary>
    /// The text is Mermaid 13's network (diagram-sankey ascii/network.ts): a rail per node headed by its name and total, a row per
    /// flow with its value, crossing the rails between its ends.
    /// </summary>
    [Theory]
    [InlineData("sankey-beta\nSource,A,6\nSource,B,3\nA,End,6\nB,End,3",
        "Source 9 A 6   B 3   End 9\n├─6─────►┤     │     │\n└─3──────╪────►┤     │\n         └─6───╪────►┤\n               └─3──►┘")]
    [InlineData("sankey-beta\n\"Source, main\",\"A \"\"quoted\"\"\",2.5\n\"A \"\"quoted\"\"\",End,2.5",
        "Source, main 2.5 A \"quoted\" 2.5 End 2.5\n└─2.5───────────►┤              │\n                 └─2.5─────────►┘")]
    // Totals are rounded to two decimals, a flow is written as given, and prefix and suffix go on both; showValues takes the totals off.
    [InlineData("%%{init: {\"sankey\":{\"showValues\":false,\"prefix\":\"$\",\"suffix\":\"k\"}}}%%\nsankey-beta\nA,B,1.005\nA,C,2",
        "A           B C\n├─$1.005k──►┘ │\n└─$2k────────►┘")]
    [InlineData("sankey-beta\nA,B,1.005\nA,C,2", "A 3.01    B 1 C 2\n├─1.005──►┘   │\n└─2──────────►┘")]
    // A flow that is not a number of zero or more is 0, as Mermaid 13 reads it.
    [InlineData("sankey-beta\nA,B,0", "A 0   B 0\n└─0──►┘")]
    [InlineData("sankey-beta\nA,B,-1", "A 0   B 0\n└─0──►┘")]
    [InlineData("sankey-beta\nA,B,NaN", "A 0   B 0\n└─0──►┘")]
    [InlineData("sankey-beta\nA,B,Infinity", "A 0   B 0\n└─0──►┘")]
    public void Text_IsMermaid13sNetwork(string source, string expected) =>
        Assert.Equal(expected, MermaidDiagram.ArrangeText(source)!.ToText(CellCharset.Unicode));

    [Fact]
    public void Sankey_CsvQuotedCommasAndEscapedQuotesRemainLiteral() {
        const string source = "sankey-beta\n\"Source, main\",\"A \"\"quoted\"\"\",2.5\n\"A \"\"quoted\"\"\",End,2.5";
        Assert.Equal(new[] { "Source, main", "A \"quoted\"", "End" }, Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })).Parts
            .Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Text ?? ""));
        Assert.StartsWith("Source, main 2.5 A \"quoted\" 2.5 End 2.5\n", MermaidDiagram.ArrangeText(source)!.ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }

    [Fact]
    public void Text_KeysWideNamesWhenTheNetworkIsWiderThanAsked() {
        string text = MermaidDiagram.ArrangeText("sankey-beta\nA long source name,A long target name,1", new TextLayoutOptions { Width = 20 })!.ToText(CellCharset.Unicode);
        Assert.Equal("N1    N2\n└─1──►┘\n\nN1  A long source name 1\nN2  A long target name 1", text);
    }

    [Fact]
    public void FractionalPaths_TranslateWithCaptionWithoutChangingCells() {
        const string content = "sankey-beta\nA,B,3\nA,C,1";
        TextScene original = MermaidDiagram.ArrangeText(content)!;
        TextScene titled = MermaidDiagram.ArrangeText("---\ntitle: Flow\n---\n" + content)!;
        Assert.NotNull(titled);
        Assert.Contains(original.ToText(), titled.ToText());
    }

    [Theory]
    [InlineData("A,B,1\nB,A,1")]
    [InlineData("A,A,1")]
    [InlineData("\"A,B,1")]
    [InlineData("A,B,1,2")]
    public void InvalidSankeyFlows_RetainSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("sankey-beta\n" + body, out _));
    [Fact]
    public void NodesAndLinks_CountAgainstTheBudgets() {
        // diagram-sankey parser.ts: nodes count against maxNodes and links against maxEdges; the first over each is refused.
        const string chart = "sankey\n\nA,B,1\nB,C,1\nC,D,1\n";
        foreach ((int nodes, int edges, string at, DiagnosticCode code) in new[] { (4, 3, "", DiagnosticCode.TooManyNodes), (3, 3, "D", DiagnosticCode.TooManyNodes), (4, 2, "C,D", DiagnosticCode.TooManyEdges) }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(chart);
            PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = nodes, MaxEdges = edges });
            if (at.Length == 0) {
                Assert.NotNull(scene);
                continue;
            }
            Assert.Null(scene);
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            Assert.Equal(code, error.Code);
            Assert.InRange(error.Span.Start, chart.IndexOf(at, StringComparison.Ordinal) - 4, chart.IndexOf(at, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void ManyNodesAndLinks_DrawUpToMermaidsLimits() {
        // Mermaid 13 takes 10,000 nodes and 5,000 links (core maxNodes, maxEdges): 5,000 links from 5,000 sources to 5,000 targets.
        var source = new System.Text.StringBuilder("sankey\n\n");
        for (int i = 0; i < 5_000; i++)
            source.Append('s').Append(i).Append(",t").Append(i).Append(',').Append(1 + (i % 7)).Append('\n');
        using (MermaidDocument document = SceneParser.Parse(source.ToString())) {
            Assert.True(SankeyLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 10_000, MaxEdges = 5_000 }, null, out _, out _));
            Assert.False(document.HasErrors);
        }
        source.Append("s0,u,1\n");
        using MermaidDocument over = SceneParser.Parse(source.ToString());
        Assert.False(SankeyLayout.Arrange(over, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 10_000, MaxEdges = 5_000 }, null, out _, out _));
        Assert.Contains(over.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Code is DiagnosticCode.TooManyNodes or DiagnosticCode.TooManyEdges);
    }

    /// <summary>
    /// A column of many nodes draws as text, as Mermaid 13 draws it: the cell canvas takes Mermaid's 5,000 links and the
    /// drawing goes up to the cell path's size limit (it stopped at 128 links and 512 rows).
    /// </summary>
    [Theory]
    [InlineData(150)]
    [InlineData(1_000)]
    public void ManyNodesInAColumn_DrawAsText(int count) {
        string source = "sankey-beta\n" + string.Join('\n', Enumerable.Range(0, count).Select(i => "S,T" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",1"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        TextScene scene = Assert.IsType<TextScene>(OrNull.ArrangeText(document));
        Assert.False(document.HasErrors);
        Assert.Contains((count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + ". T" + (count - 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + ": 1", scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }

    /// <summary>
    /// What the layout looks at, at Mermaid's 5,000 links: a few dozen entries a link where no node has many, and no more than six
    /// rounds of a node's links against each other where one has them all. Counted, so that a busy machine does not decide.
    /// </summary>
    [Theory]
    [InlineData("chain", 80 * 5_000L)]
    [InlineData("parallel", 80 * 5_000L)]
    [InlineData("pairs", 80 * 5_000L)]
    [InlineData("random", 400 * 5_000L)]
    [InlineData("hub", 13 * 5_000L * 5_000 / 2)]
    [InlineData("into", 13 * 5_000L * 5_000 / 2)]
    [InlineData("hub and chain", 13 * 5_000L * 5_000 / 2)]
    public void TheMostLinks_TakeABoundedNumberOfSteps(string shape, long most) {
        Assert.True(Steps(shape, 5_000, out long layout, out long labels));
        Assert.InRange(layout, 1, most);
        Assert.InRange(labels, 1, FlowContent.MaxPartSteps + 1_000_000);
    }

    /// <summary>Labels in each other's way are parted to the end up to a chain of 600 nodes; from there on some may stay where they are.</summary>
    [Fact]
    public void LabelsOfALongChain_ArePartedUpToALimit() {
        Assert.True(Steps("chain", 600, out _, out long labels));
        Assert.InRange(labels, 1_000_000, FlowContent.MaxPartSteps - 1);
        Assert.True(Steps("chain", 1_000, out _, out labels));
        Assert.InRange(labels, FlowContent.MaxPartSteps, FlowContent.MaxPartSteps + 1_000_000);
    }

    private static bool Steps(string shape, int links, out long layout, out long labels) {
        var source = new System.Text.StringBuilder("sankey-beta\n");
        var random = new Random(7);
        for (int i = 0; i < links; i++) {
            (string from, string to) = shape switch {
                "chain" => ("a" + i, "a" + (i + 1)),
                "parallel" => ("a", "b"),
                "pairs" => ("a" + i, "b" + i),
                "hub" => ("h", "a" + i),
                "into" => ("a" + i, "h"),
                "hub and chain" => i % 2 == 0 ? ("a" + (i / 2), "a" + ((i / 2) + 1)) : ("a0", "a" + ((i / 2) + 2)),
                _ => random.Next(links) is var one && random.Next(links) is var other && one < other ? ("n" + one, "n" + other) : ("n" + other, "n" + (one + 1)),
            };
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"{from},{to},{1 + (i % 7)}\n");
        }
        FlowContent.t_labelSteps = D3SankeyLayout.t_steps = 0;
        bool drawn = MermaidDiagram.TryArrange(source.ToString(), out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        (layout, labels) = (D3SankeyLayout.t_steps, FlowContent.t_labelSteps);
        return drawn;
    }

    /// <summary>A node with many links has them in the order of the nodes they lead to, whose places the relaxation moves one by one.</summary>
    [Fact]
    public void LinksOfALargeNode_StandInTheOrderOfTheirTargets() {
        const int Count = 300;
        var flows = new List<ChartFlow>();
        var random = new Random(3);
        double[] values = new double[Count + 1];
        for (int i = 1; i <= Count; i++) {
            flows.Add(new(0, i, values[i] = random.Next(1, 50)));
            values[0] += values[i];
        }
        int[] ranks = new int[Count + 1];
        Array.Fill(ranks, 1, 1, Count);
        double[] tops = new double[Count + 1], bottoms = new double[Count + 1], starts = new double[Count], ends = new double[Count];
        _ = D3SankeyLayout.Lay(Count + 1, 2, ranks, flows, values, 0, 4_000, 5, tops, bottoms, starts, ends);
        int[] byStart = [.. Enumerable.Range(0, Count).OrderBy(i => starts[i])], byTarget = [.. Enumerable.Range(0, Count).OrderBy(i => tops[i + 1])];
        Assert.Equal(byTarget, byStart);
    }

    /// <summary>The order that moves entries one by one and the merge it turns to give the same stable order.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(40)]
    [InlineData(1_000)]
    public void AdaptiveOrder_IsTheStableOrder(int count) {
        var random = new Random(count);
        double[] keys = [.. Enumerable.Range(0, count).Select(_ => (double)random.Next((count / 2) + 1))];
        int[] map = [.. Enumerable.Range(0, count).OrderBy(_ => random.Next())];
        foreach (bool byItem in (bool[])[false, true]) {
            foreach (int[] start in (int[][])[[.. Enumerable.Range(0, count)], [.. Enumerable.Range(0, count).Reverse()], [.. Enumerable.Range(0, count).OrderBy(i => keys[i])], [.. map]]) {
                foreach (int[] through in (int[][])[[], map]) {
                    IOrderedEnumerable<int> order = start.OrderBy(i => keys[through.Length == 0 ? i : through[i]]);
                    int[] expected = [.. byItem ? order.ThenBy(i => i) : order], actual = [.. start];
                    int[]? spare = null;
                    _ = AdaptiveOrder.Sort(actual, keys, through, byItem, ref spare);
                    Assert.Equal(expected, actual);
                }
            }
        }
    }

    /// <summary>
    /// A network too wide for its rails is drawn as bands, which say neither what a flow joins nor how much it carries: a row each says it,
    /// and the totals are rounded and written with the prefix and suffix, as in the SVG (it wrote <c>0.30000000000000004</c>).
    /// </summary>
    [Fact]
    public void Bands_ListTheFlowsAndRoundTheTotals() {
        string links = string.Join('\n', Enumerable.Range(0, 100).Select(static i => "Source,Target number " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + (i % 2 == 0 ? ",0.1" : ",0.2")));
        string text = MermaidDiagram.ArrangeText("---\nconfig:\n  sankey:\n    prefix: $\n    suffix: k\n---\nsankey-beta\n" + links)!.ToText(CellCharset.Unicode);
        Assert.Contains("\n1. Source: $15k\n", text, StringComparison.Ordinal);
        Assert.Contains("\nSource → Target number 0: $0.1k\n", text, StringComparison.Ordinal);
        Assert.Contains("\nSource → Target number 99: $0.2k", text, StringComparison.Ordinal);
    }

    /// <summary>A page wider than the network leaves it its own width, the default's or the source's, as in 13.0.0.</summary>
    [Theory]
    [InlineData("", 600)]
    [InlineData("---\nconfig:\n  sankey:\n    width: 900\n---\n", 900)]
    public void WidePage_LeavesTheNetworkItsWidth(string front, int width) =>
        Assert.Equal(width, MermaidDiagram.Arrange(front + "sankey\nA,B,10\nB,C,5", new PixelLayoutOptions { Width = 3000 }).GetSize().Width);
}
