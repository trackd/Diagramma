using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowRichLabelTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "rich-labels.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(entry => entry.GetProperty("id").GetString()!));

    [Theory]
    [InlineData(60)]
    [InlineData(120)]
    public void StyledWrapping_MeasuresAdjacentRunsAndKeepsLongWordsWhole(int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"agentflow\":{\"wrappingWidth\":" + width + "}}}%%\nagentflow-beta\nA@{label: 'One **bold word** and *italic ending*', labelType: markdown}");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, WrapWidth = width };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out _, out _));
        string[] words = string.Join(' ', builder.Labels.Select(label => label.Value)).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(new[] { "One", "bold", "word", "and", "italic", "ending" }, words);
        Assert.True(builder.Labels.Select(label => label.Y).Distinct().Count() > 1);
        foreach (IGrouping<float, GeometryLabel> line in builder.Labels.GroupBy(label => label.Y)) {
            GeometryLabel[] runs = line.ToArray();
            for (int index = 1; index < runs.Length; index++)
                Assert.Equal(runs[index - 1].X + runs[index - 1].Width, runs[index].X, 3);
            Assert.True(runs.Sum(run => run.Width) <= width + 0.01f, string.Join(" | ", runs.Select(run => $"{run.Value}: {run.Width}")));
        }
        MermaidDocument longWord = context.ParseReused("agentflow-beta\nA@{label: '**Supercalifragilisticexpialidocious**', labelType: markdown}");
        Assert.True(FlowchartPixelLayout.Arrange(longWord, options, null, true, out PixelSceneBuilder? longBuilder, out _, out _));
        GeometryLabel whole = Assert.Single(longBuilder.Labels);
        Assert.Equal("Supercalifragilisticexpialidocious", whole.Value);
        Assert.True(whole.Width > width);
    }

    [Fact]
    public void InlineStyles_ReachCpuRasterAndDoNotLeakAcrossParserReuse() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA@{label: '**Bold** and *italic*', labelType: markdown}");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out Vector2 size, out _));
        var styled = new PixelSceneBuilder();
        var plain = new PixelSceneBuilder();
        foreach (GeometryLabel label in builder.Labels) {
            styled.Label(label);
            plain.Label(label with { Decoration = LabelDecoration.None });
        }
        var raster = new RgbaRaster();
        var rasterOptions = new RasterOptions { Labels = RasterLabels.Bake, Scale = 2 };
        styled.Build(size.X, size.Y, theme: options.DefaultTheme).Rasterize(raster, rasterOptions);
        byte[] styledHash = SHA256.HashData(raster.Pixels.Span);
        plain.Build(size.X, size.Y, theme: options.DefaultTheme).Rasterize(raster, rasterOptions);
        Assert.NotEqual(styledHash, SHA256.HashData(raster.Pixels.Span));
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nA[Plain]");
        Assert.True(FlowchartPixelLayout.Arrange(fresh, options, null, true, out PixelSceneBuilder? clean, out _, out _));
        Assert.Equal(LabelDecoration.None, Assert.Single(clean.Labels).Decoration);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void RichLabels_MatchBrowserTextStylesWithoutChangingSourceSpans(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"agentflow\":{\"wrappingWidth\":1000}}}%%\n" + entry.GetProperty("source").GetString()!);
        Assert.False(document.HasErrors);
        var sourceSpans = new List<SourceSpan>();
        foreach (FlowchartNode node in document.Descendants<FlowchartNode>())
            sourceSpans.Add(node.LabelSpan);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, WrapWidth = 1000 };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out Vector2 size, out _));
        PixelScene scene = builder.Build(size.X, size.Y, theme: options.DefaultTheme);
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value is not ("A" or "B")).ToArray();
        float[] baselines = labels.Select(label => label.Y).Distinct().Order().ToArray();
        (string Value, bool, bool, bool, int)[] actual = labels.Select(label => (label.Value, (label.Decoration & LabelDecoration.Bold) != 0,
            (label.Decoration & LabelDecoration.Italic) != 0, label.FontFamily.Contains("mono", StringComparison.OrdinalIgnoreCase), Array.IndexOf(baselines, label.Y))).ToArray();
        JsonElement painted = entry.TryGetProperty("exception", out JsonElement exception) ? exception : entry;
        (string, bool, bool, bool, int)[] expected = painted.GetProperty("runs").EnumerateArray().Select(run => (run.GetProperty("text").GetString()!, run.GetProperty("bold").GetBoolean(),
            run.GetProperty("italic").GetBoolean(), run.GetProperty("mono").GetBoolean(), run.GetProperty("line").GetInt32())).ToArray();
        Assert.Equal(expected, actual);
        Assert.All(labels, label => Assert.True(float.IsFinite(label.Width) && label.Width >= 0));
        var after = new List<SourceSpan>();
        foreach (FlowchartNode node in document.Descendants<FlowchartNode>())
            after.Add(node.LabelSpan);
        Assert.Equal(sourceSpans, after);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        // A tag shown as written is escaped text, never a live element.
        Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<style>hidden", svg, StringComparison.OrdinalIgnoreCase);
        if (expected.Any(run => run.Item2))
            Assert.Contains("font-weight=\"bold\"", svg);
        if (expected.Any(run => run.Item3))
            Assert.Contains("font-style=\"italic\"", svg);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }
}
