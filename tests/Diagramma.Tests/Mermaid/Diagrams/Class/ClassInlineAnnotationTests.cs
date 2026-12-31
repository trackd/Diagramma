namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassInlineAnnotationTests {
    [Theory]
    [InlineData("A", "A", "A")]
    [InlineData("A[\"Custom\"]", "A", "Custom")]
    [InlineData("A~T~", "A", "A<T>")]
    [InlineData("`Literal name`", "Literal name", "Literal name")]
    [InlineData("A B", "A B", "AB")]
    public void InlineAnnotations_KeepTypedOwnerAndExactSourceSpans(string reference, string id, string label) {
        string source = "classDiagram\nclass " + reference + " << interface >>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ClassDeclaration declaration = Assert.Single(All<ClassDeclaration>(document));
        ClassAnnotation annotation = Assert.Single(All<ClassAnnotation>(document));
        Assert.Equal(id, annotation.Owner.Id.ToString());
        Assert.Equal(declaration.Owner.Node, annotation.Owner.Node);
        Assert.Equal("interface", annotation.Name.ToString());
        Assert.Equal("<< interface >>", annotation.Node.Text.ToString());
        Assert.Equal(source.IndexOf("interface", StringComparison.Ordinal), annotation.NameSpan.Start);
        Assert.Equal(9, annotation.NameSpan.Length);
        Assert.Equal(annotation.Node, Assert.Single(Children(declaration)).Node);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Equal("«interface»\n" + label, Assert.Single(scene.Parts).Text);
        }
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InlineBodyAnnotations_KeepNamespaceOwnershipAndSourceOrder(bool namespaced) {
        string source = "classDiagram\n" + (namespaced ? "namespace Group {\n" : "") +
            "class A~T~ <<interface>> {\n<<my service>>\n+run()\n}\n" + (namespaced ? "}\n" : "") +
            "class A[\"Renamed\"]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        List<ClassDeclaration> declarations = All<ClassDeclaration>(document);
        Assert.Equal(2, declarations.Count);
        Assert.Equal(new[] { "interface", "my service" }, Children(declarations[0]).Select(item => item.Name.ToString()));
        Assert.Equal(declarations[0].Owner.Node, declarations[1].Owner.Node);
        Assert.Equal(namespaced, declarations[0].Owner.TryGetNamespace(out _));
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Equal("«interface»\n«my service»\nRenamed<T>\n+run()", Assert.Single(scene.Parts, part => part.Id == "A").Text);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(" interface ")]
    [InlineData("my service")]
    [InlineData("service.v2 / sample")]
    public void BodyAnnotations_PreserveFreeFormPayloadSpans(string payload) {
        using var context = new MermaidParserContext();
        string source = "classDiagram\nclass A {\n<<" + payload + ">>\n}";
        MermaidDocument document = context.ParseReused(source);
        ClassAnnotation annotation = Assert.Single(All<ClassAnnotation>(document));
        Assert.Equal(payload, annotation.Name.ToString());
        Assert.Equal(source.IndexOf("<<", StringComparison.Ordinal) + 2, annotation.NameSpan.Start);
        Assert.Equal(payload.Length, annotation.NameSpan.Length);
        Assert.Equal("<<" + payload + ">>", annotation.Node.Text.ToString());
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("<< interface >> A")]
    [InlineData("<<interface>>A")]
    public void StandaloneAnnotations_TrimOnlyPayloadDelimiterWhitespace(string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A\n" + statement);
        ClassAnnotation annotation = Assert.Single(All<ClassAnnotation>(document));
        Assert.Equal("interface", annotation.Name.ToString());
        Assert.Equal(statement, annotation.Node.Text.ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("class A <<>>")]
    [InlineData("class A <<my service>>")]
    [InlineData("class A <<service.v2>>")]
    [InlineData("class A <<first>> <<second>>")]
    [InlineData("class A <<interface>>:::hot")]
    [InlineData("class A:::hot <<interface>>")]
    [InlineData("class A[\"Label\"]:::hot <<interface>>")]
    [InlineData("<<my service>> A")]
    public void InvalidAnnotationForms_RecoverWithoutPhantomDeclarations(string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + statement + "\nclass Actual");
        Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("Actual", Assert.Single(All<ClassNode>(document)).Id.ToString());
        Assert.Empty(All<ClassAnnotation>(document));
    }

    [Theory]
    [InlineData("class A[\"Literal <<interface>> label\"]")]
    [InlineData("class `A<<interface>>`")]
    public void QuotedAnnotationLikeText_DoesNotCreateAnnotations(string declaration) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + declaration);
        Assert.Empty(All<ClassAnnotation>(document));
        Assert.Single(All<ClassNode>(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void InlineAnnotationBudget_RetainsExactPayloadSpanAcrossRetries() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A << interface >>");
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 12 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal("interface", document.Text(error.Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 13 }));
        Assert.Equal("«interface»\nA", Assert.Single(scene.Parts).Text);
    }

    [Theory]
    [InlineData("#lt;#lt;interface#gt;#gt;", "<<interface>>")]
    [InlineData("#35;tag", "#tag")]
    [InlineData("#9829;love", "\u2665love")]
    [InlineData("T#amp;#unknown;", "T&#unknown;")]
    public void AnnotationCodes_AreDecodedAsMermaidDrawsThem(string payload, string drawn) {
        // Only a body line holds codes: Mermaid 13 reads it as a member line (member.ts), whose token value has them as
        // references, and draws it through readLabel (layout/box.ts).
        string body = "class A {\n<<" + payload + ">>\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + body);
        Assert.Equal(payload, Assert.Single(All<ClassAnnotation>(document)).Name.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("«" + drawn + "»\nA", Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Matches(System.Text.RegularExpressions.Regex.Escape("«" + drawn + "»") + " *│\n *│ *A ", MermaidDiagram.ArrangeText("classDiagram\n" + body)!.ToText());
        // `<<…>> A` and `class A <<…>>` take one alphanumeric token, which a code's placeholder is not (rules.ts).
        foreach (string statement in new[] { "class A\n<<" + payload + ">> A", "class A <<" + payload + ">>" })
            Assert.True(context.ParseReused("classDiagram\n" + statement).HasErrors, statement);
    }

    [Theory]
    [InlineData("class A << interface >>")]
    [InlineData("namespace Group {\nclass A~T~ <<interface>> {\n<<my service>>\n+run()\n}\n}")]
    [InlineData("class A\n<< interface >> A")]
    public void ReusedAnnotationContexts_ParseWithoutAllocating(string body) {
        string source = "classDiagram\n" + body;
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        Assert.Empty(context.ParseReused(source).Diagnostics.ToArray());
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T item in document.Descendants<T>())
            result.Add(item);
        return result;
    }

    private static List<ClassAnnotation> Children(ClassDeclaration declaration) {
        var result = new List<ClassAnnotation>();
        foreach (ClassAnnotation item in declaration.Annotations)
            result.Add(item);
        return result;
    }
}
