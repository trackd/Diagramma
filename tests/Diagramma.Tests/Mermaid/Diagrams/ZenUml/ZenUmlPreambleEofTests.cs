using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlPreambleEofTests {
    [Theory]
    [InlineData("%%{init:{'zenuml':{'actorMargin':40}}}%%", false)]
    [InlineData("%%{unfinished", false)]
    [InlineData("%%{Api.read=()}#catch(error){Store>load()}finally{End.read()}", false)]
    [InlineData("accTitle: Caption", false)]
    [InlineData("accDescr: Caption", false)]
    [InlineData("accDescr{Caption}", false)]
    [InlineData("accTitle: Caption\r", false)]
    [InlineData("accDescr{unfinished", true)]
    public void BodyPreambleAtEof_ReportsLocatedDiagnosticsWithoutReadingPastTheSource(string body, bool errors) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(errors, document.HasErrors);
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>()) {
            Assert.InRange(node.Span.Start, 0, source.Length);
            Assert.InRange(node.Span.End, node.Span.Start, source.Length);
        }
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            Assert.InRange(diagnostic.Span.Start, 0, source.Length);
            Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length);
        }
        Assert.False(context.ParseReused("zenuml\nA->B: Read", ZenUmlParser.Instance).HasErrors);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlPreambleEofAllocationTests {
    [Theory]
    [InlineData("%%{unfinished", false)]
    [InlineData("accTitle: Caption", false)]
    public void WarmedBodyPreambleAtEof_PreservesRangesWithoutAllocating(string body, bool errors) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        int parses = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors != errors)
                throw new InvalidOperationException("EOF recovery changed its diagnostic result.");
            foreach (Diagnostic diagnostic in document.Diagnostics) {
                if (diagnostic.Span.Start < 0 || diagnostic.Span.End > source.Length)
                    throw new InvalidOperationException("EOF diagnostics must reference the original source.");
            }

            parses++;
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(parses > 0);
    }
}
