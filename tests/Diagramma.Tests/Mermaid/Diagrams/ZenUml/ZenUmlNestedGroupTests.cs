using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>Groups cannot nest: Mermaid 13.0.0 shows the inner group beside the outer one. The expectations are its models.</summary>
[Collection(SerialAllocations.Name)]
public sealed class ZenUmlNestedGroupTests {
    [Theory]
    [InlineData("group Outer { A\ngroup Inner { B }\nC }", "Outer[A] Inner[B]", "A@Outer B@Inner C@")]
    [InlineData("group Outer { group Inner { Api } Store }", "Inner[Api]", "Api@Inner Store@")]
    [InlineData("group Outer { A; group X { B } group Y { C } D }", "Outer[A] X[B] Y[C]", "A@Outer B@X C@Y D@")]
    [InlineData("group Outer { A; group X { B; group Y { C } D } E }", "Outer[A] X[B] Y[C]", "A@Outer B@X C@Y D@ E@")]
    [InlineData("group Outer { A; group Inner { B }", "Outer[A] Inner[B]", "A@Outer B@Inner")]
    public void InnerGroup_IsShownBesideTheOuterOne(string body, string groups, string members) {
        using var parser = new MermaidParserContext();
        string source = "zenuml\n" + body;
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Diagnostic[] nested = document.Diagnostics.ToArray().Where(item => item.Code == DiagnosticCode.ZenUmlNestedGroup).ToArray();
        Assert.NotEmpty(nested);
        Assert.All(nested, item => {
            Assert.Equal(DiagnosticSeverity.Warning, item.Severity);
            Assert.Equal("group", document.Text(item.Span).ToString());
            Assert.Contains("cannot nest", item.Message, StringComparison.Ordinal);
        });
        var foundGroups = new List<string>();
        foreach (ZenUmlGroup group in document.Descendants<ZenUmlGroup>()) {
            var names = new List<string>();
            foreach (ZenUmlParticipant participant in group.Node.Children<ZenUmlParticipant>())
                names.Add(participant.GetNameText());
            foundGroups.Add(group.GetLabelText() + "[" + string.Join(',', names) + "]");
            Assert.StartsWith("group", group.Node.Text.ToString(), StringComparison.Ordinal);
        }
        Assert.Equal(groups, string.Join(' ', foundGroups));
        var foundMembers = new List<string>();
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                foundMembers.Add(participant.GetNameText() + "@" + (participant.Group.Node.IsDefault ? "" : participant.Group.GetLabelText()));
        }

        Assert.Equal(members, string.Join(' ', foundMembers));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(foundGroups.Count, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
    }

    [Fact]
    public void FollowingMessages_AreKept() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\ngroup Outer { group Inner { Api } Store }\nApi->Store: Read", ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int messages = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            messages++;
            Assert.Equal("Api", statement.From.GetNameText());
            Assert.Equal("Store", statement.To.GetNameText());
        }
        Assert.Equal(1, messages);
    }

    [Theory]
    [InlineData("group Outer { group Inner A }")]
    [InlineData("group Outer { group Inner { B } C.run() }")]
    [InlineData("group Outer { group Inner { B } return x }")]
    public void OtherStatementsInsideAGroup_KeepTheirErrors(string body) {
        using var parser = new MermaidParserContext();
        Assert.True(parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance).HasErrors);
    }

    [Fact]
    public void NestedGroups_ReparseWithoutAllocating() {
        const string source = "zenuml\ngroup Outer { group Inner { Api } Store }\nApi->Store: Read";
        using var parser = new MermaidParserContext();
        void Parse() {
            if (parser.ParseReused(source, ZenUmlParser.Instance).HasErrors)
                throw new InvalidOperationException("Nested groups no longer parse.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
