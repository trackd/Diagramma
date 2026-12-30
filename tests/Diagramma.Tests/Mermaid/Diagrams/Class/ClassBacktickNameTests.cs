using Diagramma.Layout;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

/// <summary>A class whose name is written in backticks is found by whatever else names it, as Mermaid 13 finds it.</summary>
public sealed class ClassBacktickNameTests {
    [Theory]
    [InlineData("class `A::B c`\nnote for `A::B c` \"text\"", "A::B c")]
    [InlineData("note for `x y` \"text\"\nclass `x y`", "x y")]
    [InlineData("class `My Box`~T~\nnote for `My Box` \"text\"", "My Box")]
    [InlineData("namespace N {\nclass `x y`\n}\nnote for `x y` \"text\"", "x y")]
    [InlineData("class N.`x y`\nnote for N.`x y` \"text\"", "N.x y")]
    [InlineData("Duck ()-- `fly able`\nnote for `fly able` \"text\"", "fly able")]
    [InlineData("class Duck Two\nnote for DuckTwo \"text\"", "DuckTwo")]
    public void Note_HasItsLineToTheClass(string body, string target) {
        (MermaidDocument document, PixelScene scene) = Arrange(body);
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart[] parts = scene.Parts.ToArray();
        ScenePart note = Assert.Single(parts, static part => part.Kind == ScenePartKind.Note);
        Assert.Equal(target, parts[note.From].Id);
        Assert.True(Note(document).TryGetTarget(out ClassNode found));
        Assert.Equal(SyntaxKind.ClassNode, found.Node.Kind);
    }

    /// <summary>Mermaid 13 draws such a note with no line and says nothing.</summary>
    [Theory]
    [InlineData("class Duck\nnote for Ghost \"text\"", "Ghost")]
    [InlineData("class Duck\nnote for `Gho st` \"text\"", "Gho st")]
    [InlineData("class `x y`\nnote for xy \"text\"", "xy")]
    [InlineData("class A~T~\nnote for A~T~ \"text\"", "A~T~")]
    [InlineData("class `x y`\nnote for N.`x y` \"text\"", "N.`x y`")]
    public void NoteForNoClass_IsDrawnWithoutALine_WithAWarning(string body, string named) {
        (MermaidDocument document, PixelScene scene) = Arrange(body);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.InvalidNote), (diagnostic.Severity, diagnostic.Code));
        Assert.Equal(named, document.Text(diagnostic.Span).ToString());
        Assert.Equal(-1, Assert.Single(scene.Parts.ToArray(), static part => part.Kind == ScenePartKind.Note).From);

        // The terminal lost the whole drawing for it.
        using var context = new MermaidParserContext();
        string text = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(context.Parse("classDiagram\n" + body), new TextLayoutOptions { Width = 100 })).ToText(CellCharset.Unicode);
        Assert.Contains("│ text │", text, StringComparison.Ordinal);
        Assert.DoesNotContain("┆", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("A::B c")]
    [InlineData("x y,Duck")]
    [InlineData("Duck, x y")]
    [InlineData("Box~T~,x y")]
    public void CssClass_ReachesANameWithBlanksInIt(string targets) {
        (MermaidDocument document, PixelScene scene) = Arrange("class `A::B c`\nclass `x y`\nclass Duck\nclass Box~T~\ncssClass \"" + targets + "\" hot\nclassDef hot fill:#f96");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(targets.Split(',').Length, Orange(scene));
    }

    /// <summary>Mermaid 13 looks for a class whose name has the backticks in it, and finds none; the rest of the list is styled.</summary>
    [Fact]
    public void CssClass_WithBackticksInItsList_StylesTheOthers_WithAWarning() {
        (MermaidDocument document, PixelScene scene) = Arrange("class `x y`\nclass Duck\ncssClass \"`x y`,Duck\" hot\nclassDef hot fill:#f96");
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.InvalidStyle), (diagnostic.Severity, diagnostic.Code));
        Assert.Equal("`x y`", document.Text(diagnostic.Span).ToString());
        Assert.Equal(1, Orange(scene));
    }

    [Theory]
    [InlineData("link `A::B c` \"https://a.example/x\"")]
    [InlineData("click `A::B c` href \"https://a.example/x\"")]
    public void LinkAndClick_ReachTheClass(string statement) {
        (MermaidDocument document, PixelScene scene) = Arrange("class `A::B c`\n" + statement);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(1, Count(SvgEncoder.EncodeToString(scene, new RasterOptions()), "href=\"https://a.example/x\""));
    }

    private static ClassNote Note(MermaidDocument document) {
        foreach (ClassNote note in document.Descendants<ClassNote>())
            return note;
        throw new InvalidOperationException("The source has no note.");
    }

    private static int Orange(PixelScene scene) => Count(SvgEncoder.EncodeToString(scene, new RasterOptions()), "fill=\"#ff9966\"");

    private static int Count(string text, string what) => text.AsSpan().Count(what);

    private static (MermaidDocument, PixelScene) Arrange(string body) {
        MermaidDocument document = SceneParser.Parse("classDiagram\n" + body);
        return (document, Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })));
    }
}
