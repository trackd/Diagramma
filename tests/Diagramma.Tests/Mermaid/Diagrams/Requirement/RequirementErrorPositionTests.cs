using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Requirement;

/// <summary>
/// The first error of a rejected requirement diagram sits where Mermaid 13 reports it (diagram-requirement detect.ts and
/// parser). <c>^</c> marks the expected start and is removed from the source.
/// </summary>
public sealed class RequirementErrorPositionTests {
    // UNCLOSED_BLOCK is at the body's `{`, wherever the body ends.
    [Theory]
    [InlineData("requirementDiagram\nrequirement a ^{\n  id: 1 }")]
    [InlineData("requirementDiagram\nrequirement a ^{\n  id: 1\n")]
    [InlineData("requirementDiagram\nrequirement a ^{\n  requirement b {\n  }\n}")]
    [InlineData("requirementDiagram\nrequirement a ^{\n  id: 1\nelement b {\n}")]
    public void UnclosedBody_IsReportedAtItsBrace(string marked) => AssertFirstError(marked, DiagnosticCode.UnclosedBlock);

    // Any JavaScript blank ends the header word; the header then wants a line break.
    [Theory]
    [InlineData("requirementDiagram\u2028^requirement a {\n}")]
    [InlineData("requirementDiagram ^requirement a {\n}")]
    public void Header_EndsAtAnyJavaScriptBlank(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);
}
