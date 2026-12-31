using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>Several declarations, or a declaration and a statement, on one line. The expectations are Mermaid 13.0.0's models.</summary>
[Collection(SerialAllocations.Name)]
public sealed class ZenUmlSharedLineTests {
    private static List<string> Participants(MermaidDocument document) {
        var result = new List<string>();
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                result.Add(participant.GetNameText() + "|" + participant.GetLabelText() + "|" + participant.Kind + "|" + participant.IsExplicit);
        }

        return result;
    }

    [Theory]
    [InlineData("A B C", "A|A|Participant|True", "B|B|Participant|True", "C|C|Participant|True")]
    [InlineData("@Actor A @Database B <<svc>> C", "A|A|Actor|True", "B|B|Database|True", "C|C|Participant|True")]
    [InlineData("A as X Y", "A|X|Participant|True", "Y|Y|Participant|True")]
    [InlineData("A as \"X Y\" Z", "A|X Y|Participant|True", "Z|Z|Participant|True")]
    [InlineData("A 1e3", "A|A|Participant|True", "1e3|1e3|Participant|True")]
    [InlineData("import X from \"module\"", "import|import|Participant|True", "X|X|Participant|True", "from|from|Participant|True", "module|module|Participant|True")]
    public void Names_AreDeclaredInSourceOrder(string body, params string[] expected) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(expected, Participants(document));
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            Assert.Fail("A list of names holds no messages.");
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void Styles_StayWithTheNameBeforeThem() {
        const string source = "zenuml\nA #fff B 120 C";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        var styles = new List<string>();
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>())
            styles.Add(participant.Node.Text.ToString() + "|" + document.Text(participant.ColorSpan).ToString() + "|" + participant.Width);
        Assert.Equal(["A #fff|#fff|", "B 120||120", "C||"], styles);
    }

    [Fact]
    public void GroupMembers_ShareALine() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\ngroup Backend { API DB }\nWeb->API.call()", ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        var members = new List<string>();
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsDeclaration)
                members.Add(participant.GetNameText() + "@" + participant.Group.GetLabelText());
        }

        Assert.Equal(["API@Backend", "DB@Backend"], members);
    }

    [Theory]
    // Only bare words can be a type, so Mermaid reads a quoted word or a leading `let` as a declaration.
    [InlineData("\"Read result\" value = Api.read()", "Read result", "", "value")]
    [InlineData("Record \"the value\" = Api.read()", "Record", "", "the value")]
    [InlineData("let Record value = Api.read()", "let", "Record", "value")]
    [InlineData("Record value = Api.read()", null, "Record", "value")]
    public void WordsBeforeAnAssignment_FollowTheGrammar(string body, string? declared, string type, string assignee) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        string[] api = ["Api|Api|Participant|False"];
        Assert.Equal(declared is null ? api : [declared + "|" + declared + "|Participant|True", .. api], Participants(document));
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.Equal("Api", statement.To.GetNameText());
            Assert.Equal("read", statement.GetMethodText());
            Assert.Equal(type, statement.GetAssigneeTypeText());
            Assert.Equal(assignee, statement.GetAssigneeText());
        }
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData("await run", "")]
    [InlineData("value = run", "value")]
    [InlineData("value = await run", "value")]
    [InlineData("const value = run", "value")]
    public void BareRightHandSide_IsASelfCall(string body, string assignee) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\nOwner.go() {" + body + "}", ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(["Owner|Owner|Participant|False"], Participants(document));
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.GetMethodText() != "run")
                continue;
            calls++;
            Assert.Equal(ZenUmlStatementKind.Sync, statement.Kind);
            Assert.Equal("Owner", statement.From.GetNameText());
            Assert.Equal("Owner", statement.To.GetNameText());
            Assert.Equal(assignee, statement.GetAssigneeText());
            Assert.Equal(body, statement.Node.Text.ToString());
        }
        Assert.Equal(1, calls);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Theory]
    [InlineData("A ) B")]
    [InlineData("A if")]
    [InlineData("A \"open")]
    [InlineData("value = run other")]
    [InlineData("await run {}")]
    [InlineData("@Actor A {}")]
    public void StrayTokens_KeepTheirErrors(string body) {
        using var parser = new MermaidParserContext();
        Assert.True(parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance).HasErrors);
    }

    [Fact]
    public void SharedLines_ReparseWithoutAllocating() {
        const string source = "zenuml\n@Actor A B as X C #fff\nlet Record value = B.read()\nawait run";
        using var parser = new MermaidParserContext();
        void Parse() {
            if (parser.ParseReused(source, ZenUmlParser.Instance).HasErrors)
                throw new InvalidOperationException("The shared line no longer parses.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
