using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowCollectionTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "collections.json")));
    public static TheoryData<string, bool> Cases() {
        var cases = new TheoryData<string, bool>();
        foreach (JsonElement entry in Corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            cases.Add(entry.GetProperty("id").GetString()!, false);
            cases.Add(entry.GetProperty("id").GetString()!, true);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Collections_MatchPinnedModelsAndRetainMetadata(string id, bool crlf) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        Assert.Equal("Recovered", Assert.Single(nodes, node => node.Id.SequenceEqual("B")).GetLabelText());
        if (document.HasErrors)
            return;
        JsonElement[] referenceNodes = entry.GetProperty("nodes").EnumerateArray().ToArray();
        Assert.Equal(referenceNodes.Length, nodes.Count);
        foreach (JsonElement reference in referenceNodes) {
            AgentflowNode node = Assert.Single(nodes, node => node.Id.SequenceEqual(reference.GetProperty("id").GetString()));
            Assert.Equal(reference.GetProperty("label").GetString(), node.GetLabelText());
            Assert.Equal(reference.GetProperty("type").GetString(), node.LabelType.ToString().ToLowerInvariant());
        }
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(item => item.Code == DiagnosticCode.AgentflowNodeDataCoerced).ToArray();
        JsonElement[] referenceWarnings = entry.GetProperty("warnings").EnumerateArray().ToArray();
        Assert.Equal(referenceWarnings.Length, warnings.Length);
        for (int index = 0; index < warnings.Length; index++) {
            string expected = referenceWarnings[index].GetProperty("text").GetString()!;
            Assert.Equal(crlf ? expected.Replace("\n", "\r\n", StringComparison.Ordinal) : expected, document.Text(warnings[index].Span).ToString());
        }
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(entry.GetProperty("keys").EnumerateArray().Select(key => key.GetString()), properties.Select(property => property.Key.ToString()));
        (SourceSpan Span, SourceSpan ValueSpan)[] spans = properties.Select(property => (property.Node.Span, property.ValueSpan)).ToArray();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(spans, properties.Select(property => (property.Node.Span, property.ValueSpan)).ToArray());
        foreach (AgentflowNode node in nodes)
            Assert.Equal(node.GetLabelText(), Assert.Single(scene.Parts, part => part.Id == node.Id.ToString()).Text);
    }

    [Theory]
    [InlineData(16, false)]
    [InlineData(80, true)]
    public void NestedCollections_AreBoundedAndDoNotContaminateParserReuse(int count, bool error) {
        var source = new System.Text.StringBuilder("agentflow-beta\nA@{\n label: Work\n payload:\n");
        for (int index = 0; index < count; index++)
            source.Append(' ', 3 + (index * 2)).AppendLine("nested:");
        source.Append(' ', 3 + (count * 2)).AppendLine("value: 1").AppendLine("}\nB[Recovered]");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        Assert.Equal(error, document.HasErrors);
        var recovered = new List<string>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            recovered.Add(node.GetLabelText());
        Assert.Contains("Recovered", recovered);
        MermaidDocument next = context.ParseReused("agentflow-beta\nFresh[Fresh]");
        Assert.False(next.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(next));
        Assert.Equal("Fresh", Assert.Single(scene.Parts).Text);
    }
}
