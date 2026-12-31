namespace Diagramma.Tests.Mermaid.Parsing.Styles;

/// <summary>Mermaid 13's <c>CALLBACK_IGNORED</c>: once at parse, at the first callback, for flowchart, class and gantt.</summary>
public sealed class CallbackWarningTests {
    private const string Flowchart = "`click … callback` and `call` run nothing by themselves; the program that draws the diagram gets them if its security settings allow it.";
    private const string Class = "`callback` and `click … call` run nothing by themselves; the program that draws the diagram gets them if its security settings allow it.";
    private const string Gantt = "`click … call` runs nothing by itself; the program that draws the diagram gets it if its security settings allow it.";

    [Theory]
    [InlineData("flowchart LR\nA --> B\nclick A callback\nclick B call go()", "click A callback", Flowchart)]
    [InlineData("flowchart LR\nA --> B\nclick A \"https://example.com\"\nclick B call go(1)", "click B call go(1)", Flowchart)]
    [InlineData("graph TD\nA\nclick A fn \"tip\"", "click A fn \"tip\"", Flowchart)]
    [InlineData("classDiagram\nclass A\ncallback A \"fn\"", "callback A \"fn\"", Class)]
    [InlineData("classDiagram\nclass A\nclick A call fn()", "click A call fn()", Class)]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nsection S\nTask :t1, 2024-01-01, 1d\nclick t1 call go()", "click t1 call go()", Gantt)]
    public void Callback_WarnsOnceAtTheFirst(string source, string statement, string message) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.CallbackIgnored);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(message, warning.Message);
        Assert.Equal(statement, source.Substring(warning.Span.Start, warning.Span.Length));
        // The callbacks are still kept for the host, and arranging adds no second warning.
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Callbacks.Count > 0);
        Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.CallbackIgnored);
    }

    [Theory]
    [InlineData("flowchart LR\nA\nclick A \"https://example.com\"")]
    [InlineData("flowchart LR\nA\nclick A href \"https://example.com\" \"tip\"")]
    [InlineData("classDiagram\nclass A\nlink A \"https://example.com\"")]
    [InlineData("classDiagram\nclass A\ncallback B \"fn\"")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nsection S\nTask :t1, 2024-01-01, 1d\nclick t1 href \"https://example.com\"")]
    [InlineData("flowchart LR\nA\nclick A callback\nB -->")]
    public void LinksUnknownClassesAndFailedParses_DoNotWarn(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.CallbackIgnored);
    }

    [Fact]
    public void Agentflow_WarnsOnceWithTheFlowchartMessage() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA[Task]\nclick A callback");
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.CallbackIgnored);
        Assert.Equal("`click … callback` and `call` run nothing by themselves; the program that draws the diagram gets them if its security settings allow it.", warning.Message);
    }
}
