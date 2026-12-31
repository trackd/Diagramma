using Diagramma.Mermaid;
using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowPlainLabelTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "plain-labels.json")));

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
    public void PlainContinuations_MatchPinnedTextTypesWarningsAndRecovery(string id, bool crlf) {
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
        foreach (JsonElement reference in entry.GetProperty("nodes").EnumerateArray()) {
            AgentflowNode node = Assert.Single(nodes, node => node.Id.SequenceEqual(reference.GetProperty("id").GetString()));
            Assert.Equal(reference.GetProperty("label").GetString(), node.GetLabelText());
            Assert.Equal(reference.GetProperty("type").GetString(), node.LabelType.ToString().ToLowerInvariant());
        }
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(item => item.Code == DiagnosticCode.AgentflowNodeDataCoerced).ToArray();
        string[] expectedWarnings = entry.GetProperty("warnings").EnumerateArray().Select(item => item.GetProperty("text").GetString()!).ToArray();
        Assert.Equal(expectedWarnings.Select(text => crlf ? text.Replace("\n", "\r\n", StringComparison.Ordinal) : text),
            warnings.Select(item => document.Text(item.Span).ToString()));
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        if (!document.HasErrors) {
            var raw = new List<(SourceSpan Span, string Text)>();
            foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
                raw.Add((property.ValueSpan, document.Text(property.ValueSpan).ToString()));
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Equal("Recovered", Assert.Single(scene.Parts, part => part.Id == "B").Text);
            AgentflowNode first = Assert.Single(nodes, node => node.Id.SequenceEqual("A"));
            Assert.Equal(first.GetLabelText().Replace("&amp;", "&", StringComparison.Ordinal).Replace('\t', ' ').Replace("\n\n", "\n", StringComparison.Ordinal),
                Assert.Single(scene.Parts, part => part.Id == "A").Text);
            Assert.All(raw, item => Assert.Equal(item.Text, document.Text(item.Span).ToString()));
            Assert.False(document.HasErrors);
        }
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh[Fresh]");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
    }
}
