namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassWhitespaceIdentityTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhitespaceNames_ResolveToOneIdentityAndKeepWrittenSpans(bool spacedFirst) {
        string source = "classDiagram\n" + (spacedFirst ? "A --wat B\nclass watB" : "class watB\nA --wat B")
            + "\nwat B : +field\nnote for watB \"Details\"\nclass Recovered";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Scene(document, true);
        ScenePart[] nodes = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
        Assert.Equal(new[] { "A", "Recovered", "watB" }, nodes.Select(part => part.Id).Order(StringComparer.Ordinal));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(("A", "watB"), (scene.Parts[edge.From].Id, scene.Parts[edge.To].Id));
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal("watB", scene.Parts[note.From].Id);
        foreach (ClassRelation relation in document.Descendants<ClassRelation>()) {
            Assert.Equal("wat B", document.Text(relation.ToSpan).ToString());
        }
        foreach (ClassDiagram diagram in document.Descendants<ClassDiagram>()) {
            Assert.True(diagram.TryFindClass("watB", out ClassNode found));
            Assert.Equal(spacedFirst ? "wat B" : "watB", found.Id.ToString());
        }
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void BacktickNames_KeepTheirSpacesAndRemainDistinctFromConcatenatedNames() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass wat B\nclass `wat B`\nA --> watB\nA --> `wat B`");
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Scene(document, true);
        Assert.Equal(new[] { "A", "wat B", "watB" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id).Order(StringComparer.Ordinal));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
    }

    [Fact]
    public void WarmedWhitespaceIdentityParsing_DoesNotAllocate() {
        const string source = "classDiagram\nA --wat B\nclass watB\nwat B : +field\nclass Recovered";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
    }

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
