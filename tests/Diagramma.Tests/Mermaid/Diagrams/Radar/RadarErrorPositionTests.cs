using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Radar;

/// <summary>
/// The first error of a rejected radar chart sits where Mermaid 13 reports it (diagram-radar detect.ts and lexer). <c>^</c>
/// marks the expected start and is removed from the source.
/// </summary>
public sealed class RadarErrorPositionTests {
    // Any JavaScript blank ends the header word; one the lexer does not skip (U+2028, U+00A0) is then reported at itself.
    [Theory]
    [InlineData("radar-beta^\u2028axis A")]
    [InlineData("radar-beta^\u2028\naxis A")]
    [InlineData("radar-beta^\u00a0\naxis A")]
    public void BlankTheLexerDoesNotSkip_IsReportedAtItself(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);
}
