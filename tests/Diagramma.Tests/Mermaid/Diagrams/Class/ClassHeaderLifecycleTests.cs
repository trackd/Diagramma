using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassHeaderLifecycleTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirstMentionType_RemainsIndependentOfLaterLabelsAndReferences(bool genericFirst) {
        string first = genericFirst ? "class A~T~" : "class A";
        string source = "classDiagram\n" + first + "\nclass A[\"Custom\"]\nclass A~U~\nA~V~ : +run()\nA~W~ --> B\n<<service>> A~X~";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, true);
        Assert.Equal("«service»\nCustom" + (genericFirst ? "<T>" : "") + "\n+run()", Assert.Single(scene.Parts, part => part.Id == "A").Text);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("A", scene.Parts[edge.From].Id);
        Assert.Equal("B", scene.Parts[edge.To].Id);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("A~T~ --> B")]
    [InlineData("A~T~ : +run()")]
    [InlineData("class A~T~")]
    public void FirstMentionType_CanComeFromDeclarationsMembersOrRelationships(string first) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + first + "\nclass A~U~[\"Custom\"]");
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, Options(false)));
        Assert.Equal("Custom<T>", Assert.Single(graph.Boxes, box => box.Id == "A").Text.Whole);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Annotations_SurviveLabelUpdatesAndRenderInSourceOrder() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A~T~\n<<service>> A\nclass A[\"Custom\"]\n<<interface>> A\nclass A~U~\n<<service>> A");
        PixelScene scene = Scene(document, true);
        Assert.Equal("«service»\n«interface»\n«service»\nCustom<T>", Assert.Single(scene.Parts).Text);
        int annotations = 0;
        foreach (ClassAnnotation annotation in document.Descendants<ClassAnnotation>()) {
            annotations++;
            Assert.Equal("A", annotation.Owner.Id.ToString());
        }
        Assert.Equal(3, annotations);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RichCustomHeaders_KeepFormattingTypeAndAnnotations(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A~T~[\"`**Important**<br/>Second`\"] {\nfield\n+run()\n}\n<<service>> A\nclass A~U~");
        PixelScene scene = Scene(document, modern);
        Assert.Equal("«service»\nImportant\nSecond<T>\nfield\n+run()", Assert.Single(scene.Parts).Text);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XElement[] text = svg.Descendants().Where(element => element.Name.LocalName == "text").ToArray();
        Assert.Equal(new[] { "«service»", "Important", "Second<T>", "field", "+run()" }, text.Select(element => element.Value));
        Assert.Contains(text, element => element.Value == "Important" && (string?)element.Attribute("font-weight") == "bold");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CombinedHeaderBudget_UsesFinalLabelTypeAndAnnotationWithRetriableSpans(bool labelLast) {
        const string label = "class A[\"Custom\"]";
        const string annotation = "<<service>> A";
        string source = "classDiagram\nclass A~T~\n" + (labelLast ? annotation + "\n" + label : label + "\n" + annotation);
        const string expected = "«service»\nCustom<T>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, Options(false) with { MaxLabelLength = expected.Length - 1 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(labelLast ? "\"Custom\"" : "service", document.Text(error.Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(false) with { MaxLabelLength = expected.Length }));
        Assert.Equal(expected, Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void CellHeader_KeepsItsLabel() {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText("classDiagram\nclass A[\"Custom\"]\nclass A~T~\n<<service>> A", new TextLayoutOptions { Width = 100 }));
        // Mermaid 13 draws the annotation on its own line above the label; the type written later is kept, which it drops.
        Assert.Matches("«service» *│\n *│ *Custom<T> ", scene.ToText());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IgnoredLaterGenerics_DoNotConsumeTheHostBudget(bool genericFirst) {
        string source = "classDiagram\n" + (genericFirst ? "class A~T~" : "class A") + "\nclass A~" + new string('U', 700) + "~";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(false) with { MaxLabelLength = 4 }));
        Assert.Equal(genericFirst ? "A<T>" : "A", Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(modern)));
}
