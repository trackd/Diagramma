using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Pie;

/// <summary>
/// The first error of a rejected pie sits where Mermaid 13 reports it (diagram-pie parser). <c>^</c> marks the expected start
/// and is removed from the source.
/// </summary>
public sealed class PieErrorPositionTests {
    // TITLE starts `[\t ]*`: a title where a line break is due is reported from the blanks before it.
    [Theory]
    [InlineData("pie title t\n\"a\": 1^ title u")]
    [InlineData("pie\naccDescr {a}^\ttitle x")]
    public void Title_WhereALineBreakIsDue_TakesItsBlanks(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);
}
