namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

[Collection(SerialAllocations.Name)]
public sealed class SwimlaneVerticalAllocationTests {
    [Theory]
    [InlineData(false, "TB", false)]
    [InlineData(true, "TB", false)]
    [InlineData(false, "BT", false)]
    [InlineData(true, "BT", false)]
    [InlineData(false, "TB", true)]
    [InlineData(true, "TB", true)]
    [InlineData(false, "BT", true)]
    [InlineData(true, "BT", true)]
    public void VerticalWidth_NoOpHintsDoNotAllocateSpeculativeLabels(bool modern, string direction, bool minimum) {
        string source = (minimum ? "%%{init:{'flowchart':{'minNodeWidth':240,'nodeSpacing':70}}}%%\n" : "")
            + "swimlane-beta " + direction
            + "\nsubgraph Client\nsubgraph Browser\na[Choose the products for the order] --> b[Confirm the delivery address]\nend\nend\nsubgraph Delivery\nc[Send the tracking information]\nend\nb --> c";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions hinted = options with { Width = minimum ? 100 : 10000 };
        PixelScene? last = null;
        long baseline = Allocations.Measure(() => last = OrNull.Arrange(document, options), warmup: 256);
        long actual = Allocations.Measure(() => last = OrNull.Arrange(document, hinted), warmup: 256);
        Assert.True(actual <= baseline, $"Hint allocated {actual} bytes; baseline allocated {baseline} bytes.");
        Assert.NotNull(last);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>The passes over the routes try a great many ways, none of which leaves an array behind: what is allocated is the drawing.</summary>
    [Fact]
    public void ManyLinks_AllocateForTheDrawingAndNotForTheWaysTried() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("swimlane-beta LR\nsubgraph Lane\nA\nB\nend\n" + string.Concat(Enumerable.Range(0, 40).Select(static i => $"A -->|L{i}| B\n")));
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene? last = null;
        long allocated = Allocations.Measure(() => last = OrNull.Arrange(document, options), warmup: 4, iterations: 1);
        Assert.InRange(allocated, 1, 600_000);
        Assert.NotNull(last);
    }

    /// <summary>The ways of 40 links between the same boxes are made of the same runs, which are looked at once each: 1.1 million steps, not 3.8.</summary>
    [Fact]
    public void ManyLinks_LookAtEachRunOnce() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("swimlane-beta LR\n" + string.Concat(Enumerable.Repeat("A -->|x| B\n", 40)));
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.InRange(LaneWork.Spent, 1, 1_500_000);
    }
}
