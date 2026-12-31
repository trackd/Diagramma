namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassRelationBudgetTests {
    [Theory]
    [InlineData("-->")]
    [InlineData("<-->")]
    [InlineData("()--")]
    public void DecodedRelationBudget_PreservesBoundariesRetrySpansAndEndpoints(string arrow) {
        const string encoded = "&#65;&#66;&#10;&#67;&#68;";
        string source = Source(arrow, encoded);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 4 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(encoded, document.Text(error.Span).ToString());
            Assert.Equal(source.IndexOf(encoded, StringComparison.Ordinal), error.Span.Start);
        }
        foreach (int budget in new[] { 5, 6 }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = budget }));
            ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
            Assert.Equal("AB\nCD", edge.Text);
            Assert.Equal(arrow == "()--" ? "B" : "A", scene.Parts[edge.From].Text);
            Assert.Equal(arrow == "()--" ? "A" : "B", scene.Parts[edge.To].Text);
            Assert.Equal(source["classDiagram\n".Length..], document.Text(edge.SourceSpan!.Value).ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("-->", false)]
    [InlineData("-->", true)]
    [InlineData("<-->", false)]
    [InlineData("<-->", true)]
    [InlineData("()--", false)]
    [InlineData("()--", true)]
    public void LongRelations_RenderCompleteTextInBothAppearances(string arrow, bool modern) {
        string label = string.Join(' ', Enumerable.Repeat("Readable relationship", 30));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(arrow, label));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }));
        Assert.Equal(label, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("-->")]
    [InlineData("<-->")]
    [InlineData("()--")]
    public void SupplementaryEntities_CountDecodedUtf16InsteadOfRawSource(string arrow) {
        string encoded = string.Concat(Enumerable.Repeat("&#128512;", 65));
        string decoded = string.Concat(Enumerable.Repeat("\U0001F600", 65));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(arrow, encoded));
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 129 }));
        Assert.Equal(DiagnosticCode.TextTooLong, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 130 }));
        Assert.Equal(decoded, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("-->")]
    [InlineData("<-->")]
    [InlineData("()--")]
    public void DecodedControls_AreDroppedAsMermaidDrawsThem(string arrow) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(arrow, "First&#7;Second"));
        for (int retry = 0; retry < 2; retry++)
            Assert.Contains(Assert.IsType<PixelScene>(OrNull.Arrange(document)).Parts, part => part.Text == "FirstSecond");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("-->")]
    [InlineData("<-->")]
    [InlineData("()--")]
    public void EmptyRelations_RemainValidAtTheMinimumHostBudget(string arrow) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nA " + arrow + " B");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 1 }));
        Assert.Equal(string.Empty, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void CellRelations_TakeLabelsUpToMermaidsLimit() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("-->", new string('A', 513)));
        Assert.True(ClassLayout.Arrange(document, 100, out TextScene? scene));
        // The class A too, in its box.
        Assert.Equal(514, scene!.ToText(CellCharset.Unicode).AsSpan().Count('A'));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("-->")]
    [InlineData("<-->")]
    [InlineData("()--")]
    public void RichRelationBudget_CountsVisibleTextAndRetainsFormatting(string arrow) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(arrow, "\"`**Important**`\""));
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 8 }));
        Assert.Equal(DiagnosticCode.TextTooLong, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 9 }));
        Assert.Equal("Important", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
        var svg = System.Xml.Linq.XDocument.Parse(Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Important" && (string?)element.Attribute("font-weight") == "bold");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static string Source(string arrow, string label) => "classDiagram\nA " + arrow + " B : " + label;
}
