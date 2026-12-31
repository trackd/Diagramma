using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Tests.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Parsing;

public sealed class PreambleDirectiveCandidateTests {
    public static TheoryData<string, string, string> Payloads() {
        var result = new TheoryData<string, string, string>();
        foreach (string head in new[] { "Api.read", "new Entry", "if" }) {
            foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
                foreach (string prefix in new[] { "; literal", "é literal" })
                    result.Add(head, newline, prefix);
            }
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(Payloads))]
    public void LiteralPercentBraceComments_KeepBalancedPayloadsNestedCallsAndFollowingNotes(string head, string newline, string prefix) {
        string payload = "first %%{" + prefix + " )" + newline + ", second";
        string source = "zenuml" + newline + "// Before" + newline + head + "(" + payload + "){Store.load()}"
            + newline + "// After" + newline + "End.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        List<ZenUmlStatement> statements = All<ZenUmlStatement>(document);
        Assert.Equal(3, statements.Count);
        ZenUmlStatement outer = statements[0];
        Assert.Equal(payload, document.Text(head == "if" ? outer.LabelSpan : outer.ArgumentsSpan).ToString());
        Assert.Equal(head + "(" + payload + "){Store.load()}", outer.Node.Text.ToString());
        Assert.Equal("Before", outer.GetCommentText());
        ZenUmlStatement nested = Assert.Single(statements, item => item.Kind == ZenUmlStatementKind.Sync && item.To.GetNameText() == "Store");
        Assert.Equal("Store.load()", nested.Node.Text.ToString());
        Assert.Equal(string.Empty, nested.GetCommentText());
        if (head == "if")
            Assert.True(nested.From.Node.IsDefault);
        else
            Assert.Equal(head == "Api.read" ? "Api" : "Entry", nested.From.GetNameText());
        ZenUmlStatement following = Assert.Single(statements, item => item.Kind == ZenUmlStatementKind.Sync && item.To.GetNameText() == "End");
        Assert.Equal("After", following.GetCommentText());
        Assert.Equal("End.read()", following.Node.Text.ToString());
        Assert.Empty(All<Directive>(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    public static TheoryData<string, bool> BodyComments() {
        var result = new TheoryData<string, bool>();
        foreach (string prefix in new[] { "é literal", "-literal", ";init: {}", "}literal", "// literal", "(literal", "{literal", "?literal", ":literal", "", "   " }) {
            foreach (bool closed in new[] { false, true })
                result.Add(prefix, closed);
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(BodyComments))]
    public void LiteralBraceComments_InZenUmlBodiesDoNotBecomeConfigurationRows(string prefix, bool closed) {
        string source = "zenuml\n%%{" + prefix + (closed ? "}%%" : " )") + "\nA->B: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Empty(All<Directive>(document));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.All(scene.Parts, part => {
            Assert.True(part.SourceSpan.HasValue);
            Assert.InRange(part.SourceSpan.Value.End, 0, source.Length);
        });
    }

    [Fact]
    public void LiteralComment_AfterConfiguredContextReuseDoesNotBecomeAThemeDirective() {
        const string body = "zenuml\nA->B: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'theme':'dark'}}%%\n" + body);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        document = context.ParseReused("zenuml\n%%{;init:{theme:'dark'}}%%\nA->B: Read");
        Assert.False(document.HasErrors);
        Assert.Empty(All<Directive>(document));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        PixelScene plain = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body));
        Assert.Equal(SvgEncoder.EncodeToString(plain, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        List<T> result = [];
        foreach (T item in document.Descendants<T>())
            result.Add(item);
        return result;
    }
}

[Collection(SerialAllocations.Name)]
public sealed class PreambleDirectiveCandidateAllocationTests {
    [Theory]
    [InlineData("Api.read")]
    [InlineData("new Entry")]
    [InlineData("if")]
    public void LiteralPercentBraceComments_ReparseWithoutTokenOrDirectiveAllocations(string head) {
        string source = "%% literal preamble\nzenuml\n" + head + "(first %%{; literal )\n, second){Store.load()}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
    }
}
