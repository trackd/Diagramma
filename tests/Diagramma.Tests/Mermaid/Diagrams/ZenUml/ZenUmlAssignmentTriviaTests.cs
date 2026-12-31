using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlAssignmentTriviaTests {
    [Theory]
    [InlineData("")]
    [InlineData("readonly /* modifier */ ")]
    public void TypedAssignmentComments_PreserveTypeTargetCallOwnershipAndOriginalRanges(string modifier) {
        string assignment = modifier + "Type /* type */ result /* before equals */ = await Api.read() {Store.load()}";
        string source = "zenuml\r\nClient.run(){" + assignment + "}\r\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int assigned = 0;
        int nested = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.To.Name.SequenceEqual("Api")) {
                assigned++;
                Assert.Equal("Client", statement.From.Name.ToString());
                Assert.Equal("Type", document.Text(statement.AssigneeTypeSpan).ToString());
                Assert.Equal("result", document.Text(statement.AssigneeSpan).ToString());
                Assert.Equal(source.IndexOf("Type", StringComparison.Ordinal), statement.AssigneeTypeSpan.Start);
                Assert.Equal(source.IndexOf("result", StringComparison.Ordinal), statement.AssigneeSpan.Start);
                Assert.Equal(assignment, document.Text(statement.Node.Span).ToString());
            }
            if (statement.To.Name.SequenceEqual("Store")) {
                nested++;
                Assert.Equal("Api", statement.From.Name.ToString());
                Assert.Equal("Store.load()", document.Text(statement.Node.Span).ToString());
            }
        }
        Assert.Equal(1, assigned);
        Assert.Equal(1, nested);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlAssignmentTriviaAllocationTests {
    [Fact]
    public void WarmedTypedAssignmentTrivia_AllocatesNoTokensOrTypeStrings() {
        const string source = "zenuml\nClient.run(){readonly /* modifier */ Type /* type */ result /* before equals */ = Api.read(){Store.load()}}";
        using var context = new MermaidParserContext();
        int assignments = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors)
                throw new InvalidOperationException("The commented typed assignment must parse.");
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
                if (!statement.AssigneeTypeSpan.IsEmpty)
                    assignments++;
            }
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(assignments > 0);
    }
}
