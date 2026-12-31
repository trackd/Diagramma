using Diagramma.Mermaid;
using System.Globalization;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string S(ReadOnlySpan<char> text) => text.ToString();

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static SequenceDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<SequenceDiagram>() : default;

    private static SequenceParticipant Participant(MermaidDocument document, string id) =>
        Diagram(document).TryFindParticipant(id, out SequenceParticipant participant) ? participant : throw new KeyNotFoundException(id);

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

    [Fact]
    public void Header_IsRoutedThroughThePipeline() {
        using MermaidDocument document = Parse("%% leading comment\nsequenceDiagram\nA->>B: hi");
        Assert.Empty(document.Diagnostics.ToArray());
        SequenceDiagram diagram = Diagram(document);
        Assert.Equal(SyntaxKind.SequenceDiagram, diagram.Node.Kind);
        Assert.Equal("sequenceDiagram", Text(document, diagram.KeywordSpan));
        Assert.Equal(2, diagram.Node.Line);
        Assert.Contains(SequenceParser.Instance, MermaidPipeline.Default.Parsers);
    }

    [Fact]
    public void Participants_RecordKindAliasAndDeclarationSpans() {
        const string source = "sequenceDiagram\nparticipant A as Alice\nactor B\nA->>B: hi";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        SequenceParticipant alice = Participant(document, "A");
        Assert.Equal(SequenceParticipantKind.Participant, alice.Kind);
        Assert.True(alice.HasAlias);
        Assert.Equal("Alice", S(alice.Label));
        Assert.Equal("participant A as Alice", S(alice.Node.Text));
        Assert.False(alice.IsImplicit);
        SequenceParticipant bob = Participant(document, "B");
        Assert.Equal(SequenceParticipantKind.Actor, bob.Kind);
        Assert.Equal("B", S(bob.Label));
        Assert.Equal((3, 7), (bob.Node.Line, document.GetLineColumn(bob.IdSpan.Start).Column));
        Assert.Equal([SyntaxKind.SequenceParticipant, SyntaxKind.SequenceParticipant, SyntaxKind.SequenceMessage], Kinds(Diagram(document).Node));
    }

    [Fact]
    public void Participants_MentionedFirstAreImplicitUntilDeclared() {
        using MermaidDocument document = Parse("sequenceDiagram\nA->>B: hi\nparticipant B as Late\nA->>C: more");
        Assert.Empty(document.Diagnostics.ToArray());
        SequenceParticipant a = Participant(document, "A");
        Assert.True(a.IsImplicit);
        Assert.Equal("A", S(a.Node.Text));
        SequenceParticipant b = Participant(document, "B");
        Assert.False(b.IsImplicit);
        Assert.Equal("Late", S(b.Label));
        Assert.Equal("participant B as Late", S(b.Node.Text));
        // Row order is first-mention order; tree order follows the declaration.
        Assert.True(a.Node.Index < b.Node.Index && b.Node.Index < Participant(document, "C").Node.Index);
        Assert.Equal(
            [SyntaxKind.SequenceParticipant, SyntaxKind.SequenceMessage, SyntaxKind.SequenceParticipant, SyntaxKind.SequenceParticipant, SyntaxKind.SequenceMessage],
            Kinds(Diagram(document).Node));
        Assert.Equal(3, All<SequenceParticipant>(document).Count);
    }

    [Theory]
    [InlineData("wrap:", SequenceTextWrap.Wrap)]
    [InlineData("nowrap:", SequenceTextWrap.NoWrap)]
    [InlineData(":wrap:", SequenceTextWrap.Wrap)]
    [InlineData(":nowrap:", SequenceTextWrap.NoWrap)]
    public void ParticipantAliasWrap_RecordsPrefixAndCleanAlias(string prefix, SequenceTextWrap wrap) {
        using MermaidDocument document = Parse($"sequenceDiagram\nactor A as {prefix} Alice Smith\nA->>B: hi");
        Assert.Empty(document.Diagnostics.ToArray());
        SequenceParticipant participant = Participant(document, "A");
        Assert.True(participant.HasAlias);
        Assert.Equal(wrap, participant.Wrap);
        Assert.Equal(prefix, Text(document, participant.WrapSpan));
        Assert.Equal("Alice Smith", S(participant.Alias));
        Assert.Equal("Alice Smith", S(participant.Label));
    }

    [Fact]
    public void ParticipantAliasWrap_EmptyAndRedeclaredAliasesRetainTheirIntent() {
        using MermaidDocument document = Parse("sequenceDiagram\nparticipant A as nowrap:\nparticipant B as wrap: First\nparticipant B\nparticipant C as nowrap: Old\nparticipant C as New");
        Assert.Empty(document.Diagnostics.ToArray());
        SequenceParticipant empty = Participant(document, "A");
        Assert.True(empty.HasAlias);
        Assert.True(empty.AliasSpan.IsEmpty);
        Assert.True(empty.LabelSpan.IsEmpty);
        Assert.Equal(SequenceTextWrap.NoWrap, empty.Wrap);
        Assert.Equal(SequenceTextWrap.Wrap, Participant(document, "B").Wrap);
        Assert.Equal("First", S(Participant(document, "B").Alias));
        Assert.Equal(SequenceTextWrap.Default, Participant(document, "C").Wrap);
        Assert.True(Participant(document, "C").WrapSpan.IsEmpty);
        Assert.Equal("New", S(Participant(document, "C").Alias));
    }

    [Fact]
    public void ParticipantMetadataAlias_RemainsLiteralAndExternalAliasTakesPrecedence() {
        using MermaidDocument document = Parse("sequenceDiagram\nparticipant A@{alias: 'nowrap: literal'}\nparticipant B@{alias: 'unused'} as wrap: Label");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("nowrap: literal", S(Participant(document, "A").Alias));
        Assert.Equal(SequenceTextWrap.Default, Participant(document, "A").Wrap);
        Assert.Equal("Label", S(Participant(document, "B").Alias));
        Assert.Equal(SequenceTextWrap.Wrap, Participant(document, "B").Wrap);
    }

    [Theory]
    [InlineData("wrap:")]
    [InlineData("nowrap:")]
    public void ParticipantAliasWrap_IsReadInCells(string prefix) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"sequenceDiagram\nparticipant A as {prefix} Alice of the long name\nA->>B: hi");
        Assert.True(SequenceTextLayout.Arrange(document, 80, out TextScene? scene));
        Assert.Equal(prefix == "nowrap:", scene!.ToText().Contains("Alice of the long name", StringComparison.Ordinal));
        Assert.Contains("Alice of the", scene.ToText());
        Assert.DoesNotContain(prefix, scene.ToText());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void CreateDestroyAndBoxes_AreRecorded() {
        const string source = "sequenceDiagram\nbox rgb(10, 20, 30) Team A\nparticipant A\nactor B\nend\nbox Plain label\nparticipant D\nend\ncreate participant C as Carol\nA->>C: make\ndestroy C";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<SequenceBox> boxes = All<SequenceBox>(document);
        Assert.Equal(2, boxes.Count);
        Assert.Equal("rgb(10, 20, 30)", S(boxes[0].Color));
        Assert.Equal("Team A", S(boxes[0].Label));
        Assert.Equal("", S(boxes[1].Color));
        Assert.Equal("Plain label", S(boxes[1].Label));
        Assert.StartsWith("box rgb", S(boxes[0].Node.Text));
        Assert.EndsWith("end", S(boxes[0].Node.Text));
        Assert.Equal([SyntaxKind.SequenceParticipant, SyntaxKind.SequenceParticipant], Kinds(boxes[0].Node));
        Assert.True(Participant(document, "B").TryGetBox(out SequenceBox owner));
        Assert.Equal(boxes[0].Node, owner.Node);
        SequenceParticipant carol = Participant(document, "C");
        Assert.True(carol.IsCreated);
        Assert.False(carol.TryGetBox(out _));
        SequenceDestroy destroy = Assert.Single(All<SequenceDestroy>(document));
        Assert.True(destroy.TryGetParticipant(out SequenceParticipant destroyed));
        Assert.Equal(carol.Node, destroyed.Node);
        Assert.Equal("C", Text(document, destroy.IdSpan));
    }

    [Fact]
    public void BoxTitleWrap_SyntaxKeepsUnresolvedLabel() {
        using MermaidDocument document = Parse("sequenceDiagram\nbox Aqua wrap: One Two\nparticipant A\nend\nbox rgb(1,2,3) nowrap: Three Four\nparticipant B\nend\nbox hsl(1,2,3) Five\nparticipant C\nend\nbox Background Six\nparticipant D\nend");
        List<SequenceBox> boxes = All<SequenceBox>(document);
        Assert.Equal(("Aqua", "wrap: One Two"), (S(boxes[0].Color), S(boxes[0].Label)));
        // Mermaid's rule: a malformed colour function leaves the whole text to the title; system colours are colours.
        Assert.Equal(("", "hsl(1,2,3) Five"), (S(boxes[2].Color), S(boxes[2].Label)));
        Assert.Equal(("Background", "Six"), (S(boxes[3].Color), S(boxes[3].Label)));
        Assert.Equal("rgb(1,2,3)", S(boxes[1].Color));
        Assert.Equal("nowrap: Three Four", S(boxes[1].Label));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("->", SequenceLineStyle.Solid, SequenceArrowHead.None, false)]
    [InlineData("-->", SequenceLineStyle.Dotted, SequenceArrowHead.None, false)]
    [InlineData("->>", SequenceLineStyle.Solid, SequenceArrowHead.Filled, false)]
    [InlineData("-->>", SequenceLineStyle.Dotted, SequenceArrowHead.Filled, false)]
    [InlineData("-x", SequenceLineStyle.Solid, SequenceArrowHead.Cross, false)]
    [InlineData("--x", SequenceLineStyle.Dotted, SequenceArrowHead.Cross, false)]
    [InlineData("-)", SequenceLineStyle.Solid, SequenceArrowHead.Async, false)]
    [InlineData("--)", SequenceLineStyle.Dotted, SequenceArrowHead.Async, false)]
    [InlineData("<<->>", SequenceLineStyle.Solid, SequenceArrowHead.Filled, true)]
    [InlineData("<<-->>", SequenceLineStyle.Dotted, SequenceArrowHead.Filled, true)]
    public void Messages_RecordEveryArrowType(string arrow, SequenceLineStyle line, SequenceArrowHead head, bool bidirectional) {
        using MermaidDocument document = Parse("sequenceDiagram\nAlice " + arrow + " Bob: hello there ");
        Assert.Empty(document.Diagnostics.ToArray());
        SequenceMessage message = Assert.Single(All<SequenceMessage>(document));
        Assert.Equal(line, message.Line);
        Assert.Equal(head, message.Head);
        Assert.Equal(bidirectional, message.IsBidirectional);
        Assert.Equal(arrow, Text(document, message.OperatorSpan));
        Assert.Equal("Alice", Text(document, message.FromSpan));
        Assert.Equal("Bob", Text(document, message.ToSpan));
        Assert.Equal("Alice", S(message.From.Id));
        Assert.Equal("Bob", S(message.To.Id));
        Assert.Equal("hello there", S(message.Text));
        Assert.Equal(SequenceActivationChange.None, message.Activation);
    }

    [Fact]
    public void Messages_RecordActivationSuffixesSelfCallsAndEmptyText() {
        using MermaidDocument document = Parse("sequenceDiagram\nA->>+B: go\nB-->>-A: back\nA->A:\nmy-svc->>other_svc: dashes");
        Assert.Empty(document.Diagnostics.ToArray());
        List<SequenceMessage> messages = All<SequenceMessage>(document);
        Assert.Equal(SequenceActivationChange.Activate, messages[0].Activation);
        Assert.Equal("->>", Text(document, messages[0].OperatorSpan));
        Assert.Equal(SequenceActivationChange.Deactivate, messages[1].Activation);
        Assert.True(messages[2].IsSelf);
        Assert.True(messages[2].TextSpan.IsEmpty);
        Assert.Equal("my-svc", S(messages[3].From.Id));
    }

    [Theory]
    [InlineData("", SequenceTextWrap.Default)]
    [InlineData("wrap:", SequenceTextWrap.Wrap)]
    [InlineData("nowrap:", SequenceTextWrap.NoWrap)]
    [InlineData(":wrap:", SequenceTextWrap.Wrap)]
    [InlineData(":nowrap:", SequenceTextWrap.NoWrap)]
    public void TextWrapPrefixes_AreRetainedForMessagesAndNotes(string prefix, SequenceTextWrap wrap) {
        using MermaidDocument document = Parse($"sequenceDiagram\nA->>B: {prefix} hello\nNote over A: {prefix} hello");
        Assert.Empty(document.Diagnostics.ToArray());
        SequenceMessage message = Assert.Single(All<SequenceMessage>(document));
        SequenceNote note = Assert.Single(All<SequenceNote>(document));
        Assert.Equal(wrap, message.Wrap);
        Assert.Equal(wrap, note.Wrap);
        Assert.Equal(prefix, Text(document, message.WrapSpan));
        Assert.Equal(prefix, Text(document, note.WrapSpan));
        Assert.Equal("hello", S(message.Text));
        Assert.Equal("hello", S(note.Text));
    }

    [Fact]
    public void ParticipantAliasWrap_EmptyAliasDoesNotFallBackToIdInCells() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nparticipant A as nowrap:\nparticipant B as Bob\nA->>B: hi");
        Assert.True(SequenceTextLayout.Arrange(document, 80, out TextScene? scene));
        Assert.DoesNotContain(scene!.Labels.ToArray(), label => label.Text == "A");
        Assert.Contains(scene.Labels.ToArray(), label => label.Text == "Bob");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("A->>B: nowrap: a message with several words")]
    [InlineData("participant A\nparticipant C\nparticipant B\nB->>A: nowrap: a message with several words")]
    [InlineData("Note over A: nowrap: a note with several words")]
    public void NoWrap_KeepsOneLineInCells(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{wrap}%%\nsequenceDiagram\n" + body);
        Assert.True(SequenceTextLayout.Arrange(document, 80, out TextScene? scene));
        Assert.Contains(body[(body.IndexOf("nowrap: ", StringComparison.Ordinal) + 8)..], scene!.ToText());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("Note right of A: nowrap: a note with several words")]
    [InlineData("Note over A,B: nowrap: a note with several words")]
    public void NoWrap_CellLayoutReportsItsApproximation(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\n" + body);
        Assert.True(SequenceTextLayout.Arrange(document, 80, out TextScene? scene));
        Assert.NotNull(scene);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("nowrap:", Text(document, diagnostic.Span));
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    public void GlobalWrap_IsReadInCells(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'sequence': {{'wrap': {value}}}}}}}%%\nsequenceDiagram\nparticipant A as Alice of the long name\nA->>B: hello");
        Assert.True(SequenceTextLayout.Arrange(document, 80, out TextScene? scene));
        Assert.Equal(value == "false", scene!.ToText().Contains("Alice of the long name", StringComparison.Ordinal));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("---\nconfig:\n  sequence:\n    mirrorActors: false\n---\n", false)]
    [InlineData("%%{init: {'sequence': {'mirrorActors': true}}}%%\n", true)]
    [InlineData("---\nconfig:\n  sequence:\n    mirrorActors: true\n---\n%%{init: {'sequence': {'mirrorActors': false}}}%%\n", false)]
    public void MirrorActors_ControlsCellFooters(string config, bool mirror) {
        const string body = "sequenceDiagram\nactor A as Alice\nparticipant B as Bob\nA->>+B: hello\nNote over A,B: note\nB-->>-A: reply";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(config + body);
        Assert.True(SequenceTextLayout.Arrange(document, 80, out TextScene? scene));
        Assert.NotNull(scene);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(mirror ? 2 : 1, scene.ToText().Split("Alice").Length - 1);
        Assert.Equal(mirror ? 2 : 1, scene.ToText().Split("Bob").Length - 1);
        Assert.Contains("hello", scene.ToText());
        Assert.Contains("reply", scene.ToText());
    }

    [Fact]
    public void MirrorActorsFalse_PublicCellSceneHasNoFooterShapes() {
        const string body = "sequenceDiagram\nA->>B: hello";
        TextScene mirrored = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(body));
        TextScene single = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText("%%{init: {'sequence': {'mirrorActors': false}}}%%\n" + body));
        Assert.True(single.Height < mirrored.Height);
        Assert.DoesNotContain(single.Shapes.ToArray(), shape => shape.Id.EndsWith("$footer", StringComparison.Ordinal));
        Assert.Equal(2, mirrored.Shapes.ToArray().Count(shape => shape.Id.EndsWith("$footer", StringComparison.Ordinal)));
        Assert.Single(single.Links.ToArray());
    }

    [Fact]
    public void ActivationsAndAutonumber_AreStatements() {
        using MermaidDocument document = Parse("sequenceDiagram\nautonumber\nactivate A\ndeactivate A\nautonumber 10 5\nautonumber off\nA->>B: x");
        Assert.Empty(document.Diagnostics.ToArray());
        List<SequenceActivation> activations = All<SequenceActivation>(document);
        Assert.True(activations[0].IsActivate);
        Assert.False(activations[1].IsActivate);
        Assert.True(activations[0].TryGetParticipant(out SequenceParticipant active));
        Assert.Equal("A", S(active.Id));
        Assert.Equal("deactivate A", S(activations[1].Node.Text));
        List<SequenceAutonumber> numbers = All<SequenceAutonumber>(document);
        Assert.Equal((null, null, false), (numbers[0].Start, numbers[0].Step, numbers[0].IsOff));
        Assert.Equal((10, 5), (numbers[1].Start, numbers[1].Step));
        Assert.Equal("5", Text(document, numbers[1].StepSpan));
        Assert.True(numbers[2].IsOff);
    }

    [Fact]
    public void Notes_RecordPlacementParticipantsAndText() {
        using MermaidDocument document = Parse("sequenceDiagram\nNote left of A: left\nnote right of B: right\nNote over A, B: both <br/> lines\nNOTE over C: one");
        Assert.Empty(document.Diagnostics.ToArray());
        List<SequenceNote> notes = All<SequenceNote>(document);
        Assert.Equal([SequenceNotePlacement.LeftOf, SequenceNotePlacement.RightOf, SequenceNotePlacement.Over, SequenceNotePlacement.Over], notes.Select(note => note.Placement));
        Assert.Equal("left", S(notes[0].Text));
        Assert.Equal("A", S(notes[2].First.Id));
        Assert.Equal("B", S(notes[2].Second.Id));
        Assert.Equal("B", Text(document, notes[2].SecondSpan));
        Assert.Equal("both <br/> lines", S(notes[2].Text));
        Assert.Equal(notes[3].First.Node, notes[3].Second.Node);
    }

    [Theory]
    [InlineData("loop", SequenceBlockKind.Loop)]
    [InlineData("alt", SequenceBlockKind.Alt)]
    [InlineData("opt", SequenceBlockKind.Opt)]
    [InlineData("par", SequenceBlockKind.Par)]
    [InlineData("critical", SequenceBlockKind.Critical)]
    [InlineData("break", SequenceBlockKind.Break)]
    [InlineData("rect", SequenceBlockKind.Rect)]
    public void Blocks_AreContainersSpanningToEnd(string keyword, SequenceBlockKind kind) {
        string source = "sequenceDiagram\n" + keyword + " some label\n  A->>B: inside\nend\nB->>A: after";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        SequenceBlock block = Assert.Single(All<SequenceBlock>(document));
        Assert.Equal(kind, block.Kind);
        Assert.Equal(keyword, Text(document, block.KeywordSpan));
        Assert.Equal("some label", S(block.Label));
        Assert.Equal(keyword + " some label", Text(document, block.HeaderSpan));
        Assert.Equal(keyword + " some label\n  A->>B: inside\nend", S(block.Node.Text));
        Assert.Equal([SyntaxKind.SequenceMessage], Kinds(block.Node));
        Assert.Equal(SyntaxKind.SequenceDiagram, All<SequenceMessage>(document)[1].Node.Parent.Kind);
    }

    [Theory]
    [InlineData("alt", "else", SequenceBranchKind.Else)]
    [InlineData("par", "and", SequenceBranchKind.And)]
    [InlineData("critical", "option", SequenceBranchKind.Option)]
    public void Branches_HoldTheirSectionsStatements(string keyword, string divider, SequenceBranchKind kind) {
        string source = "sequenceDiagram\n" + keyword + " first\nA->>B: one\n" + divider + " second\nB->>A: two\nNote over A: n\n" + divider + "\nA->>A: three\nend";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        SequenceBlock block = Assert.Single(All<SequenceBlock>(document));
        Assert.Equal([SyntaxKind.SequenceMessage, SyntaxKind.SequenceBranch, SyntaxKind.SequenceBranch], Kinds(block.Node));
        List<SequenceBranch> branches = All<SequenceBranch>(document);
        Assert.Equal(kind, branches[0].Kind);
        Assert.Equal("second", S(branches[0].Label));
        Assert.Equal(divider + " second\nB->>A: two\nNote over A: n", S(branches[0].Node.Text));
        Assert.Equal([SyntaxKind.SequenceMessage, SyntaxKind.SequenceNote], Kinds(branches[0].Node));
        Assert.True(branches[1].LabelSpan.IsEmpty);
        Assert.Equal(divider + "\nA->>A: three", S(branches[1].Node.Text));
        Assert.Equal(block.Node, branches[1].Owner.Node);
    }

    [Fact]
    public void Blocks_Nest() {
        const string source = "sequenceDiagram\nloop outer\n  alt yes\n    A->>B: x\n  else no\n    opt deep\n      B->>A: y\n    end\n  end\n  A->>A: z\nend";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<SequenceBlock> blocks = All<SequenceBlock>(document);
        Assert.Equal([SequenceBlockKind.Loop, SequenceBlockKind.Alt, SequenceBlockKind.Opt], blocks.Select(block => block.Kind));
        Assert.Equal([SyntaxKind.SequenceBlock, SyntaxKind.SequenceMessage], Kinds(blocks[0].Node));
        Assert.Equal(SyntaxKind.SequenceBranch, blocks[2].Node.Parent.Kind);
        Assert.Equal(blocks[1].Node, blocks[2].Node.Parent.Parent);
        SequenceMessage y = All<SequenceMessage>(document)[1];
        Assert.Equal(blocks[2].Node, y.Node.Parent);
        Assert.Equal((7, 7), (y.Node.Line, y.Node.Column));
        Assert.Equal("opt deep\n      B->>A: y\n    end", S(blocks[2].Node.Text));
        int inside = 0;
        foreach (SequenceMessage message in blocks[0].Node.Descendants<SequenceMessage>())
            inside += message.Node.Parent.IsDefault ? 0 : 1;
        Assert.Equal(3, inside);
    }

    [Fact]
    public void PercentComments_AreWholeLines() {
        using MermaidDocument document = Parse("sequenceDiagram\n%% whole line\nA->>B: \"50%% off\" %% text # comment\n");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("\"50%% off\" %% text", S(Assert.Single(All<SequenceMessage>(document)).Text));
    }

    [Theory]
    [InlineData("sequenceDiagram extra\nA->>B: x", DiagnosticCode.InvalidMessage, "")]
    [InlineData("A->>B: x", DiagnosticCode.ExpectedHeader, "A->>B: x")]
    [InlineData("sequenceDiagram\nA B: x", DiagnosticCode.InvalidMessage, ": x")]
    [InlineData("sequenceDiagram\nA->>B no colon", DiagnosticCode.InvalidMessage, "")]
    [InlineData("sequenceDiagram\nA<<->B: x", DiagnosticCode.InvalidMessage, "<<->")]
    [InlineData("sequenceDiagram\n->>B: x", DiagnosticCode.InvalidIdentifier, "->>")]
    [InlineData("sequenceDiagram\nNote beside A: x", DiagnosticCode.InvalidNote, "Note beside A: x")]
    [InlineData("sequenceDiagram\nNote over A", DiagnosticCode.InvalidNote, "Note over A")]
    [InlineData("sequenceDiagram\nNote left of A,B: x", DiagnosticCode.InvalidNote, ",")]
    // Settings no `}` closes run to the end of the text, where Mermaid reports them.
    [InlineData("sequenceDiagram\nparticipant A@{", DiagnosticCode.InvalidParticipant, "")]
    [InlineData("sequenceDiagram\ncreate box A", DiagnosticCode.InvalidParticipant, "create box A")]
    [InlineData("sequenceDiagram\nautonumber x", DiagnosticCode.InvalidAutonumber, "x")]
    [InlineData("sequenceDiagram\nautonumber 1 2 3", DiagnosticCode.InvalidAutonumber, "1 2 3")]
    [InlineData("sequenceDiagram\nend", DiagnosticCode.UnmatchedEnd, "end")]
    [InlineData("sequenceDiagram\nelse no", DiagnosticCode.MisplacedBranch, "else no")]
    [InlineData("sequenceDiagram\nloop x\nelse no\nend", DiagnosticCode.MisplacedBranch, "else")]
    [InlineData("sequenceDiagram\nalt x\nand no\nend", DiagnosticCode.MisplacedBranch, "and")]
    [InlineData("sequenceDiagram\nloop open\nA->>B: x", DiagnosticCode.UnclosedBlock, "loop open\nA->>B: x")]
    [InlineData("sequenceDiagram\nbox G\nA->>B: x\nend", DiagnosticCode.InvalidBox, "A->>B: x")]
    [InlineData("sequenceDiagram\nbox G\ncreate participant A\nend\nC->>A: x", DiagnosticCode.InvalidBox, "create participant A")]
    [InlineData("sequenceDiagram\nbox G\nparticipant A\nend\nbox H\nparticipant A\nend", DiagnosticCode.InvalidBox, "participant A")]
    [InlineData("sequenceDiagram\nend->>B: x", DiagnosticCode.UnmatchedEnd, "end")]
    [InlineData("sequenceDiagram\nA->>End user: x", DiagnosticCode.ReservedIdentifier, "End")]
    [InlineData("sequenceDiagram\nautonumber 10.001", DiagnosticCode.InvalidAutonumber, "10.001")]
    [InlineData("sequenceDiagram\nA->>B: x\ndeactivate A", DiagnosticCode.InactiveParticipant, "deactivate A")]
    [InlineData("sequenceDiagram\nA-->>-B: x", DiagnosticCode.InactiveParticipant, "-->>")]
    [InlineData("sequenceDiagram\nparticipant A\ncreate participant A\nB->>A: x", DiagnosticCode.DuplicateIdentifier, "create participant A")]
    [InlineData("sequenceDiagram\ncreate participant A\nB->>C: x", DiagnosticCode.InvalidParticipant, "create participant A")]
    [InlineData("sequenceDiagram\nA->>B: x\ndestroy A\nB->>C: x", DiagnosticCode.InvalidParticipant, "destroy A")]
    [InlineData("sequenceDiagram\nA->>B: \u0001", DiagnosticCode.ControlCharacter, "\u0001")]
    public void MalformedLines_ReportLocatedDiagnostics(string source, DiagnosticCode code, string text) {
        // Call the sequence parser directly so input without a header still reaches it.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, SequenceParser.Instance);
        Assert.True(document.HasErrors);
        Diagnostic diagnostic = document.Diagnostics[0];
        Assert.Equal(code, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(text, Text(document, diagnostic.Span));
    }

    [Fact]
    public void MalformedLines_ReportOnceAndParsingResumes() {
        using MermaidDocument document = Parse("sequenceDiagram\nA->>B: ok\nnot a message\nNote nowhere\nB->>A: still parsed\nend");
        Assert.Equal([DiagnosticCode.InvalidMessage, DiagnosticCode.InvalidNote, DiagnosticCode.UnmatchedEnd], Codes(document));
        Assert.Equal(2, All<SequenceMessage>(document).Count);
        Assert.Equal((3, 14), document.GetLineColumn(document.Diagnostics[0].Span.Start)); // Mermaid 13: after the actor "not a message"
    }

    [Fact]
    public void Autonumber_StartStepAndOff_Render() {
        TextScene scene = MermaidDiagram.ArrangeText("sequenceDiagram\nautonumber 10 5\nA->>B: x\nB->>A: y\nautonumber off\nA->>B: z")!;
        Assert.Equal(["10. x", "15. y", "z"], scene.Links.ToArray().Select(link => link.Label));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("---\nconfig:\n  sequence:\n    showSequenceNumbers: true\n---\n", true)]
    [InlineData("%%{init: {'sequence': {'showSequenceNumbers': false}}}%%\n", false)]
    [InlineData("---\nconfig:\n  sequence:\n    showSequenceNumbers: false\n---\n%%{init: {'sequence': {'showSequenceNumbers': true}}}%%\n", true)]
    public void ShowSequenceNumbers_ConfiguresCellMessages(string config, bool show) {
        const string body = "sequenceDiagram\nA->>B: first\nNote over A: note\nautonumber off\nB->>A: second\nautonumber 10 5\nA->>B: third\nautonumber off\nB->>A: fourth";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(config + body);
        Assert.True(SequenceTextLayout.Arrange(document, 80, out TextScene? scene));
        Assert.NotNull(scene);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(show ? ["1. first", "2. second", "10. third", "15. fourth"] : ["first", "second", "10. third", "fourth"],
            scene.Links.ToArray().Select(link => link.Label));
    }

    [Fact]
    public void InvalidShowSequenceNumbers_CellWarnsAndPreservesAutonumber() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'sequence': {'showSequenceNumbers': 'invalid'}}}%%\nsequenceDiagram\nautonumber\nA->>B: hello");
        Assert.True(SequenceTextLayout.Arrange(document, 80, out TextScene? scene));
        Assert.Equal("1. hello", Assert.Single(scene!.Links.ToArray()).Label);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.NotRendered, DiagnosticSeverity.Warning), (diagnostic.Code, diagnostic.Severity));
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
        Assert.Equal(100 * 4, All<SequenceMessage>(document).Count);
        Assert.Equal(16, All<SequenceParticipant>(document).Count);
    }

    [Fact]
    public void Enumeration_DoesNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Large(50));
        int Walk() {
            int total = 0;
            foreach (SequenceMessage message in document.Descendants<SequenceMessage>())
                total += message.From.Id.Length + message.Text.Length + (int)message.Head;
            foreach (SequenceBlock block in document.Descendants<SequenceBlock>())
                foreach (SyntaxNode child in block.Node.Children())
                    total += (int)child.Kind;
            foreach (SequenceNote note in document.Descendants<SequenceNote>())
                total += note.Second.Label.Length;
            return total;
        }

        int expected = Walk();
        int actual = 0;
        Assert.Equal(0, Allocations.Measure(() => actual = Walk()));
        Assert.Equal(expected, actual);
    }

    /// <summary>Every construct, repeated: 16 participants, 4 messages, a note and an alt/else block per round.</summary>
    private static string Large(int rounds) {
        var builder = new StringBuilder("sequenceDiagram\nautonumber\n");
        for (int i = 0; i < 16; i++)
            builder.Append(CultureInfo.InvariantCulture, $"{(i % 2 == 0 ? "participant" : "actor")} P{i} as Person {i}\n");
        for (int i = 0; i < rounds; i++) {
            int a = i % 16;
            int b = (i + 1) % 16;
            builder.Append(CultureInfo.InvariantCulture, $"alt round {i}\n  P{a}->>+P{b}: request {i}\n  Note over P{a},P{b}: note {i}\n  P{b}-->>-P{a}: reply\nelse other\n  P{a}-xP{b}: drop\n  activate P{a}\n  deactivate P{a}\nend\nP{a}->P{a}: self %% comment\n");
        }

        return builder.ToString();
    }
}
