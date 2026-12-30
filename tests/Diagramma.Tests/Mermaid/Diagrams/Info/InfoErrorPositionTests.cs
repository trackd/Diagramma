using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Info;

/// <summary>
/// The first error of a rejected info diagram sits where Mermaid 13 reports it (diagram-info parser). <c>^</c> marks the expected
/// start and is removed from the source.
/// </summary>
public sealed class InfoErrorPositionTests {
    // The token that does not fit is reported; TITLE takes the blanks before it and has no word boundary.
    [Theory]
    [InlineData("info\ntitle^x")]
    [InlineData("info\naccDescr {a}^ title x")]
    [InlineData("info\naccDescr {a}^\ttitle x")]
    public void Statement_IsReportedAtTheTokenThatDoesNotFit(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);
}
