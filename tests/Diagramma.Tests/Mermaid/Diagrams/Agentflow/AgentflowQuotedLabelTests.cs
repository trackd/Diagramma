using Diagramma.Mermaid;
using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowQuotedLabelTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "quotes.json")));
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
    public void QuotedScalars_MatchPinnedTextDiagnosticsAndRecovery(string id, bool crlf) {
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
        AgentflowNode first = Assert.Single(nodes, node => node.Id.SequenceEqual("A"));
        Assert.Equal(entry.GetProperty("expected").GetString(), first.GetLabelText());
        Assert.Equal("Recovered", Assert.Single(nodes, node => node.Id.SequenceEqual("B")).GetLabelText());
        if (!document.HasErrors) {
            FlowchartNode raw = first.Node.As<FlowchartNode>();
            string expectedRaw = entry.GetProperty("raw").GetString()!;
            if (crlf)
                expectedRaw = expectedRaw.Replace("\n", "\r\n", StringComparison.Ordinal);
            Assert.Equal(expectedRaw, raw.Label.ToString());
            Assert.Equal(source[raw.LabelSpan.Start..raw.LabelSpan.End], raw.Label.ToString());
            Assert.NotEmpty(raw.Label.ToString());
        }
    }

    [Theory]
    [InlineData("\"First\n Second\"", "First\nSecond")]
    [InlineData("'First\n Second'", "First Second")]
    [InlineData("\"First\\nSecond\"", "First\nSecond")]
    [InlineData("\"\\x41\\u03a9\\U0001f600\"", "AΩ😀")]
    public void QuotedText_ReachesPixelLabels(string value, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"agentflow-beta\nA@{{\n label: {value}\n}}");
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Id == "A").Text);
    }

    [Fact]
    public void InvalidEscape_DoesNotReplacePriorLabelOrContaminateNextParse() {
        using var context = new MermaidParserContext();
        MermaidDocument invalid = context.ParseReused("agentflow-beta\nA[Original]\nA@{ label: \"Bad\\q\" }\nB[Recovered]");
        Assert.True(invalid.HasErrors);
        foreach (AgentflowNode node in invalid.Descendants<AgentflowNode>())
            Assert.Equal(node.Id.SequenceEqual("A") ? "Original" : "Recovered", node.GetLabelText());
        MermaidDocument next = context.ParseReused("agentflow-beta\nA@{ label: \"Fresh\\ntext\" }");
        Assert.False(next.HasErrors);
        foreach (AgentflowNode node in next.Descendants<AgentflowNode>())
            Assert.Equal("Fresh\ntext", node.GetLabelText());
    }
}
