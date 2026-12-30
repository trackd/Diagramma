using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

/// <summary>
/// The first error of a rejected agentflow sits where Mermaid 13 reports it (diagram-agentflow lexer). <c>^</c> marks the
/// expected start and is removed from the source.
/// </summary>
public sealed class AgentflowErrorPositionTests {
    // LINK starts `\s*`: a link where a space is due is reported with the blanks before it.
    [Fact]
    public void Link_TakesTheBlanksBeforeIt() {
        AssertFirstError("agentflow-beta\nstyle^ --> class\n default --> interpolate", DiagnosticCode.InvalidStyle);
        AssertFirstError("agentflow-beta\n flow^ --> b\n c --> d", DiagnosticCode.InvalidSubgraph);
    }

    // A repeated key is reported where it is written: a quoted one at its opening quote.
    [Fact]
    public void RepeatedQuotedKey_IsReportedAtItsQuote() {
        AssertFirstError("agentflow-beta\nA@{label: Changed, \"null\": two, ^\"null\": three}", DiagnosticCode.InvalidAttributes);
        AssertFirstError("agentflow-beta\nA@{label: Changed, False: one, ^\"false\": two}", DiagnosticCode.InvalidAttributes);
    }

    // A statement that the text ends in is reported before the newlines at the end, after its blanks.
    [Fact]
    public void UnfinishedStatement_IsReportedBeforeTheLastNewlines() {
        AssertFirstError("agentflow LR\na --> b\nclick^\n", DiagnosticCode.InvalidClick);
        AssertFirstError("agentflow LR\na --> b\nclick a^\n", DiagnosticCode.InvalidClick);
        AssertFirstError("agentflow LR\na --> b\nclick a href^\n", DiagnosticCode.InvalidClick);
        AssertFirstError("agentflow LR\na --> b\nclick a call fn(^\n", DiagnosticCode.InvalidClick);
        AssertFirstError("agentflow LR\na --> b\nclick a call^\n\n", DiagnosticCode.InvalidClick);
        AssertFirstError("agentflow LR\na --> b\na --> ^\n\n", DiagnosticCode.InvalidIdentifier);
    }
}
