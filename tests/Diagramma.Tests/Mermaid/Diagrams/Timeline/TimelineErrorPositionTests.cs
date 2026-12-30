using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Timeline;

/// <summary>
/// The first error of a rejected timeline sits where Mermaid 13 reports it (diagram-timeline parser). <c>^</c> marks the
/// expected start and is removed from the source.
/// </summary>
public sealed class TimelineErrorPositionTests {
    // An accessible title or description without text is reported at the end, before the line breaks that end the text.
    [Theory]
    [InlineData("timeline\n  2002 : x\n  accTitle: ^")]
    [InlineData("timeline\n  2002 : x\n  accDescr:^")]
    [InlineData("timeline\naccTitle:^")]
    [InlineData("timeline\naccTitle: ^\n\n")]
    public void EmptyAccessibleText_IsReportedAtTheEnd(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);
}
