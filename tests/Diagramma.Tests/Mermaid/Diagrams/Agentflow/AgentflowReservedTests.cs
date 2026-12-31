using Diagramma.Mermaid;
using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowReservedTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "reserved.json")));
    public static TheoryData<string, bool> Cases() {
        var result = new TheoryData<string, bool>();
        foreach (JsonElement entry in Corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            result.Add(entry.GetProperty("id").GetString()!, false);
            result.Add(entry.GetProperty("id").GetString()!, true);
        }
        return result;
    }

    [Fact]
    public void IgnoredMetadata_RetainsRawValuesAfterConnectorPromotionAndRendering() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nconnectors@{label: 123, shape: banana, view: collapsed}\nconnector connectors\nA[Visible]");
        Assert.False(document.HasErrors);
        Assert.Empty(document.Diagnostics.ToArray());
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(["label", "shape", "view"], properties.Select(property => property.Key.ToString()));
        Assert.Equal(["123", "banana", "collapsed"], properties.Select(property => property.Value.ToString()));
        var spans = properties.Select(property => property.ValueSpan).ToArray();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("connectors", Assert.Single(scene.Parts, part => part.Id == "connectors").Text);
        Assert.Equal(spans, properties.Select(property => property.ValueSpan));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReservedPlaceholders_MatchPinnedModelsWarningsAndPixelProjection(string id, bool crlf) {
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
        JsonElement[] reference = entry.GetProperty("nodes").EnumerateArray().ToArray();
        Assert.Equal(reference.Length, nodes.Count);
        foreach (JsonElement expected in reference) {
            AgentflowNode node = Assert.Single(nodes, node => node.Id.SequenceEqual(expected.GetProperty("id").GetString()));
            Assert.Equal(expected.GetProperty("label").GetString(), node.GetLabelText());
            Assert.Equal(expected.GetProperty("flow").GetBoolean(), node.IsFlow);
            Assert.Equal(expected.GetProperty("connector").GetBoolean(), node.IsConnector);
        }
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(item => item.Severity == DiagnosticSeverity.Warning).ToArray();
        JsonElement[] expectedWarnings = entry.GetProperty("warnings").EnumerateArray().ToArray();
        Assert.Equal(expectedWarnings.Length, warnings.Length);
        for (int index = 0; index < warnings.Length; index++) {
            Assert.Equal("AGENTFLOW_RESERVED_ID", expectedWarnings[index].GetProperty("code").GetString());
            Assert.Equal(DiagnosticCode.AgentflowReservedId, warnings[index].Code);
            Assert.Equal(expectedWarnings[index].GetProperty("text").GetString(), document.Text(warnings[index].Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(reference.Length, scene.Parts.Count(part => part.Kind is ScenePartKind.Node or ScenePartKind.Group));
        foreach (JsonElement expected in reference)
            Assert.Equal(expected.GetProperty("label").GetString(), Assert.Single(scene.Parts, part => part.Id == expected.GetProperty("id").GetString()).Text);
        Assert.DoesNotContain(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh[Fresh]");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
        Assert.Equal("Fresh", Assert.Single(Assert.IsType<PixelScene>(OrNull.Arrange(fresh)).Parts).Text);
    }
}
