
namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

/// <summary>
/// Mermaid 13 reads every cell of an entity's attribute as markdown (<c>markdownAlwaysOn</c> is on in er) and draws its bold
/// and italic text in bold and italic: the type, the name and the comment, written in backticks or not.
/// </summary>
public sealed class EntityCellMarkdownTests {
    // The runs Mermaid 13.0.0 draws for each source: "B:" marks bold text, "I:" italic.
    [Theory]
    [InlineData("erDiagram\nCAR {\n  string name PK \"`a **bold** and *it*`\"\n}", "string|name|PK|a |B:bold| and |I:it")]
    [InlineData("erDiagram\nCAR {\n  int count \"plain **b** *i*\"\n}", "int|count|plain |B:b| |I:i")]
    [InlineData("erDiagram\nCAR {\n  *int* _count_\n}", "I:int|I:count")]
    [InlineData("erDiagram\nCAR {\n  **string** __label__ UK\n}", "B:string|B:label|UK")]
    [InlineData("erDiagram\nCAR {\n  `*t*` `__n__` PK, FK \"**c**\"\n}", "I:t|B:n|PK,FK|B:c")]
    public void AttributeCells_DrawBoldAndItalicRuns(string source, string expected) =>
        Assert.Equal(expected, string.Join('|', Cells(source, DiagramTheme.Default)));

    [Fact]
    public void ClassicTheme_DrawsTheSameRuns() =>
        Assert.Equal("I:int|B:x|B:c", string.Join('|', Cells("erDiagram\nCAR {\n  *int* **x** \"**c**\"\n}", DiagramTheme.Classic)));

    [Fact]
    public void MarkdownOff_DrawsCellsAsWritten() =>
        Assert.Equal("**int**|x", string.Join('|', Cells("---\nconfig:\n  er:\n    markdownAlwaysOn: false\n---\nerDiagram\nCAR {\n  **int** x\n}", DiagramTheme.Default)));

    [Fact]
    public void StyledCells_TakeTheirMeasuredWidth() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("erDiagram\nCAR {\n  int x \"a **bold** and *it*\"\n}");
        Assert.True(EntityLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? drawing, out _));
        GeometryLabel[] runs = drawing.Labels.Where(label => label.Value is "a " or "bold" or " and " or "it").OrderBy(label => label.Left).ToArray();
        Assert.Equal(4, runs.Length);
        for (int i = 1; i < runs.Length; i++)
            Assert.Equal(runs[i - 1].Left + runs[i - 1].Width, runs[i].Left, 0.01f);
    }

    private static IEnumerable<string> Cells(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(EntityLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder? drawing, out _));
        Assert.False(document.HasErrors);
        return drawing.Labels.Skip(1).Select(label =>
            ((label.Decoration & LabelDecoration.Bold) != 0 ? "B:" : "") + ((label.Decoration & LabelDecoration.Italic) != 0 ? "I:" : "") + label.Value);
    }

    /// <summary>A name on two lines is a name: an entity without attributes has no row under it.</summary>
    [Fact]
    public void ANameOnTwoLines_IsNoAttribute() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("erDiagram\nORDER[\"two<br/>lines\"]\nITEM[\"a<br>b\"] {\nint c\n}");
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? scene, out _));
        Assert.Equal(["a", "b", "c", "int", "lines", "two"], scene.Labels.Select(label => label.Value).Order(StringComparer.Ordinal));
    }
}
