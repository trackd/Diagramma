using Diagramma.Tests.Mermaid.Parsing.Configuration;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

/// <summary>The models Mermaid 13.0.0 reads (checked with its parser), and where Diagramma keeps more of the source.</summary>
public sealed class StateLexerTests {
    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }

    /// <summary>The drawn states as <c>composite&gt;id=label</c>, the transitions and the notes, in source order.</summary>
    private static string Model(MermaidDocument document) {
        var parts = new List<string>();
        PixelGraph? graph = StateLayout.Arrange(document, new PixelLayoutOptions());
        Assert.NotNull(graph);
        var drawn = graph.Boxes.Where(box => !box.IsNote).ToDictionary(box => box.Id, box => box);
        foreach (StateNode state in document.Descendants<StateNode>()) {
            if (state.IsMarker || !drawn.TryGetValue(state.Id.ToString(), out PixelGraph.Box? box))
                continue;
            string composite = state.TryGetParent(out StateComposite parent) ? parent.State.Id.ToString() + ">" : "";
            string label = state.Kind is StateNodeKind.State ? box.Label.Replace('\n', '|') : state.Kind.ToString();
            parts.Add(composite + state.Id.ToString() + (label == state.Id.ToString() ? "" : "=" + label));
        }
        foreach (StateTransition transition in document.Descendants<StateTransition>())
            parts.Add(Name(transition.From) + "->" + Name(transition.To) + (transition.LabelSpan.IsEmpty ? "" : ":" + transition.Label.ToString()));
        parts.AddRange(graph.Boxes.Where(box => box.IsNote).Select(box => "note " + box.Label.Replace('\n', '|')));
        return string.Join(' ', parts);

        static string Name(StateNode state) {
            return state.IsMarker ? "[*]" : state.Id.ToString();
        }
    }

    private static string Model(string body, params DiagnosticCode[] codes) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\n" + body);
        Assert.Equal(codes, document.Diagnostics.ToArray().WithoutConfigKeys().Select(diagnostic => diagnostic.Code));
        Assert.False(document.HasErrors);
        return Model(document);
    }

    [Theory]
    [InlineData("state valid { X }", "valid valid>X")]
    [InlineData("state A { B --> C : x\n} D --> E", "A A>B A>C D E B->C:x D->E")]
    [InlineData("A B C", "A B C")]
    [InlineData("A --> B C --> D", "A B C D A->B C->D")]
    [InlineData("A ::: x", "A")]
    [InlineData("hide empty descriptions", "hide empty descriptions")]
    [InlineData("STATE X {\nA\n}\nNOTE left of A : t", "X X>A note t")]
    [InlineData("state X {\nA\n: text\nB\n-->\nC\n}", "X X>A=text X>B X>C B->C")]
    [InlineData("A : b:c\nB :: d", "A=b:c B=: d")]
    [InlineData("A;B --> C;", "A;B C; A;B->C;")]
    [InlineData("A :  \nB", "A B")]
    public void Statements_NeedNoSeparator(string body, string model) => Assert.Equal(model, Model(body));

    [Theory]
    [InlineData("A%%{init: {}}%% --> B", "A B A->B")]
    [InlineData("A --> B %%{init: {}}%%\n B --> C", "A B C A->B B->C")]
    [InlineData("state \"long%%{init: {}}%% name\" as L", "L=long name")]
    [InlineData("A : x %%{init: {\n \"a\": 1}}%% z", "A=x z")]
    [InlineData("note left of A\nx %%{init: {}}%% y\n%% gone\nz\nend note", "A note x y|z")]
    [InlineData("A --> B %% c\nA #c\n#d\nB%%e", "A B A->B")]
    [InlineData("A : x %% c", "A=x %% c")]
    [InlineData("note left of A %%c\nt\nend note", "A note %%c|t")]
    [InlineData("state E %% as F\nE", "E")]
    public void DirectivesAreCut_AndCommentsRunToTheLineEnd(string body, string model) => Assert.Equal(model, Model(body));

    [Theory]
    [InlineData("#35;\nA --> B", "#35;=# A B A->B")]
    [InlineData("#amp; : hello", "#amp;=hello")]
    [InlineData("A#35;b --> C", "A#35;b=A#b C A#35;b->C")]
    public void AnEntityStartsAStatement_NotAComment(string body, string model) => Assert.Equal(model, Model(body));

    [Theory]
    [InlineData("direction\nRL\nA --> B", DiagramDirection.RightToLeft)]
    [InlineData("DIRECTION lr foo\nA --> B", DiagramDirection.LeftToRight)]
    [InlineData("direction TD\nA --> B", DiagramDirection.TopToBottom)] // two states in Mermaid, which has no TD
    [InlineData("A --> B direction BT", DiagramDirection.BottomToTop)] // Mermaid drops the transition
    public void Direction_MayGoOnOnTheNextLine(string body, DiagramDirection direction) {
        Assert.Equal("A B A->B", Model(body));
        using var context = new MermaidParserContext();
        Assert.Equal(direction, All<StateDirection>(context.ParseReused("stateDiagram-v2\n" + body))[0].Direction);
    }

    [Fact]
    public void Settings_ReadAnyCase() =>
        Assert.Equal("A", Model("scale 350 width\nSCALE 10 width HIDE EMPTY DESCRIPTION\nA", DiagnosticCode.NotRendered, DiagnosticCode.NotRendered, DiagnosticCode.NotRendered));

    [Fact]
    public void AnUnknownDirection_IsTwoStates() => Assert.Equal("direction XY", Model("direction XY", DiagnosticCode.InvalidDirection));

    [Fact]
    public void AStateOnItsOwn_IsDrawnOnlyWhereItIsMentioned() {
        Assert.Equal("A C A->C", Model("state A B\nA --> C", DiagnosticCode.NotRendered));
        Assert.Equal("A B A->B", Model("state A <<unknown>>\nA --> B", DiagnosticCode.NotRendered));
        Assert.Equal("X Y X->Y", Model("state X:::hot\nclassDef hot fill:#f00\nX --> Y"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate X {\nstate foo\n}");
        StateDeclaration declaration = All<StateDeclaration>(document)[0];
        Assert.Equal("foo", declaration.State.Id.ToString());
        Assert.Equal("state foo", declaration.Node.Text.ToString());
        Assert.Equal("X", Model(document));
    }

    [Theory]
    [InlineData("state f <<fork>>\nstate j [[join]]\nstate c <<choice>> x <<fork>>", "f=Fork j=Join c <<choice>> x=Fork")]
    [InlineData("A --> f\nstate f <<fork>>", "A f A->f")] // a plain state in Mermaid, which looks only at the first mention
    [InlineData("state \"x\" as C <<choice>>\nC --> D", "C=x D C->D")] // a state named `"x" as C` in Mermaid
    [InlineData("state f <<fork>> A --> f", "f=Fork A A->f")]
    public void Stereotypes_TakeEverythingBeforeThemAsTheId(string body, string model) => Assert.Equal(model, Model(body));

    [Theory]
    [InlineData("state \"a\nb\" as X\nX --> Y", "X=a|b Y X->Y")]
    [InlineData("state \"x\" as A : more", "A=x|more")]
    [InlineData("state \"x\" as A B {\nC\n}", "A B=x A B>C")]
    [InlineData("state \"  \" as A\nA --> B", "A B A->B")]
    public void QuotedDescriptions(string body, string model) => Assert.Equal(model, Model(body));

    [Theory]
    [InlineData("A : x; y", "A=x y")] // and a state named `;` in Mermaid
    [InlineData("A --> B : x; C --> D", "A B C D A->B:x C->D")]
    [InlineData("note left of A : x; B --> C", "A B C B->C note x")]
    [InlineData("A : a #35; b &amp; c;", "A=a # b & c")]
    [InlineData("note left of A:text", "A note text")] // `ext` in Mermaid
    [InlineData("note left of A\n  : spaced", "A note spaced")] // `: spaced` in Mermaid
    public void ASemicolonEndsATextButNotAnEntity(string body, string model) => Assert.Equal(model, Model(body));

    [Theory]
    [InlineData("state X {\nA\n}\nstate Y {\nA\n}", "X Y Y>A")]
    [InlineData("state X {\nstate Y {\nA\n}\nA --> B\n}", "X X>Y X>A X>B A->B")]
    [InlineData("state X {\nX --> A\n}", "X X>A X->A")]
    [InlineData("state X {\nA\n}\nstate X {\nB\n}", "X X>A X>B")]
    [InlineData("A --> B\nstate C {\nstate A {\nZ\n}\n}", "B C C>A A>Z A->B")]
    [InlineData("state A {\nB\n}\nB --> C", "A A>B C B->C")]
    public void AStateBelongsToTheLastCompositeThatMentionsIt(string body, string model) => Assert.Equal(model, Model(body));

    [Fact]
    public void AReopenedComposite_AddsItsOwnRegions() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate X {\nA --> B\n--\nC\n}\nstate X {\nD\n--\nE\n}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("X X>A X>B X>C X>D X>E A->B", Model(document));
        Assert.Equal("state X {\nA --> B\n--\nC\n}", All<StateComposite>(document)[0].Node.Text.ToString());
        Assert.Equal(["A --> B", "--\nC", "D", "--\nE"], Regions(document));
    }

    [Fact]
    public void AnEmptyLastRegion_LeavesTheCompositeUndivided() {
        const string body = "state X {\n[*] --> A\n--\n[*] --> B\nB --> [*]\n--\n%% nothing\n}";
        Assert.Equal("X X>A X>B [*]->A [*]->B B->[*]", Model(body, DiagnosticCode.InvalidRegion));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\n" + body);
        Assert.False(All<StateComposite>(document)[0].HasRegions);
        List<StateTransition> transitions = All<StateTransition>(document);
        Assert.Equal(transitions[0].From.Node, transitions[1].From.Node);
        PixelGraph graph = StateLayout.Arrange(document, new PixelLayoutOptions())!;
        Assert.Equal(1, graph.Boxes.Count(box => box.IsCluster));
        Assert.Equal(5, graph.Boxes.Count);
        // An empty region before others is one.
        document = context.ParseReused("stateDiagram-v2\nstate X {\n--\nB\n}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(2, Regions(document).Length);
    }

    private static string[] Regions(MermaidDocument document) => [.. All<StateRegion>(document).Select(region => region.Node.Text.ToString())];

    [Fact]
    public void AMarkerWithADescription_IsAState() {
        using var context = new MermaidParserContext();
        PixelGraph graph = StateLayout.Arrange(context.ParseReused("stateDiagram-v2\n[*] : hi\n[*] --> A"), new PixelLayoutOptions())!;
        Assert.Equal(["hi", "A"], graph.Boxes.Select(box => box.Label));
        Assert.Equal(ShapeKind.RoundedRectangle, graph.Boxes[0].Shape);
    }

    [Fact]
    public void StyleStatements_ReadTheirNamesAsMermaidDoes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\na --> b\nc --> d\nclass a,b , c,  d x\nclass a,\nstyle a\nCLASSDEF\tx fill:#f00;\nclassDef y\nd --> e");
        Assert.Equal([DiagnosticCode.InvalidStyle, DiagnosticCode.InvalidStyle, DiagnosticCode.InvalidStyle],
            document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code != DiagnosticCode.StyleValueDropped).Select(static diagnostic => diagnostic.Code));
        Assert.False(document.HasErrors);
        StyleClassAssignment assignment = All<StyleClassAssignment>(document)[0];
        Assert.Equal("a,b , c,  d", document.Text(assignment.TargetsSpan).ToString());
        // Mermaid takes the line after `classDef y` as its value.
        Assert.Equal(3, All<StateTransition>(document).Count);
        Assert.True(StateLayout.Arrange(document, 120, null, null, out TextScene? scene), string.Join("; ", document.Diagnostics.ToArray()));
        Assert.Equal(4, scene!.Shapes.ToArray().Count(shape => shape.Style.Fill == TextColor.FromRgb(255, 0, 0)));
    }

    [Fact]
    public void FloatingNotes_AreReadAndNotDrawn() => Assert.Equal("A", Model("note \"f\" as N1 x\nnote \"two\nlines\" as N2\nA", DiagnosticCode.NotRendered, DiagnosticCode.NotRendered));

    [Fact]
    public void Spans_PointIntoTheSource() {
        using var context = new MermaidParserContext();
        const string source = "stateDiagram-v2\r\n%% c\r\n  A%%{init: {}}%% --> #35; : go #lt; on\r\n";
        MermaidDocument document = context.ParseReused(source);
        StateTransition transition = All<StateTransition>(document)[0];
        Assert.Equal("A", document.Text(transition.FromSpan).ToString());
        Assert.Equal("#35;", document.Text(transition.ToSpan).ToString());
        Assert.Equal("go #lt; on", transition.Label.ToString());
        Assert.Equal("A%%{init: {}}%% --> #35; : go #lt; on", transition.Node.Text.ToString());
        Assert.Equal((3, 3), (transition.Node.Line, transition.Node.Column));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        const string source = "stateDiagram-v2 A B\nstate X { [*] --> C : #35; x; D\n--\n[*] --> E\n--\n}\nstate X { F }\nstate g h\nstate f <<fork>>\nnote left of C\n a\n end note\nnote \"x\" as N\nclass A,B hot\ndirection LR";
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source), warmup: 256));
    }
}
