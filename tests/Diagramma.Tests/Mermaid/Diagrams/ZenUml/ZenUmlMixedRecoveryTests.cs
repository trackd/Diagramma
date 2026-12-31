using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlMixedRecoveryTests {
    [Fact]
    public void MultipleLexerErrors_ReplayOnceAfterAnUnclosedConstructor() {
        const string source = "zenuml\nnew Entry(value\n\"first\n\"second\nEnd.read()";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Diagnostic[] strings = document.Diagnostics.ToArray().Where(diagnostic => diagnostic.Code == DiagnosticCode.UnterminatedString).ToArray();
        Assert.Equal(2, strings.Length);
        Assert.Equal(new SourceSpan(source.IndexOf("\"first", StringComparison.Ordinal), 6), strings[0].Span);
        Assert.Equal(new SourceSpan(source.IndexOf("\"second", StringComparison.Ordinal), 7), strings[1].Span);
        int recovered = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.To.GetNameText() == "End")
                recovered++;
        }

        Assert.Equal(1, recovered);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void MixedStringErrors_RetainFollowingCallsAndUniqueOriginalDiagnostics(bool firstLine, bool nested) {
        foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
            string source = "zenuml" + newline + (nested ? "Owner.run(){" : "")
                + "Api.read(" + (firstLine ? "\"broken" : "value" + newline + "\"broken")
                + newline + "// Retained" + newline + "End.read()" + (nested ? "}" + newline + "After.read()" : "");
            using var parser = new MermaidParserContext();
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            Assert.True(document.HasErrors);
            Diagnostic[] diagnostics = document.Diagnostics.ToArray();
            Assert.Equal(2, diagnostics.Length);
            Diagnostic quoted = Assert.Single(diagnostics, diagnostic => diagnostic.Code == DiagnosticCode.UnterminatedString);
            Assert.Equal(new SourceSpan(source.IndexOf('"'), 7), quoted.Span);
            Diagnostic arguments = Assert.Single(diagnostics, diagnostic => diagnostic.Code == DiagnosticCode.UnbalancedBracket);
            Assert.Equal(new SourceSpan(source.IndexOf("Api.read(", StringComparison.Ordinal) + 8, 1), arguments.Span);
            int end = 0, after = 0;
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
                if (statement.To.GetNameText() == "End") {
                    end++;
                    Assert.Equal("End.read()", statement.Node.Text.ToString());
                    Assert.Equal("// Retained", document.Text(statement.CommentSpan).ToString());
                    if (nested)
                        Assert.Equal("Owner", statement.From.GetNameText());
                    else
                        Assert.True(statement.From.Node.IsDefault);
                }
                if (statement.To.GetNameText() == "After") {
                    after++;
                    Assert.True(statement.From.Node.IsDefault);
                }
            }
            Assert.Equal(1, end);
            Assert.Equal(nested ? 1 : 0, after);
            Assert.True(document.SourceText.SequenceEqual(source));
        }
    }

    [Fact]
    public void ReplayedDiagnostics_DoNotRemoveAnEarlierError() {
        const string source = "zenuml\n)\nApi.read(value\n\"broken\nEnd.read()";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Span.Start == 7 && diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnterminatedString);
        bool found = false;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            found |= statement.To.GetNameText() == "End";
        Assert.True(found);
    }

    [Fact]
    public void MixedRecovery_ReusesDiagnosticAndSyntaxStorage() {
        const string source = "zenuml\nOwner.run(){Api.read(value\r\n\"broken\r\nEnd.read()}\r\nAfter.read()";
        using var parser = new MermaidParserContext();
        void Parse() {
            MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
            if (!document.HasErrors || document.Diagnostics.Length != 2)
                throw new InvalidOperationException("Mixed recovery changed its diagnostics.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
