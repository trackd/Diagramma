using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Quadrant;

/// <summary>
/// The first error of a rejected quadrant chart sits where Mermaid 13 reports it (diagram-quadrant parser). <c>^</c> marks the
/// expected start and is removed from the source.
/// </summary>
public sealed class QuadrantErrorPositionTests {
    // A `classDef` cut short is reported at the token where it stops.
    [Theory]
    [InlineData("quadrantChart\nclassDef ^ c color: #f00\n")]
    [InlineData("quadrantChart\nclassDef c^\nclassDef\n")]
    [InlineData("quadrantChart\nclassDef a^_b color: #f00\n")]
    public void ClassDef_CutShort_IsReportedWhereItStops(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidStyle);

    // A style of blanks alone is reported over them.
    [Fact]
    public void BlankStyle_IsReportedAtItsBlanks() => AssertFirstError("quadrantChart\nP: [0.1, 0.2]^\t\n", DiagnosticCode.InvalidStyle);

    // A token that takes the blanks before it is reported after them.
    [Fact]
    public void Token_IsReportedAfterItsBlanks() {
        AssertFirstError("quadrantChart\nx-axis a --> b ^--> c\n", DiagnosticCode.InvalidAxis);
        AssertFirstError("quadrantChart\na ^x-axis b: [0.5, 0.5]\n", DiagnosticCode.InvalidPoint);
    }
}
