using Diagramma.Mermaid;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

public sealed class StateSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string S(ReadOnlySpan<char> text) => text.ToString();

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static StateDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<StateDiagram>() : default;

    private static StateNode State(MermaidDocument document, string id) =>
        Diagram(document).TryFindState(id, out StateNode state) ? state : throw new KeyNotFoundException(id);

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static List<SyntaxKind> Kinds(SyntaxNode node) {
        var kinds = new List<SyntaxKind>();
        foreach (SyntaxNode child in node.Children())
            kinds.Add(child.Kind);
        return kinds;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    private static TextScene Render(string source, int width = 80) {
        TextScene? scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width });
        Assert.NotNull(scene);
        return scene;
    }

    [Fact]
    public void Header_IsRoutedThroughThePipeline() {
        using MermaidDocument v1 = Parse("%% c\nstateDiagram\nA --> B");
        Assert.Empty(v1.Diagnostics.ToArray());
        Assert.False(Diagram(v1).IsVersion2);
        Assert.Equal(2, Diagram(v1).Node.Line);
        using MermaidDocument v2 = Parse("stateDiagram-v2\nA --> B");
        Assert.True(Diagram(v2).IsVersion2);
        Assert.Equal("stateDiagram-v2", Text(v2, Diagram(v2).KeywordSpan));
        Assert.Contains(StateParser.Instance, MermaidPipeline.Default.Parsers);
    }

    [Fact]
    public void Transitions_CreateStatesAtFirstMention() {
        const string source = "stateDiagram-v2\n[*] --> Idle\nIdle --> Running : start\nRunning --> [*]";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal([SyntaxKind.StateNode, SyntaxKind.StateNode, SyntaxKind.StateTransition, SyntaxKind.StateNode, SyntaxKind.StateTransition, SyntaxKind.StateNode, SyntaxKind.StateTransition], Kinds(Diagram(document).Node));
        List<StateTransition> transitions = All<StateTransition>(document);
        Assert.Equal(StateNodeKind.Initial, transitions[0].From.Kind);
        Assert.True(transitions[0].From.IsMarker);
        Assert.Equal("Idle", S(transitions[0].To.Id));
        Assert.Equal("start", S(transitions[1].Label));
        Assert.Equal("-->", Text(document, transitions[1].OperatorSpan));
        Assert.Equal("Running", Text(document, transitions[1].ToSpan));
        Assert.Equal(StateNodeKind.Final, transitions[2].To.Kind);
        Assert.Equal("Idle --> Running : start", S(transitions[1].Node.Text));
        Assert.Equal((3, 1), (transitions[1].Node.Line, transitions[1].Node.Column));
    }

    [Fact]
    public void Markers_AreScopedToTheirComposite() {
        const string source = "stateDiagram-v2\n[*] --> A\nstate A {\n[*] --> B\nB --> [*]\n}\nA --> [*]";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<StateNode> markers = All<StateNode>(document).Where(state => state.IsMarker).ToList();
        Assert.Equal(4, markers.Count);
        Assert.Equal([SyntaxKind.StateDiagram, SyntaxKind.StateComposite, SyntaxKind.StateComposite, SyntaxKind.StateDiagram], markers.Select(marker => marker.Node.Parent.Kind));
        Assert.Equal(markers[0].Node, All<StateTransition>(document)[0].From.Node);
    }

    [Fact]
    public void Composite_SpansToItsBraceAndHoldsItsStatements() {
        const string source = "stateDiagram-v2\nstate \"Long name\" as Group {\ndirection LR\nA --> B\n}\nGroup --> Done";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        StateComposite group = All<StateComposite>(document).Single();
        Assert.Equal("state \"Long name\" as Group {\ndirection LR\nA --> B\n}", S(group.Node.Text));
        Assert.True(group.State.IsComposite);
        Assert.Equal("Long name", S(group.State.Label));
        Assert.False(group.HasRegions);
        Assert.Equal([SyntaxKind.StateDirection, SyntaxKind.StateNode, SyntaxKind.StateNode, SyntaxKind.StateTransition], Kinds(group.Node));
        Assert.True(State(document, "A").TryGetParent(out StateComposite container));
        Assert.Equal(group.Node, container.Node);
        StateDirection direction = All<StateDirection>(document).Single();
        Assert.Equal(DiagramDirection.LeftToRight, direction.Direction);
        Assert.Equal(group.Node, direction.Scope);
        Assert.False(State(document, "Done").TryGetParent(out _));
    }

    [Fact]
    public void State_MovesIntoTheLastCompositeThatMentionsIt() {
        using MermaidDocument document = Parse("stateDiagram-v2\nA --> B\nstate Box {\nA --> C\n}\nstate Other {\nA --> D\n}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.True(State(document, "A").TryGetParent(out StateComposite container));
        Assert.Equal("Other", S(container.State.Id));
        Assert.False(State(document, "B").TryGetParent(out _));
    }

    [Fact]
    public void Concurrency_SplitsTheCompositeIntoRegions() {
        const string source = "stateDiagram-v2\nstate Active {\ndirection LR\n[*] --> Playing\n--\n[*] --> Screen\n--\nOff\n}";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        StateComposite active = All<StateComposite>(document).Single();
        Assert.True(active.HasRegions);
        Assert.Equal([SyntaxKind.StateRegion, SyntaxKind.StateRegion, SyntaxKind.StateRegion], Kinds(active.Node));
        List<StateRegion> regions = All<StateRegion>(document);
        Assert.Equal([SyntaxKind.StateDirection, SyntaxKind.StateNode, SyntaxKind.StateNode, SyntaxKind.StateTransition], Kinds(regions[0].Node));
        Assert.Equal("direction LR\n[*] --> Playing", S(regions[0].Node.Text));
        Assert.Equal("--\n[*] --> Screen", S(regions[1].Node.Text));
        Assert.Equal(active.Node, regions[2].Owner.Node);
        // A direction before the first divider is the first region's, as in Mermaid.
        Assert.Equal(regions[0].Node, All<StateDirection>(document).Single().Scope);
        Assert.Equal(2, All<StateNode>(document).Count(state => state.IsMarker));
    }

    [Fact]
    public void Declarations_RecordLabelsStereotypesAndDescriptions() {
        const string source = "stateDiagram-v2\nstate \"Work\" as W\nstate J <<join>>\nstate C <<choice>>\nC : picked\nW : later\nPlain";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<StateDeclaration> declarations = All<StateDeclaration>(document);
        Assert.Equal(4, declarations.Count);
        Assert.True(declarations[0].HasLabel);
        Assert.Equal("Work", Text(document, declarations[0].LabelSpan));
        Assert.Equal(StateNodeKind.Join, declarations[1].Stereotype);
        Assert.Equal("<<join>>", Text(document, declarations[1].StereotypeSpan));
        Assert.Equal("Plain", S(declarations[3].State.Id));
        Assert.False(declarations[3].HasLabel);
        List<StateDescription> descriptions = All<StateDescription>(document);
        Assert.Equal("picked", S(descriptions[0].Text));
        // Labels describe ordinary states; raw declarations still retain their authored stereotypes.
        Assert.Equal(StateNodeKind.State, State(document, "C").Kind);
        Assert.Equal("picked", S(State(document, "C").Label));
        Assert.Equal("later", S(State(document, "W").Label));
        Assert.Equal("", S(State(document, "J").Label));
        Assert.Equal("Plain", S(State(document, "Plain").Label));
    }

    [Fact]
    public void Notes_SingleLineAndBlock() {
        const string source = "stateDiagram-v2\nA --> B\nnote left of A : short\nnote right of B\n  first\n  second\nend note";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<StateNote> notes = All<StateNote>(document);
        Assert.True(notes[0].IsLeft);
        Assert.False(notes[0].IsBlock);
        Assert.Equal("short", S(notes[0].Text));
        Assert.True(notes[0].TryGetTarget(out StateNode a));
        Assert.Equal("A", S(a.Id));
        Assert.True(notes[1].IsBlock);
        Assert.Equal("first\n  second", S(notes[1].Text));
        Assert.Equal("note right of B\n  first\n  second\nend note", S(notes[1].Node.Text));
        Assert.Contains("second", Render(source).ToText());
    }

    [Fact]
    public void Styles_ClassDefClassAndInlineClasses() {
        const string source = "stateDiagram-v2\nA --> B:::hot\nC:::cold\nclassDef hot fill:#f00\nclassDef cold fill:#00f\nclass A hot";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<StyleClassDefinition> classDefs = All<StyleClassDefinition>(document);
        Assert.Equal(2, classDefs.Count);
        Assert.Equal("A", Text(document, All<StyleClassAssignment>(document).Single().TargetsSpan));
        Assert.Equal("fill:#f00", Text(document, classDefs[0].ValueSpan));
        List<StyleClassReference> refs = All<StyleClassReference>(document);
        Assert.Equal(["hot", "cold"], refs.Select(item => S(item.Name)));
        Assert.Equal("B", S(refs[0].Owner.As<StateNode>().Id));
        Assert.Equal(SyntaxKind.StateTransition, refs[0].Node.Parent.Kind);
        Assert.Equal(SyntaxKind.StateDeclaration, refs[1].Node.Parent.Kind);
        TextScene scene = Render(source);
        Assert.Equal(TextColor.FromRgb(255, 0, 0), scene.Shapes.ToArray().Single(shape => shape.Id == "B").Style.Fill);
        Assert.Equal(TextColor.FromRgb(0, 0, 255), scene.Shapes.ToArray().Single(shape => shape.Id == "C").Style.Fill);
        Assert.DoesNotContain(scene.Labels.ToArray(), label => label.Text.Contains("::", StringComparison.Ordinal));
    }

    [Fact]
    public void Layout_RendersEveryConstruct() {
        const string source = "stateDiagram-v2\nstate F <<fork>>\n[*] --> F\nF --> P\nstate P {\n[*] --> X\n--\n[*] --> Y\n}\nP --> [*]\nnote right of P : done";
        TextScene scene = Render(source);
        string[] ids = [.. scene.Shapes.ToArray().Select(shape => shape.Id)];
        Assert.Contains("$start-1", ids);
        Assert.Contains("$end-1", ids);
        Assert.Contains(ids, id => id.StartsWith("$region", StringComparison.Ordinal));
        // In cells Mermaid 13 draws the fork as a box saying so.
        Assert.Contains(scene.Shapes.ToArray(), shape => shape.Id == "F" && shape.Kind == ShapeKind.RoundedRectangle);
        Assert.Contains(scene.Labels.ToArray(), label => label.Text == "fork F");
    }

    [Theory]
    [InlineData("stateDiagram-v2\nA --> B\n}", DiagnosticCode.UnmatchedEnd)]
    [InlineData("stateDiagram-v2\n--", DiagnosticCode.InvalidRegion)]
    [InlineData("stateDiagram-v2\nstate A {\nB", DiagnosticCode.UnclosedBlock)]
    [InlineData("stateDiagram-v2\nnote left of A\ntext", DiagnosticCode.UnclosedBlock)]
    [InlineData("stateDiagram-v2\nnote over A: x", DiagnosticCode.InvalidNote)]
    [InlineData("stateDiagram-v2\nstate A <<fork>> {\n}", DiagnosticCode.InvalidState)]
    [InlineData("stateDiagram-v2\nstate \"bad\" notAlias A", DiagnosticCode.InvalidState)]
    [InlineData("stateDiagram-v2\nstate \"open as A", DiagnosticCode.UnterminatedString)]
    [InlineData("stateDiagram-v2\nA -->", DiagnosticCode.InvalidIdentifier)]
    [InlineData("stateDiagram-v2\nA --> B --> C", DiagnosticCode.InvalidIdentifier)]
    [InlineData("stateDiagram-v2\na-b --> c", DiagnosticCode.InvalidIdentifier)]
    [InlineData("stateDiagram-v2\nA --> B :\nC", DiagnosticCode.InvalidIdentifier)]
    [InlineData("stateDiagram-v2\nstate A b {\nB\n}", DiagnosticCode.InvalidIdentifier)]
    [InlineData("stateDiagram-v2\ndefault", DiagnosticCode.InvalidIdentifier)]
    [InlineData("stateDiagram-v2\nscale 350", DiagnosticCode.InvalidIdentifier)]
    [InlineData("stateDiagram-v2\nnote left of A : at 10:30", DiagnosticCode.InvalidIdentifier)]
    [InlineData("stateDiagram-v2\nnote \"assume\" as N2", DiagnosticCode.InvalidNote)]
    [InlineData("stateDiagram-v2\nclassDef my-class fill:red", DiagnosticCode.InvalidStyle)]
    [InlineData("stateDiagram-v2\nstateDiagram\nA", DiagnosticCode.UnexpectedToken)]
    [InlineData("stateDiagram-v2\naccDescr {\nnever closed", DiagnosticCode.UnclosedDescription)]
    [InlineData("stateDiagram-v2\nA --> B\u0007", DiagnosticCode.ControlCharacter)]
    public void MalformedInput_ReportsOneDiagnostic(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal([code], Codes(document));
        Assert.True(document.HasErrors);
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Fact]
    public void MalformedInput_ResumesAtTheNextLine() {
        using MermaidDocument document = Parse("stateDiagram-v2\nA --> \"b\"\nB --> C\nstate X <<fork>> {\nC --> D\n}");
        Assert.Equal([DiagnosticCode.InvalidIdentifier, DiagnosticCode.InvalidState], Codes(document));
        Assert.Equal(2, All<StateTransition>(document).Count);
        Assert.Equal((2, 7), document.GetLineColumn(document.Diagnostics[0].Span.Start)); // at the target Mermaid finds instead of a state
    }

    [Theory]
    [InlineData("stateDiagram-v2\n%% nothing", DiagnosticCode.EmptyDiagram)]
    public void LoweringLimits_AreDiagnostics(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.False(StateLayout.Arrange(document, 80, null, null, out _));
        Assert.Equal([code], Codes(document));
    }

    [Fact]
    public void LoweringLimits_NotesAndDepth() {
        using var context = new MermaidParserContext();
        string notes = "stateDiagram-v2\nA --> B\n" + string.Join('\n', Enumerable.Range(0, StateLayout.MaxNotes + 1).Select(i => $"note right of A: n{i}"));
        MermaidDocument document = context.ParseReused(notes);
        Assert.False(StateLayout.Arrange(document, 240, null, null, out _));
        Assert.Equal([DiagnosticCode.TooManyStatements], Codes(document));
        const int Depth = StateLayout.MaxCompositeDepth + 1;
        string deep = "stateDiagram-v2\n" + string.Concat(Enumerable.Range(0, Depth).Select(i => $"state C{i} {{\n")) + "X --> Y\n" + string.Concat(Enumerable.Repeat("}\n", Depth));
        document = context.ParseReused(deep);
        Assert.False(document.HasErrors);
        Assert.False(StateLayout.Arrange(document, 240, null, null, out _));
        Assert.Equal([DiagnosticCode.SubgraphTooDeep], Codes(document));
        string longNote = "stateDiagram-v2\nA --> B\nnote left of A\n" + string.Join('\n', Enumerable.Repeat(new string('m', 60), (StateLayout.MaxNoteLength / 60) + 1)) + "\nend note";
        document = context.ParseReused(longNote);
        Assert.False(StateLayout.Arrange(document, 240, null, null, out _));
        Assert.Equal([DiagnosticCode.LabelTooLong], Codes(document));
    }

    [Fact]
    public void LargeDiagrams_RenderPastTheOldNodeCap() {
        string source = "stateDiagram-v2\n" + string.Join('\n', Enumerable.Range(0, 70).Select(i => $"S{i} --> S{i + 1}"));
        Assert.Equal(71, Render(source, 240).Shapes.Length);
    }

    private static string Large(int count) {
        var builder = new StringBuilder("stateDiagram-v2\n[*] --> S0\n");
        for (int i = 0; i < count; i++) {
            builder.Append('S').Append(i).Append(" --> S").Append(i + 1).Append(" : step ").Append(i).Append('\n');
            if (i % 10 == 0)
                builder.Append("state G").Append(i).Append(" {\n[*] --> I").Append(i).Append("\n--\nJ").Append(i).Append(" : region\n}\nnote right of S").Append(i).Append(" : n\nS").Append(i).Append(":::hot\n");
        }

        builder.Append("classDef hot fill:#f00\n");
        return builder.ToString();
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        string source = Large(100);
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(0, allocated);
        Assert.Equal(100 + 1 + 10, All<StateTransition>(document).Count);
        Assert.Equal(10, All<StateComposite>(document).Count);
        Assert.Equal(20, All<StateRegion>(document).Count);
    }

    [Fact]
    public void Enumeration_DoesNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Large(50));
        int Walk() {
            int total = 0;
            foreach (StateTransition transition in document.Descendants<StateTransition>())
                total += transition.From.Label.Length + transition.Label.Length;
            foreach (StateComposite composite in document.Descendants<StateComposite>())
                foreach (SyntaxNode child in composite.Node.Children())
                    total += (int)child.Kind;
            foreach (StateNote note in document.Descendants<StateNote>())
                total += note.Text.Length + (note.TryGetTarget(out StateNode target) ? target.Id.Length : 0);
            return total;
        }

        int expected = Walk();
        int actual = 0;
        Assert.Equal(0, Allocations.Measure(() => actual = Walk()));
        Assert.Equal(expected, actual);
    }
}
