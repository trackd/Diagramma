using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Families;

public sealed class FamilyTests {
    [Theory]
    [InlineData("stateDiagram")]
    [InlineData("stateDiagram-v2")]
    public void StateTransitions_PreserveLabelsIdsAndStartEndMarkers(string header) {
        string source = header + "\n[*] --> Idle\nIdle --> Running: start\nRunning --> [*]: done\nstate \"Work in progress\" as Running";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        Assert.Equal(source, scene.Source);
        Assert.Equal(4, scene.Shapes.Length);
        Assert.Equal(3, scene.Links.Length);
        Assert.Single(scene.Shapes.ToArray(), shape => shape.Kind == ShapeKind.InitialState);
        Assert.Single(scene.Shapes.ToArray(), shape => shape.Kind == ShapeKind.FinalState);
        Assert.Contains("Work in progress", scene.ToText());
        Assert.Contains("●", scene.ToText());
        Assert.Contains("◉", scene.ToText());
        SceneShape[] shapes = scene.Shapes.ToArray();
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "Idle" && shapes[link.To].Id == "Running" && link.Label == "start");
    }

    [Fact]
    public void CompositeStates_RouteNestedTransitionsAndKeepScopedMarkers() {
        const string source = "stateDiagram-v2\n[*] --> Group\nstate Group {\n[*] --> A\nA --> B\nB --> [*]\n}\nB --> Done\nDone --> [*]";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        Assert.Equal(4, scene.Shapes.ToArray().Count(shape => shape.Kind is ShapeKind.InitialState or ShapeKind.FinalState));
        Assert.Contains(scene.Shapes.ToArray(), shape => shape.Id == "Group" && shape.Kind == ShapeKind.Cluster);
        SceneShape[] shapes = scene.Shapes.ToArray();
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "B" && shapes[link.To].Id == "Done");
    }

    [Theory]
    [InlineData("state A <<unknown>>")]
    [InlineData("note right of A")]
    [InlineData("state A {\nB")]
    [InlineData("A -->")]
    [InlineData("state \"bad\" notAlias A")]
    public void UnsupportedStates_KeepSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("stateDiagram-v2\n" + body, out _));

    [Fact]
    public void SequenceMessages_PreserveParticipantsOrderKindsAliasesAndSelfCalls() {
        const string source = "sequenceDiagram\nautonumber\nactor A as Alice\nparticipant B as Bob\nA->>B: Hello\nB-->>A: Reply\nA->>A: Think\nNote over A,B: 漢字 note";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        Assert.Equal(source, scene.Source);
        Assert.Equal("A", scene.Shapes.Span[0].Id);
        Assert.Equal("B", scene.Shapes.Span[1].Id);
        // Mermaid 13's text boxes an actor's name in a rounded box.
        Assert.Equal(ShapeKind.RoundedRectangle, scene.Shapes.Span[0].Kind);
        Assert.Equal(3, scene.Links.Length);
        Assert.Equal("1. Hello", scene.Links.Span[0].Label);
        Assert.True(scene.Links.Span[1].Dotted);
        Assert.Equal(scene.Links.Span[2].From, scene.Links.Span[2].To);
        Assert.Equal(3, scene.Links.Span[2].StrokeCount);
        Assert.All(scene.Arrows.ToArray(), arrow => Assert.True(arrow.AtTip));
        Assert.Contains(scene.Arrows.ToArray(), arrow => arrow.Direction == '◀');
        Assert.Contains("Alice", scene.ToText());
        Assert.Contains("Bob", scene.ToText());
        Assert.Contains("漢字 note", scene.ToText());
        Assert.All(scene.ToText().Split('\n'), line => Assert.InRange(TerminalCells.Measure(line), 0, scene.Width));
        Assert.NotEmpty(scene.Rasterize(4, 8).Pixels.ToArray());
    }

    [Theory]
    [InlineData("->>", false, true)]
    [InlineData("-->>", true, true)]
    [InlineData("->", false, false)]
    [InlineData("-->", true, false)]
    public void SequenceArrows_RetainDottedAndHeads(string arrow, bool dotted, bool head) {
        TextScene scene = MermaidDiagram.ArrangeText("sequenceDiagram\nA" + arrow + "B: text", new TextLayoutOptions { Width = 60 })!;
        Assert.NotNull(scene);
        Assert.Equal(dotted, scene.Links.Span[0].Dotted);
        // Mermaid 13's text draws no head on `->` and `-->` (solid_open and dotted_open in its ARROW_HEADS).
        Assert.Equal(head, scene.Links.Span[0].Directed);
        Assert.Equal(head ? [('▶', true)] : [], scene.Arrows.ToArray().Select(item => (item.Direction, item.AtTip)));
    }

    [Theory]
    [InlineData("loop retry\nA->>B: test")]
    [InlineData("A-->>-B: deactivate without activation")]
    [InlineData("Note beside A: invalid")]
    [InlineData("Note left of A,B: invalid")]
    [InlineData("participant A@{")]
    public void UnsupportedSequences_KeepSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("sequenceDiagram\n" + body, out _));

    [Fact]
    public void SequenceSizing_WrapsMessageClustersAndRejectsADrawingPastTheColumnLimit() {
        TextScene scene = MermaidDiagram.ArrangeText("sequenceDiagram\nA->>B: 漢字 👩‍💻 漢字 👩‍💻 漢字 👩‍💻", new TextLayoutOptions { Width = 30 })!;
        Assert.NotNull(scene);
        Assert.Contains(scene.Labels.ToArray(), label => label.Text.Contains("👩‍💻", StringComparison.Ordinal));
        Assert.All(scene.ToText().Split('\n'), row => Assert.InRange(TerminalCells.Measure(row), 0, 30));
        // Participants are no longer capped at 16: past the 240-column drawing limit, it is the drawing that is refused.
        string tooMany = "sequenceDiagram\n" + string.Join('\n', Enumerable.Range(0, 60).Select(i => "participant P" + i));
        Assert.False(MermaidDiagram.TryArrangeText(tooMany, out _, new TextLayoutOptions { Width = 240 }));
        // Too wide for 8 columns: drawn anyway, as Mermaid 13 does (CellsTooWide).
        Assert.True(MermaidDiagram.TryArrangeText("sequenceDiagram\nA->>B: test", out TextScene? narrow, new TextLayoutOptions { Width = 8 }));
        Assert.True(narrow!.Width > 8);
    }

    [Theory]
    [InlineData("loop retry", "")]
    [InlineData("alt ready", "else waiting\nB-->>A: no\n")]
    [InlineData("opt enabled", "")]
    [InlineData("par tasks", "and other task\nB-->>A: second\n")]
    [InlineData("critical lock", "option failed\nB-->>A: error\n")]
    [InlineData("break timeout", "")]
    public void SequenceFragments_RetainFramesBranchesAndMessageOrder(string fragment, string branch) {
        TextScene scene = MermaidDiagram.ArrangeText("sequenceDiagram\n" + fragment + "\nA->>B: first\n" + branch + "end")!;
        Assert.NotNull(scene);
        SceneShape frame = Assert.Single(scene.Shapes.ToArray(), shape => shape.Kind == ShapeKind.Cluster);
        // The keyword, then the guard in brackets, as Mermaid 13's text heads a block.
        int space = fragment.IndexOf(' ', StringComparison.Ordinal);
        Assert.Contains(string.Concat(fragment.AsSpan(0, space), " [", fragment.AsSpan(space + 1), "]"), scene.ToText());
        Assert.Equal("first", scene.Links.Span[0].Label);
        Assert.All(scene.Arrows.ToArray(), arrow => Assert.InRange(arrow.Y, frame.Y + 1, frame.Y + frame.Height - 2));
        Assert.Equal(branch.Length == 0 ? 1 : 2, scene.Links.Length);
    }

    [Theory]
    [InlineData("end")]
    [InlineData("else no\nA->>B: test")]
    [InlineData("loop retry\nA->>B: test\nelse no\nend")]
    [InlineData("alt yes\nA->>B: test\nand invalid\nend")]
    public void InvalidSequenceFragments_RetainSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("sequenceDiagram\n" + body, out _));

    [Fact]
    public void SequenceActivations_KeepNestedBarsAndAttachMessagesToTheirEdges() {
        const string source = "sequenceDiagram\nA->>+B: start\nactivate B\nB->B: nested\ndeactivate B\nB-->>-A: done";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        SceneShape[] bars = [.. scene.Shapes.ToArray().Where(shape => shape.Kind == ShapeKind.Activation)];
        Assert.Equal(2, bars.Length);
        Assert.True(bars[1].X > bars[0].X);
        Assert.True(bars[1].Y >= bars[0].Y);
        Assert.True(bars[1].Y + bars[1].Height <= bars[0].Y + bars[0].Height);
        Assert.Equal(3, scene.Links.Length);
        Arrow first = scene.Arrows.Span[0];
        Assert.Equal(bars[0].X, first.X);
        Assert.True(first.AtTip);
    }

    [Fact]
    public void Notes_ClipActivationBarsAndLifelines() {
        TextScene scene = MermaidDiagram.ArrangeText("sequenceDiagram\nA->>+B: start\nNote over A,B: note\nB-->>-A: end")!;
        Assert.NotNull(scene);
        SceneShape note = scene.Shapes.ToArray().Single(shape => shape.Id.StartsWith("$note", StringComparison.Ordinal));
        SceneShape[] bars = [.. scene.Shapes.ToArray().Where(shape => shape.Kind == ShapeKind.Activation)];
        Assert.Equal(2, bars.Length);
        Assert.All(bars, bar => Assert.True(bar.Y + bar.Height <= note.Y || bar.Y >= note.Y + note.Height));
    }
}
