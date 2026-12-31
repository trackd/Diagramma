using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>The token rules of Mermaid 13's sequence lexer; the expected models are those its parser returns.</summary>
public sealed class SequenceTokenTests {
    private static MermaidDocument Parse(string source) {
        MermaidDocument document = SceneParser.Parse(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity != DiagnosticSeverity.Info);
        return document;
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static string[] Participants(MermaidDocument document) =>
        [.. All<SequenceParticipant>(document).Select(participant => $"{participant.Id}={participant.Label}")];

    private static string[] Messages(MermaidDocument document) =>
        [.. All<SequenceMessage>(document).Select(message => $"{message.From.Id}>{message.To.Id}:{message.Text}")];

    [Theory]
    [InlineData("participant A %% c\nA %% c->>B: hi %% c", new[] { "A %% c=A %% c", "B=B" }, new[] { "A %% c>B:hi %% c" })]
    [InlineData("#end;->>B: x\nparticipant #a;b", new[] { "#end;=#end;", "B=B", "#a;b=#a;b" }, new[] { "#end;>B:x" })]
    [InlineData("links A: {\"n\": \"u\"}\nlink C: L @ u\nparticipant B", new[] { "A=A", "C=C", "B=B" }, new string[0])]
    [InlineData("A->>B: 50% # c\n%B\nC->>D: x # c", new[] { "A=A", "B=B", "C=C", "D=D" }, new[] { "A>B:50%", "C>D:x" })]
    [InlineData("1->>2: x", new[] { "1=1", "2=2" }, new[] { "1>2:x" })]
    [InlineData("Alice->> \nBob: Hello", new[] { "Alice=Alice", "Bob=Bob" }, new[] { "Alice>Bob:Hello" })]
    [InlineData("participant Web Server as WS", new[] { "Web Server as WS=Web Server as WS" }, new string[0])]
    [InlineData("endpoint->>B: y", new[] { "endpoint=endpoint", "B=B" }, new[] { "endpoint>B:y" })]
    [InlineData("actor A@{ \"type\" : \"database\" } AS Orders", new[] { "A=Orders" }, new string[0])]
    public void Identifiers_FollowTheLexer(string body, string[] participants, string[] messages) {
        using MermaidDocument document = Parse("sequenceDiagram\n" + body);
        Assert.Equal(participants, Participants(document));
        Assert.Equal(messages, Messages(document));
    }

    [Fact]
    public void Directives_AreCutInsideAStatement() {
        const string source = "sequenceDiagram\npar%%{init: {}}%%ticipant A%%{init: {}}%%B\nAB->>C: hi %%{init: {}}%% there\nNote over A%%{init: {}}%%B: sty%%{init: {}}%%le";
        using MermaidDocument document = Parse(source);
        Assert.Equal(2, All<SequenceParticipant>(document).Count);
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.Equal("hi there", Assert.Single(scene.Links.ToArray()).Label);
        PixelScene pixels = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        string[] text = [.. pixels.Parts.Select(part => part.Text)];
        Assert.Contains("AB", text);
        Assert.Contains("hi there", text); // Drawn with its runs of spaces as one, as in Mermaid 13.
        Assert.Contains("style", text);
    }

    [Fact]
    public void SourceSpans_PointIntoTheSource() {
        const string source = "sequenceDiagram\r\n%% note\r\n  A%%{init: {}}%%->>#amp;B: caf\u00e9 #35; x\r\n";
        using MermaidDocument document = Parse(source);
        SequenceMessage message = Assert.Single(All<SequenceMessage>(document));
        Assert.Equal("->>", document.Text(message.OperatorSpan).ToString());
        Assert.Equal("#amp;B", message.To.Id.ToString());
        Assert.Equal("caf\u00e9 #35; x", message.Text.ToString());
        Assert.EndsWith("->>#amp;B: caf\u00e9 #35; x", message.Node.Text.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"A-|\B: x", SequenceArrowHead.FilledTop, SequenceLineStyle.Solid, false)]
    [InlineData("A--|/B: x", SequenceArrowHead.FilledBottom, SequenceLineStyle.Dotted, false)]
    [InlineData("A/|-B: x", SequenceArrowHead.FilledTop, SequenceLineStyle.Solid, true)]
    [InlineData(@"A\\--B: x", SequenceArrowHead.StickBottom, SequenceLineStyle.Dotted, true)]
    [InlineData("A//--B: x", SequenceArrowHead.StickTop, SequenceLineStyle.Dotted, true)]
    public void HalfArrows_RunFromTheFirstParticipant(string body, SequenceArrowHead head, SequenceLineStyle line, bool reverse) {
        using MermaidDocument document = Parse("sequenceDiagram\n" + body);
        SequenceMessage message = Assert.Single(All<SequenceMessage>(document));
        Assert.Equal(("A", "B"), (message.From.Id.ToString(), message.To.Id.ToString()));
        Assert.Equal((head, line, reverse), (message.Head, message.Line, message.IsReverse));
    }

    [Fact]
    public void Redeclaration_WithoutAliasKeepsKindAndLabel() {
        using MermaidDocument document = Parse("sequenceDiagram\nparticipant A as Alice\nactor A\nparticipant B\nactor B as Bob\nbox G\nparticipant C\nend\nparticipant C as See");
        Assert.Equal(["A=Alice", "B=Bob", "C=See"], Participants(document).Order());
        SequenceParticipant[] all = [.. All<SequenceParticipant>(document)];
        Assert.Equal(SequenceParticipantKind.Participant, all.Single(item => item.Id is "A").Kind);
        Assert.Equal(SequenceParticipantKind.Actor, all.Single(item => item.Id is "B").Kind);
        Assert.Equal(SyntaxKind.SequenceBox, all.Single(item => item.Id is "C").Node.Parent.Kind);
    }

    [Fact]
    public void ActivationAndDestroy_AddNoParticipant() {
        const string source = "sequenceDiagram\nactivate B\nactivate Z\ndestroy Z\nA->>Z: x\nA->>B: y\nactivate Q\ndestroy R";
        using MermaidDocument document = Parse(source);
        Assert.Equal(["A=A", "Z=Z", "B=B"], Participants(document));
        SequenceActivation[] activations = [.. All<SequenceActivation>(document)];
        Assert.True(activations[0].TryGetParticipant(out SequenceParticipant participant));
        Assert.Equal("B", participant.Id.ToString());
        Assert.False(activations[2].TryGetParticipant(out _));
        Assert.Equal("Q", activations[2].Id.ToString());
        List<SequenceDestroy> destroys = All<SequenceDestroy>(document);
        Assert.True(destroys[0].TryGetParticipant(out participant));
        Assert.Equal("Z", participant.Id.ToString());
        Assert.False(destroys[1].TryGetParticipant(out _));
        Assert.Equal("R", destroys[1].Id.ToString());
        Assert.Equal(2, MermaidDiagram.ArrangeText("sequenceDiagram\nactivate Q\nA->>Z: x\nA->>B: y")!.Links.Length);
        Assert.NotNull(MermaidDiagram.Arrange(source));
    }

    [Theory]
    [InlineData("accTitle:\n\nT\naccDescr{x}", "T", "x")]
    [InlineData("accDescr : D", null, "D")]
    public void Accessibility_FollowsTheLexer(string body, string? title, string description) {
        using MermaidDocument document = Parse("sequenceDiagram\n" + body);
        Assert.Equal(title, All<AccessibleTitle>(document) is [var item] ? item.Text.ToString() : null);
        Assert.Equal(description, Assert.Single(All<AccessibleDescription>(document)).Text.ToString());
    }

    [Fact]
    public void UnclosedDescription_TakesTheRestWithAWarning() {
        using MermaidDocument document = SceneParser.Parse("sequenceDiagram\naccDescr {\nA->>B: x");
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.UnclosedDescription), (diagnostic.Severity, diagnostic.Code));
        Assert.Equal("accDescr {", document.Text(diagnostic.Span).ToString());
        Assert.Equal("A->>B: x", Assert.Single(All<AccessibleDescription>(document)).Text.ToString());
    }

    [Fact]
    public void MetadataOnSeveralLines_IsABlockMapping() {
        using MermaidDocument document = Parse("sequenceDiagram\nparticipant A@{\ntype: actor # comment\nalias: Foo, Bar\n}");
        SequenceParticipant participant = Assert.Single(All<SequenceParticipant>(document));
        Assert.Equal(("Foo, Bar", SequenceParticipantKind.Actor), (participant.Label.ToString(), participant.Kind));
    }

    [Fact]
    public void Blocks_MayShareAKeywordPrefixAndHoldBoxes() {
        using MermaidDocument document = Parse("sequenceDiagram\nLOOP wrap: hello # c\nbox Aqua Team\nparticipant A\nend\nEND\npar_over x\nand y\nend");
        SequenceBlock[] blocks = [.. All<SequenceBlock>(document)];
        Assert.Equal(["hello", "x"], blocks.Select(block => block.Label.ToString()));
        Assert.Equal(SequenceBlockKind.Par, blocks[1].Kind);
        Assert.Equal(blocks[0].Node, Assert.Single(All<SequenceBox>(document)).Node.Parent);
    }

    [Theory]
    [InlineData("box G\nparticipant X\nA->>X: one\nX->>A: two", "A->>X: one", new[] { "A>X:one", "X>A:two" })]
    [InlineData("box G\nparticipant X\nA->>X: one\nend\nX->>A: two", "A->>X: one", new[] { "A>X:one", "X>A:two" })]
    [InlineData("box G\nparticipant X\nloop q\nA->>X: one\nend\nend\nX->>A: two", "loop q", new[] { "A>X:one", "X>A:two" })]
    public void BoxWithoutEnd_ClosesAtTheNextLine(string body, string line, string[] messages) {
        using MermaidDocument document = SceneParser.Parse("sequenceDiagram\n" + body);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.InvalidBox, line), (diagnostic.Code, document.Text(diagnostic.Span).ToString()));
        Assert.Equal(messages, Messages(document));
        Assert.Equal("box G\nparticipant X", Assert.Single(All<SequenceBox>(document)).Node.Text.ToString());
        Assert.Equal(SyntaxKind.SequenceBox, All<SequenceParticipant>(document).Single(item => item.Id is "X").Node.Parent.Kind);
    }

    [Fact]
    public void BoxWithoutEnd_KeepsTheBranchesOfItsBlock() {
        using MermaidDocument document = SceneParser.Parse("sequenceDiagram\nalt a\nbox B\nparticipant X\nelse\nA->>B: x\nend");
        Assert.Equal(["A>B:x"], Messages(document));
        Assert.Equal(Assert.Single(All<SequenceBranch>(document)).Node, Assert.Single(All<SequenceMessage>(document)).Node.Parent);
        // As in Mermaid, the only `end` belongs to the box.
        Assert.Equal([DiagnosticCode.InvalidBox, DiagnosticCode.UnclosedBlock], document.Diagnostics.ToArray().Select(item => item.Code));
    }

    [Theory]
    [InlineData("participant A@{\"type\"\nB->>C: x\nparticipant D@{\"type\":\"actor\"}\nA->>E: y", "\"type\"")]
    [InlineData("participant A@{\n\"type\": \"actor\",\n\"alias\": \"Z\"\n}\nA->>E: y", ",")]
    [InlineData("participant A@{ type: [ }\nA->>E: y", "}")]
    [InlineData("participant A@{\ntype: actor\nfoo\n}\nA->>E: y", "foo")]
    public void InvalidSettings_ReportOnceAndKeepTheParticipant(string body, string text) {
        using MermaidDocument document = SceneParser.Parse("sequenceDiagram\n" + body);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        // Mermaid 13 reports invalid settings at their `@`; the span runs to what is invalid.
        Assert.Equal(DiagnosticCode.InvalidParticipant, diagnostic.Code);
        Assert.StartsWith("@{", document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
        Assert.EndsWith(text, document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
        Assert.Equal(["A=A", "E=E"], Participants(document));
        Assert.Equal(["A>E:y"], Messages(document));
    }

    [Theory]
    [InlineData("create destroy C as L\nA->>C: x")]
    [InlineData("create destroy C@{\"type\":\"actor\"}\nA->>C: x")]
    public void CreateDestroy_TakesTheIdAlone(string body) {
        using MermaidDocument document = SceneParser.Parse("sequenceDiagram\n" + body);
        Assert.Equal(DiagnosticCode.InvalidIdentifier, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Equal(["A>C:x"], Messages(document));
    }

    [Fact]
    public void CutIds_AreFoundByTheirText() {
        using MermaidDocument document = Parse("sequenceDiagram\nA%%{a}%%B->>C: x\nAB->>C: y\nA%%{b}%%B->>C: z\nactivate A%%{c}%%B\nactivate Q");
        Assert.Equal(2, All<SequenceParticipant>(document).Count);
        SequenceDiagram diagram = Assert.Single(All<SequenceDiagram>(document));
        Assert.True(diagram.TryFindParticipant("AB", out SequenceParticipant participant));
        Assert.Equal("A%%{a}%%B", participant.Id.ToString());
        Assert.False(diagram.TryFindParticipant("Q", out _));
        Assert.True(All<SequenceActivation>(document)[0].TryGetParticipant(out SequenceParticipant active));
        Assert.Equal(participant.Node, active.Node);
    }

    [Fact]
    public void CommentLineInsideAnId_IsNoPartOfIt() {
        using MermaidDocument document = Parse("sequenceDiagram\nA\u2028%% c\nB->>C: x\nA\u2028%% d\nB->>C: y");
        Assert.Equal(2, All<SequenceParticipant>(document).Count);
        List<SequenceMessage> messages = All<SequenceMessage>(document);
        Assert.Equal(messages[0].From.Node, messages[1].From.Node);
    }

    [Theory]
    [InlineData("autonumber 1 \n%% c\n2\nA->>B: x", 1, 2)]
    [InlineData("autonumber \n5 \n\n6\nA->>B: x", 5, 6)]
    public void Autonumber_ContinuesBehindATrailingBlank(string body, int start, int step) {
        using MermaidDocument document = Parse("sequenceDiagram\n" + body);
        SequenceAutonumber number = Assert.Single(All<SequenceAutonumber>(document));
        Assert.Equal((start, step), (number.Start, number.Step));
        Assert.Equal(["A>B:x"], Messages(document));
    }

    [Theory]
    [InlineData("A->>B: x\ndeactivate A")]
    [InlineData("A-->>-B: x")]
    public void InactiveParticipant_IsReportedOnce(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\n" + body);
        Assert.Null(OrNull.Arrange(document));
        Assert.False(SequenceTextLayout.Arrange(document, 80, out _));
        Assert.Equal(DiagnosticCode.InactiveParticipant, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData("box re%%{a}%%d wr%%{a}%%ap: Team\nparticipant A\nend", "box red wrap: Team\nparticipant A\nend")]
    [InlineData("rect rgb(0,%%{a}%%255,0)\nA->>B: x\nend", "rect rgb(0,255,0)\nA->>B: x\nend")]
    public void Directives_AreCutFromBoxColoursAndPrefixes(string cut, string plain) {
        static string Draw(string body) {
            return SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange("sequenceDiagram\n" + body)), new RasterOptions());
        }

        Assert.Equal(Draw(plain), Draw(cut));
    }

    [Fact]
    public void Autonumber_TakesTwoDecimals() {
        using MermaidDocument document = Parse("sequenceDiagram\nautonumber 10.1 .01\nA->>B: x");
        Assert.Equal(["10.1. x"], MermaidDiagram.ArrangeText("sequenceDiagram\nautonumber 10.1 .01\nA->>B: x")!.Links.ToArray().Select(link => link.Label));
    }
}
