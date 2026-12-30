using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

/// <summary>
/// The first error of a rejected ER diagram sits where Mermaid 13 reports it (diagram-er parser). <c>^</c> marks the expected
/// start and is removed from the source.
/// </summary>
public sealed class EntityErrorPositionTests {
    // A body that never closes is reported at its `{`.
    [Theory]
    [InlineData("erDiagram\nA ^{\nstring x")]
    [InlineData("erDiagram\nA ^{\n`unclosed")]
    [InlineData("erDiagram\n Blo^{rf\n")]
    public void UnclosedBody_IsReportedAtItsBrace(string marked) => AssertFirstError(marked, DiagnosticCode.UnclosedBlock);

    // A line that ends too early is reported at its line break, or at the end of the text.
    [Theory]
    [InlineData("erDiagram\n Blo[rf^\n")]
    [InlineData("erDiagram\nA[x  ^\n")]
    [InlineData("erDiagram\n Blo[rf^")]
    public void EarlyLineEnd_IsReportedThere(string marked) => AssertFirstError(marked, DiagnosticCode.UnbalancedBracket);

    // A value the text ends before is reported at the end, before the line breaks that end the text.
    [Theory]
    [InlineData("erDiagram\naccTitle:^")]
    [InlineData("erDiagram\naccTitle: ^\n\n")]
    [InlineData("erDiagram\nA\naccDescr:  ^")]
    public void MissingValue_IsReportedAtTheEnd(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);

    // An entity is reported at its `#`, and a quoted name with a control character at its quote.
    [Fact]
    public void Entity_IsReportedAtItsHash() => AssertFirstError("erDiagram\nA {\nstring x^#amp;y\n}", DiagnosticCode.InvalidAttribute);

    [Theory]
    [InlineData("erDiagram\n ^\"Blo\brf\"\n")]
    [InlineData("erDiagram\n ^\"Blo\vrf\"\n")]
    public void QuotedName_WithAControlCharacter_IsReportedAtItsQuote(string marked) => AssertFirstError(marked, DiagnosticCode.ControlCharacter);
}
