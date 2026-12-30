using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Sankey;

/// <summary>
/// The first error of a rejected sankey sits where Mermaid 13 reports it (diagram-sankey parser). <c>^</c> marks the expected
/// start and is removed from the source.
/// </summary>
public sealed class SankeyErrorPositionTests {
    // A line of blanks between rows is reported at its start; a cycle at its first link's first name.
    [Theory]
    [InlineData("sankey\na,b,1\n^   \nc,d,2")]
    [InlineData("sankey\n^  \na,b,1")]
    [InlineData("sankey\n      ^__proto__,A,0.597\n      A,__proto__,0.403\n      ")]
    public void Link_IsReportedAtItsStart(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidLink);
}
