using Diagramma.Mermaid;
using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowLabelTypeTests {
    [Fact]
    public void ResolvedTypes_KeepAuthoredQuotesAndResetOnParserReuse() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA@{ label: '**Ready**', labelType: text }\nB@{ label: '**Ready**' }\nC@{ label: '`**Ready**`' }");
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        Assert.Equal(3, nodes.Count);
        Assert.All(nodes, node => Assert.Equal(TextForm.SingleQuoted, new FlowchartNode(node.Node).LabelForm));
        Assert.Equal(AgentflowLabelType.Text, Assert.Single(nodes, node => node.Id.SequenceEqual("A")).LabelType);
        // Mermaid 13: with no labelType a label is text, unless it is one backtick-quoted markdown string.
        Assert.Equal(AgentflowLabelType.Text, Assert.Single(nodes, node => node.Id.SequenceEqual("B")).LabelType);
        AgentflowNode backticked = Assert.Single(nodes, node => node.Id.SequenceEqual("C"));
        Assert.Equal(AgentflowLabelType.Markdown, backticked.LabelType);
        Assert.Equal("**Ready**", backticked.GetLabelText());
        MermaidDocument next = context.ParseReused("agentflow-beta\nA[**Fresh**]");
        var fresh = new List<AgentflowNode>();
        foreach (AgentflowNode node in next.Descendants<AgentflowNode>())
            fresh.Add(node);
        AgentflowNode first = Assert.Single(fresh);
        Assert.Equal(AgentflowLabelType.Text, first.LabelType);
        Assert.Equal("**Fresh**", first.GetLabelText());
        Assert.Empty(next.Diagnostics.ToArray());
    }

    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "label-types.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(entry => entry.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(Cases))]
    public void LabelTypes_MatchPinnedModelsWarningsAndPixelInterpretation(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        Assert.Equal(entry.GetProperty("nodes").GetArrayLength(), nodes.Count);
        foreach (JsonElement reference in entry.GetProperty("nodes").EnumerateArray()) {
            AgentflowNode node = Assert.Single(nodes, node => node.Id.SequenceEqual(reference.GetProperty("id").GetString()));
            Assert.Equal(reference.GetProperty("type").GetString(), node.LabelType.ToString().ToLowerInvariant());
            Assert.Equal(reference.GetProperty("label").GetString(), node.GetLabelText());
        }
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(item => item.Code == DiagnosticCode.AgentflowNodeDataCoerced).ToArray();
        JsonElement[] referenceWarnings = entry.GetProperty("warnings").EnumerateArray().ToArray();
        Assert.Equal(referenceWarnings.Length, warnings.Length);
        for (int index = 0; index < warnings.Length; index++)
            Assert.Equal(referenceWarnings[index].GetProperty("text").GetString(), document.Text(warnings[index].Span).ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        foreach (AgentflowNode node in nodes) {
            string expected = node.GetLabelText();
            if (node.LabelType == AgentflowLabelType.Markdown)
                expected = expected.Replace("**", "", StringComparison.Ordinal);
            Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Id == node.Id.ToString()).Text);
        }
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }
}
