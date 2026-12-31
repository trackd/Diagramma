namespace Diagramma.Tests.Mermaid.Diagnostics;

/// <summary>Asserts where the first error of a rejected diagram starts: <c>^</c> marks the place and is removed from the source.</summary>
internal static class MarkedErrorPosition {
    internal static void AssertFirstError(string marked, DiagnosticCode code) {
        int expected = marked.IndexOf('^', StringComparison.Ordinal);
        string source = marked.Remove(expected, 1);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic first = document.Diagnostics.ToArray().First(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal((code, expected), (first.Code, first.Span.Start));
    }
}
