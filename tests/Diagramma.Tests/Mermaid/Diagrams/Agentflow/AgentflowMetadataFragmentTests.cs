using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowMetadataFragmentTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "metadata-fragments.json")));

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
    public void MetadataFragments_MatchPinnedFieldsWarningsAndRecovery(string id, bool crlf) {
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
            Assert.Equal(Assert.Single(nodes, node => node.Id.SequenceEqual("A")).GetLabelText().Replace("&amp;", "&", StringComparison.Ordinal),
                Assert.Single(scene.Parts, part => part.Id == "A").Text);
            if (id == "flow")
                Assert.DoesNotContain(scene.Parts, part => part.Id == "Inner");
        }
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh[Fresh]");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
    }

    [Fact]
    public void FragmentRanges_KeepAuthoredDelimitersAndResolvedLabelAndShape() {
        const string source = "agentflow-beta\nA@{la}@{bel: fir}@{st, shape: to}@{ol}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(new[] { "label", "shape" }, properties.Select(property => property.GetKeyText()));
        Assert.Equal(new[] { "la}@{bel", "shape" }, properties.Select(property => property.Key.ToString()));
        Assert.Equal(new[] { "fir}@{st", "to}@{ol" }, properties.Select(property => property.Value.ToString()));
        (SourceSpan Span, SourceSpan KeySpan, SourceSpan ValueSpan)[] before = properties.Select(property => (property.Node.Span, property.KeySpan, property.ValueSpan)).ToArray();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>()) {
            Assert.Equal("first", node.GetLabelText());
            Assert.Equal("fir}@{st", document.Text(new FlowchartNode(node.Node).LabelSpan).ToString());
            Assert.Equal(FlowchartNodeShape.Subroutine, new FlowchartNode(node.Node).Shape);
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("first", Assert.Single(scene.Parts).Text);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Equal(source, document.Source);
        Assert.Equal(before, properties.Select(property => (property.Node.Span, property.KeySpan, property.ValueSpan)).ToArray());
    }

    [Fact]
    public void FragmentedEdgeProperties_ReplaceEarlierMetadataWithoutInventingDuplicates() {
        const string source = "agentflow-beta\nA e@--> B\ne@{curve: linear}\ne@{cur}@{ve: ba}@{sis}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(new[] { "curve", "curve" }, properties.Select(property => property.GetKeyText()));
        Assert.All(properties, property => Assert.True(property.IsOnEdge));
        Assert.Equal("ba}@{sis", properties[1].Value.ToString());
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Equal(source, document.Source);
    }
}
