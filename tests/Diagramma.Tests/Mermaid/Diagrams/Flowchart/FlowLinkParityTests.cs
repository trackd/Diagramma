using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// Flowchart links continued on the next line, links opening with a dot, <c>class</c> targets with <c>*</c> and block spans
/// past Mermaid's cap, with near misses: <c>accepted</c> records whether mermaid@13.0.0 parses and renders each source, and
/// <c>meaning-corpus.mjs</c> re-judges them against Mermaid 13 on every run.
/// </summary>
public sealed class FlowLinkParityTests {
    private static JsonDocument Corpus() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "mermaid13-flow-links.json")));

    public static TheoryData<string> Cases() {
        using JsonDocument corpus = Corpus();
        var data = new TheoryData<string>();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray())
            data.Add(entry.GetProperty("id").GetString()!);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Source_AcceptedExactlyWhenMermaid13AcceptsIt(string id) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(e => e.GetProperty("id").GetString() == id);
        bool expected = entry.GetProperty("accepted").GetBoolean();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        Assert.True(expected != document.HasErrors, $"{id}: Mermaid 13 {(expected ? "accepts" : "rejects")} it, Diagramma {(document.HasErrors ? "rejects" : "accepts")} it.");
        if (expected) {
            Assert.NotNull(MermaidDiagram.Arrange(document));
            Assert.False(document.HasErrors);
        }
    }
}
