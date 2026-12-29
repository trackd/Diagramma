using Diagramma.Layout;
namespace Diagramma.Tests.Rendering;

/// <summary>
/// The allocation budget of drawing cell text (docs/internal/reviews/terminal-review.md, "Allocation budget"): the cell buffer is pooled, so a
/// render allocates the output text and per-node and per-edge records, not storage per cell.
/// </summary>
public sealed class CellTextAllocationTests {
    [Theory]
    // Bytes measured at the change (Debug build), with about a quarter of headroom.
    [InlineData("flowchart LR\n A --> B --> C\n A --> D", 10_000)]
    [InlineData("flowchart TD\n subgraph one\n A -->|label| B\n end\n B ==> C\n C -.-> D\n D --o E", 21_500)]
    [InlineData("flowchart TD\n A[A rather long label that wraps] --> B{Decision}\n B -->|yes| C\n B -->|no| D", 12_800)]
    public void Render_StaysWithinTheBudget(string source, long budget) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        var options = new TextLayoutOptions { Width = 120 };
        long bytes = Allocations.Measure(() => MermaidDiagram.ArrangeText(document, options));
        Assert.True(bytes / 32 <= budget, $"{bytes / 32} bytes a render, budget {budget}");
    }
}
