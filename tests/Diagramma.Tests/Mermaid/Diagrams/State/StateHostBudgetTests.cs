using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateHostBudgetTests {
    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
    private static string Nodes(int count) => "stateDiagram-v2\n" + string.Join('\n', Enumerable.Range(0, count).Select(i => "S" + i));
    private static string Nested(int count) => "stateDiagram-v2\n"
        + string.Concat(Enumerable.Range(0, count).Select(i => $"state G{i} {{\n"))
        + "Leaf\n" + string.Concat(Enumerable.Repeat("}\n", count));

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void NodeBudget_ReportsTheFirstExcessStateAndRetainsTheTree(int count) {
        using var context = new MermaidParserContext();
        string source = Nodes(count);
        MermaidDocument document = context.ParseReused(source);
        int rows = document.NodeCount;
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxNodes = 3 });
        if (count > 3) {
            Assert.Null(scene);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyNodes, diagnostic.Code);
            Assert.Equal("S3", document.Text(diagnostic.Span).ToString());
            scene = OrNull.Arrange(document, Options(true) with { MaxNodes = 4 });
        }
        Assert.NotNull(scene);
        Assert.Equal(count, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(rows, document.NodeCount);
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void InitialAndFinalMarkers_ConsumeTheNodeBudget() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\n[*] --> A\nA --> [*]");
        Assert.Null(OrNull.Arrange(document, Options(true) with { MaxNodes = 2 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyNodes, diagnostic.Code);
        Assert.Equal("[*]", document.Text(diagnostic.Span).ToString());
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxNodes = 3 });
        Assert.NotNull(scene);
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void EdgeBudget_IncludesZeroAndReportsTheExcessOperator(int count) {
        using var context = new MermaidParserContext();
        string source = "stateDiagram-v2\nA\nB\n" + string.Join('\n', Enumerable.Range(0, count).Select(i => $"A --> B: Link {i}"));
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxEdges = 1 });
        if (count > 1) {
            Assert.Null(scene);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyEdges, diagnostic.Code);
            Assert.Equal("-->", document.Text(diagnostic.Span).ToString());
            Assert.Equal(source.LastIndexOf("-->", StringComparison.Ordinal), diagnostic.Span.Start);
            scene = OrNull.Arrange(document, Options(true) with { MaxEdges = 2 });
        }
        if (count == 0)
            scene = OrNull.Arrange(document, Options(true) with { MaxEdges = 0 });
        Assert.NotNull(scene);
        Assert.Equal(count, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>13.0.0 draws both with <c>limits.maxEdges</c> 1: a note is no transition.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Notes_TakeNoEdgeBudget(bool noteFirst) {
        using var context = new MermaidParserContext();
        const string note = "note right of A: Important";
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA\nB\n" + (noteFirst ? note + "\nA --> B" : "A --> B\n" + note));
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxEdges = 1 });
        Assert.NotNull(scene);
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note && part.Text == "Important");
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ANote_IsDrawnWithoutAnyEdgeBudget() =>
        Assert.NotNull(MermaidDiagram.Arrange("stateDiagram-v2\nA\nnote right of A: Important", Options(true) with { MaxEdges = 0 }));

    [Fact]
    public void EarlierNotes_LeaveALaterStateItsRoom() {
        PixelScene scene = MermaidDiagram.Arrange("stateDiagram-v2\nA\nnote right of A: Important\nB", Options(true) with { MaxNodes = 2 });
        Assert.NotNull(scene);
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Notes_HaveANodeBudgetOfTheirOwnAndCanExceedSixteen(bool modern) {
        using var context = new MermaidParserContext();
        string source = "stateDiagram-v2\nA\n" + string.Join('\n', Enumerable.Range(0, 17).Select(i => $"note right of A: Note {i}"));
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, Options(modern) with { MaxNodes = 16 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyNodes, diagnostic.Code);
        Assert.Equal("note right of A: Note 16", document.Text(diagnostic.Span).ToString());
        PixelScene? scene = OrNull.Arrange(document, Options(modern) with { MaxNodes = 17, MaxEdges = 0 });
        Assert.NotNull(scene);
        Assert.Equal(17, scene.Parts.Count(part => part.Kind == ScenePartKind.Note));
        Assert.Contains("Note 16", SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void DepthBudget_IsInclusiveAndReportsTheExcessComposite(int depth) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nested(depth));
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxDepth = 2 });
        if (depth > 2) {
            Assert.Null(scene);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.SubgraphTooDeep, diagnostic.Code);
            Assert.StartsWith("state G2", document.Text(diagnostic.Span).ToString());
            scene = OrNull.Arrange(document, Options(true) with { MaxDepth = 3 });
        }
        Assert.NotNull(scene);
        Assert.Equal(depth, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Single(scene.Parts, part => part.Id == "Leaf");
    }

    [Fact]
    public void ParallelRegions_CountAsGroupsAndNotAsStates() {
        using var context = new MermaidParserContext();
        const string source = "stateDiagram-v2\nstate Parallel {\nA\n--\nB\n}";
        MermaidDocument document = context.ParseReused(source);
        // The composite, A and B, as 13.0.0 counts them with limits.maxNodes.
        Assert.Null(OrNull.Arrange(document, Options(true) with { MaxNodes = 2 }));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
        document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, Options(true) with { MaxDepth = 1 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.SubgraphTooDeep, diagnostic.Code);
        Assert.False(diagnostic.Span.IsEmpty);
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxNodes = 3, MaxDepth = 2 });
        Assert.NotNull(scene);
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
    }

    [Fact]
    public void DefaultPixels_AcceptNineCompositesAndLongCommentSource() {
        using var context = new MermaidParserContext();
        string source = Nested(9) + "%% " + new string('x', 32_768);
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, Options(true));
        Assert.NotNull(scene);
        Assert.Equal(9, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Single(scene.Parts, part => part.Id == "Leaf");
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LargeInputs_ReachTheExplicitVertexGuardInsteadOfOldLowererCaps(bool transitions) {
        using var context = new MermaidParserContext();
        string source = transitions ? "stateDiagram-v2\n" + string.Join('\n', Enumerable.Range(0, 1025).Select(i => $"A --> B: Link {i}")) : Nodes(513);
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, Options(true) with { MaxVertices = 1 }));
        Assert.Equal(DiagnosticCode.TooManyVertices, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultPixels_RenderMoreThan512IndependentStates(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nodes(513));
        PixelScene? scene = OrNull.Arrange(document, Options(modern));
        Assert.NotNull(scene);
        Assert.Equal(513, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Contains(scene.Parts, part => part.Id == "S512" && part.Text == "S512");
        Assert.Contains(">S512</text>", SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void LargerPixelBudgets_PreserveCellNoteDepthAndSourceLimits() {
        Assert.False(MermaidDiagram.TryArrangeText(Nested(Diagramma.Mermaid.Diagrams.MermaidLimits.MaxDepth + 1), out _, new TextLayoutOptions { Width = 120 }));
        Assert.False(MermaidDiagram.TryArrangeText(Nodes(1) + "\n%% " + new string('x', SceneParser.MaxCellSourceLength), out _, new TextLayoutOptions { Width = 120 }));
    }
}
