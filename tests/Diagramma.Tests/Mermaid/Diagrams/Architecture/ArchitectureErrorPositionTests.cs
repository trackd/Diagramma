using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

/// <summary>
/// The first error of a rejected architecture diagram sits where Mermaid 13 reports it (diagram-architecture parser.ts
/// <c>edge</c> and <c>accessibilityName</c>, lexer.ts, normalise.ts). <c>^</c> marks the expected start and is removed.
/// </summary>
public sealed class ArchitectureErrorPositionTests {
    // A line that starts with an id is an edge: it fails at what follows the id, a line break or the end included.
    [Theory]
    [InlineData("architecture-beta\nService ^a")]
    [InlineData("architecture-beta\nservicea^\ngroupg(cloud)")]
    [InlineData("architecture-beta\nservice a\na^\nservice c")]
    [InlineData("architecture-beta\na^")]
    public void Edge_FailsAfterItsFirstId(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidEdge);

    // `accTitle` without `:` and a bare `accDescr` are ids that Mermaid reports themselves.
    [Theory]
    [InlineData("architecture-beta\n^accTitle x\nservice a")]
    [InlineData("architecture-beta\n^accDescr\nservice a")]
    public void AccessibilityName_IsReportedAtItself(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidEdge);

    // TITLE takes the blanks before it, and has no word boundary.
    [Fact]
    public void Title_TakesTheBlanksBeforeIt() {
        AssertFirstError("architecture-beta\nservice^ titlex", DiagnosticCode.InvalidIdentifier);
        AssertFirstError("architecture-beta\na^  title x", DiagnosticCode.InvalidEdge);
    }

    // `align` reports the first member that is not a declared service or junction, or that repeats.
    [Theory]
    [InlineData("architecture-beta\nalign row ^a b")]
    [InlineData("architecture-beta\nservice a\nservice b\nalign row a b ^ghost")]
    [InlineData("architecture-beta\ngroup g\nservice a\nalign column a ^g")]
    [InlineData("architecture-beta\nservice a\nalign row a ^a")]
    public void Align_ReportsTheMember(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidIdentifier);
}
