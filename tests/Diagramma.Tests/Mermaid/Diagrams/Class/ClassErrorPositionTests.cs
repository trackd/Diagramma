namespace Diagramma.Tests.Mermaid.Diagrams.Class;

/// <summary>
/// The first error of a rejected class diagram sits on the token Mermaid 13's class parser reports (diagram-class
/// parser/base.ts <c>report</c> and <c>unclosedMode</c>, parser.ts), one group per cause. <c>^</c> marks the expected start
/// and is removed from the source.
/// </summary>
public sealed class ClassErrorPositionTests {
    private static void AssertFirstError(string marked, DiagnosticCode code) {
        int expected = marked.IndexOf('^', StringComparison.Ordinal);
        string source = marked.Remove(expected, 1);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic first = document.Diagnostics.ToArray().First(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal((code, expected), (first.Code, first.Span.Start));
    }

    // Mermaid detects `/^\s*classDiagram/`, so any JavaScript blank, U+2028 included, ends the header word.
    [Theory]
    [InlineData("classDiagram\u2028^direction LR\nA")]
    [InlineData("classDiagram\u2028^A")]
    public void Header_EndsAtAnyJavaScriptBlank(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);

    // UNCLOSED_BODY at the body's `{`; UNCLOSED_STRING at a note's opening quote; UNCLOSED_NAMESPACE at `namespace`.
    [Theory]
    [InlineData("classDiagram\nclass A ^{")]
    [InlineData("classDiagram\nclass A ^{\n+x")]
    [InlineData("classDiagram\nclass A[\"x{\"] ^{\n+x")]
    [InlineData("classDiagram\nnote ^\"open")]
    [InlineData("classDiagram\nnote for A ^\"open\nB")]
    [InlineData("classDiagram\n^namespace N {\nclass A")]
    public void UnclosedBlock_IsReportedAtItsOpener(string marked) => AssertFirstError(marked, DiagnosticCode.UnclosedBlock);

    // `note` wants a string: the token found after it is reported, and the newline token (`\s*\n`) takes the blanks before it.
    [Theory]
    [InlineData("classDiagram\n   note ^direction")]
    [InlineData("classDiagram\nnote ^{}")]
    [InlineData("classDiagram\nnote ^function(arg1, arg2)")]
    [InlineData("classDiagram\nnote    ^: label")]
    [InlineData("classDiagram\n   note^ \n")]
    [InlineData("classDiagram\nnote^\nA")]
    [InlineData("classDiagram\nnote   ^")]
    public void Note_ReportsTheTokenAfterTheKeyword(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidNote);

    // A label is `:[^:\n;]+`: an empty one leaves its `:` alone, and a named directive is cut out before lexing.
    [Theory]
    [InlineData("classDiagram\nA ^:;")]
    [InlineData("classDiagram\nA ^::x")]
    [InlineData("classDiagram\nA : x %%{init: {\"a\":\"style\"}}%% ^:#y;\nB")]
    [InlineData("classDiagram\nA : x ^: y")]
    [InlineData("classDiagram\nA : x %%{init^: {\"a\":\"b\"}}%%")]
    public void Label_ReportsTheFirstStopMermaidLexes(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);

    // A class name ends at the first character no name token takes, or at a `.` after no word (the error starts there).
    [Theory]
    [InlineData("classDiagram\nA ^#y; B")]
    [InlineData("classDiagram\nAb^$c")]
    public void Name_ReportsTheFirstCharacterOutsideIt(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidIdentifier);

    // The callback name runs to `(` and its arguments to `)`, over lines: one that reaches the end is reported at its opener.
    [Theory]
    [InlineData("classDiagram\nclick A ^call")]
    [InlineData("classDiagram\nclick A ^call\nB")]
    [InlineData("classDiagram\nclick A call f^(")]
    [InlineData("classDiagram\nclick A call f^(x\nB")]
    public void Callback_LeftOpenIsReportedAtItsOpener(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidClick);
}
