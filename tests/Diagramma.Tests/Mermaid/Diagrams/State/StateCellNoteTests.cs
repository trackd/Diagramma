using Diagramma.Layout;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

/// <summary>
/// The cell drawing lays a note out as Mermaid 13's text output does (diagram-state layout/prepare.ts, `scopes`): a box of its
/// state's scope, joined by a dotted line from the state (`right of`) or to it (`left of`), placed in the ranks like any other.
/// </summary>
public sealed class StateCellNoteTests {
    [Fact]
    public void NoteConnectorsCrossNoTransition() {
        const string source = """
            stateDiagram-v2
              [*] --> A
              A --> B
              A --> C
              B --> D
              C --> D
              note right of B : note on B
              note left of C : note on C
            """;
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 100 }));
        string cells = scene.ToText();
        Assert.DoesNotContain('┼', cells);
        Assert.Contains("note on B", cells);
        Assert.Contains("note on C", cells);
        // Both notes are boxes of the drawing, each joined to its state by one dotted line.
        Assert.Equal(2, scene.Shapes.ToArray().Count(shape => shape.Id.StartsWith("$note", StringComparison.Ordinal)));
        Assert.Equal(2, scene.Links.ToArray().Count(link => link.Dotted && !link.Directed));
    }
}
