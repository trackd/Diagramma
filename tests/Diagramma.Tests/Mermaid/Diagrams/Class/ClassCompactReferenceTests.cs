using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassCompactReferenceTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Class", "compact-grammar.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(row => row.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(Cases))]
    public void ClassTextAndIdentity_MatchBothNativeModels(string id) {
        JsonElement row = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(row => row.GetProperty("id").GetString() == id);
        string source = row.GetProperty("source").GetString()!;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            ScenePart[] classes = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).OrderBy(part => part.Id, StringComparer.Ordinal).ToArray();
            JsonElement[] expected = row.GetProperty("classes").EnumerateArray().OrderBy(part => part.GetProperty("id").GetString(), StringComparer.Ordinal).ToArray();
            Assert.Equal(expected.Length, classes.Length);
            for (int index = 0; index < classes.Length; index++) {
                Assert.Equal(expected[index].GetProperty("id").GetString(), classes[index].Id);
                Assert.Equal(expected[index].GetProperty("text").GetString(), classes[index].Text);
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }
}
