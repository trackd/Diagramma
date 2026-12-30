using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

/// <summary>
/// The first error of a rejected state diagram sits where Mermaid 13 reports it (diagram-state parser). <c>^</c> marks the
/// expected start and is removed from the source.
/// </summary>
public sealed class StateErrorPositionTests {
    // MULTI_WORD_STATE names the words; a transition's bad target is reported at itself.
    [Theory]
    [InlineData("stateDiagram-v2\n  state ^a b {\n  }\n")]
    [InlineData("stateDiagram-v2\n        state ^invalid syntax with more than 2 words { Z }")]
    [InlineData("stateDiagram\n  [*] --> ^\"Order\"\n")]
    [InlineData("stateDiagram\n  A --> ^\"Order\"\n")]
    public void Statement_IsReportedAtTheTokenThatDoesNotFit(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidIdentifier);

    // `scale` fails after its number, or where the number should start.
    [Theory]
    [InlineData("stateDiagram-v2\n  scale 350^\n  A\n")]
    [InlineData("stateDiagram-v2\n  scale ^x\n")]
    [InlineData("stateDiagram-v2\n  scale 3^ widthx\n")]
    public void Scale_FailsAfterItsNumber(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidIdentifier);

    // A floating note fails where `as` was due: at an `as` that starts its text, after the text, or at the end of the text.
    [Theory]
    [InlineData("stateDiagram-v2\n  note \"floating\" as N1\n  note \"^assume\" as N2\n")]
    [InlineData("stateDiagram-v2\n  note \"a\" ^b\n")]
    [InlineData("stateDiagram-v2\n  note \"a\"^\n")]
    [InlineData("stateDiagram-v2\n  note \"a\"  \n  ^A")]
    [InlineData("stateDiagram-v2\n  note \"never closed^")]
    [InlineData("stateDiagram-v2\n  note \"never closed\n  A^")]
    public void FloatingNote_FailsWhereAsWasDue(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidNote);

    // A note whose side is neither `left of` nor `right of` fails at the side, as Mermaid's lexer does; a half-typed side
    // near the end of the text (language-service golden state/completions/note-side.mmd) once read past it.
    [Theory]
    [InlineData("stateDiagram-v2\n  Idle --> Busy\n  note ^l\n")]
    [InlineData("stateDiagram-v2\n  Idle --> Busy\n  note ^l")]
    [InlineData("stateDiagram-v2\n  note ^right")]
    [InlineData("stateDiagram-v2\n  note ^over A: x\n")]
    public void Note_FailsAtAnUnknownSide(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidNote);

    // A description whose quote never closes runs to the end of the text, where Mermaid misses its `as`.
    [Theory]
    [InlineData("stateDiagram-v2\n  state \"never closed^")]
    [InlineData("stateDiagram-v2\n  state \"never closed^\n\n")]
    public void UnclosedDescription_IsReportedAtTheEnd(string marked) => AssertFirstError(marked, DiagnosticCode.UnterminatedString);
}
