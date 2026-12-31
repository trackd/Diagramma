using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowMetadataCommaTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "metadata-commas.json")));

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
    public void MetadataCommas_MatchPinnedTextFallbackAndRecovery(string id, bool crlf) {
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
            if (entry.GetProperty("shapeError").GetBoolean() && reference.GetProperty("id").GetString() != "B")
                continue;
            AgentflowNode node = Assert.Single(nodes, node => node.Id.SequenceEqual(reference.GetProperty("id").GetString()));
            Assert.Equal(reference.GetProperty("label").GetString(), node.GetLabelText());
            Assert.Equal(reference.GetProperty("type").GetString(), node.LabelType.ToString().ToLowerInvariant());
            Assert.Equal(reference.GetProperty("shape").GetString() == "fr-rect", new FlowchartNode(node.Node).Shape == FlowchartNodeShape.Subroutine);
        }
        if (entry.GetProperty("shapeError").GetBoolean())
            Assert.Contains(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.UnknownShape);
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(item => item.Code == DiagnosticCode.AgentflowNodeDataCoerced).ToArray();
        string[] expectedWarnings = entry.GetProperty("warnings").EnumerateArray().Select(item => item.GetProperty("text").GetString()!).ToArray();
        if (!document.HasErrors) {
            Assert.Equal(expectedWarnings.Select(text => crlf ? text.Replace("\n", "\r\n", StringComparison.Ordinal) : text),
                warnings.Select(item => document.Text(item.Span).ToString()));
        }

        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        if (!document.HasErrors) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Equal("Recovered", Assert.Single(scene.Parts, part => part.Id == "B").Text);
            Assert.Equal(Assert.Single(nodes, node => node.Id.SequenceEqual("A")).GetLabelText().Replace("<br/>", "\n", StringComparison.Ordinal),
                Assert.Single(scene.Parts, part => part.Id == "A").Text);
        }
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh@{label: Fresh}");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
    }

    [Fact]
    public void Retry_PreservesAuthoredRangesAndDoesNotLeakTrialPropertiesOrWarnings() {
        const string source = "agentflow-beta\nA@{\n label: [one, two],\n shape: tool,\n}\nB[Recovered]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(new[] { "label", "shape" }, properties.Select(property => property.GetKeyText()));
        Assert.Equal("[one, two]", properties[0].Value.ToString());
        Assert.Contains("[one, two]", document.Text(properties[0].Node.Span).ToString());
        (SourceSpan Span, SourceSpan KeySpan, SourceSpan ValueSpan)[] spans = properties.Select(property => (property.Node.Span, property.KeySpan, property.ValueSpan)).ToArray();
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AgentflowNodeDataCoerced);
        Assert.Equal(source[source.IndexOf("@{", StringComparison.Ordinal)..(source.LastIndexOf('}') + 1)], document.Text(warning.Span).ToString());
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(spans, properties.Select(property => (property.Node.Span, property.KeySpan, property.ValueSpan)).ToArray());
        Assert.Equal(source, document.Source);
    }

    [Fact]
    public void RepeatedMappings_KeepEachSelectedPassIndependent() {
        const string source = "agentflow-beta\nA@{\n label: [one],\n shape: tool,\n}\nB@{\n label: first, second\n}\nC@{\n label: 'third',\n shape: task,\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("one", Assert.Single(scene.Parts, part => part.Id == "A").Text);
        Assert.Equal("first, second", Assert.Single(scene.Parts, part => part.Id == "B").Text);
        Assert.Equal("third", Assert.Single(scene.Parts, part => part.Id == "C").Text);
        int properties = 0;
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties++;
        Assert.Equal(5, properties);
        Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AgentflowNodeDataCoerced);
        Assert.Equal(source, document.Source);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MalformedContinuations_ReportBoundedDiagnosticsAndPermitParserReuse(bool recovered) {
        string source = recovered
            ? "agentflow-beta\nA@{\n la be\nl: f0rst,\n  seco)nd\n pay-load{: [one],\n}\nB[Recovered]"
            : "agentflow-beta\nA@{\n label: first,\n  second";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == (recovered ? DiagnosticCode.InvalidAttributes : DiagnosticCode.UnbalancedBracket));
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length));
        if (recovered) {
            bool found = false;
            foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
                found |= node.Id.SequenceEqual("B") && node.GetLabelText() == "Recovered";
            Assert.True(found);
        }
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh@{label: Fresh}");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
        Assert.Equal("Fresh", Assert.Single(Assert.IsType<PixelScene>(OrNull.Arrange(fresh)).Parts).Text);
    }
}
