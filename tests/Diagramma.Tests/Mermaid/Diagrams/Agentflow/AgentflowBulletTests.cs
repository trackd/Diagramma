using System.Numerics;
using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowBulletTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "bullets.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(entry => entry.GetProperty("id").GetString()!));

    [Fact]
    public void WrappedBullets_KeepHangingIndentAndRetainOriginalLabel() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"agentflow\":{\"wrappingWidth\":90}}}%%\nagentflow-beta\nA@{label: \"- One **bold** item with more words to wrap\\n  - Nested *item* with more words to wrap\", labelType: markdown}");
        string original = "";
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            original = node.GetLabelText();
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out Vector2 size, out _));
        GeometryLabel[][] lines = builder.Labels.GroupBy(label => label.Y).OrderBy(line => line.Key).Select(line => line.ToArray()).ToArray();
        Assert.True(lines.Length >= 4);
        int nested = Array.FindIndex(lines, line => line[0].Value.StartsWith('◦'));
        Assert.True(nested > 1 && nested < lines.Length - 1);
        float left = lines[0][0].X;
        LabelFont font = options.Font with { Size = lines[0][0].FontSize };
        float firstHang = font.Measure("• ");
        float nestedHang = font.Measure("◦ ");
        for (int line = 1; line < nested; line++)
            Assert.Equal(left + firstHang, lines[line][0].X, 3);
        Assert.Equal(left + firstHang, lines[nested][0].X, 3);
        for (int line = nested + 1; line < lines.Length; line++)
            Assert.Equal(left + firstHang + nestedHang, lines[line][0].X, 3);
        PixelScene scene = builder.Build(size.X, size.Y, theme: options.DefaultTheme);
        Assert.Contains("• One", Assert.Single(scene.Parts).Text);
        Assert.StartsWith("- One **bold**", original, StringComparison.Ordinal);
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            Assert.Equal(original, node.GetLabelText());
    }

    [Theory]
    [InlineData("text")]
    [InlineData("string")]
    public void LiteralLabelTypes_KeepListMarkers(string type) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA@{label: \"- First\\n  - Second\",labelType: " + type + "}");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out _, out _));
        Assert.Equal(new[] { "- First", "- Second" }, builder.Labels.Select(label => label.Value));
        Assert.All(builder.Labels, label => Assert.Equal(LabelDecoration.None, label.Decoration));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void BulletLabels_MatchBrowserMarkersTextAndInlineStyles(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"agentflow\":{\"wrappingWidth\":1000}}}%%\n" + entry.GetProperty("source").GetString()!);
        Assert.False(document.HasErrors);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out _, out _));
        float[] baselines = builder.Labels.Select(label => label.Y).Distinct().Order().ToArray();
        (string Value, bool, bool, bool, int)[] actual = builder.Labels.Select(label => (label.Value, (label.Decoration & LabelDecoration.Bold) != 0,
            (label.Decoration & LabelDecoration.Italic) != 0, label.FontFamily.Contains("mono", StringComparison.OrdinalIgnoreCase), Array.IndexOf(baselines, label.Y))).ToArray();
        (string, bool, bool, bool, int)[] expected = entry.GetProperty("runs").EnumerateArray().Select(run => (run.GetProperty("text").GetString()!, run.GetProperty("bold").GetBoolean(),
            run.GetProperty("italic").GetBoolean(), run.GetProperty("mono").GetBoolean(), run.GetProperty("line").GetInt32())).ToArray();
        Assert.Equal(expected, actual);
    }
}
