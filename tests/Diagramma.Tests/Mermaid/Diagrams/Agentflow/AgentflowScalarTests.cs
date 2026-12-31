using Diagramma.Mermaid;
using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;
using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowScalarTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "scalars.json")));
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
    public void MetadataScalars_MatchPinnedValidationAndRecoverWithoutPartialChanges(string id, bool crlf) {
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
        foreach (JsonElement reference in entry.GetProperty("nodes").EnumerateArray())
            Assert.Equal(reference.GetProperty("label").GetString(), Assert.Single(nodes, node => node.Id.SequenceEqual(reference.GetProperty("id").GetString())).GetLabelText());
        if (id == "shape-before-bad") {
            using var baselineContext = new MermaidParserContext();
            MermaidDocument baseline = baselineContext.ParseReused("agentflow-beta\nA[Original]");
            foreach (AgentflowNode original in baseline.Descendants<AgentflowNode>())
                Assert.Equal(new FlowchartNode(original.Node).Shape, new FlowchartNode(Assert.Single(nodes, node => node.Id.SequenceEqual("A")).Node).Shape);
        }
        if (document.HasErrors) {
            Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidAttributes && diagnostic.Span.Length > 0);
            Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        }
        else {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Equal("Recovered", Assert.Single(scene.Parts, part => part.Id == "B").Text);
            Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        }
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh[Fresh]");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
        Assert.Equal("Fresh", Assert.Single(Assert.IsType<PixelScene>(OrNull.Arrange(fresh)).Parts).Text);
    }
}
