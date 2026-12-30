using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>
/// The first error of a rejected ZenUML diagram sits where Mermaid 13 reports it. <c>^</c> marks the expected start and
/// is removed from the source.
/// </summary>
public sealed class ZenUmlErrorPositionTests {
    // Mermaid reports an error at a token from its first character: a string at its opening quote, an annotator at its `@`.
    [Fact]
    public void ErrorAtAQuotedToken_StartsAtTheQuote() {
        AssertFirstError("zenuml\nref ^\"Review\"", DiagnosticCode.UnbalancedBracket);
        AssertFirstError("zenuml\nif ^\"Read\"", DiagnosticCode.UnbalancedBracket);
    }
}
