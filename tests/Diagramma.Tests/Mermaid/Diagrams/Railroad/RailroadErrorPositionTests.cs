using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Railroad;

/// <summary>
/// The first error of a rejected railroad diagram sits where Mermaid 13 reports it (diagram-railroad lexer). <c>^</c> marks the
/// expected start and is removed from the source.
/// </summary>
public sealed class RailroadErrorPositionTests {
    // Mermaid skips ASCII blanks only: U+2028, U+2029 and U+00A0 are characters no rule takes, reported at themselves.
    [Theory]
    [InlineData("railroad-beta\na = terminal(\"x\") ;^\u2028b = terminal(\"y\") ;")]
    [InlineData("railroad-ebnf-beta\n^\u2029a = \"x\" ;")]
    [InlineData("railroad-peg-beta^\u2028a <- \"x\" ;")]
    public void LineSeparator_IsReportedAtItself(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidIdentifier);

    [Fact]
    public void NoBreakSpace_IsReportedAtItself() => AssertFirstError("railroad-ebnf-beta\na = \"x\"^\u00a0, \"y\" ;", DiagnosticCode.UnexpectedToken);
}
