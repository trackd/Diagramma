using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Kanban;

/// <summary>
/// The first error of a rejected kanban sits where Mermaid 13 reports it (shared/parser/tree-parser.ts <c>namedToken</c>,
/// kanban parser.ts <c>namedRange</c> and <c>yamlInput</c>). <c>^</c> marks the expected start and is removed from the source.
/// </summary>
public sealed class KanbanErrorPositionTests {
    // An unexpected indent names what follows it; a decoration starts at its `:::` or `::icon(`.
    [Theory]
    [InlineData("kanban\n  a\n  :::\n    ^f")]
    [InlineData("kanban\n  a\n  :::\r%% c\n    ^b")]
    [InlineData("kanban\n  a\n  :::x\u2028^y\n    b")]
    [InlineData("kanban\n  a\n    b@{ x: 1 } ^extra")]
    [InlineData("kanban\n  a\n    b[label]@{ x: 1 }^:::c")]
    public void Unexpected_NamesTheTokenAfterAnIndent(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);

    // Data read in place is placed where YAML stops reading the flow mapping v12 wrapped it in.
    [Theory]
    [InlineData("kanban\n  a\n    b@{ x: [ ^}")]
    [InlineData("kanban\n  a\n    b@{ label: ^\"back\\slash\" }")]
    [InlineData("kanban\n  a\n    b@{ label: ^\"\\x4\" }")]
    [InlineData("kanban\n  a\n    b@{ x: 1\u2028y^: 2 }")]
    public void InvalidData_IsPlacedWhereYamlStops(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidYaml);

    [Fact]
    public void DuplicateKey_IsReportedAtTheSecondKey() =>
        AssertFirstError("kanban\n  a\n    b@{ x: 1, ^x: 2 }", DiagnosticCode.DuplicateDataKey);
}
