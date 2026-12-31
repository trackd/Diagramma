using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlExpressionTextTests {
    [Fact]
    public void ReturnQuotedValue_OmitsItsQuotesAndExcludesTrailingTrivia() {
        const string content = "done; } value", value = "\"" + content + "\"";
        const string source = "zenuml\nClient.run(){Api.read(){return " + value + " /* explanation */; Store.load()}\nEnd.read()}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        ZenUmlStatement statement = Find(document, ZenUmlStatementKind.Return);
        Assert.Equal(content, document.Text(statement.LabelSpan).ToString());
        Assert.Equal(source.IndexOf(content, StringComparison.Ordinal), statement.LabelSpan.Start);
        Assert.Equal("return " + value, document.Text(statement.Node.Span).ToString());
        Assert.Equal("Api", statement.From.Name.ToString());
        Assert.Equal("Client", statement.To.Name.ToString());
        foreach (ZenUmlStatement call in document.Descendants<ZenUmlStatement>()) {
            if (call.Kind == ZenUmlStatementKind.Sync && call.To.Name.SequenceEqual("Store"))
                Assert.Equal("Api", call.From.Name.ToString());
        }
    }

    [Theory]
    [InlineData("// explanation", "explanation")]
    [InlineData("%% explanation", "")]
    public void TrailingComments_DoNotBecomePartOfTheReturnValue(string comment, string followingNote) {
        string source = "zenuml\nApi.read(){return result " + comment + "\r\nStore.load()}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        ZenUmlStatement statement = Find(document, ZenUmlStatementKind.Return);
        Assert.Equal("result", document.Text(statement.LabelSpan).ToString());
        Assert.Equal("return result", document.Text(statement.Node.Span).ToString());
        int following = 0;
        foreach (ZenUmlStatement call in document.Descendants<ZenUmlStatement>()) {
            if (call.Kind == ZenUmlStatementKind.Sync && call.To.Name.SequenceEqual("Store")) {
                following++;
                Assert.Equal(followingNote, call.GetCommentText());
                Assert.Equal("Api", call.From.Name.ToString());
            }
        }

        Assert.Equal(1, following);
    }

    [Theory]
    [InlineData("return   // explanation", ZenUmlStatementKind.Return, "return")]
    [InlineData("ref(\"\",Api,Store)   // explanation", ZenUmlStatementKind.Reference, "ref(\"\",Api,Store)")]
    public void EmptyExpressions_KeepTheirOwnerRangeOutOfTrailingTrivia(string body, ZenUmlStatementKind kind, string expected) {
        string source = "zenuml\n" + body + "\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        ZenUmlStatement statement = Find(document, kind);
        Assert.True(statement.LabelSpan.IsEmpty);
        Assert.Equal(expected, document.Text(statement.Node.Span).ToString());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void ParenthesizedMultilineReturn_PreservesValueRangeAndFollowingCallScope(string newline) {
        string value = "format(" + newline + " value," + newline + " \"safe; }\"" + newline + ")";
        string source = "zenuml\nApi.run(){return " + value + "\nStore.load()}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        ZenUmlStatement statement = Find(document, ZenUmlStatementKind.Return);
        Assert.Equal(value, document.Text(statement.LabelSpan).ToString());
        Assert.Equal(source.IndexOf(value, StringComparison.Ordinal), statement.LabelSpan.Start);
        Assert.Equal("return " + value, document.Text(statement.Node.Span).ToString());
        int following = 0;
        foreach (ZenUmlStatement call in document.Descendants<ZenUmlStatement>()) {
            if (call.Kind == ZenUmlStatementKind.Sync && call.To.Name.SequenceEqual("Store")) {
                following++;
                Assert.Equal("Api", call.From.Name.ToString());
            }
        }

        Assert.Equal(1, following);
    }

    [Theory]
    [InlineData("Review \"pending", true)]
    [InlineData("\"pending", true)]
    public void ReferencePlainTextAndInitialQuotedLabels_RetainTheirDistinctStringRules(string label, bool errors) {
        string source = "zenuml\nref(Api,Store) " + label + "\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(errors, document.HasErrors);
        ZenUmlStatement statement = Find(document, ZenUmlStatementKind.Reference);
        Assert.Equal("Api", statement.GetLabelText());
        int following = 0;
        foreach (ZenUmlStatement call in document.Descendants<ZenUmlStatement>()) {
            if (call.Kind == ZenUmlStatementKind.Sync && !call.To.Node.IsDefault && call.To.Name.SequenceEqual("End"))
                following++;
        }

        Assert.Equal(1, following);
    }

    [Fact]
    public void ColonText_RetainsBalancedPayloadAndTheEnclosingBlockBoundary() {
        const string value = "summary: {ready: true}";
        const string source = "zenuml\nApi.read(){return " + value + "}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        ZenUmlStatement statement = Find(document, ZenUmlStatementKind.Return);
        Assert.Equal(value, document.Text(statement.LabelSpan).ToString());
        Assert.Equal("return " + value, document.Text(statement.Node.Span).ToString());
    }

    private static ZenUmlStatement Find(MermaidDocument document, ZenUmlStatementKind kind) {
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == kind)
                return statement;
        }

        Assert.Fail("The expected statement was not retained.");
        return default;
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlExpressionTextAllocationTests {
    [Theory]
    [InlineData("zenuml\nApi.run(){return format(\n value,\n \"safe; }\"\n)\nStore.load()}\nEnd.read()")]
    [InlineData("zenuml\nref(\"Review pending\",Api,Store)\nEnd.read()")]
    [InlineData("zenuml\nApi.read(){return summary: {ready: true}}\nEnd.read()")]
    public void WarmedExpressionCursorReads_AllocateNoTokenOrValueStrings(string source) {
        using var context = new MermaidParserContext();
        int length = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors)
                throw new InvalidOperationException("Expression text must retain its scope and delimiters.");
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
                length += statement.LabelSpan.Length;
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(length > 0);
    }
}
