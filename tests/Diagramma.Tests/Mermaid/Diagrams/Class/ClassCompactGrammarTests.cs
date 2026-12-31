using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassCompactGrammarTests {
    [Theory]
    [InlineData("class A {}", "A")]
    [InlineData("class A { +field }", "A\n+field")]
    [InlineData("class A{ +run() Result$ }", "A\n+run() : Result")]
    [InlineData("class A { +field; +run() }", "A\n+field; +run()")]
    [InlineData("class A <<interface>> {}", "«interface»\nA")]
    [InlineData("class A { <<interface>> }", "«interface»\nA")]
    [InlineData("class A[\"{ Label }\"] { +field }", "{ Label }\n+field")]
    [InlineData("class `A{B}` { +field }", "A{B}\n+field")]
    public void CompactBodies_KeepNativeMeaningAndExactDeclarationMemberSpans(string statement, string expected) {
        string source = "classDiagram\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ClassDeclaration declaration = Assert.Single(All<ClassDeclaration>(document));
        Assert.True(declaration.HasBody);
        Assert.Equal(statement, declaration.Node.Text.ToString());
        foreach (ClassMember member in All<ClassMember>(document)) {
            Assert.Equal(member.Text.ToString(), document.Text(member.TextSpan).ToString());
            Assert.DoesNotContain('}', member.Text.ToString());
            Assert.Equal(source.IndexOf(member.Text.ToString(), StringComparison.Ordinal), member.TextSpan.Start);
        }
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Equal(expected, Assert.Single(scene.Parts).Text);
        }
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("namespace A { namespace B { class X { +field } } }")]
    [InlineData("namespace A {\nnamespace B {\nclass X {\n+field }}}")]
    public void CompactNestedBlocks_PreserveLexicalOwnershipAndFullClosingRanges(string body) {
        string source = "classDiagram\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        List<ClassNamespace> groups = All<ClassNamespace>(document);
        Assert.Equal(2, groups.Count);
        Assert.Equal(body, groups[0].Node.Text.ToString());
        Assert.Equal(groups[0].Node, groups[1].Node.Parent);
        ClassDeclaration declaration = Assert.Single(All<ClassDeclaration>(document));
        Assert.Equal(groups[1].Node, declaration.Node.Parent);
        ClassMember member = Assert.Single(All<ClassMember>(document));
        Assert.Equal("+field", member.Text.ToString());
        Assert.Equal(source.IndexOf("+field", StringComparison.Ordinal), member.TextSpan.Start);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("X\n+field", Assert.Single(scene.Parts, part => part.Id == "X").Text);
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("namespace A { class B }")]
    [InlineData("namespace `A{B}` { class X }")]
    [InlineData("class A {\n+field }")]
    public void CompactClosingForms_RenderWithoutPhantomMembers(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + body);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.DoesNotContain(All<ClassMember>(document), member => member.Text.Contains('}'));
    }

    [Theory]
    [InlineData("class A {} class B {}")]
    [InlineData("namespace A { class B {} class C {} }")]
    [InlineData("class A {} invalid")]
    [InlineData("class A { +\"field}\" }")]
    [InlineData("class A { +field { data } }")]
    [InlineData("class A { +field")]
    [InlineData("class A; class B")]
    public void InvalidCompactStatements_RetainErrorsAndRecoverOnTheNextLine(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + body + "\nclass Recovered");
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
        // An unclosed class consumes subsequent member lines, as in the multiline grammar.
        if (!body.EndsWith("+field", StringComparison.Ordinal) && !body.Contains("{ data", StringComparison.Ordinal))
            Assert.Contains(All<ClassNode>(document), node => node.Id.SequenceEqual("Recovered"));
    }

    [Theory]
    [InlineData("class `A%%B`", "A%%B")]
    [InlineData("class `A\"B`", "A\"B")]
    [InlineData("class `A-->B`", "A-->B")]
    [InlineData("class `A}B`", "A}B")]
    public void BacktickNames_KeepCommentMarkersQuotesAndDelimitersLiteral(string body, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + body);
        ClassNode node = Assert.Single(All<ClassNode>(document));
        Assert.Equal(expected, node.Id.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(expected, Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MemberSemicolons_StayInsideOneAuthoredMember() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A { +field; +run() }");
        Assert.Equal("+field; +run()", Assert.Single(All<ClassMember>(document)).Text.ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LongIdentifiers_ParseWithoutCopiesAndUsePixelLabelBudgets(bool namespaced) {
        string name = new('A', 513);
        string source = "classDiagram\n" + (namespaced ? "namespace " + name + " { class X }" : "class " + name);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 512 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(name, document.Text(error.Span).ToString());
        }
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 513 }));
        document = context.ParseReused(source);
        // Text breaks a name wider than any drawing.
        Assert.Equal(513, MermaidDiagram.ArrangeText(document).ToText(CellCharset.Unicode).AsSpan().Count('A'));
    }

    [Fact]
    public void LongHiddenAliases_DoNotConsumeTheDisplayedHeaderBudget() {
        string name = new('A', 700);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass " + name + "[\"Short\"] {}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 5 }));
        Assert.Equal(name, Assert.Single(scene.Parts).Id);
        Assert.Equal("Short", Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReusedCompactAndLongNameParsing_DoesNotAllocate() {
        string source = "classDiagram\nnamespace A.B { class " + new string('C', 700) + " { +run() Result$ }}";
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        Assert.Empty(context.ParseReused(source).Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LongNamespaceNames_WrapReadablyWithoutChangingSemanticIdentity(bool modern) {
        string name = new('A', 513);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace " + name + " { class X }");
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, WrapWidth = 160 }, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel[] lines = builder.Labels.Where(label => label.Value != "X").ToArray();
        Assert.True(lines.Length > 2);
        Assert.Equal(name, string.Concat(lines.Select(label => label.Value)));
        Assert.All(lines, label => Assert.InRange(label.Width, 0, 160.1f));
        Assert.Equal(name, Assert.Single(builder.Build(size.X, size.Y).Parts, part => part.Kind == ScenePartKind.Group).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MarkdownLabelForms_ExposeInnerSourceSpansWithoutLosingDelimiters(bool compact) {
        string statement = "class A[\"`**{ Important }**`\"]" + (compact ? " { +field }" : "");
        string source = "classDiagram\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ClassDeclaration declaration = Assert.Single(All<ClassDeclaration>(document));
        Assert.Equal(TextForm.Quoted | TextForm.Markdown, declaration.LabelForm);
        Assert.Equal("**{ Important }**", declaration.Label.ToString());
        Assert.Equal(source.IndexOf("**", StringComparison.Ordinal), declaration.LabelSpan.Start);
        Assert.Equal(statement, declaration.Node.Text.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("{ Important }" + (compact ? "\n+field" : ""), Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("namespace A { note \"Details\" }", "Details")]
    [InlineData("namespace A { note \"Inside } literal\" }", "Inside } literal")]
    [InlineData("namespace A {\nnote \"First\nLast\" }", "First\nLast")]
    [InlineData("class X\nnamespace A { note for X \"Details\" }", "Details")]
    public void CompactNotes_CloseNamespacesWithoutConsumingBracesOrLosingSpans(string body, string expected) {
        string source = "classDiagram\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ClassNote note = Assert.Single(All<ClassNote>(document));
        Assert.Equal(expected, note.Text.ToString());
        Assert.Equal(source.IndexOf(expected, StringComparison.Ordinal), note.TextSpan.Start);
        Assert.EndsWith("\"", note.Node.Text.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Text == expected);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T value in document.Descendants<T>())
            result.Add(value);
        return result;
    }
}
