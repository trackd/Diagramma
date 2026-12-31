using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassBareReferenceTests {
    [Theory]
    [InlineData("Ignored")]
    [InlineData("Ignored~T~")]
    [InlineData("title Inline title")]
    [InlineData("A b c")]
    [InlineData("`Ignored class name`")]
    public void BareReferences_DoNotDeclareExtraClassesOrVisibleCaptions(string reference) {
        string source = "classDiagram\n" + reference + "\nclass A";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Scene(document, true);
        ScenePart node = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node);
        Assert.Equal("A", node.Id);
        Assert.Equal("A", node.Text);
        Assert.Equal(source, document.SourceText);
        foreach (ClassDiagram diagram in document.Descendants<ClassDiagram>())
            Assert.False(diagram.TryFindClass("Ignored", out _));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>Mermaid 13's class lexer reads these words as keywords, so the bare name ends before them and a line break must follow.</summary>
    [Theory]
    [InlineData("A\u2028direction TB", 2)]
    [InlineData("A\u2028foo direction LR", 2)]
    [InlineData("A class B", 2)]
    [InlineData("A style A fill:#f00", 2)]
    [InlineData("A\u2028classDef x fill:#f00", 2)]
    [InlineData("A note \"x\"", 2)]
    public void BareReferences_RejectAKeywordAfterTheName(string reference, int column) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + reference + "\nB");
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnexpectedToken, diagnostic.Code);
        Assert.Equal(13 + column, diagnostic.Span.Start);
    }

    [Theory]
    [InlineData("A direction TB")]
    [InlineData("A\u2028direction")]
    [InlineData("A classes noted")]
    [InlineData("A classy Bnote")]
    public void BareReferences_KeepWordsThatAreNoKeywordToken(string reference) {
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused("classDiagram\n" + reference + "\nB").HasErrors);
    }

    [Fact]
    public void BareGenericReference_DoesNotChangeAnExistingClassLabel() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A\nA~T~");
        ScenePart node = Assert.Single(Scene(document, true).Parts, part => part.Kind == ScenePartKind.Node);
        Assert.Equal("A", node.Text);
        Assert.Equal("A", node.Id);
        Assert.Equal("A", document.Text(node.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BareReferenceOnly_IsAnAcceptedEmptyDiagramStatement(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nIgnored");
        PixelScene scene = Scene(document, modern);
        Assert.Empty(scene.Parts);
        (int Width, int Height) size = scene.GetSize();
        Assert.InRange(size.Width, 1, 10000);
        Assert.InRange(size.Height, 1, 10000);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BareReferencesInsideNamespaces_AreRejectedWithoutMovingRealClasses(bool future) {
        string source = "classDiagram\n" + (future ? "" : "class A\n") + "namespace Group {\nA\n}\n" + (future ? "class A" : "");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnexpectedToken, error.Code);
        Assert.Equal("A", document.Text(error.Span).ToString());
        int classes = 0;
        foreach (ClassNode node in document.Descendants<ClassNode>()) {
            classes++;
            Assert.Equal("A", node.Id.ToString());
            Assert.False(node.TryGetNamespace(out _));
        }
        Assert.Equal(1, classes);
    }

    [Fact]
    public void IgnoredReferences_DoNotConsumeTheClassNodeBudget() {
        string source = "classDiagram\n" + string.Join('\n', Enumerable.Range(0, 600).Select(index => "Ignored" + index)) + "\nclass A";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal("A", Assert.Single(Scene(document, true).Parts).Id);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReferenceStatements_KeepRawNameAndGenericSpansWithoutCreatingClasses() {
        // Not `Alpha Beta~T, U~ %% comment`: Mermaid's comment takes the line break, and the backtick name would run on.
        const string source = "classDiagram\nAlpha Beta~T, U~\n%% comment\n`Literal name`\nnamespace Group {\nclass Actual\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var references = new List<ClassReferenceStatement>();
        foreach (ClassReferenceStatement reference in document.Descendants<ClassReferenceStatement>())
            references.Add(reference);
        Assert.Equal(2, references.Count);
        Assert.Equal("Alpha Beta", references[0].Name.ToString());
        Assert.Equal(source.IndexOf("Alpha Beta", StringComparison.Ordinal), references[0].NameSpan.Start);
        Assert.True(references[0].HasGenerics);
        Assert.Equal("T, U", references[0].Generics.ToString());
        Assert.Equal(source.IndexOf("T, U", StringComparison.Ordinal), references[0].GenericsSpan.Start);
        Assert.Equal("Literal name", references[1].Name.ToString());
        Assert.False(references[1].HasGenerics);
        Assert.Equal("`Literal name`", references[1].Node.Text.ToString());
        foreach (ClassReferenceStatement reference in references) {
            Assert.True(reference.Node.Parent.Is<ClassDiagram>());
        }
        foreach (ClassDiagram diagram in document.Descendants<ClassDiagram>()) {
            Assert.False(diagram.TryFindClass("AlphaBeta", out _));
            Assert.False(diagram.TryFindClass("Alpha Beta", out _));
            Assert.True(diagram.TryFindClass("Actual", out _));
        }
        Assert.Equal("Actual", Assert.Single(Scene(document, true).Parts, part => part.Kind == ScenePartKind.Node).Id);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WarmedReferenceParsing_PreservesSourceSpansWithoutAllocating() {
        const string source = "classDiagram\nAlpha . Beta~T~\n`Literal name`\nclass A";
        using var context = new MermaidParserContext();
        int names = 0;
        SourceSpan name = default;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            names = 0;
            foreach (ClassReferenceStatement reference in document.Descendants<ClassReferenceStatement>()) {
                names += reference.NameSpan.Length + reference.GenericsSpan.Length;
                name = reference.NameSpan;
            }
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal("Alpha . Beta".Length + "T".Length + "Literal name".Length, names);
        Assert.Equal(source.IndexOf("Literal name", StringComparison.Ordinal), name.Start);
    }

    [Fact]
    public void EarlierIgnoredReferences_DoNotStealTheDefiningClassSourceSpan() {
        const string source = "classDiagram\nA~T~\nclass A";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ScenePart node = Assert.Single(Scene(document, true).Parts);
        Assert.Equal("A", node.Text);
        Assert.Equal(source.LastIndexOf('A'), node.SourceSpan!.Value.Start);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TabSeparatedKeywords_RemainStatementsInsteadOfIgnoredNames(bool modern) {
        const string source = "classDiagram\nclass\tA\nclass\tB\ndirection\tLR\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, modern);
        Assert.Equal(new[] { "A", "B" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id));
        (Vector2 Min, Vector2 Max) a = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "A"));
        (Vector2 Min, Vector2 Max) b = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "B"));
        Assert.True(b.Min.X > a.Max.X);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TargetedNotes_FloatWhenUnresolvedAndBindWhenARealClassIsDeclared(bool declared) {
        string source = "classDiagram\nIgnored\nnote for Ignored \"Note\"\nclass A" + (declared ? "\nclass Ignored" : "");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, true);
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal("Note", note.Text);
        if (declared)
            Assert.Equal("Ignored", scene.Parts[note.From].Id);
        else
            Assert.Equal(-1, note.From);
        Assert.Equal(declared ? 2 : 1, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal("note for Ignored \"Note\"", document.Text(note.SourceSpan!.Value).ToString());
        foreach (ClassNote syntax in document.Descendants<ClassNote>())
            Assert.Equal("Ignored", syntax.Target.ToString());
        // A note that loses its line says so.
        Assert.Equal(declared ? [] : new[] { (DiagnosticSeverity.Warning, DiagnosticCode.InvalidNote) }, document.Diagnostics.ToArray().Select(static item => (item.Severity, item.Code)));
    }

    [Theory]
    [InlineData("A.B")]
    [InlineData("A.B.C")]
    [InlineData("Alpha . Beta")]
    [InlineData("Alpha Beta.Gamma Delta")]
    [InlineData("A.2")]
    [InlineData("A.B~T~")]
    public void DottedBareReferences_KeepRawSpansWithoutCreatingClasses(string name) {
        string source = "classDiagram\n" + name + "\nclass C";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        foreach (bool modern in new[] { false, true })
            Assert.Equal("C", Assert.Single(Scene(document, modern).Parts).Id);
        int references = 0;
        foreach (ClassReferenceStatement reference in document.Descendants<ClassReferenceStatement>()) {
            references++;
            Assert.Equal(name, reference.Node.Text.ToString());
            Assert.Equal(source.IndexOf(name, StringComparison.Ordinal), reference.NameSpan.Start);
            Assert.Equal(name.EndsWith("~T~", StringComparison.Ordinal) ? "A.B" : name, reference.Name.ToString());
            Assert.Equal(name.EndsWith("~T~", StringComparison.Ordinal), reference.HasGenerics);
        }
        Assert.Equal(1, references);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(".A")]
    [InlineData("A.")]
    [InlineData(".")]
    [InlineData("A.$B", "$B")] // Mermaid reports the token its name does not take
    public void MalformedDottedReferences_ReportOriginalNameAndRecover(string name, string? reported = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + name + "\nclass C");
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidIdentifier, error.Code);
        Assert.Equal(reported ?? name, document.Text(error.Span).ToString());
        int nodes = 0;
        foreach (ClassNode node in document.Descendants<ClassNode>()) {
            nodes++;
            Assert.Equal("C", node.Id.ToString());
        }
        Assert.Equal(1, nodes);
    }

    [Fact]
    public void DoubleDot_RemainsADependencyRelationWithRealEndpoints() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nA..B\nclass C");
        PixelScene scene = Scene(document, true);
        Assert.Equal(new[] { "A", "B", "C" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("A", scene.Parts[edge.From].Id);
        Assert.Equal("B", scene.Parts[edge.To].Id);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
