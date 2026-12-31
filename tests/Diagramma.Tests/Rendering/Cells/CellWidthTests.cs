using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Rendering.Cells;

/// <summary>
/// What a cell render does when the drawing is wider than the columns asked for, as Mermaid 13's text output does
/// (<c>ascii.maxWidth</c>): an LR graph turns TB below 80 columns when that is narrower, and what still does not fit is drawn
/// anyway, never cropped, with a <see cref="DiagnosticCode.CellsTooWide"/> warning.
/// </summary>
public sealed class CellWidthTests {
    [Fact]
    public void LeftToRight_TurnsTopToBottom_WhenThatFits() {
        // Mermaid 13's compact_fit golden: three nodes LR at 20 columns draw as a column.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("graph LR\nA --> B --> C");
        TextScene scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 20 });
        Assert.True(scene.Width <= 20, scene.ToText());
        Assert.True(scene.Height > scene.Width / 2, scene.ToText());
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);
        // With room it stays LR.
        TextScene wide = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 100 });
        Assert.True(wide.Width > wide.Height, wide.ToText());
    }

    [Fact]
    public void LeftToRightWithSubgraphs_TurnsTopToBottomAsAWhole() {
        // The subgraph inherits the turn with the rest of the graph, as in Mermaid 13.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nsubgraph S\nA --> B\nend\nB --> E --> F --> G --> H");
        TextScene scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 40 });
        Assert.True(scene.Width <= 40, scene.ToText());
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);
        TextScene wide = MermaidDiagram.ArrangeText(context.ParseReused("flowchart LR\nsubgraph S\nA --> B\nend\nB --> E --> F --> G --> H"), new TextLayoutOptions { Width = 120 });
        Assert.True(wide.Width > wide.Height, wide.ToText());
    }

    [Fact]
    public void TooWide_IsDrawnAnywayWithAWarning() {
        // As Mermaid 13's cannot_fit golden: what does not fit is drawn whole, with ASCII_TOO_WIDE. Four siblings need more than 8 columns.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\nA --> LongLabel & C & D & E");
        TextScene scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 8 });
        Assert.NotNull(scene);
        Assert.True(scene.Width > 8);
        Assert.Contains("LongLabel", scene.ToText(), StringComparison.Ordinal);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("columns wide", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        // Rendering again does not repeat the warning.
        OrNull.ArrangeText(document, new TextLayoutOptions { Width = 8 });
        Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);
        // Parse returns it too, rather than throwing.
        Assert.Contains("LongLabel", MermaidDiagram.ArrangeText("flowchart TD\nA --> LongLabel & C & D & E", new TextLayoutOptions { Width = 8 }).ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public void BeyondTheSizeLimit_ReportsItsOwnDiagnostic() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\n" + string.Join(" --> ", Enumerable.Range(0, 800).Select(static i => "n" + i.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        Assert.Null(OrNull.ArrangeText(document, new TextLayoutOptions { Width = 100 }));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.DrawingTooLarge);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.LayoutFailed);
    }

    [Fact]
    public void WordsThatTheColumnsHold_StayWhole_AndTheDrawingIsTooWide() {
        // Mermaid's swimlanes.md#8 at 80 columns: a lane's share is narrower than "application", which 80 columns hold. Mermaid 13
        // draws it too wide (ASCII_TOO_WIDE) with every word whole; the uniform grid with the word broken is not drawn.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("swimlane LR" + Mermaid.Diagrams.Flowchart.SwimlaneUsecaseTests.Lanes);
        TextScene scene = MermaidDiagram.ArrangeText(document);
        Assert.True(scene.Width > 80, scene.ToText());
        Assert.Contains("application", scene.ToText(), StringComparison.Ordinal);
        Assert.Contains("Send welcome", scene.ToText(), StringComparison.Ordinal);
        Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);
        // A word wider than all the columns still breaks, as Mermaid 13 wraps it, and the drawing fits.
        string word = new('x', 100);
        MermaidDocument longWord = context.ParseReused($"flowchart LR\nsubgraph S\nA[{word}]\nend\nA --> B");
        TextScene broken = MermaidDiagram.ArrangeText(longWord);
        Assert.True(broken.Width <= 80, broken.ToText());
        Assert.DoesNotContain(word, broken.ToText(), StringComparison.Ordinal);
        Assert.DoesNotContain(longWord.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);
    }
}
