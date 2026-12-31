using Diagramma.Mermaid;
using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowLabelValueTests {
    [Fact]
    public void ConvertedLabels_KeepOneWarningPerAuthoredBlock() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA@{ label: 12 }\nB@{ label: true }");
        Assert.False(document.HasErrors);
        Diagnostic[] warnings = document.Diagnostics.ToArray();
        Assert.Equal(2, warnings.Length);
        Assert.All(warnings, warning => Assert.Equal(DiagnosticCode.AgentflowNodeDataCoerced, warning.Code));
        Assert.Equal(new[] { "@{ label: 12 }", "@{ label: true }" }, warnings.Select(warning => document.Text(warning.Span).ToString()));
    }

    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "label-values.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(entry => entry.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(Cases))]
    public void LabelValues_MatchPinnedTextWarningsAndPixelOutput(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        Assert.Equal("Recovered", Assert.Single(nodes, node => node.Id.SequenceEqual("B")).GetLabelText());
        if (document.HasErrors)
            return;
        AgentflowNode first = Assert.Single(nodes, node => node.Id.SequenceEqual("A"));
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        FlowchartNodeProperty label = Assert.Single(properties, property => property.Key.SequenceEqual("label"));
        string raw = entry.GetProperty("value").GetString()!;
        string expectedRaw = raw.Length >= 2 && raw[0] is '\'' or '"' ? raw[1..^1] : raw;
        Assert.Equal(expectedRaw, document.Text(label.ValueSpan).ToString());
        string expected = entry.GetProperty("expected").GetString()!;
        Assert.Equal(expected, first.GetLabelText());
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(item => item.Code.ToString() == "AgentflowNodeDataCoerced").ToArray();
        JsonElement[] reference = entry.GetProperty("warnings").EnumerateArray().ToArray();
        Assert.Equal(reference.Length, warnings.Length);
        for (int index = 0; index < reference.Length; index++)
            Assert.Equal(reference[index].GetProperty("text").GetString(), document.Text(warnings[index].Span).ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Id == "A").Text);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Equal(expectedRaw, document.Text(label.ValueSpan).ToString());
    }

    [Theory]
    [InlineData("A[Next]", "Next")]
    [InlineData("A@{ label: 'Quoted' }", "Quoted")]
    [InlineData("A@{ label: null }", "one,two")]
    [InlineData("connector A[Service]", "Service")]
    [InlineData("flow A[Work]\nB\nend", "Work")]
    public void ConvertedLabels_RespectLaterDeclarationsAndParserReuse(string replacement, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA@{ label: [one, two] }\n" + replacement);
        Assert.False(document.HasErrors);
        var labels = new List<string>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>()) {
            if (node.Id.SequenceEqual("A"))
                labels.Add(node.GetLabelText());
        }
        Assert.Equal(expected, Assert.Single(labels));
        MermaidDocument next = context.ParseReused("agentflow-beta\nA[Fresh]");
        var freshLabels = new List<string>();
        foreach (AgentflowNode node in next.Descendants<AgentflowNode>())
            freshLabels.Add(node.GetLabelText());
        Assert.Equal("Fresh", Assert.Single(freshLabels));
        Assert.Empty(next.Diagnostics.ToArray());
    }
}
