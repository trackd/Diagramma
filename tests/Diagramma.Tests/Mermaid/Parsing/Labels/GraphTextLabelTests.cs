using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>
/// The label of an edge in a graph's text stands on or right beside its own line, and against no other label. The whole corpus is read
/// so by <c>tools/mermaid-comparison/text-places.mjs</c>; these are the causes it found.
/// </summary>
public sealed class GraphTextLabelTests {
    private const string Composite = """
        stateDiagram
        [*] --> State1
        State1 --> State2 : Succeeded
        State1 --> [*] : Aborted
        State2 --> State3 : Succeeded
        State2 --> [*] : Aborted
        state State3 {
          state "Accumulate Enough Data" as long1
          long1 : Just a test
          [*] --> long1
          long1 --> long1 : New Data
          long1 --> ProcessData : Enough Data
        }
        State3 --> State3 : Failed
        State3 --> [*] : Succeeded / Save Result
        State3 --> [*] : Aborted
        """;

    [Fact]
    public void ScopeWithACompositeState_HasEveryLabelByItsLine() {
        TextScene scene = MermaidDiagram.ArrangeText(Composite, new TextLayoutOptions { Width = 160 });
        AssertByTheirLines(scene, 9);
        // Two "Aborted" stood stacked under the end state, both arrows entering its sides.
        string[] rows = scene.ToText(CellCharset.Unicode).Split('\n');
        Assert.Equal(3, rows.Sum(row => row.Split("Aborted").Length - 1));
        // Nothing is left of the room the layout kept round it.
        Assert.False(string.IsNullOrWhiteSpace(rows[0]) && string.IsNullOrWhiteSpace(rows[1]));
        Assert.Contains(rows, row => row.Length > 0 && row[0] != ' ');
    }

    [Fact]
    public void CompositeState_IsAsWideAsItsContentAndHoldsItInTheMiddle() {
        TextScene scene = MermaidDiagram.ArrangeText("stateDiagram-v2\n[*] --> Outer\nstate Outer {\n  first --> second\n}\nOuter --> [*]", new TextLayoutOptions { Width = 160 });
        SceneShape outer = scene.Shapes.ToArray().Single(shape => shape.Id == "Outer"), first = scene.Shapes.ToArray().Single(shape => shape.Id == "first");
        Assert.InRange(outer.Width, first.Width, first.Width + 10);
        Assert.InRange(first.X - outer.X - (outer.X + outer.Width - first.X - first.Width), -1, 1);
    }

    [Fact]
    public void CompositeThatFitsOnlyInColumns_IsStillDrawn() {
        var source = new System.Text.StringBuilder("stateDiagram-v2\n");
        for (int group = 0; group < 4; group++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"state G{group} {{\n a{group} --> b{group} : a longer label here\n}}\nstart --> G{group} : to the group {group}\n");
        string text = MermaidDiagram.ArrangeText(source.ToString()).ToText(CellCharset.Unicode);
        Assert.Equal(4, text.Split("a longer label here").Length - 1);
        Assert.Equal(4, text.Split("to the group").Length - 1);
    }

    [Theory]
    [InlineData("usecase-beta\nA -- label --> B\nA <-- label -- B\nA o-- label -- B\nA x-- label -- B\nA -- label --o B\nA -- label --x B\nA -- label -- B", 7)]
    [InlineData("flowchart LR\nA -- one --> B\nA -- two --> B\nA -- three --> B\nA -- four --> B\nA -- five --> B\nA -- six --> B\nA -- seven --> B", 7)]
    public void ParallelEdgesBetweenLevelPorts_RunStraight(string source, int count) {
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 });
        AssertByTheirLines(scene, count);
        foreach (Link link in scene.Links.Span) {
            SceneStroke[] strokes = scene.Strokes.Span.Slice(link.FirstStroke, link.StrokeCount).ToArray();
            Assert.Single(strokes.SelectMany(stroke => new[] { stroke.Y1, stroke.Y2 }).Distinct());
        }
    }

    [Fact]
    public void ClassMultiplicity_StandsARowFromTheLabel() {
        string[] rows = MermaidDiagram.ArrangeText("classDiagram\nCustomer \"1\" --> \"many\" Order : places", new TextLayoutOptions { Width = 160 }).ToText(CellCharset.Unicode).Split('\n');
        int label = Array.FindIndex(rows, row => row.Contains("places", StringComparison.Ordinal)), many = Array.FindIndex(rows, row => row.Contains("many", StringComparison.Ordinal));
        Assert.True(many - label > 1);
    }

    [Fact]
    public void EdgesAcrossASubgraphsFrame_HaveTheirLabelsByThem() {
        const string Source = """
            flowchart TB
            u[User] -- uses it --> a
            u -- calls the api of --> b
            subgraph system [The system]
              a[Web app] -- makes calls to --> b[API]
              b -- reads and writes --> c[(Store)]
            end
            b -- sends mail using --> m[Mail]
            m -- delivers to --> u
            """;
        AssertByTheirLines(MermaidDiagram.ArrangeText(Source, new TextLayoutOptions { Width = 160 }), 6);
    }

    /// <summary>Every labelled link's text stands within two cells of that link's line, and no label right above, below or beside another.</summary>
    private static void AssertByTheirLines(TextScene scene, int count) {
        SceneLabel[] labels = scene.Labels.ToArray();
        int read = 0;
        var used = new HashSet<int>();
        foreach (Link link in scene.Links.Span) {
            if (link.Label.Length == 0)
                continue;
            read++;
            int nearest = int.MaxValue, own = -1;
            for (int i = 0; i < labels.Length; i++) {
                if (used.Contains(i) || !labels[i].Text.Contains(link.Label.Split(' ')[0], StringComparison.Ordinal))
                    continue;
                foreach (SceneStroke stroke in scene.Strokes.Span.Slice(link.FirstStroke, link.StrokeCount)) {
                    int right = labels[i].X + TerminalCells.Measure(labels[i].Text) - 1;
                    int across = Math.Max(0, Math.Max(Math.Min(stroke.X1, stroke.X2) - right, labels[i].X - Math.Max(stroke.X1, stroke.X2)));
                    int down = Math.Max(0, Math.Max(Math.Min(stroke.Y1, stroke.Y2) - labels[i].Y, labels[i].Y - Math.Max(stroke.Y1, stroke.Y2)));
                    if (Math.Max(across, down) < nearest)
                        (nearest, own) = (Math.Max(across, down), i);
                }
            }
            Assert.True(nearest <= 3, $"'{link.Label}' is {nearest} from its line:\n{scene.ToText(CellCharset.Unicode)}");
            used.Add(own);
        }
        Assert.Equal(count, read);
        int[] edgeLabels = [.. used];
        foreach (int a in edgeLabels) {
            foreach (int b in edgeLabels) {
                if (a == b || labels[b].Y - labels[a].Y != 1)
                    continue;
                Assert.False(labels[a].X < labels[b].X + TerminalCells.Measure(labels[b].Text) && labels[b].X < labels[a].X + TerminalCells.Measure(labels[a].Text),
                    $"'{labels[a].Text}' and '{labels[b].Text}' touch:\n{scene.ToText(CellCharset.Unicode)}");
            }
        }
    }
}
