using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Parsing;

/// <summary>
/// First errors that Mermaid 13 reports after a header keyword, at an unclosed block's opener, at the start of a link token,
/// or inside YAML shape data, checked against Mermaid 13.0.0 (the cases of <c>mermaid13-source-error-positions.json</c> and
/// neighbours probed with the same release). <c>^</c> marks the expected start and is removed from the source.
/// </summary>
public sealed class HeaderAndBlockErrorPositionTests {
    // Each type is detected by its keyword as a prefix (diagram-*/parser/detect.ts); its lexer then reads the keyword and
    // fails at what follows it on the line.
    [Theory]
    [InlineData("classDiagram^-\n  A <|-- B")]
    [InlineData("classDiagram^-beta:\n  A <|-- B")]
    [InlineData("classDiagram^-v2x\n  A <|-- B")]
    [InlineData("requirementDiagram^-beta\n")]
    [InlineData("requirementDiagram^:\n")]
    public void Header_WithAGluedSuffix_FailsAfterTheKeyword(string marked) => AssertFirstError(marked, DiagnosticCode.UnexpectedToken);

    [Theory]
    [InlineData("^classDiagramx\n  A")]
    [InlineData("^erDiagramx\n  A")]
    [InlineData("^ganttx\n  title x")]
    [InlineData("^journeyx\n  title x")]
    [InlineData("^timelinex\n  title x")]
    [InlineData("^requirementDiagramx\n")]
    [InlineData("^requirement\n")]
    public void Header_RunIntoAWord_FailsAtItsStart(string marked) => AssertFirstError(marked, DiagnosticCode.ExpectedHeader);

    [Theory]
    [InlineData("erDiagram^:\n  A", DiagnosticCode.InvalidIdentifier)]
    [InlineData("erDiagram-beta^:\n  A", DiagnosticCode.InvalidIdentifier)]
    [InlineData("gantt^:\n  title x", DiagnosticCode.InvalidTask)]
    [InlineData("gantt^-beta\n  title x", DiagnosticCode.InvalidTask)]
    [InlineData("gantt-beta^:\n  title x", DiagnosticCode.InvalidTask)]
    [InlineData("journey^:\n  title x", DiagnosticCode.InvalidTask)]
    [InlineData("journey-beta^\n  title x", DiagnosticCode.InvalidTask)]
    [InlineData("timeline^:\n  title x", DiagnosticCode.InvalidEvent)]
    [InlineData("json^:\n{}", DiagnosticCode.InvalidJson)]
    [InlineData("json-beta^:\n{}", DiagnosticCode.InvalidJson)]
    [InlineData("json  ^x\n{}", DiagnosticCode.InvalidJson)]
    [InlineData("yaml ^x\na: 1", DiagnosticCode.InvalidYaml)]
    [InlineData("^yaml:\na: 1", DiagnosticCode.InvalidYaml)]
    [InlineData("swimlane-beta^: LR\n  A", DiagnosticCode.ExpectedHeader)]
    [InlineData("swimlane-beta^-x\n  A", DiagnosticCode.ExpectedHeader)]
    public void Header_WithAGluedSuffix_FailsWhereTheBodyFails(string marked, DiagnosticCode code) => AssertFirstError(marked, code);

    // Deliberate difference "header with a glued suffix": where Mermaid 13 would read the glued text as content and accept
    // it, the header is refused at that text.
    [Theory]
    [InlineData("erDiagram^-\n  A")]
    [InlineData("erDiagram^-beta\n  A")]
    [InlineData("timeline^-\n  title x")]
    [InlineData("gantt^-x: 1d\n")]
    [InlineData("journey^-x: 5: Me\n")]
    public void Header_WithContentMermaidWouldAccept_IsRefusedAtTheGluedText(string marked) => AssertFirstError(marked, DiagnosticCode.ExpectedHeader);

    [Theory]
    [InlineData("erDiagram\n  A")]
    [InlineData("erDiagram LR\n  A")]
    [InlineData("timeline LR\n  title x")]
    [InlineData("gantt\n  title x")]
    [InlineData("journey\n  title x")]
    [InlineData("json %%c\n{}")]
    [InlineData("yaml%%c\na: 1")]
    [InlineData("classDiagram-v2\n  A")]
    public void Header_WithNothingGlued_IsAccepted(string source) {
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source).HasErrors);
    }

    // State: UNCLOSED_COMPOSITE at the `{`; ER: UNCLOSED_SUBGRAPH at the name; usecase: the end of the text; block: the
    // diagnostics in source order, so the opener comes before an error inside the block.
    [Theory]
    [InlineData("stateDiagram-v2\nstate Work ^{\nA --> B")]
    [InlineData("erDiagram\nsubgraph ^sales [Sales]\nA")]
    [InlineData("usecase-beta\nsystemBoundary Outer\nA(\"Work\")^")]
    [InlineData("usecase-beta\nsystemBoundary Outer\nA(\"Work\")^\n\n")]
    [InlineData("block-beta\n^block:group\nA[Work]")]
    public void UnclosedBlock_IsReportedWhereMermaidReportsIt(string marked) => AssertFirstError(marked, DiagnosticCode.UnclosedBlock);

    // Flowchart links open with `\s*` (diagram-flowchart lexer.ts RE_LINK), so a link that cannot stand there fails where its
    // blanks begin; `end` takes the blanks after it.
    [Theory]
    [InlineData("flowchart TD\nA --> B;^\n--> C")]
    [InlineData("flowchart TD\nA --> B;^\n\n--> C")]
    [InlineData("flowchart TD^\n  --> C")]
    [InlineData("flowchart TD\nclassDef x fill:red^\n--> B")]
    [InlineData("flowchart TD\nsubgraph S\nA\nend\n^--> B")]
    public void Link_WithNoSource_FailsWhereItsTokenStarts(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidIdentifier);

    [Theory]
    [InlineData("flowchart TD\nA^ -- B")]
    [InlineData("flowchart TD\nA^   -. B")]
    [InlineData("flowchart TD\nA^\n  -- B")]
    public void EdgeLabel_LeftOpen_FailsWhereItsTokenStarts(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidEdgeLabel);

    [Theory]
    [InlineData("flowchart TD\nA^[Unclosed\nB[Recovered]")]
    [InlineData("flowchart TD\nA{^{Unclosed\nB")]
    public void NodeLabel_LeftOpen_FailsAtTheInnermostOpenBracket(string marked) => AssertFirstError(marked, DiagnosticCode.UnbalancedBracket);

    [Theory]
    [InlineData("flowchart TD\nC\nclass C*^")]
    [InlineData("flowchart TD\nC\nclass C  ^")]
    [InlineData("flowchart TD\nC\nclass^")]
    public void ClassStatement_WithNoClassName_FailsAtTheLineEnd(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidStyle);

    [Theory]
    [InlineData("sequenceDiagram\nA->>^: Wrong\nA->>B: ok")]
    [InlineData("sequenceDiagram\nA->>^\nB")]
    [InlineData("sequenceDiagram\nNote right of ^: x")]
    public void Message_WithNoTarget_FailsWhereTheTargetShouldBe(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidIdentifier);

    [Theory]
    [InlineData("classDiagram\nclass A[^\"Unclosed\nclass R", DiagnosticCode.UnbalancedBracket)]
    [InlineData("classDiagram\nclass A[\"x\"^\nclass R", DiagnosticCode.UnbalancedBracket)]
    [InlineData("classDiagram\nclass A[^x\nclass R", DiagnosticCode.UnbalancedBracket)]
    [InlineData("classDiagram\nnamespace A[\"x\" ^{\nclass X\n}", DiagnosticCode.UnbalancedBracket)]
    [InlineData("classDiagram\nnamespace A. ^{\nclass X\n}", DiagnosticCode.InvalidIdentifier)]
    [InlineData("classDiagram\nnamespace A^..B {\nclass X\n}", DiagnosticCode.InvalidIdentifier)]
    [InlineData("classDiagram\nnamespace A.B. ^{\nclass X\n}", DiagnosticCode.InvalidIdentifier)]
    [InlineData("classDiagram\nnamespace A^* {\nclass X\n}", DiagnosticCode.InvalidIdentifier)]
    public void ClassLabelsAndNamespaceNames_FailAtMermaidsToken(string marked, DiagnosticCode code) => AssertFirstError(marked, code);

    // YAML's "unexpected content after a value", placed in the source (kanban parser.ts yamlInput reads it in place); a `#`
    // rules out reading in place, so agentflow then reports the whole `@{ … }`.
    [Theory]
    [InlineData("kanban\nTodo\n  a[Design]@{\n assigned: 'Alice'^,\n ticket: '42'\n }", DiagnosticCode.InvalidYaml)]
    [InlineData("kanban\nTodo\n  a[Design]@{\n assigned: [a] ^b\n }", DiagnosticCode.InvalidYaml)]
    [InlineData("agentflow-beta\nA[Original]\nA^@{label: [one # comment\n two]}\nB[Recovered]", DiagnosticCode.InvalidAttributes)]
    public void ShapeData_FailsWhereMermaidPlacesIt(string marked, DiagnosticCode code) => AssertFirstError(marked, code);

    [Theory]
    [InlineData("zenuml\nvalue = ^Api: Read\nEnd.read()", DiagnosticCode.InvalidMessage)]
    [InlineData("zenuml\nawait ^Api: Read\nEnd.read()", DiagnosticCode.InvalidMessage)]
    [InlineData("zenuml\nstatic Api^.read()\nreadonly Store.load()", DiagnosticCode.UnexpectedToken)]
    [InlineData("zenuml\nreadonly \"Read result\" ^\"the value\" = await Api.read()", DiagnosticCode.UnexpectedToken)]
    public void ZenUml_FailsAtMermaidsToken(string marked, DiagnosticCode code) => AssertFirstError(marked, code);

    // A `try`, `catch` or `finally` without its block fails at what follows past the line break (parser.ts parseBlock,
    // reportMissingOpener); a line that opens with `(` starts no statement, so a list or condition left open before it, or
    // a header without a body, fails at that `(` (parseStatements, "Unexpected `(`").
    [Theory]
    [InlineData("zenuml\ntry{Api.read()}catch(error)\n^Store.read()", DiagnosticCode.UnbalancedBracket)]
    [InlineData("zenuml\ntry{Api.read()}catch(error)\n\n  ^Store.read()", DiagnosticCode.UnbalancedBracket)]
    [InlineData("zenuml\ntry\n^A.b()", DiagnosticCode.UnbalancedBracket)]
    [InlineData("zenuml\ntry{A.b()}finally\n^A.b()", DiagnosticCode.UnbalancedBracket)]
    [InlineData("zenuml\nA.c() {\ntry{A.b()}catch(e)\n^A.b()\n}", DiagnosticCode.UnbalancedBracket)]
    [InlineData("zenuml\ntry{A.b()}catch(e)^;\nA.b()", DiagnosticCode.UnbalancedBracket)]
    [InlineData("zenuml\nApi.read(a\n^(b)", DiagnosticCode.InvalidIdentifier)]
    [InlineData("zenuml\nnew Entry(a\n^(b)", DiagnosticCode.InvalidIdentifier)]
    [InlineData("zenuml\nApi.read(a <<x\r\n^(>> ,b){Store.load()}\nEnd.read()", DiagnosticCode.InvalidIdentifier)]
    [InlineData("zenuml\nif(a <<x\r\n^(>> ,b){Store.load()}\nEnd.read()", DiagnosticCode.InvalidIdentifier)]
    [InlineData("zenuml\nif(x)\n^(b)", DiagnosticCode.InvalidIdentifier)]
    [InlineData("zenuml\nloop(x)\n^(b)", DiagnosticCode.InvalidIdentifier)]
    public void ZenUml_MissingBlockOrOpenList_FailsAtWhatFollows(string marked, DiagnosticCode code) => AssertFirstError(marked, code);
}
