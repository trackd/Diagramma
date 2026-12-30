using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// The first error of a rejected flowchart sits where Mermaid 13 reports it (diagram-flowchart lexer and parser). <c>^</c>
/// marks the expected start and is removed from the source.
/// </summary>
public sealed class FlowchartErrorPositionTests {
    // Errors are reported in source order: a stray `:` before an entity outside a label comes first, a directive cut or not.
    [Theory]
    [InlineData("flowchart LR\nA ^:#y;\nB")]
    [InlineData("flowchart LR\nA %%{init: {\"a\":\"style\"}}%% ^:#y;\nB")]
    public void Errors_AreReportedInSourceOrder(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidEdge);

    // An edge text whose closer has no head is reported at the closer, where Mermaid's lexer fails; one with none at its opener.
    [Theory]
    [InlineData("graph TD;A-- text including graph space ^--B")]
    [InlineData("graph TD\nA-- a-b ^--B\nC")]
    [InlineData("graph TD\nA-- x ^--\nC")]
    [InlineData("graph TD\nA== x ^== B\nC")]
    [InlineData("graph TD\nA^-- text -B\nC")]
    [InlineData("graph TD\nA^-- text ==B\nC")]
    public void EdgeText_WithAHeadlessCloser_IsReportedAtTheCloser(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidEdgeLabel);
}
