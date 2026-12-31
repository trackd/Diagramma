using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowShapeTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "shapes.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Shapes_MatchPinnedFallbacksAndWinningSourceWarnings(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        Assert.Equal(entry.GetProperty("error").GetBoolean(), document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>()) {
            if (!node.IsFlow)
                nodes.Add(node);
        }
        if (document.HasErrors) {
            Assert.Contains(nodes, node => node.Id.SequenceEqual("B") && node.GetLabelText() == "Recovered");
            return;
        }
        JsonElement[] referenceNodes = entry.GetProperty("nodes").EnumerateArray().ToArray();
        Assert.Equal(referenceNodes.Length, nodes.Count);
        foreach (JsonElement reference in referenceNodes) {
            AgentflowNode node = Assert.Single(nodes, node => node.Id.SequenceEqual(reference.GetProperty("id").GetString()));
            Assert.Equal(reference.GetProperty("label").GetString(), node.GetLabelText());
            Assert.Equal(reference.GetProperty("shape").GetString(), new FlowchartNode(node.Node).Shape switch {
                FlowchartNodeShape.Rounded => "rounded",
                FlowchartNodeShape.Subroutine => "fr-rect",
                FlowchartNodeShape.LeanRight => "lean-r",
                FlowchartNodeShape.Rhombus => "diam",
                FlowchartNodeShape.Hexagon => "hex",
                FlowchartNodeShape.Document => "lin-doc",
                _ => "unexpected",
            });
        }
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(item => item.Code.ToString().StartsWith("AgentflowShape", StringComparison.Ordinal)).ToArray();
        JsonElement[] expectedWarnings = entry.GetProperty("warnings").EnumerateArray().ToArray();
        Assert.Equal(expectedWarnings.Length, warnings.Length);
        for (int index = 0; index < warnings.Length; index++) {
            Assert.Equal(expectedWarnings[index].GetProperty("code").GetString() == "SHAPE_REMOVED" ? "AgentflowShapeRemoved" : "AgentflowShapeUnsupported", warnings[index].Code.ToString());
            Assert.Equal(expectedWarnings[index].GetProperty("message").GetString(), warnings[index].Message);
            Assert.Equal(expectedWarnings[index].GetProperty("text").GetString(), document.Text(warnings[index].Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        foreach (AgentflowNode node in nodes.Where(node => !node.TryGetCollapsedInto(out _)))
            Assert.Equal(node.GetLabelText(), Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == node.Id.ToString()).Text);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }
}
