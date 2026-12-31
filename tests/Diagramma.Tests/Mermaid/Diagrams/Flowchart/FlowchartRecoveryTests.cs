namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class FlowchartRecoveryTests {
    [Theory]
    [InlineData("flowchart TB", "A(-)")]
    [InlineData("flowchart TB", "A (-)-> B")]
    public void ShortEllipseDelimiter_ReportsDiagnosticAndRecovers(string header, string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header + "\n" + statement + "\nRecovered[Recovered]");
        Assert.True(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnterminatedShape && document.Text(diagnostic.Span).SequenceEqual("(-)"));
        var labels = new List<string>();
        foreach (FlowchartNode node in document.Descendants<FlowchartNode>())
            labels.Add(node.Label.ToString());
        Assert.Contains("Recovered", labels);
        MermaidDocument fresh = context.ParseReused(header + "\nFresh[Fresh]");
        Assert.False(fresh.HasErrors);
        Assert.Empty(fresh.Diagnostics.ToArray());
        Assert.Equal("Fresh", Assert.Single(Assert.IsType<PixelScene>(OrNull.Arrange(fresh)).Parts).Text);
    }

    [Theory]
    [InlineData("flowchart TB")]
    public void EmptyEllipseWithBothDelimiters_RemainsValid(string header) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header + "\nA(--)");
        Assert.False(document.HasErrors);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }
}
