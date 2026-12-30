using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.TreeView;

/// <summary>
/// The first error of a rejected tree view sits where Mermaid 13 reports it (diagram-treeview lexer and parser). <c>^</c> marks
/// the expected start and is removed from the source.
/// </summary>
public sealed class TreeViewErrorPositionTests {
    // TITLE and CLASS start `[\t ]*`: such a token out of place is reported with the blanks before it.
    [Theory]
    [InlineData("treeView-beta\n  a\n^  title.txt")]
    [InlineData("treeView-beta\nsrc/\n^  title.txt\n  b")]
    public void Title_AfterANode_KeepsItsBlanks(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);

    [Theory]
    [InlineData("treeView-beta\n^  :::x\na")]
    public void Class_BeforeTheFirstNode_KeepsItsBlanks(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidIdentifier);

    // An unclosed name is reported at its quote, past any box drawing, tab or entity before it.
    [Theory]
    [InlineData("treeView-beta\n├── a\n\t└── ^\"b\n└── c")]
    [InlineData("treeView-beta\n├── a\n#amp;├── ^\"b\n└── c")]
    [InlineData("treeView-beta\n├─ a\n│ ├─ b\n│ │ ├─ c\n│ │ │ └─ ^\"d\n└─ e")]
    [InlineData("treeView-beta\n├─ a\n│ └─ ^\"b\n└─ c icon(x y)")]
    public void UnclosedName_IsReportedAtItsQuote(string marked) => AssertFirstError(marked, DiagnosticCode.UnterminatedString);

    // A second header is reported after its indent.
    [Fact]
    public void SecondHeader_IsReportedAfterItsIndent() => AssertFirstError("treeView-beta\na\n  ^treeView-beta\nb", DiagnosticCode.UnexpectedToken);
}
