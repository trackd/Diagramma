using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowNestedCollectionTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "nested-collections.json")));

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
    public void NestedCollections_MatchPinnedValuesWarningsAndRecovery(string id, bool crlf) {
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
        }
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(item => item.Code == DiagnosticCode.AgentflowNodeDataCoerced).ToArray();
        string[] expectedWarnings = expected.GetProperty("warnings").EnumerateArray().Select(item => item.GetProperty("text").GetString()!).ToArray();
        Assert.Equal(expectedWarnings.Select(text => crlf ? text.Replace("\n", "\r\n", StringComparison.Ordinal) : text),
            warnings.Select(item => document.Text(item.Span).ToString()));
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        if (!document.HasErrors) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Equal("Recovered", Assert.Single(scene.Parts, part => part.Id == "B").Text);
            Assert.Equal(Assert.Single(nodes, node => node.Id.SequenceEqual("A")).GetLabelText().Replace("&amp;", "&", StringComparison.Ordinal),
                Assert.Single(scene.Parts, part => part.Id == "A").Text);
        }
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh@{label: Fresh}");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(16, false, false)]
    [InlineData(80, true, false)]
    [InlineData(16, false, true)]
    [InlineData(80, true, true)]
    public void NestedSequenceAndFlowDepths_AreBoundedAndResetOnReuse(int count, bool error, bool flow) {
        string value = flow
            ? new string('[', count) + "item" + new string(']', count)
            : string.Join(' ', Enumerable.Repeat("-", count)) + " item";
        string source = "agentflow-beta\nA@{\n label:\n   " + value + "\n}\nB[Recovered]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(error, document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        Assert.Equal("Recovered", Assert.Single(nodes, node => node.Id.SequenceEqual("B")).GetLabelText());
        if (!error) {
            Assert.Equal("item", Assert.Single(nodes, node => node.Id.SequenceEqual("A")).GetLabelText());
            Assert.Equal("item", Assert.Single(Assert.IsType<PixelScene>(OrNull.Arrange(document)).Parts, part => part.Id == "A").Text);
        }
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh@{label: Fresh}");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
    }

    [Fact]
    public void MixedCollections_RetainTopLevelFieldsAndAuthoredRangesAfterRendering() {
        const string source = "agentflow-beta\nA@{\n label:\n   - - one\n     - two\n   - [three,\n      four]\n payload:\n   - \"name\": value\n     tags: [one,\n            two]\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(new[] { "label", "payload" }, properties.Select(property => property.GetKeyText()));
        Assert.Contains("- - one", properties[0].Value.ToString());
        Assert.Contains("[three,\n      four]", properties[0].Value.ToString());
        Assert.DoesNotContain("payload", properties[0].Value.ToString());
        Assert.Contains("\"name\": value", properties[1].Value.ToString());
        (SourceSpan Span, SourceSpan KeySpan, SourceSpan ValueSpan, string Raw)[] before = properties.Select(property => (property.Node.Span, property.KeySpan, property.ValueSpan, Raw: property.Value.ToString())).ToArray();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("one,two,three,four", Assert.Single(scene.Parts).Text);
        Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.AgentflowNodeDataCoerced);
        Assert.Equal(before, properties.Select(property => (property.Node.Span, property.KeySpan, property.ValueSpan, Raw: property.Value.ToString())).ToArray());
        Assert.Equal(source, document.Source);
    }
}
