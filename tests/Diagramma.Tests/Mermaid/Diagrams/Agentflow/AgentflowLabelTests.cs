using Diagramma.Mermaid;
using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowLabelTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "labels.json")));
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
    public void BlockScalars_MatchPinnedTextAndReachPixelLabels(string id, bool crlf) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        AgentflowNode first = Assert.Single(nodes, node => node.Id.SequenceEqual("A"));
        string expected = entry.GetProperty("expected").GetString()!;
        Assert.Equal(expected, first.GetLabelText());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        // The model keeps the scalar; the drawing leaves its blank lines and the breaks at its end out, as 13.0.0 does.
        Assert.Equal(string.Join('\n', expected.Split('\n').Where(line => line.Trim().Length > 0)), Assert.Single(scene.Parts, part => part.Id == "A").Text);
        FlowchartNode raw = first.Node.As<FlowchartNode>();
        Assert.StartsWith(id.Split('-')[0][..1], raw.Label.ToString());
        Assert.Contains("First", raw.Label.ToString());
        Assert.Equal(raw.Label.ToString(), document.Text(raw.LabelSpan).ToString());
        Assert.Equal("B", Assert.Single(nodes, node => node.Id.SequenceEqual("B")).GetLabelText());
    }

    [Theory]
    [InlineData("|garbage")]
    public void InvalidBlockHeader_ReportsErrorAndRecovers(string header) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"agentflow-beta\nA@{{\n label: {header}\n    Original\n}}\nB[Recovered]");
        Assert.True(document.HasErrors);
        var labels = new List<string>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            labels.Add(node.GetLabelText());
        Assert.Contains("Recovered", labels);
    }

    [Theory]
    [InlineData("A[Replacement]")]
    [InlineData("A@{ label: Replacement }")]
    public void LaterLabel_ReplacesDecodedBlockText(string replacement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA@{\n label: |-\n    Original\n}\n" + replacement);
        Assert.False(document.HasErrors);
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            Assert.Equal("Replacement", node.GetLabelText());
    }
}
