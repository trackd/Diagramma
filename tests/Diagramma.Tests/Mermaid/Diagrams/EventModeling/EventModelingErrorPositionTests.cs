using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.EventModeling;

/// <summary>
/// The first error of a rejected event model sits where Mermaid 13 reports it (diagram-eventmodeling parser). <c>^</c> marks the
/// expected start and is removed from the source.
/// </summary>
public sealed class EventModelingErrorPositionTests {
    // `eventmodeling` must be followed by a blank, a line break, a comment or the end: else the header is reported.
    [Theory]
    [InlineData("^eventmodeling-beta\ntf 01 evt A")]
    [InlineData("^eventmodeling{\ntf 01 evt A")]
    [InlineData("^eventmodeling;\ntf 01 evt A")]
    public void Header_GluedToText_IsReported(string marked) => AssertFirstError(marked, DiagnosticCode.ExpectedHeader);

    // EM_TITLE starts `[\t ]*`: a `title` where a name is due is reported from the blanks before it.
    [Theory]
    [InlineData("eventmodeling\ntf 01 evt^ titleBar")]
    [InlineData("eventmodeling\ntf 01 evt^  title")]
    public void Title_WhereANameIsDue_TakesItsBlanks(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);
}
