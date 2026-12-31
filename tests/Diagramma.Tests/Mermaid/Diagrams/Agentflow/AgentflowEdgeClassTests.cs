using System.Numerics;
using System.Text.Json;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowEdgeClassTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "edge-classes.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(entry => entry.GetProperty("id").GetString()!));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GeneratedEdgeClasses_ReachCpuRasterWithWrittenOwnerSpans(bool mermaidTheme) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta LR\nA --> B\nL_A_B_0:::hot\nclassDef hot stroke:#123456,stroke-width:6px");
        Assert.False(document.HasErrors);
        var references = new List<StyleClassReference>();
        foreach (StyleClassReference reference in document.Descendants<StyleClassReference>())
            references.Add(reference);
        StyleClassReference written = Assert.Single(references);
        Assert.Equal("hot", document.Text(written.NameSpan).ToString());
        Assert.Equal(SyntaxKind.FlowchartEdge, written.Owner.Kind);
        Assert.Equal("L_A_B_0", new AgentflowEdge(written.Owner).Id.ToString());
        Assert.True(new AgentflowEdge(written.Owner).IdSpan.IsEmpty);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document,
            new PixelLayoutOptions { DefaultTheme = mermaidTheme ? DiagramTheme.Default : DiagramTheme.Classic }));
        Assert.Equal("L_A_B_0", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Id);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = 2 });
        int coloredPixels = 0;
        for (int offset = 0; offset < raster.Pixels.Length; offset += 4) {
            ReadOnlySpan<byte> pixel = raster.Pixels.Span.Slice(offset, 4);
            if (pixel[0] == 0x12 && pixel[1] == 0x34 && pixel[2] == 0x56 && pixel[3] == 255)
                coloredPixels++;
        }
        Assert.True(coloredPixels > 40, $"Expected an opaque authored-color edge stroke, found {coloredPixels} pixels.");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void EdgeIdentities_PreserveAuthoredRangesAndResetOnParserReuse() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA e@--> B\nC e@--> D\ne:::hot\nA --> B");
        Assert.False(document.HasErrors);
        var edges = new List<AgentflowEdge>();
        foreach (AgentflowEdge edge in document.Descendants<AgentflowEdge>())
            edges.Add(edge);
        Assert.Equal(3, edges.Count);
        Assert.Equal("e", document.Text(edges[0].IdSpan).ToString());
        Assert.Equal("e", document.Text(edges[1].IdSpan).ToString());
        Assert.True(edges[0].IsUserDefinedId);
        Assert.False(edges[1].IsUserDefinedId);
        Assert.Equal("L_C_D_0", edges[1].Id.ToString());
        Assert.Equal("L_A_B_2", edges[2].Id.ToString());
        Assert.True(edges[2].IdSpan.IsEmpty);
        string[] retainedClasses = edges[0].Classes.ToArray();
        Assert.Equal(["hot"], retainedClasses);
        Assert.Empty(edges[1].Classes.ToArray());
        Assert.Empty(edges[2].Classes.ToArray());
        MermaidDocument next = context.ParseReused("agentflow-beta\nA --> B");
        var fresh = new List<AgentflowEdge>();
        foreach (AgentflowEdge edge in next.Descendants<AgentflowEdge>())
            fresh.Add(edge);
        AgentflowEdge reset = Assert.Single(fresh);
        Assert.Equal("L_A_B_0", reset.Id.ToString());
        Assert.True(reset.IdSpan.IsEmpty);
        Assert.Empty(reset.Classes.ToArray());
        Assert.Equal(["hot"], retainedClasses);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EdgeClasses_MatchPinnedIdentityOrderAndPaintedStyles(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        var edges = new List<AgentflowEdge>();
        foreach (AgentflowEdge edge in document.Descendants<AgentflowEdge>())
            edges.Add(edge);
        JsonElement[] reference = entry.GetProperty("edges").EnumerateArray().ToArray();
        Assert.Equal(reference.Length, edges.Count);
        for (int index = 0; index < reference.Length; index++) {
            Assert.Equal(reference[index].GetProperty("id").GetString(), edges[index].Id.ToString());
            Assert.Equal(reference[index].GetProperty("from").GetString(), edges[index].From.Id.ToString());
            Assert.Equal(reference[index].GetProperty("to").GetString(), edges[index].To.Id.ToString());
            Assert.Equal(reference[index].GetProperty("classes").EnumerateArray().Select(value => value.GetString()), edges[index].Classes.ToArray());
            Assert.Equal(reference[index].GetProperty("authored").GetBoolean(), edges[index].IsUserDefinedId);
        }
        // Pin the reference's default edge ink (13.0.0 `default` theme); theme defaults have separate visual contracts.
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default with { Line = 0x1f2240 } };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out Vector2 size, out _));
        PixelScene scene = builder.Build(size.X, size.Y, theme: options.DefaultTheme);
        JsonElement[] painted = entry.GetProperty("painted").EnumerateArray().ToArray();
        PixelCommand[] strokes = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeBezier).ToArray();
        Assert.NotEmpty(strokes);
        if (painted.Length > 1)
            Assert.Equal(painted.Length, strokes.Length);
        for (int index = 0; index < strokes.Length; index++) {
            JsonElement expected = painted[painted.Length == 1 ? 0 : index];
            int color = (strokes[index].Ink.Rgb >= 0 ? strokes[index].Ink.Rgb : options.DefaultTheme.Line).Rgb;
            Assert.Equal(expected.GetProperty("stroke").GetString(), $"#{color:x6}");
            Assert.Equal(expected.GetProperty("width").GetSingle() * PixelScene.LinePixel, strokes[index].Width);
            string dash = expected.GetProperty("dash").GetString()!;
            Assert.Equal(dash != "none", strokes[index].Dotted);
            if (dash == "6px, 3px")
                Assert.Equal((6f, 3f), strokes[index].Pattern);
        }
        Assert.Equal(edges.Count, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        if (id == "label-color")
            Assert.Contains("#654321", SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }
}
