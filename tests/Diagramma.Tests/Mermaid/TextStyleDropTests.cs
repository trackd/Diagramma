using Diagramma.Layout;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// A style never costs a text drawing: what Mermaid 13's text cannot read of a <c>style</c>, <c>classDef</c>, C4 style update or
/// shape-data key is dropped with one <c>ASCII_DROPPED</c> warning (or a <c>NotRendered</c> note), and the diagram is drawn.
/// </summary>
public sealed class TextStyleDropTests {
    [Theory]
    [InlineData("flowchart TD\nA --> B\nstyle A background:#fff", "A", "colours and styles (style, classDef, linkStyle)")]
    [InlineData("flowchart TD\nA --> B\nclassDef c fill:#f9f,stroke-dasharray: 5 5\nclass A c", "A", "colours and styles (style, classDef, linkStyle)")]
    [InlineData("block\nA B\nstyle A fill:#f00,stroke-dasharray: 5 5", "A", "colours and styles (style, classDef, class)")]
    [InlineData("classDiagram\nclass Animal\nstyle Animal background:#bbb", "Animal", "colours and styles")]
    [InlineData("erDiagram\nA ||--o{ B : has\nstyle A fill:#f9f,stroke-dasharray: 5 5", "has", "colours and styles (style, classDef, class)")]
    [InlineData("stateDiagram-v2\n[*] --> Moving\nclassDef c background:#bbb\nclass Moving c", "Moving", "state styles")]
    [InlineData("requirementDiagram\nrequirement a {\nid: 1\n}\nstyle a stroke-dasharray: 5 5", "a", "colours and styles (style, classDef, class)")]
    [InlineData("C4Context\nPerson(a, \"Alice\")\nSystem(b, \"Bank\")\nRel(a, b, \"Uses\")\nUpdateElementStyle(a, $bgColor=\"nope\")", "Alice", "colours ($bgColor, $fontColor, $borderColor, $textColor, $lineColor)")]
    [InlineData("C4Context\nPerson(a, \"Alice\")\nSystem(b, \"Bank\")\nRel(a, b, \"Uses\")\nUpdateRelStyle(a, b, $textColor=\"blue\")", "Uses", "colours ($bgColor, $fontColor, $borderColor, $textColor, $lineColor)")]
    [InlineData("C4Context\nPerson(a, \"Alice\")\nSystem(b, \"Bank\")\nRel(a, b, \"Uses\")\nUpdateRelStyle(a, b, $offsetY=\"-40\")", "Uses", "label offsets ($offsetX, $offsetY)")]
    [InlineData("flowchart TD\nA@{ icon: \"fa:user\", form: \"square\", label: \"User Icon\", pos: \"t\", h: 60 }", "User Icon", "images and icons (labels kept)")]
    [InlineData("kanban\n  a\n    b@{ ticket: X, icon: star }", "b", "icons (::icon() and @{ icon })")]
    public void Text_DrawsTheDiagramAndDropsTheStyle(string source, string drawn, string what) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Assert.Contains(drawn, scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Severity == DiagnosticSeverity.Error);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AsciiDropped);
        Assert.Equal("Text output has no " + what + "; dropped.", warning.Message);
    }

    [Theory]
    [InlineData("flowchart TD\nA@{ row: 1, column: 1 } --> B@{ row: 2, column: 1, horizontalAlign: right }", "B")]
    [InlineData("flowchart TB\nA --> D@{ shape: circle, other: \"clock\" }", "D")]
    [InlineData("kanban\n  a\n    b@{ foo: bar }", "b")]
    [InlineData("kanban\n  root@{ priority: high, assigned: knsv }", "root")]
    [InlineData("C4Context\nPerson(a, \"Alice\")\nPerson(b, \"Bob\")\nRel(a, b, \"knows\")\nUpdateLayoutConfig($c4ShapeInRow=\"3\")", "Alice")]
    public void Text_DrawsWhatTheKeysDoNotChange(string source, string drawn) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Assert.Contains(drawn, scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.Contains(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Text_KeepsTheDeclarationsItCanRead() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart TD\nA\nstyle A fill:#ff0000,stroke-dasharray: 5 5");
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        string[] rows = scene.ToText(CellCharset.Unicode).Split('\n');
        int row = Array.FindIndex(rows, line => line.Contains('A', StringComparison.Ordinal));
        Assert.Equal(0xff0000, scene.CellStyle(rows[row].IndexOf('A', StringComparison.Ordinal), row, TextStyle.Plain).Background.Rgb);
        Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AsciiDropped);
    }

    [Fact]
    public void Text_KanbanPriorityItDoesNotKnowIsDrawnWithAWarning() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("kanban\n  a\n    b@{ priority: true }");
        Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Assert.Contains(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.InvalidValue && item.Severity == DiagnosticSeverity.Warning);
    }
}
