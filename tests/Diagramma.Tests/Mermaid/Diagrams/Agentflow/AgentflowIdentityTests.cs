using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowIdentityTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "identities.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    [Fact]
    public void MergedFlow_RetainsAuthoredIdAndAnonymousSourceNesting() {
        const string source = "agentflow-beta\nflow subGraph1[Named]\nA\nend\nflow\nB\nend\nsubGraph1 --> C";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        AgentflowNode flow = Assert.Single(nodes, node => node.IsFlow);
        Assert.Equal("subGraph1", document.Text(flow.IdSpan).ToString());
        AgentflowNode member = Assert.Single(nodes, node => node.Id.SequenceEqual("B"));
        Assert.True(member.TryGetParent(out AgentflowNode parent));
        Assert.Equal(flow.Node, parent.Node);
        Assert.NotEqual(flow.Node, member.Node.Parent);
        Assert.Equal("flow\nB\nend", document.Text(member.Node.Parent.Span).ToString());
        Assert.Equal("B", document.Text(member.IdSpan).ToString());
        MermaidDocument next = context.ParseReused("agentflow-beta\nflow\nFresh\nend\nsubGraph0 --> Done");
        Assert.False(next.HasErrors);
        var nextFlows = new List<AgentflowNode>();
        foreach (AgentflowNode node in next.Descendants<AgentflowNode>()) {
            if (node.IsFlow)
                nextFlows.Add(node);
        }
        AgentflowNode fresh = Assert.Single(nextFlows);
        Assert.Equal("subGraph0", fresh.Id.ToString());
        Assert.True(fresh.IdSpan.IsEmpty);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void IdentityCollisions_MatchPinnedMembershipAndPixelProjection(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        JsonElement expected = entry.GetProperty("expected");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        Assert.Equal(expected.GetProperty("error").GetBoolean(), document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        JsonElement[] referenceNodes = expected.GetProperty("nodes").EnumerateArray().ToArray();
        Assert.Equal(referenceNodes.Length, nodes.Count);
        foreach (JsonElement reference in referenceNodes) {
            AgentflowNode node = Assert.Single(nodes, node => node.Id.SequenceEqual(reference.GetProperty("id").GetString()));
            Assert.Equal(reference.GetProperty("label").GetString(), node.GetLabelText());
            Assert.Equal(reference.GetProperty("flow").GetBoolean(), node.IsFlow);
            Assert.Equal(reference.GetProperty("parent").GetString(), node.TryGetParent(out AgentflowNode nodeParent) ? nodeParent.Id.ToString() : null);
            Assert.Equal(reference.GetProperty("hidden").GetString(), node.TryGetCollapsedInto(out AgentflowNode hiding) ? hiding.Id.ToString() : null);
            if (node.IsFlow)
                Assert.Equal(reference.GetProperty("collapsed").GetBoolean(), node.IsCollapsed);
            else
                Assert.Equal(reference.GetProperty("connector").GetBoolean(), node.IsConnector);
        }
        var edges = new List<(string From, string To)>();
        foreach (FlowchartEdge edge in document.Descendants<FlowchartEdge>())
            edges.Add((new AgentflowNode(edge.From.Node).Id.ToString(), new AgentflowNode(edge.To.Node).Id.ToString()));
        Assert.Equal(expected.GetProperty("edges").EnumerateArray().Select(edge =>
            (edge.GetProperty("from").GetString()!, edge.GetProperty("to").GetString()!)), edges);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        foreach (JsonElement reference in referenceNodes.Where(node => node.GetProperty("hidden").ValueKind == JsonValueKind.Null)) {
            ScenePart part = Assert.Single(scene.Parts, part => part.Kind is ScenePartKind.Node or ScenePartKind.Group && part.Id == reference.GetProperty("id").GetString());
            Assert.Equal(reference.GetProperty("label").GetString(), part.Text);
            Assert.True(part.SourceSpan.HasValue);
        }
        foreach (JsonElement reference in referenceNodes.Where(node => node.GetProperty("hidden").ValueKind != JsonValueKind.Null))
            Assert.DoesNotContain(scene.Parts, part => part.Kind is ScenePartKind.Node or ScenePartKind.Group && part.Id == reference.GetProperty("id").GetString());
        Dictionary<string, string> projection = referenceNodes.ToDictionary(node => node.GetProperty("id").GetString()!, node =>
            node.GetProperty("hidden").GetString() ?? node.GetProperty("id").GetString()!);
        var visibleEdges = new List<(string From, string To)>();
        int[] undrawn = entry.GetProperty("renderingExceptions").EnumerateArray().Select(item => item.GetProperty("edge").GetInt32()).ToArray();
        for (int index = 0; index < edges.Count; index++) {
            (string From, string To) edge = edges[index];
            if (undrawn.Contains(index))
                continue;
            if (!projection.TryGetValue(edge.From, out string? from) || !projection.TryGetValue(edge.To, out string? to))
                continue;
            if (from != to || edge.From == edge.To)
                visibleEdges.Add((from, to));
        }
        Assert.Equal(visibleEdges, scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)
            .Select(part => (scene.Parts[part.From].Id, scene.Parts[part.To].Id)));
        int ignoredTitles = entry.TryGetProperty("ignoredTitles", out JsonElement ignored) ? ignored.GetInt32() : 0;
        Assert.Equal(undrawn.Length + ignoredTitles, document.Diagnostics.ToArray().Count(diagnostic => diagnostic.Code == DiagnosticCode.NotRendered));
    }
}
