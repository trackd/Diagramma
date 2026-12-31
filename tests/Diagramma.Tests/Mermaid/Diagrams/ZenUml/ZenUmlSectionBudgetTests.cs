using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlSectionBudgetTests {
    [Theory]
    [InlineData("if(x){Api.x()}else if(LongGuard){Api.x()}", "LongGuard", 9)]
    [InlineData("try{Api.x()}catch(LongGuard){Api.x()}", "LongGuard", 9)]
    [InlineData("if(x){Api.x()}else if(\"\\L\\o\\n\\g\"){Api.x()}", "\"\\L\\o\\n\\g\"", 10)]
    public void LaterSectionGuards_EnforceTheBudgetAtTheirOriginalLabelAndAllowRetry(string body, string raw, int exactBudget) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 3 }));
        var diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(raw, document.Text(diagnostic.Span).ToString());
        Assert.Equal(source.IndexOf(raw, StringComparison.Ordinal), diagnostic.Span.Start);
        document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = exactBudget }));
        Assert.False(document.HasErrors);
    }
}
