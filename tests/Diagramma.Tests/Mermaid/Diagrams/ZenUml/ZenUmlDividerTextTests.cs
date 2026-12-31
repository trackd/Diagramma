using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlDividerTextTests {
    [Theory]
    [InlineData("Review \"request")]
    [InlineData("Don't lose the calls")]
    [InlineData("Read; then write")]
    [InlineData("result // explanation")]
    [InlineData("result %% explanation")]
    [InlineData("Step == divider value")]
    public void OpaqueDividerCaption_PreservesPunctuationAndOriginalLineWithoutCapturingFollowingCalls(string label) {
        string line = "== " + label + " == ";
        string source = "zenuml\r\n" + line + "\r\nApi.read()\r\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int dividers = 0, calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Divider) {
                dividers++;
                Assert.Equal(label, document.Text(statement.LabelSpan).ToString());
                Assert.Equal(source.IndexOf(label, StringComparison.Ordinal), statement.LabelSpan.Start);
                Assert.Equal(line, document.Text(statement.Node.Span).ToString());
            }
            else {
                calls++;
                Assert.True(statement.To.Name.SequenceEqual("Api") || statement.To.Name.SequenceEqual("End"));
                Assert.Equal(SyntaxKind.ZenUmlDiagram, statement.Node.Parent.Kind);
            }
        }
        Assert.Equal(1, dividers);
        Assert.Equal(2, calls);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Text == label);
    }

    [Fact]
    public void MidlineDoubleEquals_DoesNotBecomeAnUnintendedDividerStatement() {
        const string source = "zenuml\nApi.read(); == Not a divider ==\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            Assert.NotEqual(ZenUmlStatementKind.Divider, statement.Kind);
            calls++;
        }
        Assert.Equal(2, calls);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlDividerTextAllocationTests {
    [Fact]
    public void WarmedOpaqueDividerReads_AllocateNoTokenOrCaptionStrings() {
        const string source = "zenuml\n== Review \"request; keep // and %% text ==\nApi.read()\nEnd.read()";
        using var context = new MermaidParserContext();
        int length = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors)
                throw new InvalidOperationException("Divider punctuation is opaque text.");
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
                length += statement.LabelSpan.Length;
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(length > 0);
    }
}
