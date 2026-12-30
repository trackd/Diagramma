
namespace Diagramma.Tests.Mermaid;

public sealed class RenderTests {
    [Fact]
    public void Flowchart_RendersExpectedBoxesAndArrow() {
        Assert.True(FlowchartTextLayout.TryRender("flowchart TD\nA[Start] --> B[End]", 40, out string text));
        // Each box as wide as its own label, a blank and its border each side, as Mermaid 13 draws it.
        Assert.Equal("┌───────┐\n│ Start │\n└───────┘\n    │\n    │\n    ▼\n ┌─────┐\n │ End │\n └─────┘", text);
    }

    [Theory]
    [InlineData("TD", "▼", false)]
    [InlineData("TB", "▼", false)]
    [InlineData("BT", "▲", true)]
    [InlineData("LR", "▶", false)]
    [InlineData("RL", "◀", true)]
    public void Flowchart_RespectsDirection(string direction, string arrow, bool reverse) {
        Assert.True(FlowchartTextLayout.TryRender($"graph {direction}; A[Start] --> B[End]", 60, out string text));
        Assert.Contains(arrow, text);
        Assert.Equal(reverse, text.IndexOf("End", StringComparison.Ordinal) < text.IndexOf("Start", StringComparison.Ordinal));
    }

    [Fact]
    public void Flowchart_PreservesBranchesLabelsAndLatestNodeDefinitions() {
        const string source = "flowchart TD\nA[Request] --> B{Valid?}\nB -->|yes| C(Proceed)\nB -.->|no| D[Reject]\nC --> E\nD --> E[Finish]\nA[Input]";
        Assert.True(FlowchartTextLayout.TryRender(source, 80, out string text));
        foreach (string label in new[] { "Input", "Valid?", "Proceed", "Reject", "Finish", "yes", "no" })
            Assert.Contains(label, text);
        Assert.DoesNotContain("Request", text);
        Assert.Contains('◇', text);
        Assert.Contains('╭', text);
        Assert.Contains('┄', text);
        // Each edge into Finish has its own port and arrowhead, as in Mermaid 13.
        Assert.Equal(5, text.Count(c => c == '▼'));
    }

    [Fact]
    public void Flowchart_PreservesUnicodeCommentsAndQuotedSeparators() {
        const string source = "%% title\nflowchart LR; A[\"漢字; é 👩‍💻\"] --> B[\"a [b] &amp; c\"]\n  %% trailing\n";
        Assert.True(FlowchartTextLayout.TryRender(source, 70, out string text));
        Assert.Contains("漢字; é 👩‍💻", text);
        Assert.Contains("a [b] & c", text);
        Assert.DoesNotContain("trailing", text);
        Assert.All(text.Split('\n'), line => Assert.InRange(TerminalCells.Measure(line), 0, 70));
    }

    [Fact]
    public void Flowchart_HorizontalBranchesKeepDistinctEdgeLabels() {
        const string source = "flowchart LR\nA[Request] --> B{Ready?}\nB -->|yes| C(Run)\nB -.->|no| D[Stop]";
        Assert.True(FlowchartTextLayout.TryRender(source, 80, out string text));
        Assert.Contains("yes", text);
        Assert.Contains("no", text);
        Assert.Contains("Run", text);
        Assert.Contains("Stop", text);
        Assert.Equal(3, text.Count(c => c == '▶'));
    }

    [Theory]
    [InlineData("sequenceDiagram\nAlice->>Bob: hello")]
    [InlineData("flowchart TD\nA[missing")]
    [InlineData("flowchart TD\nA{{{Hexagon}}} --> B")]
    [InlineData("flowchart TD\nA -->")]
    public void Flowchart_RejectsUnsupportedOrMalformedInputWithoutPartialOutput(string source) {
        Assert.False(FlowchartTextLayout.TryRender(source, 80, out string text));
        Assert.Empty(text);
    }

    [Fact]
    public void Flowchart_BoundsSizeAndWrapsLabelsWithoutSplittingClusters() {
        Assert.True(FlowchartTextLayout.TryRender("flowchart TD\nA[漢字漢字漢字] --> B[End]", 10, out string text));
        Assert.All(text.Split('\n'), line => Assert.InRange(TerminalCells.Measure(line), 0, 10));
        Assert.Contains("漢字漢字", text);
        // Too wide for 8 columns LR: it turns TB, as Mermaid 13 does below 80 columns, and fits.
        Assert.True(FlowchartTextLayout.TryRender("flowchart LR\nA --> B --> C --> D", 8, out string narrow));
        Assert.Contains("D", narrow, StringComparison.Ordinal);
        Assert.False(FlowchartTextLayout.TryRender("flowchart TD\n" + new string('a', 32768), 80, out _));
        Assert.False(FlowchartTextLayout.TryRender("flowchart TD\n" + new string('a', 513), 80, out _));
        Assert.False(FlowchartTextLayout.TryRender("flowchart TD\n" + string.Join('\n', Enumerable.Range(0, 65).Select(i => $"A{i}")), 80, out _));
    }

    [Fact]
    public void Flowchart_RoutesSkippedRanksAndPreservesMultilineLabels() {
        const string source = "flowchart TD\nA[Start<br/>Here] --> B --> C[Finish]\nA --> C";
        Assert.True(FlowchartTextLayout.TryRender(source, 60, out string text));
        Assert.Contains("Start", text);
        Assert.Contains("Here", text);
        Assert.Contains("Finish", text);
        Assert.DoesNotContain("<br", text);
        Assert.All(text.Split('\n'), line => Assert.InRange(TerminalCells.Measure(line), 0, 60));
    }

    [Theory]
    [InlineData("TD")]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void Flowchart_RoutesCyclesSelfLoopsAndSkippedRanks(string direction) {
        foreach (string graph in new[] {
            "A[Start] --> B[Work] --> A",
            "A[Retry] -->|again| A",
            "A[Start] --> B[Work] --> C[End]\nA -->|skip| C"
        }) {
            Assert.True(FlowchartTextLayout.TryRender($"flowchart {direction}\n{graph}", 100, out string text));
            Assert.DoesNotContain("flowchart", text);
            // A self-loop goes round its box across the flow, as Mermaid 13 draws it: below an LR or RL box, back up into it; right
            // of a TB or BT box, back left into it.
            bool loop = graph.Contains("again", StringComparison.Ordinal);
            Assert.Contains(loop ? direction is "LR" or "RL" ? '▲' : '◀' : direction is "LR" ? '▶' : direction is "RL" ? '◀' : direction is "BT" ? '▲' : '▼', text);
            if (graph.Contains("again", StringComparison.Ordinal))
                Assert.Contains("again", text);
            if (graph.Contains("skip", StringComparison.Ordinal))
                Assert.Contains("skip", text);
            Assert.All(text.Split('\n'), line => Assert.InRange(TerminalCells.Measure(line), 0, 100));
        }
    }
}
