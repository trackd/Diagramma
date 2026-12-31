using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowWrapOpportunityTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "label-wraps.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(entry => entry.GetProperty("id").GetString()!));

    [Fact]
    public void SoftBreak_DoesNotWrapAnOtherwiseFittingWord() {
        var font = new LabelFont();
        float width = font.Measure("AA ai", bold: true) + 0.01f;
        var text = new PixelText(
            new[] { new PixelTextLine([new("AA a\u00adi", LabelDecoration.Bold)]) }, font, width, false);
        Assert.Equal("AA ai", Assert.Single(text.Lines.ToArray()).Text);
        Assert.True(text.Size.X <= width);
    }

    [Fact]
    public void CjkPunctuationAndEmoji_StayAttachedAtNarrowWidths() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"agentflow\":{\"wrappingWidth\":40}}}%%\nagentflow-beta\nA@{label: '**「東京」、京都。大阪！**', labelType: markdown}");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out _, out _));
        foreach (IGrouping<float, GeometryLabel> line in builder.Labels.GroupBy(label => label.Y)) {
            string text = string.Concat(line.Select(label => label.Value));
            Assert.DoesNotContain(text[0], "、。！）」");
            Assert.DoesNotContain(text[^1], "「（");
        }
        Assert.Equal("「東京」、京都。大阪！", string.Concat(builder.Labels.Select(label => label.Value)));
        MermaidDocument emoji = context.ParseReused("%%{init: {\"agentflow\":{\"wrappingWidth\":1}}}%%\nagentflow-beta\nA@{label: '**👩🏽‍💻**', labelType: markdown}");
        Assert.True(FlowchartPixelLayout.Arrange(emoji, options, null, true, out PixelSceneBuilder? emojiBuilder, out _, out _));
        Assert.Equal("👩🏽‍💻", Assert.Single(emojiBuilder.Labels).Value);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void WrapOpportunities_PreserveBrowserCharactersStylesAndUsefulBreaks(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        int width = entry.GetProperty("width").GetInt32();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"agentflow\":{\"wrappingWidth\":" + width + "}}}%%\n" + entry.GetProperty("source").GetString()!);
        Assert.False(document.HasErrors);
        Assert.True(FlowchartPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true, out PixelSceneBuilder? builder, out _, out _));
        bool soft = id.StartsWith("soft", StringComparison.Ordinal) || id.StartsWith("multipleSoft", StringComparison.Ordinal);
        var actual = new List<(char Character, bool Bold, bool Italic)>();
        foreach (GeometryLabel label in builder.Labels) {
            Assert.DoesNotContain('\u00ad', label.Value);
            foreach (char character in label.Value) {
                if (!char.IsWhiteSpace(character) && !(soft && character == '-'))
                    actual.Add((character, (label.Decoration & LabelDecoration.Bold) != 0, (label.Decoration & LabelDecoration.Italic) != 0));
            }
        }
        var expected = new List<(char Character, bool Bold, bool Italic)>();
        foreach (JsonElement run in entry.GetProperty("runs").EnumerateArray()) {
            foreach (char character in run.GetProperty("text").GetString()!) {
                if (!char.IsWhiteSpace(character) && character != '\u00ad' && !(soft && character == '-'))
                    expected.Add((character, run.GetProperty("bold").GetBoolean(), run.GetProperty("italic").GetBoolean()));
            }
        }
        Assert.Equal(expected, actual);
        if (entry.GetProperty("runs").EnumerateArray().Any(run => run.GetProperty("line").GetInt32() > 0))
            Assert.True(builder.Labels.Select(label => label.Y).Distinct().Count() > 1);
    }

    [Theory]
    [InlineData(40, true)]
    [InlineData(160, false)]
    public void SoftHyphen_IsDrawnOnlyAtTheChosenBreak(int width, bool broken) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"agentflow\":{\"wrappingWidth\":" + width + "}}}%%\nagentflow-beta\nA@{label: '**co\u00adoperate**', labelType: markdown}");
        Assert.True(FlowchartPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true, out PixelSceneBuilder? builder, out _, out _));
        string text = string.Concat(builder.Labels.Select(label => label.Value));
        Assert.Equal(broken ? "co-operate" : "cooperate", text);
        Assert.All(builder.Labels, label => Assert.True((label.Decoration & LabelDecoration.Bold) != 0));
    }
}
