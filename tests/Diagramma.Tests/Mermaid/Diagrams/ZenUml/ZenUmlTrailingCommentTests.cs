using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlTrailingCommentTests {
    public static TheoryData<string> Prefixes => new() {
        "zenuml\nClient->Api: Read",
        "zenuml\nApi.read(){Store.load()}",
        "zenuml\nApi as \"Public API\"",
    };

    [Theory]
    [MemberData(nameof(Prefixes))]
    public void UnfinishedTrailingComment_PreservesTheCompletedDiagramAndItsSources(string prefix) {
        using var parser = new MermaidParserContext();
        foreach (string ending in new[] { "\n", "\r\n", "\r" }) {
            string control = prefix.Replace("\n", ending, StringComparison.Ordinal);
            string source = control + ending + "/* unfinished" + ending + "Store.hidden()" + ending + "@Actor Phantom";
            MermaidDocument document = parser.ParseReused(source);
            Assert.False(document.HasErrors);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(DiagnosticCode.ZenUmlUnterminatedComment, warning.Code);
            Assert.Equal(source.IndexOf("/*", StringComparison.Ordinal), warning.Span.Start);
            Assert.Equal(source.Length, warning.Span.End);
            foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
                var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
                PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(control, options));
                Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
                Assert.Equal(expected.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.SourceSpan)),
                    actual.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.SourceSpan)));
                Assert.DoesNotContain(actual.Parts, part => part.Id is "Phantom" || part.Text.Contains("hidden", StringComparison.Ordinal));
            }
            Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(0, Allocations.Measure(() => parser.ParseReused(source), warmup: 256));
        }
    }

    [Theory]
    // Mermaid 13 reads an argument list left open to the end of the text as the rest of the text, with a warning.
    [InlineData("zenuml\nApi.read(value /* unfinished)\nStore.hidden()", DiagnosticCode.UnbalancedBracket, false)]
    [InlineData("zenuml\nApi.read(){\n/* unfinished\nStore.hidden()}", DiagnosticCode.ZenUmlUnclosedBlock, false)]
    public void CommentWarning_PreservesStructuralDiagnostics(string source, DiagnosticCode structuralCode, bool hasErrors) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source);
        Assert.Equal(hasErrors, document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == structuralCode
            && diagnostic.Severity == (hasErrors ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.ZenUmlUnterminatedComment);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(source.IndexOf("/*", StringComparison.Ordinal), warning.Span.Start);
        Assert.Equal(source.Length, warning.Span.End);
        if (hasErrors) {
            Assert.Null(OrNull.Arrange(document));
        }
        else {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            // The comment hides the call; an open argument list takes it into its text instead.
            Assert.Equal(structuralCode == DiagnosticCode.UnbalancedBracket,
                scene.Parts.Any(part => part.Text.Contains("hidden", StringComparison.Ordinal)));
        }
        Assert.Equal(0, Allocations.Measure(() => parser.ParseReused(source), warmup: 256));
    }
}
