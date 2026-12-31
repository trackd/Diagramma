namespace Diagramma.Tests.Mermaid.Diagnostics;

/// <summary>
/// Mermaid 13's architecture, radar, wardley, usecase, treeView and gitGraph parsers report their diagnostics in source order,
/// so a check made after the parse (an unknown parent, a missing entry) comes before a syntax error further on. The
/// diagnostics themselves are the same; only their order follows Mermaid's.
/// </summary>
public sealed class DiagnosticOrderTests {
    // Sources and Mermaid 13.0.0's first error (line, column) from the conformance corpus.
    [Theory]
    [InlineData("architecture-beta\njunction j\njunction j2 in g\njunction j3(server)[x]", 3, 16)]
    [InlineData("radar-beta\naxis A, B\ncurve c{A: 1}\ncurve d{1 2}", 3, 7)]
    [InlineData("gitGraph\ncommit\ncheckout x\nbranch a order:x\nmerge y\ncommit", 3, 10)]
    public void FirstError_IsTheEarliest(string source, int line, int column) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic[] errors = [.. document.Diagnostics.ToArray().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];
        Assert.True(errors.Length > 1);
        Assert.Equal((line, column), Position(source, errors[0].Span.Start));
        for (int i = 1; i < errors.Length; i++)
            Assert.True(errors[i - 1].Span.Start <= errors[i].Span.Start);
    }

    [Fact]
    public void UnclosedBoundary_StaysAfterTheSyntaxErrors() {
        // Mermaid 13's usecase has no unclosed boundary error: the missing `}` fails at the end, after the others.
        using var context = new MermaidParserContext();
        const string source = "usecase-beta\nactor User\nsystemBoundary Shop\n  Browse\nUser --> Browse";
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal([DiagnosticCode.UnexpectedToken, DiagnosticCode.UnclosedBlock], document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code));
        Assert.Equal(5, Position(source, document.Diagnostics[0].Span.Start).Line);
    }

    [Fact]
    public void WardleyPipeline_ClosesAtABraceAfterAComponent() {
        using var context = new MermaidParserContext();
        const string source = "wardley-beta\ncomponent P [0.5, 0.5]\npipeline P {\n  component c [0.2] }\nP -> P";
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnexpectedToken, error.Code);
        Assert.Equal("}", source.Substring(error.Span.Start, error.Span.Length));
    }

    private static (int Line, int Column) Position(string source, int offset) {
        int line = 1, start = 0;
        for (int i = 0; i < offset; i++) {
            if (source[i] == '\n')
                (line, start) = (line + 1, i + 1);
        }

        return (line, offset - start + 1);
    }
}
