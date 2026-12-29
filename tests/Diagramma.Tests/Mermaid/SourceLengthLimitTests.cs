namespace Diagramma.Tests.Mermaid;

/// <summary>Cell scenes stop at 50,000 UTF-16 code units (Mermaid 13's <c>maxSourceLength</c>) and say so; pixel layout has no such limit.</summary>
public sealed class SourceLengthLimitTests {
    private static string Flowchart(int minimumLength) {
        var source = new System.Text.StringBuilder("flowchart TD\n");
        for (int i = 0; source.Length <= minimumLength; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"n{i}[Node {i}] --> n{i + 1}\n");
        return source.ToString();
    }

    [Fact]
    public void LongSource_CellRenderReportsSourceTooLargeOnceAndPixelsStillArrange() {
        string source = Flowchart(Diagramma.Mermaid.Parsing.SceneParser.MaxCellSourceLength);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.Null(MermaidDiagram.ArrangeText(document));
        Assert.Null(MermaidDiagram.ArrangeText(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCode.SourceTooLarge), (diagnostic.Severity, diagnostic.Code));
        Assert.Equal(new SourceSpan(0, source.Length), diagnostic.Span);
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void SourceAtTheLimit_StillRendersCells() {
        string source = "flowchart TD\nA --> B\n";
        const int Limit = Diagramma.Mermaid.Parsing.SceneParser.MaxCellSourceLength;
        while (source.Length < Limit)
            source += "%%" + new string('x', Math.Min(200, Limit - source.Length - 3)) + "\n";
        Assert.Equal(Limit, source.Length);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene? scene = MermaidDiagram.ArrangeText(document);
        Assert.True(scene is not null, string.Join("; ", document.Diagnostics.ToArray()));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.SourceTooLarge);
    }
}
