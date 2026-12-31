using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary><c>Api.one().two()</c> is one call named by the whole chain, as in Mermaid 13.0.0.</summary>
[Collection(SerialAllocations.Name)]
public sealed class ZenUmlCallChainTests {
    [Theory]
    [InlineData("Api.one().two()", "one().two", "", "one().two()")]
    [InlineData("Api.one( a ).two.three( b )", "one(a).two.three", "b", "one(a).two.three(b)")]
    [InlineData("Api.\"first call\"(\"x)\").if()", "first call(\"x)\").if", "", "first call(\"x)\").if()")]
    [InlineData("Api . one(f(1).g) . /* note */ two()", "one(f(1).g).two", "", "one(f(1).g).two()")]
    [InlineData("Api.[rocket]go().[star]stop()", "[rocket]go().[star]stop", "", null)]
    public void Chain_IsOneCallWithTheWholeName(string body, string method, string arguments, string? drawn) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body + " { Store.load() }", ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        var calls = new List<ZenUmlStatement>();
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            calls.Add(statement);
        Assert.Equal(2, calls.Count);
        Assert.Equal("Api", calls[0].To.GetNameText());
        Assert.Equal(method, calls[0].GetMethodText());
        Assert.Equal(arguments, calls[0].Arguments.ToString());
        Assert.Equal(body + " { Store.load() }", calls[0].Node.Text.ToString());
        Assert.Equal("Api", calls[1].From.GetNameText());
        Assert.Equal("Store", calls[1].To.GetNameText());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        if (drawn is not null)
            Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == drawn);
    }

    [Fact]
    public void AssignedChainFromASender_KeepsItsEnds() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\nRecord value = Client->Api.one(a).two(b)\nEnd.read()", ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        var found = new List<string>();
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            found.Add((statement.From.Node.IsDefault ? "" : statement.From.GetNameText()) + ">" + statement.To.GetNameText() + " "
                + statement.GetAssigneeTypeText() + " " + statement.GetAssigneeText() + " " + statement.GetMethodText());
        }

        Assert.Equal(["Client>Api Record value one(a).two", ">End   read"], found);
    }

    [Theory]
    [InlineData("Api.one().()")]
    [InlineData("Api.one().\nStore.run()")]
    [InlineData("run().next()")]
    [InlineData("new Api().one()")]
    public void OtherDots_KeepTheirErrors(string body) {
        using var parser = new MermaidParserContext();
        Assert.True(parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance).HasErrors);
    }

    [Fact]
    public void ChainLabel_StaysInsideTheLabelLimit() {
        using var parser = new MermaidParserContext();
        const string source = "zenuml\nApi.one(a).two(b)";
        Assert.NotNull(MermaidDiagram.Arrange(parser.ParseReused(source, ZenUmlParser.Instance), new PixelLayoutOptions { MaxLabelLength = 13 }));
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 12 }));
        Assert.Equal(DiagnosticCode.TextTooLong, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void Chain_ReparsesWithoutAllocating() {
        const string source = "zenuml\nApi.one(a).two(b).three()\nApi.one().two()";
        using var parser = new MermaidParserContext();
        void Parse() {
            if (parser.ParseReused(source, ZenUmlParser.Instance).HasErrors)
                throw new InvalidOperationException("The chain no longer parses.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
