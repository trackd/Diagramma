using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowSequenceKeyTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "sequence-keys.json")));
    public static TheoryData<string, bool> Cases() {
        var result = new TheoryData<string, bool>();
        foreach (JsonElement entry in Corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            result.Add(entry.GetProperty("id").GetString()!, false);
            result.Add(entry.GetProperty("id").GetString()!, true);
        }
        return result;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void SequenceKeys_MatchPinnedLookupDuplicatesAndRecovery(string id, bool crlf) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        JsonElement expectedResult = entry;
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(expectedResult.GetProperty("error").GetBoolean(), document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        foreach (JsonElement expected in expectedResult.GetProperty("nodes").EnumerateArray()) {
            AgentflowNode actual = Assert.Single(nodes, node => node.Id.SequenceEqual(expected.GetProperty("id").GetString()));
            Assert.Equal(expected.GetProperty("label").GetString(), actual.GetLabelText());
            Assert.Equal(expected.GetProperty("type").GetString(), actual.LabelType.ToString().ToLowerInvariant());
            Assert.Equal(expected.GetProperty("shape").GetString() == "fr-rect", new FlowchartNode(actual.Node).Shape == FlowchartNodeShape.Subroutine);
            var keys = new List<string>();
            foreach (FlowchartNodeProperty property in actual.Node.Children<FlowchartNodeProperty>())
                keys.Add(property.GetKeyText());
            if (!document.HasErrors)
                Assert.Equal(expected.GetProperty("keys").EnumerateArray().Select(key => key.GetString()), keys);
        }
        foreach (JsonElement expected in expectedResult.GetProperty("flows").EnumerateArray())
            Assert.Equal(expected.GetProperty("collapsed").GetBoolean(), Assert.Single(nodes, node => node.Id.SequenceEqual(expected.GetProperty("id").GetString())).IsCollapsed);
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        if (!document.HasErrors) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Equal("Recovered", Assert.Single(scene.Parts, part => part.Id == "B").Text);
        }
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh[Fresh]");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
    }

    [Fact]
    public void NormalizedSequenceKeys_RetainWrittenKeyAndValueSpansAfterRendering() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA@{[\"\\u006cabel\"]: Work, [\"a:b\", null]: ignored}");
        Assert.False(document.HasErrors);
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(new[] { "label", "a:b," }, properties.Select(property => property.GetKeyText()));
        Assert.Equal(new[] { "[\"\\u006cabel\"]", "[\"a:b\", null]" }, properties.Select(property => property.Key.ToString()));
        (SourceSpan KeySpan, SourceSpan ValueSpan, string Key, string Value)[] raw = properties.Select(property => (property.KeySpan, property.ValueSpan, Key: property.Key.ToString(), Value: property.Value.ToString())).ToArray();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("Work", Assert.Single(scene.Parts).Text);
        Assert.Equal(raw, properties.Select(property => (property.KeySpan, property.ValueSpan, Key: property.Key.ToString(), Value: property.Value.ToString())).ToArray());
    }

    [Fact]
    public void FragmentedSequenceKey_RetainsAuthoredDelimitersInItsRawSpan() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA@{[la}@{bel]: Work}");
        Assert.False(document.HasErrors);
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        FlowchartNodeProperty actualProperty = Assert.Single(properties);
        Assert.Equal("label", actualProperty.GetKeyText());
        Assert.Equal("[la}@{bel]", actualProperty.Key.ToString());
        Assert.Equal("Work", actualProperty.Value.ToString());
        Assert.Equal("Work", Assert.Single(Assert.IsType<PixelScene>(OrNull.Arrange(document)).Parts).Text);
    }

    [Theory]
    [InlineData(16, false)]
    [InlineData(63, false)]
    [InlineData(64, true)]
    [InlineData(65, true)]
    [InlineData(80, true)]
    public void SequenceKeyDepth_IsBoundedAndParserReuseRemainsClean(int depth, bool rejected) {
        using var context = new MermaidParserContext();
        string key = new string('[', depth) + "label" + new string(']', depth);
        MermaidDocument document = context.ParseReused($"agentflow-beta\nA[Original]\nA@{{{key}: Work}}\nB[Recovered]");
        Assert.Equal(rejected, document.HasErrors);
        if (!rejected)
            Assert.Equal("Work", Assert.Single(Assert.IsType<PixelScene>(OrNull.Arrange(document)).Parts, part => part.Id == "A").Text);
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh[Fresh]");
        Assert.Empty(fresh.Diagnostics.ToArray());
        Assert.Equal("Fresh", Assert.Single(Assert.IsType<PixelScene>(OrNull.Arrange(fresh)).Parts).Text);
    }
}
