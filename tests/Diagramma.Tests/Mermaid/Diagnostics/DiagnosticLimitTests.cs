using Diagramma.Mermaid;
using Diagramma.Tests.Mermaid.Limits;

namespace Diagramma.Tests.Mermaid.Diagnostics;

/// <summary>A document keeps at most 1,000 diagnostics, then one TooManyDiagnostics (security audit finding 8).</summary>
public sealed class DiagnosticLimitTests {
    [Fact]
    public void ManyErrors_StopAtTheLimit_WithOneFinalWarning() {
        string source = "usecase-beta\n" + string.Concat(Enumerable.Repeat("package p {\n", 5_000));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic[] diagnostics = document.Diagnostics.ToArray();
        Assert.Equal(1_001, diagnostics.Length);
        Assert.Equal(DiagnosticCode.TooManyDiagnostics, diagnostics[^1].Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostics[^1].Severity);
        Assert.Equal(source.Length, diagnostics[^1].Span.Start);
        Assert.Single(diagnostics, static diagnostic => diagnostic.Code == DiagnosticCode.TooManyDiagnostics);
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
    }

    [Fact]
    public void FewErrors_AreAllKept() {
        string source = "usecase-beta\n" + string.Concat(Enumerable.Repeat("package p {\n", 10));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.TooManyDiagnostics);
        Assert.NotEmpty(document.Diagnostics.ToArray());
    }

    // Past the cap the first error is still kept, so arrange, which looks for an error in the list, does not draw.
    [Fact]
    public void ErrorAfterTheLimit_IsKept_AndStopsArrange() {
        string source = "---\nconfig:\n" + string.Concat(Enumerable.Range(0, 1_100).Select(static i => $"  k{i}: 1\n")) + "---\nflowchart LR\nA --> B -->\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Diagnostic[] diagnostics = document.Diagnostics.ToArray();
        Assert.Single(diagnostics, static diagnostic => diagnostic.Code == DiagnosticCode.TooManyDiagnostics);
        Assert.Contains(diagnostics, static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Null(OrNull.Arrange(document));
    }

    // An embedded diagram's reports reach its host through a set, not a scan of every host diagnostic.
    [Fact]
    public void ManyEmbeddedReports_StayLinear() {
        string block = "mermaid b[\"B\"] {\nusecase-beta\n" + string.Concat(Enumerable.Repeat("package p {\n", 40)) + "}\n";
        string source = "flowchart LR\n" + string.Concat(Enumerable.Range(0, 900).Select(i => block.Replace("mermaid b", $"mermaid b{i}", StringComparison.Ordinal)));
        HostileInputTests.Within(() => {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            Assert.True(document.Diagnostics.Length <= DiagnosticLimit);
        });
    }

    private const int DiagnosticLimit = 1_001;
}
