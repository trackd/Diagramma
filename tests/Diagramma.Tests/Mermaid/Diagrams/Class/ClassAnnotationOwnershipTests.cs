namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassAnnotationOwnershipTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UndeclaredOwner_ReportsOriginalSpanWithoutCreatingAPhantomClass(bool forward) {
        string source = "classDiagram\n<<interface>> Ghost\n" + (forward ? "class Ghost\n" : "") + "class Actual";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnexpectedToken, error.Code);
        Assert.Equal(source.IndexOf("Ghost", StringComparison.Ordinal), error.Span.Start);
        Assert.Equal("Ghost", document.Text(error.Span).ToString());
        var classes = new List<string>();
        foreach (ClassNode node in document.Descendants<ClassNode>())
            classes.Add(node.Id.ToString());
        Assert.Equal(forward ? new[] { "Ghost", "Actual" } : new[] { "Actual" }, classes);
        int annotations = 0;
        foreach (ClassAnnotation _ in document.Descendants<ClassAnnotation>())
            annotations++;
        Assert.Equal(0, annotations);
        Assert.Null(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData("class A")]
    [InlineData("A : +run()")]
    [InlineData("A --> B")]
    public void PreviouslyDeclaredOwners_KeepAnnotationAndAuthoredSpans(string declaration) {
        const string annotation = "<<interface>> A";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + declaration + "\n" + annotation);
        Assert.Empty(document.Diagnostics.ToArray());
        var annotations = new List<ClassAnnotation>();
        foreach (ClassAnnotation item in document.Descendants<ClassAnnotation>())
            annotations.Add(item);
        ClassAnnotation actual = Assert.Single(annotations);
        Assert.Equal("A", actual.Owner.Id.ToString());
        Assert.Equal("interface", actual.Name.ToString());
        Assert.Equal(annotation, document.Text(actual.Node.Span).ToString());
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Contains(scene.Parts, part => part.Id == "A" && part.Text.Contains("«interface»", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void NamespaceAnnotation_IsRejectedWithoutReparentingExistingClass() {
        const string annotation = "<<interface>> A";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A\nnamespace Group {\n" + annotation + "\nclass B\n}");
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnexpectedToken, error.Code);
        Assert.Equal(annotation, document.Text(error.Span).ToString());
        int classes = 0;
        foreach (ClassNode node in document.Descendants<ClassNode>()) {
            classes++;
            if (node.Id.SequenceEqual("A")) {
                Assert.False(node.TryGetNamespace(out _));
            }
            else {
                Assert.Equal("B", node.Id.ToString());
                Assert.True(node.TryGetNamespace(out _));
            }
        }
        Assert.Equal(2, classes);
    }

    [Theory]
    [InlineData("class `Literal name`", "`Literal name`")]
    [InlineData("class A~T~", "A~T~")]
    [InlineData("class A B", "AB")]
    public void OwnerIdentity_PreservesLiteralGenericAndSpacedNames(string declaration, string target) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + declaration + "\n<<service>> " + target);
        Assert.Empty(document.Diagnostics.ToArray());
        int annotations = 0;
        foreach (ClassAnnotation item in document.Descendants<ClassAnnotation>()) {
            annotations++;
            Assert.Equal("service", item.Name.ToString());
        }
        Assert.Equal(1, annotations);
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReusedAnnotationParsing_DoesNotAllocate(bool declared) {
        string source = "classDiagram\n" + (declared ? "class A\n" : "") + "<<interface>> A\nclass B";
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        Assert.Equal(!declared, context.ParseReused(source).HasErrors);
    }
}
