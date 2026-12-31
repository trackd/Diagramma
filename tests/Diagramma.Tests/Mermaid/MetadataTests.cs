namespace Diagramma.Tests.Mermaid;

public sealed class MetadataTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedInvalidAccessibleTitles_AllocateNothingAfterTheirOriginalDiagnostic(bool tooLong) {
        string value = tooLong ? new string('x', SceneParser.MaxMetadataLength + 1) : "Bad \u0001 title";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\naccTitle: " + value + "\nA-->B");
        Assert.Null(OrNull.Arrange(document));
        long allocated = Allocations.Measure(() => OrNull.Arrange(document));
        Assert.Equal(0, allocated);
        Assert.Single(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacedInvalidAccessibleTitles_StillReportTheEarlierAuthoredValue(bool tooLong) {
        string value = tooLong ? new string('x', SceneParser.MaxMetadataLength + 1) : "Bad \u0001 title";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\naccTitle: " + value + "\naccTitle: Safe\nA-->B");
        Assert.Null(OrNull.Arrange(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(tooLong ? DiagnosticCode.MetadataTooLong : DiagnosticCode.InvalidLabelText, diagnostic.Code);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void RepeatedAccessibleTitles_KeepTheLastOwnedValueAfterContextReuse() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\naccTitle: First\naccTitle: Last\nA-->B");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        context.ParseReused("flowchart LR\naccTitle: Different\nX-->Y");
        Assert.Equal("Last", scene.AccessibleTitle);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedPixelMetadataFailures_KeepOneOriginalDiagnostic(bool tooLong) {
        string value = tooLong ? new string('x', SceneParser.MaxMetadataLength + 1) : "Bad \u0001 title";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\naccTitle: " + value + "\nA-->B");
        Assert.Null(OrNull.Arrange(document));
        Assert.Null(OrNull.Arrange(document));
        Assert.Null(OrNull.Arrange(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(tooLong ? DiagnosticCode.MetadataTooLong : DiagnosticCode.InvalidLabelText, diagnostic.Code);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData("flowchart TD\nA --> B")]
    [InlineData("stateDiagram-v2\nA --> B")]
    [InlineData("sequenceDiagram\nA->>B: text")]
    [InlineData("classDiagram\nA --> B")]
    [InlineData("erDiagram\nA ||--o{ B : has")]
    public void AccessibilityAndLeadingComments_PreserveSourceWithoutCreatingNodes(string body) {
        int header = body.IndexOf('\n');
        string source = "%% comment { ignored\n" + body[..header] + "\naccTitle: Example\naccDescr {\nFirst line\nSecond line\n}" + body[header..];
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        Assert.Same(source, scene.Source);
        Assert.Equal("Example", scene.AccessibleTitle);
        Assert.Equal("First line\nSecond line", scene.AccessibleDescription);
        Assert.DoesNotContain("accTitle", scene.ToText());
        Assert.DoesNotContain("First line", scene.ToText());
        Assert.DoesNotContain(scene.Shapes.ToArray(), shape => shape.Id is "accTitle" or "accDescr");
    }

    [Theory]
    [InlineData("flowchart TD\nA --> B")]
    [InlineData("sequenceDiagram\nA->>B: text")]
    [InlineData("zenuml\nA.b()")]
    public void AccessibilityBeforeTheHeader_IsNoDiagram(string body) {
        // Mermaid 13 looks for the diagram keyword after front matter, directives and comments only.
        const string metadata = "%% comment\naccTitle: Example\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(metadata + body);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal(metadata.IndexOf("accTitle", StringComparison.Ordinal), error.Span.Start);
        Assert.False(MermaidDiagram.TryArrangeText(metadata + body, out _));
    }

    [Theory]
    [InlineData("accDescr: one line", "one line")]
    [InlineData("accDescr { inline }", "inline")]
    public void AccessibilityDescriptions_AcceptBothSingleLineForms(string metadata, string expected) {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\n" + metadata + "\nA --> B")!;
        Assert.NotNull(scene);
        Assert.Equal(expected, scene.AccessibleDescription);
    }

    [Theory]
    [InlineData("accDescr {\nnever closed")]
    [InlineData("accTitle: \u001b[2J")]
    public void UnsupportedConfigurationOrInvalidMetadata_RetainsSourceFallback(string metadata) => Assert.False(MermaidDiagram.TryArrangeText("flowchart TD\n" + metadata + "\nA --> B", out _));
}
