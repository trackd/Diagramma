using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowSvgTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "svg.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void OverlayRegions_ScaleWithTheExportAndOptOutLeavesGeometryIdentical(int scale) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("agentflow-beta\nA[Order]\nclick A href \"/orders\" \"Details\""));
        var raster = new RasterOptions { Scale = scale };
        XElement active = XDocument.Parse(SvgEncoder.EncodeToString(scene, raster)).Root!;
        XElement inert = XDocument.Parse(SvgEncoder.EncodeToString(scene, raster, new SvgOptions { Links = LinkPolicy.None })).Root!;
        XElement overlay = Assert.Single(active.Elements(), element => (string?)element.Attribute("data-interactions") == "true");
        Assert.Equal($"scale({scale})", (string?)overlay.Attribute("transform"));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement polygon = Assert.Single(overlay.Descendants(svg + "polygon"));
        Assert.Equal("all", (string?)polygon.Attribute("pointer-events"));
        Assert.Equal("transparent", (string?)polygon.Attribute("fill"));
        overlay.Remove();
        Assert.True(XNode.DeepEquals(active, inert));
        Assert.Equal("/orders", scene.Parts[0].Link!.Url);
    }

    [Fact]
    public void Encoding_DoesNotChangeRasterPixelsOrRetainPriorSceneMetadata() {
        using var context = new MermaidParserContext();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused("agentflow-beta\nA\nclick A href \"/first\" \"First\"")));
        var before = new RgbaRaster();
        var after = new RgbaRaster();
        scene.Rasterize(before, new RasterOptions { Labels = RasterLabels.Bake });
        var buffer = new ByteBuffer();
        SvgEncoder.Encode(buffer, scene, new RasterOptions());
        scene.Rasterize(after, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(before.Pixels.ToArray(), after.Pixels.ToArray());
        PixelScene other = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused("agentflow-beta\nB")));
        buffer.Clear();
        SvgEncoder.Encode(buffer, other, new RasterOptions());
        string output = System.Text.Encoding.UTF8.GetString(buffer.Span);
        Assert.DoesNotContain("/first", output);
        Assert.DoesNotContain("data-interactions", output);
        Assert.Contains("/first", SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void TooltipText_IsEscapedAndInvalidXmlCharactersAreReplaced() {
        const string tooltip = "</title><script>launch()</script>&\u0001";
        var builder = new PixelSceneBuilder();
        int part = builder.Part(ScenePartKind.Node, "A", "Order");
        builder.Area(part, System.Numerics.Vector2.Zero, new System.Numerics.Vector2(50, 30));
        builder.Interactions(part, new SceneLink("/orders"), Array.Empty<SceneCallback>(), tooltip, null);
        PixelScene scene = builder.Build(50, 30);
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Equal(tooltip.Replace('\u0001', '\ufffd'), Assert.Single(root.Descendants(svg + "title")).Value);
        Assert.Empty(root.Descendants(svg + "script"));
        Assert.Equal(tooltip, scene.Parts[0].Tooltip);
    }

    [Fact]
    public void UnknownWindow_IsRejectedOnlyForAgentflow() {
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused("agentflow-beta\nA\nclick A href \"/orders\" popup").HasErrors);
        MermaidDocument document = context.ParseReused("flowchart TD\nA\nclick A href \"/orders\" popup");
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        // Mermaid keeps the link and drops the unknown window.
        string svgText = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("href=\"/orders\"", svgText);
        Assert.DoesNotContain("popup", svgText);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceSvg_ExportsNativeLinksAndTooltipsWithoutChangingRawMetadata(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(entry => entry.GetProperty("id").GetString() == id);
        JsonElement expected = entry.GetProperty("expected");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        if (expected.TryGetProperty("error", out _)) {
            Assert.True(document.HasErrors);
            Assert.Null(OrNull.Arrange(document));
            return;
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        SceneLink? original = scene.Parts.FirstOrDefault(part => part.Link is not null)?.Link;
        string? rawUrl = original?.Url;
        var options = new SvgOptions { Links = entry.TryGetProperty("hostStrict", out var strict) && strict.GetBoolean() ? LinkPolicy.RelativeOnly : LinkPolicy.Default };
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions(), options)).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] links = root.Descendants(svg + "a").ToArray();
        JsonElement[] referenceLinks = expected.GetProperty("links").EnumerateArray().ToArray();
        // Intentional difference: Mermaid 13.0.0's strict level keeps an absolute https link, but the
        // host's RelativeOnly policy is stricter and drops it.
        if (options.Links == LinkPolicy.RelativeOnly && id == "host-strict-web")
            referenceLinks = [];
        Assert.Equal(referenceLinks.Length, links.Length);
        for (int index = 0; index < links.Length; index++) {
            Assert.Equal(referenceLinks[index].GetProperty("id").GetString(), (string?)links[index].Attribute("data-id"));
            Assert.Equal(referenceLinks[index].GetProperty("href").GetString(), (string?)links[index].Attribute("href"));
            Assert.Equal(referenceLinks[index].GetProperty("target").GetString(), (string?)links[index].Attribute("target"));
            Assert.Equal(referenceLinks[index].GetProperty("rel").GetString(), (string?)links[index].Attribute("rel"));
        }
        XElement[] titles = root.Descendants(svg + "title").ToArray();
        JsonElement[] referenceTitles = expected.GetProperty("tooltips").EnumerateArray().ToArray();
        Assert.Equal(referenceTitles.Length, titles.Length);
        foreach (JsonElement title in referenceTitles) {
            XElement actual = Assert.Single(titles, element => (string?)element.Parent!.Attribute("data-id") == title.GetProperty("id").GetString());
            Assert.Equal(title.GetProperty("text").GetString(), actual.Value);
        }
        Assert.Same(original, scene.Parts.FirstOrDefault(part => part.Link is not null)?.Link);
        Assert.Equal(rawUrl, original?.Url);
        Assert.Empty(root.Descendants(svg + "script"));
        Assert.DoesNotContain(root.DescendantsAndSelf().Attributes(), attribute => attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase));
    }
}
