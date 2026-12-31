
namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassHostBudgetTests {
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void NodeBudget_PreservesTheTreeAndReportsTheFirstExcessClass(int count) {
        string source = "classDiagram\n" + string.Join('\n', Enumerable.Range(0, count).Select(i => "class C" + i));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        int rows = document.NodeCount;
        PixelScene? scene = null;
        for (int retry = 0; retry < 2; retry++) {
            scene = OrNull.Arrange(document, Options(true) with { MaxNodes = 3 });
            if (count > 3) {
                Assert.Null(scene);
                Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
                Assert.Equal("C3", document.Text(error.Span).ToString());
            }
        }
        scene ??= OrNull.Arrange(document, Options(true) with { MaxNodes = 4 });
        Assert.NotNull(scene);
        Assert.Equal(count, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(rows, document.NodeCount);
        Assert.Equal(source, document.SourceText);
    }

    /// <summary>13.0.0 draws both with <c>limits.maxNodes</c> 2: it counts classes alone. Our notes have as much room of their own.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NotesAndClasses_HaveANodeBudgetEach(bool noteFirst) {
        const string note = "note for A \"One\"\nnote for A \"Two\"";
        string source = "classDiagram\nclass A\n" + (noteFirst ? note + "\nclass B" : "class B\n" + note);
        using var context = new MermaidParserContext();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), Options(true) with { MaxNodes = 2 }));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Note));
        foreach (string excess in (string[])["class C", "note for A \"Three\""]) {
            MermaidDocument document = context.ParseReused(source + "\n" + excess);
            Assert.Null(OrNull.Arrange(document, Options(true) with { MaxNodes = 2 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
            Assert.EndsWith(document.Text(error.Span).ToString(), excess, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("-->")]
    [InlineData("<-->")]
    [InlineData("--()")]
    public void EdgeBudget_CountsAllMarkerFormsAndSupportsRetries(string op) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nA " + op + " B");
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, Options(true) with { MaxEdges = 0 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyEdges, error.Code);
            Assert.Equal(op, document.Text(error.Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true) with { MaxEdges = 1 }));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
    }

    /// <summary>13.0.0 draws both with <c>limits.maxEdges</c> 1: a note is no relationship.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Notes_TakeNoEdgeBudget(bool noteFirst) {
        const string note = "note for A \"Important\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A\nclass B\n" + (noteFirst ? note + "\nA --> B" : "A --> B\n" + note));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true) with { MaxEdges = 1 }));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void NamespaceDepth_AllowsLeavesAtTheLastLevelAndReportsTheExcessGroup() {
        const string source = "classDiagram\nnamespace Outer {\nnamespace Inner {\nclass A\n}\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, Options(true) with { MaxDepth = 1 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.NestingTooDeep, error.Code);
            Assert.Equal("namespace Inner {\nclass A\n}", document.Text(error.Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true) with { MaxDepth = 2, MaxNodes = 3 }));
        Assert.Contains(scene.Parts, part => part.Id == "A");
    }

    [Fact]
    public void MemberLists_UseTheHostBudgetAndPreserveRowsOnRetry() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A {\n+one\n+two\n+three()\n}");
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, Options(true) with { MaxNodes = 2 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyStatements, error.Code);
            Assert.Equal("+three()", document.Text(error.Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true) with { MaxNodes = 3 }));
        Assert.Equal("A\n+one\n+two\n+three()", Assert.Single(scene.Parts).Text);
    }

    [Theory]
    [InlineData("classDef one fill:#ddeeff\nclassDef two fill:#ffeecc", "classDef two fill:#ffeecc")]
    [InlineData("style A fill:#ddeeff\nstyle B fill:#ffeecc", "style B fill:#ffeecc")]
    [InlineData("cssClass \"A\" one\ncssClass \"B\" two", "cssClass \"B\" two")]
    [InlineData("cssClass \"A\" one\ncssClass \"A\" two", "cssClass \"A\" two")]
    [InlineData("class A:::one\nclass A:::two", "two")]
    public void StyleBudgets_ReportTheExcessEntryAndAllowRetainedDocumentRetry(string styles, string offending) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A\nclass B\n" + styles);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 1 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.StyleLimitExceeded, error.Code);
            Assert.Equal(offending, document.Text(error.Span).ToString());
        }
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 2 }));
    }

    [Fact]
    public void StyleUpdates_DoNotConsumeAnotherTableEntry() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A:::one\nclassDef one fill:#ddeeff\nclassDef one stroke:#123456\nstyle A color:#654321\nstyle A stroke-width:2");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 1 }));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("nodes-513")]
    [InlineData("edges-1025")]
    [InlineData("members-129")]
    [InlineData("notes-17")]
    [InlineData("definitions-33")]
    [InlineData("inline-9")]
    [InlineData("source-over-32K")]
    public void PixelDefaults_ExceedTheOldCellCaps(string example) {
        string body = example switch {
            "nodes-513" => string.Join('\n', Enumerable.Range(0, 513).Select(i => "class C" + i)),
            "edges-1025" => string.Join('\n', Enumerable.Range(0, 1025).Select(i => "A --> B : e" + i)),
            "members-129" => "class A {\n" + string.Join('\n', Enumerable.Range(0, 129).Select(i => "+field" + i)) + "\n}",
            "notes-17" => "class A\n" + string.Join('\n', Enumerable.Range(0, 17).Select(i => "note for A \"note" + i + "\"")),
            "definitions-33" => "class A\n" + string.Join('\n', Enumerable.Range(0, 33).Select(i => "classDef c" + i + " fill:#ddeeff")),
            "inline-9" => "class A\n" + string.Join('\n', Enumerable.Range(0, 9).Select(i => "class A:::c" + i)),
            _ => "class A {\n" + string.Join('\n', Enumerable.Range(0, 90).Select(i => "+field" + i + " " + new string('a', 360))) + "\n}",
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + body);
        PixelGraph? graph = ClassLayout.Arrange(document, new PixelLayoutOptions());
        Assert.NotNull(graph);
        Assert.Empty(document.Diagnostics.ToArray());
        // Styles have one limit in cells and pixels.
        bool drawn = example is "definitions-33" or "inline-9";
        Assert.Equal(drawn, ClassLayout.Arrange(document, 80, out _));
        Assert.Equal(drawn, document.Diagnostics.IsEmpty);
    }

    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
}
