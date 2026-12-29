using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Usecase;

/// <summary>
/// Use case text output: Mermaid 13 draws the graph in cells (diagram-usecase's ascii.ts), an actor with no border as its three-line
/// figure (<c> O </c>, <c>/|\</c>, <c>/ \</c>) and its label under it (<c>drawActor</c> in ascii/draw.ts), a use case as a box.
/// </summary>
public sealed class UsecaseTextOutputTests {
    private const string Actor = "usecase-beta\nactor User\nUser --> Login";

    private static string Draw(string source, CellCharset charset) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        return Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 })).ToText(charset);
    }

    [Fact]
    public void Actor_IsTheFigureWithItsLabelUnder() {
        Assert.Equal("""
               O        ╭───────╮
              /|\──────▶( Login )
              / \       ╰───────╯
             User
            """, Draw(Actor, CellCharset.Unicode));
    }

    [Fact]
    public void Actor_InAscii_IsTheSameFigure() {
        Assert.Equal("""
               O        +-------+
              /|\------>( Login )
              / \       +-------+
             User
            """, Draw(Actor, CellCharset.Ascii));
    }

    /// <summary>Mermaid 13 writes a use case's label rows between ( ), and a rectangle's between [ ] (<c>drawUseCase</c>), in both charsets.</summary>
    [Theory]
    [InlineData(CellCharset.Unicode, "( Log in )", "[ Pay it ]")]
    [InlineData(CellCharset.Ascii, "( Log in )", "[ Pay it ]")]
    public void UseCase_HasItsLabelRowsInBrackets(CellCharset charset, string oval, string rectangle) {
        string text = Draw("usecase-beta\nactor User\nLogin(\"Log in\")\nPay[\"Pay it\"]\nUser --> Login\nUser --> Pay", charset);
        Assert.Contains(oval, text, StringComparison.Ordinal);
        Assert.Contains(rectangle, text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("usecase-beta")]
    [InlineData("usecase-beta\ndirection TB")]
    public void EmptyDiagram_DrawsNoText(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        Assert.Null(MermaidDiagram.ArrangeText(document));
        Assert.Null(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
    }

    /// <summary>Backticks alone are text, as in every label (core text/label-source.ts); <c>markdownAlwaysOn</c> makes them code and the other marks markdown.</summary>
    [Theory]
    [InlineData("", true)]
    [InlineData("---\nconfig:\n  markdownAlwaysOn: true\n---\n", false)]
    [InlineData("---\nconfig:\n  usecase:\n    markdownAlwaysOn: true\n---\n", false)]
    public void Labels_ShowTheirMarksUnlessMarkdownIsAlwaysOn(string config, bool marks) {
        string text = Draw(config + "usecase-beta\nsystemBoundary B[`frame **f**`]\nactor A(`man **m**`)\nU(`oval **o**`)\nS[a `box` **b**]\nend\nA -- `line **l**` --> U\nnote for U \"a **note**\"", CellCharset.Unicode);
        foreach (string label in (string[])["`frame **f**`", "`man **m**`", "`oval **o**`", "a `box` **b**", "`line **l**`", "a **note**"]) {
            // In a code span the other marks are text.
            string read = label[0] == '`' ? label.Trim('`') : label.Replace("*", "").Replace("`", "");
            Assert.Contains(marks ? label : read, text);
        }
        Assert.Equal(marks, text.Contains('`'));
    }
}
