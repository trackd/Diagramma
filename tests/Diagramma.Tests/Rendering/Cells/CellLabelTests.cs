using Diagramma.Layout;
using System.Text.RegularExpressions;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Tests.Rendering.Cells;

/// <summary>
/// Where a box's label goes in the cell drawing, as Mermaid 13's text output puts it: each line centred in its box, the odd
/// cell of what is left on the right, and wrapped only between words, the box as wide as its longest word.
/// </summary>
public sealed partial class CellLabelTests {
    // samples/TerminalDemo.cs, sample 1 and the builder of sample 7.
    private const string Flow = "flowchart TD\nA[Start] --> B{Ready?}\nB -->|yes| C(Run job)\nB -.->|no| D[Wait]\nC --> E((Done))\nD --> B";

    private static FlowchartBuilder Builder() => MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
        .Node("Build")
        .Decision("green", "Green?")
        .Node("Ship")
        .Edge("Build", "green")
        .Edge("green", "Ship", "yes")
        .Edge("green", "Build", "no", FlowchartArrow.Dotted);

    [GeneratedRegex(@"[│|]( *)(Start|Run job|Wait|Ready\?|Build|Ship|Green\?)( *)[│|]")]
    private static partial Regex BoxLabel();

    [GeneratedRegex(@"\|( *)Book( *)\|")]
    private static partial Regex Book();

    [Theory]
    [InlineData(80)]
    [InlineData(160)]
    public void BoxLabel_IsCentredAsMermaidCentresIt(int width) {
        TextScene scene = MermaidDiagram.ArrangeText(Flow, new TextLayoutOptions { Width = width });
        string text = scene.ToText(CellCharset.Unicode);
        // A rectangle's label as a diamond's: centred, the odd cell on the right.
        int found = 0;
        foreach (Match match in BoxLabel().Matches(text)) {
            int left = match.Groups[1].Length, right = match.Groups[3].Length;
            Assert.True(left == (left + right) / 2, $"'{match.Groups[2].Value}' is not centred:\n{text}");
            found++;
        }
        Assert.Equal(4, found);
        Assert.Contains("│ Start │", text, StringComparison.Ordinal);
    }

    [Fact]
    public void BoxLabel_WithAnOddCellLeft_PutsItOnTheRight() {
        // Mermaid 13 centres "BOOK" in 17 cells as 6 + 4 + 7 (er/attributes_closing_brace_inline); here in a box as wide as "Shelf",
        // 2 + 4 + 3.
        string text = MermaidDiagram.ArrangeText("flowchart LR\nA[\"Book<br>Shelf\"] --> B[Library]", new TextLayoutOptions { Width = 160 }).ToText(CellCharset.Ascii);
        Match book = Book().Match(text);
        Assert.True(book.Success, text);
        Assert.Equal(book.Groups[1].Length + book.Groups[2].Length - 1, 2 * book.Groups[1].Length);
    }

    [Theory]
    [InlineData(80, CellCharset.Unicode)]
    [InlineData(80, CellCharset.Ascii)]
    [InlineData(40, CellCharset.Unicode)]
    [InlineData(60, CellCharset.Ascii)]
    [InlineData(120, CellCharset.Unicode)]
    [InlineData(160, CellCharset.Ascii)]
    public void Builder_DecisionLabel_NeverBreaksInsideAWord(int width, CellCharset charset) {
        // The builder demo: at 80 columns "Green?" wrapped to "Green" and "?" in a diamond of 14 cells.
        string text = Builder().ToText(width, charset);
        Assert.Contains("Green?", text, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"[│|*◇] *\? *[│|*◇]", text);
        foreach (string word in (string[])["Build", "Ship"])
            Assert.Contains(word, text, StringComparison.Ordinal);
    }

    [Fact]
    public void LongWord_WidensItsBox_AndIsNotBroken() {
        // Wider than the room of a column at 50 columns: each box takes its word whole, up to Mermaid 13's 15-cell node wrap.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart LR\nA[Configuration pipeline] --> B{Recompilation?} --> C[Done]");
        TextScene scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 50 });
        Assert.Contains("Configuration", scene.ToText(), StringComparison.Ordinal);
        Assert.Contains("Recompilation?", scene.ToText(), StringComparison.Ordinal);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void WordsTooWideForAnyWidth_AreBrokenRatherThanNotDrawn() {
        // Thirteen classes in one rank, each as wide as its longest word, are wider than the cell path draws: as a last resort the
        // labels wrap inside words, as before, and the drawing is still made.
        const string Source = "classDiagram\nclass C1[\"OneWord\"]\nclass C2[\"With, Comma\"]\nclass C3[\"With (Brackets)\"]\nclass C4[\"With [Brackets]\"]\n"
            + "class C5[\"With {Brackets}\"]\nclass C6[\" \"]\nclass C7[\"With 1 number\"]\nclass C8[\"With . period...\"]\nclass C9[\"With - dash\"]\n"
            + "class C10[\"With _ underscore\"]\nclass C11[\"With ' single quote\"]\nclass C12[\"With ~!@#$%^&*()_+=-/?\"]\nclass C13[\"With Città foreign language\"]\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Source);
        Assert.NotNull(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }
}
