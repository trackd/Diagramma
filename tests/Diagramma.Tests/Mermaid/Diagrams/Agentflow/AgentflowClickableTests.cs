using System.Text.Json;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowClickableTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "clickable.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    [Fact]
    public void ImplicitClass_ReachesCpuWithoutInventingWrittenClassSpans() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA[Order]:::authored\nclick A callback\nclassDef authored fill:#abcdef\nclassDef clickable fill:#123456,stroke:#654321,color:#ffffff");
        AgentflowNode node = default;
        foreach (AgentflowNode candidate in document.Descendants<AgentflowNode>())
            node = candidate;
        string[] names = node.Classes.ToArray();
        Assert.Equal(new[] { "authored", "clickable" }, names);
        var written = new List<StyleClassReference>();
        foreach (StyleClassReference reference in document.Descendants<StyleClassReference>())
            written.Add(reference);
        StyleClassReference authored = Assert.Single(written);
        Assert.Equal("authored", document.Text(authored.NameSpan).ToString());
        Assert.Equal(node.Node, authored.Owner);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = 2 });
        Assert.True(ContainsColor(raster, 0x123456));
        Assert.True(ContainsColor(raster, 0x654321));
        MermaidDocument next = context.ParseReused("agentflow-beta\nA[Plain]");
        foreach (AgentflowNode plain in next.Descendants<AgentflowNode>())
            Assert.Empty(plain.Classes.ToArray());
        Assert.Equal(new[] { "authored", "clickable" }, names);
        Assert.Contains("#123456", SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TargetLists_BindEachDeclarationAndRetainIndependentMetadata(bool includeMissing) {
        string ids = includeMissing ? "A,B,missing" : "A,B";
        string source = $"agentflow-beta\nA\nclick {ids} href \"/orders\" \"Orders\" _blank\nB\nclick {ids} call inspect(1)";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var clicks = new List<Click>();
        foreach (Click click in document.Descendants<Click>())
            clicks.Add(click);
        Assert.Equal(ids, clicks[0].Target.ToString());
        Assert.False(clicks[0].TryGetTarget(out _));
        var targets = new List<string>();
        foreach (SourceSpan target in clicks[0].Targets)
            targets.Add(document.Text(target).ToString());
        Assert.Equal(ids.Split(','), targets);
        var classes = new Dictionary<string, string[]>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            classes[node.Id.ToString()] = node.Classes.ToArray();
        Assert.Equal(new[] { "clickable", "clickable" }, classes["A"]);
        Assert.Equal(new[] { "clickable" }, classes["B"]);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart first = Assert.Single(scene.Parts, part => part.Id == "A");
        ScenePart second = Assert.Single(scene.Parts, part => part.Id == "B");
        Assert.Equal("/orders", first.Link!.Url);
        Assert.Null(second.Link);
        Assert.Equal("Orders", first.Tooltip);
        Assert.Equal("Orders", second.Tooltip);
        Assert.Equal("inspect", Assert.Single(first.Callbacks).Name);
        Assert.Equal("inspect", Assert.Single(second.Callbacks).Name);
        Assert.Equal(first.Callbacks[0].SourceSpan, second.Callbacks[0].SourceSpan);
        Assert.DoesNotContain(scene.Parts, part => part.Id == "missing");
    }

    [Fact]
    public void FlowchartClassBehavior_IsUnaffectedByAgentflowClassResolution() {
        const string body = "flowchart TD\nA:::before\nclass A after\nclassDef before fill:#abcdef\nclassDef after fill:#fedcba\nclassDef clickable fill:#123456";
        using var context = new MermaidParserContext();
        Assert.NotNull(MermaidDiagram.Arrange(context.ParseReused("agentflow-beta\nA\nclick A callback")));
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(body + "\nclick A callback")));
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body));
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    private static bool ContainsColor(RgbaRaster raster, int color) {
        for (int offset = 0; offset < raster.Pixels.Length; offset += 4) {
            ReadOnlySpan<byte> pixel = raster.Pixels.Span.Slice(offset, 4);
            if (pixel[0] == ((color >> 16) & 255) && pixel[1] == ((color >> 8) & 255) && pixel[2] == (color & 255))
                return true;
        }
        return false;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceClickableClasses_PreserveOrderAndRenderedColors(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(entry => entry.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        Assert.False(document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        JsonElement[] referenceNodes = entry.GetProperty("expected").GetProperty("classes").EnumerateArray().ToArray();
        Assert.Equal(referenceNodes.Length, nodes.Count);
        foreach (JsonElement reference in referenceNodes) {
            AgentflowNode node = Assert.Single(nodes, node => node.Id.SequenceEqual(reference.GetProperty("id").GetString()));
            Assert.Equal(reference.GetProperty("names").EnumerateArray().Select(value => value.GetString()), node.Classes.ToArray());
        }
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(FlowchartPixelLayout.Arrange(document, ThemeReader.Apply(document, options), null, false, out _, out _, out FlowchartPixelLayout? layout));
        JsonElement[] colors = entry.GetProperty("expected").GetProperty("colors").EnumerateArray().ToArray();
        Assert.Equal(colors.Length, layout.Boxes.Count);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        foreach (JsonElement reference in colors) {
            FlowchartPixelLayout.Box box = Assert.Single(layout.Boxes, box => new AgentflowNode(new SyntaxNode(document, box.Row)).Id.SequenceEqual(reference.GetProperty("id").GetString()));
            string? fill = reference.GetProperty("fill").GetString();
            Assert.Equal(fill, box.Fill is { } actual ? $"#{actual:x6}" : null);
            Assert.Equal(reference.GetProperty("stroke").GetString(), $"#{box.Stroke:x6}");
            if (fill is not null)
                Assert.Contains(fill, svg);
        }
    }
}
