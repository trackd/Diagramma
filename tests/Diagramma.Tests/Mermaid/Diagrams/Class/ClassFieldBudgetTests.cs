using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassFieldBudgetTests {
    [Theory]
    [InlineData("header")]
    [InlineData("member")]
    public void DecodedFields_RespectBoundariesAndRetryAtOriginalSpans(string kind) {
        const string encoded = "&#65;&#66;&#67;&#68;";
        string source = Source(kind, encoded);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 3 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(kind == "header" ? "\"" + encoded + "\"" : encoded, document.Text(error.Span).ToString());
        }
        foreach (int budget in new[] { 4, 5 }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = budget }));
            Assert.Equal(kind == "header" ? "ABCD" : "A\nABCD", Assert.Single(scene.Parts, part => part.Id == "A").Text);
        }
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("header", false)]
    [InlineData("header", true)]
    [InlineData("member", false)]
    [InlineData("member", true)]
    [InlineData("generic", false)]
    [InlineData("generic", true)]
    public void LongFields_RenderCompleteTextInBothAppearances(string kind, bool modern) {
        string field = kind == "generic" ? string.Join(',', Enumerable.Repeat("Type", 110)) : string.Join(' ', Enumerable.Repeat("Readable field", 45));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(kind, field));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }));
        string expected = kind == "generic" ? "A<" + field + ">" : kind == "member" ? "A\n" + field : field;
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Id == "A").Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("class A B~T~", "AB", "AB<T>", "A B~T~")]
    [InlineData("class `Literal name`~T~", "Literal name", "Literal name<T>", "Literal name`~T~")]
    public void GenericHeaders_CountDisplayedNamesAndRetainIdentity(string declaration, string id, string expected, string authored) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + declaration);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = expected.Length - 1 }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
        Assert.Equal(authored, document.Text(error.Span).ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = expected.Length }));
        ScenePart node = Assert.Single(scene.Parts);
        Assert.Equal(id, node.Id);
        Assert.Equal(expected, node.Text);
    }

    [Theory]
    [InlineData("+run() Result", "+run() : Result")]
    [InlineData("+List~T~ items", "+List<T> items")]
    public void MemberBudgets_CountCompletedDisplayFormatting(string authored, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("member", authored));
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = expected.Length - 1 }));
        Assert.Equal(authored, document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = expected.Length }));
        Assert.Equal("A\n" + expected, Assert.Single(scene.Parts).Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnnotationHeaders_CountCombinedTextBeforeJoining(bool multiple) {
        string source = "classDiagram\nclass A\n<<service>> A" + (multiple ? "\n<<entity>> A" : "");
        string expected = multiple ? "«service»\n«entity»\nA" : "«service»\nA";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = expected.Length - 1 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(multiple ? "entity" : "service", document.Text(error.Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = expected.Length }));
        Assert.Equal(expected, Assert.Single(scene.Parts).Text);
    }

    [Theory]
    [InlineData("header")]
    [InlineData("member")]
    public void SupplementaryEntities_CountDecodedUtf16InsteadOfRawSource(string kind) {
        string encoded = string.Concat(Enumerable.Repeat("&#128512;", 65));
        string decoded = string.Concat(Enumerable.Repeat("\U0001F600", 65));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(kind, encoded));
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 129 }));
        Assert.Equal(DiagnosticCode.TextTooLong, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 130 }));
        Assert.Equal(kind == "header" ? decoded : "A\n" + decoded, Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void HeadersAndMemberRows_HaveIndependentBudgets() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A[\"ABCD\"] {\nABCD\nABCD\n}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 4 }));
        Assert.Equal("ABCD\nABCD\nABCD", Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ImplicitHeaders_UseTheBudgetWhileShortExplicitLabelsCanReplaceLongIds() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass LongIdentifier");
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 13 }));
        Assert.Equal("LongIdentifier", document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 14 }));
        document = context.ParseReused("classDiagram\nclass LongIdentifier[\"ok\"]");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 2 }));
        Assert.Equal("ok", Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void NamespaceCaptions_UseHostBudgetAndPreserveContainment() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace Wide {\nclass A\n}");
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 3 }));
        Assert.Equal("Wide", document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 4 }));
        ScenePart group = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
        ScenePart node = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node);
        Assert.Equal("Wide", group.Text);
        Assert.Equal("A", node.Id);
        (Vector2 Min, Vector2 Max) groupBounds = scene.PartBounds(scene.Parts.ToList().IndexOf(group));
        (Vector2 Min, Vector2 Max) nodeBounds = scene.PartBounds(scene.Parts.ToList().IndexOf(node));
        Assert.InRange(nodeBounds.Min.X, groupBounds.Min.X, groupBounds.Max.X);
        Assert.InRange(nodeBounds.Max.X, groupBounds.Min.X, groupBounds.Max.X);
        Assert.InRange(nodeBounds.Min.Y, groupBounds.Min.Y, groupBounds.Max.Y);
        Assert.InRange(nodeBounds.Max.Y, groupBounds.Min.Y, groupBounds.Max.Y);
    }

    [Fact]
    public void RichHeaders_CountVisibleTextAndRetainBoldFormatting() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A[\"`**Important**`\"]");
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 8 }));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 9 }));
        Assert.Equal("Important", Assert.Single(scene.Parts).Text);
        var svg = System.Xml.Linq.XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Important" && (string?)element.Attribute("font-weight") == "bold");
    }

    [Theory]
    [InlineData("header")]
    [InlineData("member")]
    [InlineData("generic")]
    public void CellFields_RetainTheirLegacyLimitsAndDiagnostics(string kind) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(kind, new string('T', MermaidLimits.MaxLabelLength + 1)));
        Assert.False(ClassLayout.Arrange(document, 100, out _));
        Assert.Equal(DiagnosticCode.InvalidLabelText, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData("header")]
    [InlineData("member")]
    [InlineData("generic")]
    public void FieldControls_AreDroppedWhenDecodedAndRefusedWhenRaw(string kind) {
        string field = kind == "generic" ? "AA\u0007BB" : "AA&#7;BB";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(kind, field));
        Assert.Equal(kind == "generic", document.HasErrors);
        for (int retry = 0; retry < 2; retry++) {
            PixelScene? scene = OrNull.Arrange(document);
            if (kind == "generic") {
                Assert.Null(scene);
                Assert.Equal("\u0007", document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
            }
            else {
                Assert.Contains(Assert.IsType<PixelScene>(scene).Parts, part => part.Text?.Contains("AABB", StringComparison.Ordinal) == true);
            }
        }
    }

    [Fact]
    public void GenericControlValidation_RejectsTabsAllowedByTheSourceLexer() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("generic", "AA\tBB"));
        Assert.False(document.HasErrors);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.InvalidLabelText, error.Code);
            Assert.Equal("A~AA\tBB~", document.Text(error.Span).ToString());
        }
    }

    [Fact]
    public void EmptyExplicitHeaders_RemainValidAtTheMinimumBudget() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("header", string.Empty));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 1 }));
        Assert.Equal(string.Empty, Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("header", false)]
    [InlineData("header", true)]
    [InlineData("member", false)]
    [InlineData("member", true)]
    [InlineData("generic", false)]
    [InlineData("generic", true)]
    public void LongFields_WrapIntoVisibleGeometryWithoutLosingCharacters(string kind, bool modern) {
        string field = kind == "generic" ? string.Join(',', Enumerable.Repeat("Type", 110)) : string.Join(' ', Enumerable.Repeat("Readable field", 45));
        string expected = kind == "generic" ? "A<" + field + ">" : kind == "member" ? "A\n" + field : field;
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = modern ? 160 : 240 };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(kind, field));
        Assert.True(ClassLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.InRange(size.X, 1, options.Width!.Value + 100);
        Assert.True(builder.Labels.Count > 2);
        Assert.Equal(expected.Replace(" ", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal), string.Concat(builder.Labels.Select(label => label.Value)).Replace(" ", "", StringComparison.Ordinal));
        foreach (GeometryLabel label in builder.Labels) {
            if (kind == "generic")
                Assert.True(label.Value.EndsWith(',') || label.Value.EndsWith('>'));
            Assert.InRange(label.Left, -0.1f, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X + 0.1f);
            Assert.InRange(label.Y - (label.LineHeight / 2), -0.1f, size.Y);
            Assert.InRange(label.Y + (label.LineHeight / 2), 0, size.Y + 0.1f);
        }
        Assert.Equal(expected, Assert.Single(builder.Build(size.X, size.Y).Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void LongMethodContinuations_RemainInTheOperationsCompartment() {
        string parameters = string.Join(',', Enumerable.Repeat("parameter", 65));
        string method = "+run(" + parameters + ") Result";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("member", "field\n" + method));
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        PixelGraph.Box box = Assert.Single(graph.Boxes);
        Assert.Equal(2, box.Sections.Count);
        Assert.Equal("field", Assert.Single(Assert.Single(box.Sections[0])));
        Assert.True(box.Sections[1].Count > 1);
        string shown = string.Concat(box.Sections[1].Select(row => Assert.Single(row))).Replace(" ", "", StringComparison.Ordinal);
        Assert.Equal(("+run(" + parameters + ") : Result").Replace(" ", "", StringComparison.Ordinal), shown);
    }

    [Fact]
    public void CommaWrapping_PrefersSignatureBoundariesAndPreservesGraphemes() {
        const string text = "A\U0001F600,B\U0001F600,C\U0001F600";
        LabelFont font = new PixelLayoutOptions().Font;
        float width = font.Measure("A\U0001F600,B", false) + 0.1f;
        var wrapped = new PixelText(text.AsMemory(), font, width, false, breakLongWords: true, breakAtCommas: true);
        Assert.Equal(new[] { "A\U0001F600,", "B\U0001F600,", "C\U0001F600" }, wrapped.Lines.ToArray().Select(line => line.Text));
        Assert.Equal(text, string.Concat(wrapped.Lines.ToArray().Select(line => line.Text)));
        Assert.All(wrapped.Lines.ToArray(), line => Assert.InRange(line.Width, 0, width));
        var ordinary = new PixelText(text.AsMemory(), font, width, false, breakLongWords: true);
        Assert.NotEqual(wrapped.Lines[0].Text, ordinary.Lines[0].Text);
    }

    private static string Source(string kind, string field) => "classDiagram\n" + (kind switch {
        "header" => "class A[\"" + field + "\"]",
        "generic" => "class A~" + field + "~",
        _ => "class A {\n" + field + "\n}",
    });
}
