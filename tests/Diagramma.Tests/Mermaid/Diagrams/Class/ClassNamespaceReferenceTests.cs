using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassNamespaceReferenceTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Class", "namespace-identity.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(row => row.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(Cases))]
    public void LogicalNamespaceModels_MatchBothIndependentReferences(string id) {
        JsonElement row = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(row => row.GetProperty("id").GetString() == id);
        string source = row.GetProperty("source").GetString()!;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        if (row.GetProperty("rejected").GetBoolean()) {
            Assert.True(document.HasErrors);
            Assert.Null(OrNull.Arrange(document));
            return;
        }
        foreach (bool modern in new[] { false, true }) {
            PixelGraph graph = ClassNamespaceIdentityTests.Graph(document, modern, 2000);
            string Path(int index) {
                PixelGraph.Box box = graph.Boxes[index];
                return (box.Parent < 0 ? "" : Path(box.Parent) + "/") + box.Label;
            }
            string[] groups = Enumerable.Range(0, graph.Boxes.Count).Where(index => graph.Boxes[index].IsCluster).Select(Path).Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(row.GetProperty("groups").EnumerateArray().Select(value => value.GetString()!).Order(StringComparer.Ordinal), groups);
            PixelGraph.Box[] classes = graph.Boxes.Where(box => !box.IsCluster).OrderBy(box => box.Id, StringComparer.Ordinal).ToArray();
            JsonElement[] expected = row.GetProperty("classes").EnumerateArray().OrderBy(value => value.GetProperty("id").GetString(), StringComparer.Ordinal).ToArray();
            Assert.Equal(expected.Length, classes.Length);
            for (int index = 0; index < classes.Length; index++) {
                Assert.Equal(expected[index].GetProperty("id").GetString(), classes[index].Id);
                Assert.Equal(expected[index].GetProperty("parent").GetString(), classes[index].Parent < 0 ? "" : Path(classes[index].Parent));
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }
}
