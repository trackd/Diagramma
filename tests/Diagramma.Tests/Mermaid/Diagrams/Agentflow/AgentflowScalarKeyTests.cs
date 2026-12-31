using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowScalarKeyTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "scalar-keys.json")));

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
    public void ScalarKeys_MatchPinnedNamesDuplicatesAndRecovery(string id, bool crlf) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        foreach (JsonElement expected in entry.GetProperty("nodes").EnumerateArray()) {
            AgentflowNode actual = Assert.Single(nodes, node => node.Id.SequenceEqual(expected.GetProperty("id").GetString()));
            Assert.Equal(expected.GetProperty("label").GetString(), actual.GetLabelText());
            Assert.Equal(expected.GetProperty("type").GetString(), actual.LabelType.ToString().ToLowerInvariant());
            if (!document.HasErrors) {
                var keys = new List<string>();
                foreach (FlowchartNodeProperty property in actual.Node.Children<FlowchartNodeProperty>())
                    keys.Add(property.GetKeyText());
                Assert.Equal(expected.GetProperty("keys").EnumerateArray().Select(key => key.GetString()).Order(), keys.Distinct().Order());
            }
        }
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        if (!document.HasErrors) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Equal("Recovered", Assert.Single(scene.Parts, part => part.Id == "B").Text);
            Assert.Equal(entry.GetProperty("nodes")[0].GetProperty("label").GetString(), Assert.Single(scene.Parts, part => part.Id == "A").Text);
        }
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh[Fresh]");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
    }

    [Fact]
    public void ScalarKeyNormalization_PreservesAuthoredSpansAndQuotedDistinctions() {
        using var context = new MermaidParserContext();
        const string source = "agentflow-beta\nA@{: empty, 0x10: number, FALSE: boolean, \"~\": text, [null]: sequence, label: Work}";
        using MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(new[] { "null", "16", "false", "~", "", "label" }, properties.Select(property => property.GetKeyText()));
        (SourceSpan KeySpan, SourceSpan ValueSpan, string Key, string Value)[] raw = properties.Select(property => (property.KeySpan, property.ValueSpan, Key: property.Key.ToString(), Value: property.Value.ToString())).ToArray();
        Assert.Equal(new[] { "", "0x10", "FALSE", "~", "[null]", "label" }, raw.Select(property => property.Key));
        Assert.Equal("Work", Assert.Single(Assert.IsType<PixelScene>(OrNull.Arrange(document)).Parts).Text);
        Assert.Equal(raw, properties.Select(property => (property.KeySpan, property.ValueSpan, Key: property.Key.ToString(), Value: property.Value.ToString())).ToArray());
    }
}
