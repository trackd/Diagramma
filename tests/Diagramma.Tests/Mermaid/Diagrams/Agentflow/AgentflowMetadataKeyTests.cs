using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowMetadataKeyTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "metadata-keys.json")));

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
    public void MetadataKeys_MatchPinnedDecodedFieldsDuplicatesAndRecovery(string id, bool crlf) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        JsonElement expected = entry;
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(expected.GetProperty("error").GetBoolean(), document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        foreach (JsonElement reference in expected.GetProperty("nodes").EnumerateArray()) {
            AgentflowNode node = Assert.Single(nodes, node => node.Id.SequenceEqual(reference.GetProperty("id").GetString()));
            Assert.Equal(reference.GetProperty("label").GetString(), node.GetLabelText());
            Assert.Equal(reference.GetProperty("type").GetString(), node.LabelType.ToString().ToLowerInvariant());
            if (reference.TryGetProperty("shape", out JsonElement shape))
                Assert.Equal(shape.GetString() == "fr-rect", new FlowchartNode(node.Node).Shape == FlowchartNodeShape.Subroutine);
            if (reference.TryGetProperty("collapsed", out JsonElement collapsed))
                Assert.Equal(collapsed.GetBoolean(), node.IsCollapsed);
        }
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(item => item.Code == DiagnosticCode.AgentflowNodeDataCoerced).ToArray();
        string[] expectedWarnings = expected.GetProperty("warnings").EnumerateArray().Select(item => item.GetProperty("text").GetString()!).ToArray();
        Assert.Equal(expectedWarnings.Select(text => crlf ? text.Replace("\n", "\r\n", StringComparison.Ordinal) : text),
            warnings.Select(item => document.Text(item.Span).ToString()));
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
    public void NormalizedKeys_DecodeWithoutReplacingAuthoredKeyAndValueSpans() {
        using var context = new MermaidParserContext();
        const string source = "agentflow-beta\nA@{\"\\u006cabel\": Changed, \"a:b\": ignored}";
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(new[] { "label", "a:b" }, properties.Select(property => property.GetKeyText()));
        Assert.Equal(new[] { "\\u006cabel", "a:b" }, properties.Select(property => property.Key.ToString()));
        (SourceSpan KeySpan, SourceSpan ValueSpan, string Key, string Value)[] raw = properties.Select(property => (property.KeySpan, property.ValueSpan, Key: property.Key.ToString(), Value: property.Value.ToString())).ToArray();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("Changed", Assert.Single(scene.Parts).Text);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Equal(raw, properties.Select(property => (property.KeySpan, property.ValueSpan, Key: property.Key.ToString(), Value: property.Value.ToString())).ToArray());
        MermaidDocument ordinary = context.ParseReused("flowchart TD\nA@{shape: rect}");
        foreach (FlowchartNodeProperty property in ordinary.Descendants<FlowchartNodeProperty>())
            Assert.Equal(property.Key.ToString(), property.GetKeyText());
    }
}
