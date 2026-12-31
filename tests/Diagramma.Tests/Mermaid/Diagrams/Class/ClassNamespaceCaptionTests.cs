using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassNamespaceCaptionTests {
    [Theory]
    [InlineData("Shapes[\"Basic Shapes\"]", "Shapes", "Basic Shapes", TextForm.Plain)]
    [InlineData("Shapes [ \"Basic Shapes\" ]", "Shapes", "Basic Shapes", TextForm.Plain)]
    [InlineData("`Shapes Group`[\"Basic Shapes\"]", "Shapes Group", "Basic Shapes", TextForm.Backtick)]
    [InlineData("Shapes Group[\"Basic Shapes\"]", "Shapes Group", "Basic Shapes", TextForm.Plain)]
    [InlineData("Shapes[\"Basic &#83;hapes\"]", "Shapes", "Basic Shapes", TextForm.Plain)]
    public void NamespaceCaptions_KeepNamesLabelsFormsAndClassOwnership(string header, string name, string expected, TextForm form) {
        string source = Source(header);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ClassNamespace group = Assert.Single(Groups(document));
        Assert.Equal(name, group.Name.ToString());
        Assert.Equal(form, group.NameForm);
        Assert.True(group.HasLabel);
        Assert.Equal(TextForm.Quoted, group.LabelForm);
        Assert.Equal(source.IndexOf(name, StringComparison.Ordinal), group.NameSpan.Start);
        Assert.Equal(name.Length, group.NameSpan.Length);
        Assert.Equal(source.IndexOf('"') + 1, group.LabelSpan.Start);
        foreach (ClassNode node in document.Descendants<ClassNode>()) {
            Assert.True(node.TryGetNamespace(out ClassNamespace owner));
            Assert.Equal(group.Node, owner.Node);
        }
        foreach (bool modern in new[] { false, true }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(modern)));
            ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
            Assert.Equal(expected, part.Text);
            Assert.Equal("namespace " + header + " {\nclass A\n}", document.Text(part.SourceSpan!.Value).ToString());
            Assert.Contains(scene.Parts, part => part.Id == "A");
        }
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("Basic Shapes", "BasicShapes", TextForm.Plain)]
    [InlineData("`Basic Shapes`", "Basic Shapes", TextForm.Backtick)]
    [InlineData("`Shapes [Group]`", "Shapes [Group]", TextForm.Backtick)]
    public void UnlabeledNamespaces_KeepRawNamesAndUseTheCorrectWhitespaceIdentity(string header, string expected, TextForm form) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(header));
        ClassNamespace group = Assert.Single(Groups(document));
        Assert.False(group.HasLabel);
        Assert.True(group.LabelSpan.IsEmpty);
        Assert.True(group.Label.IsEmpty);
        Assert.Equal(form, group.NameForm);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("Shapes[Basic Shapes]")]
    [InlineData("Shapes[\"\"]")]
    [InlineData("Shapes[\"one\" \"two\"]")]
    [InlineData("Shapes[\"one\\\"two\"]")]
    [InlineData("\"Basic Shapes\"")]
    [InlineData("``")]
    public void InvalidNamespaceForms_RecoverWithoutCreatingAContainer(string header) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nnamespace " + header + " {\nclass Actual");
        Assert.Single(document.Diagnostics.ToArray());
        Assert.Empty(Groups(document));
        foreach (ClassNode node in document.Descendants<ClassNode>()) {
            Assert.Equal("Actual", node.Id.ToString());
            Assert.False(node.TryGetNamespace(out _));
        }
    }

    [Fact]
    public void NamespaceCaptionBudgets_UseDecodedTextAndRetainTheOriginalQuotedSpan() {
        const string authored = "\"Basic &#83;hapes\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("Shapes[" + authored + "]"));
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, Options(true) with { MaxLabelLength = 11 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(authored, document.Text(error.Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true) with { MaxLabelLength = 12 }));
        Assert.Equal("Basic Shapes", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("<b>Basic</b><br/>Shapes", "Basic\nShapes", false)]
    [InlineData("`**Basic Shapes**`", "Basic Shapes", true)]
    public void RichNamespaceCaptions_KeepMeasuredLinesAndPortableStyles(string authored, string expected, bool markdown) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("Shapes[\"" + authored + "\"]"));
        ClassNamespace group = Assert.Single(Groups(document));
        Assert.Equal(TextForm.Quoted | (markdown ? TextForm.Markdown : TextForm.Plain), group.LabelForm);
        foreach (bool modern in new[] { false, true }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(modern)));
            Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group).Text);
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == (markdown ? "Basic Shapes" : "Basic")
                && (string?)element.Attribute("font-weight") == "bold");
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void NestedCaptionOwnership_DoesNotChangeClassSourceIdentity() {
        const string source = "classDiagram\nnamespace Outer[\"Outside\"] {\nnamespace `Inner Group`[\"Inside\"] {\nclass A\n}\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        List<ClassNamespace> groups = Groups(document);
        Assert.Equal(2, groups.Count);
        Assert.Equal(groups[0].Node, groups[1].Node.Parent);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart node = Assert.Single(scene.Parts, part => part.Id == "A");
        Assert.Equal("A", document.Text(node.SourceSpan!.Value).ToString());
        Assert.Equal(new[] { "Outside", "Inside" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Group).Select(part => part.Text));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReusedNamespaceCaptionParsing_DoesNotAllocate() {
        string source = Source("`Shapes Group`[\"Basic &#83;hapes\"]");
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        Assert.Empty(context.ParseReused(source).Diagnostics.ToArray());
    }

    [Fact]
    public void DottedBacktickNamespace_ExpandsHierarchyAndRetainsDeclarationSpans() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("`Outer.Inner`[\"Caption\"]"));
        Assert.False(document.HasErrors);
        Assert.Equal("Outer.Inner", Assert.Single(Groups(document)).Name.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(new[] { "Outer", "Caption" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Group).Select(part => part.Text));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void LaterNamespaceDeclarations_ReparentTheClassWithoutReplacingItsFirstSourceIdentity() {
        const string source = "classDiagram\nnamespace First[\"First group\"] {\nclass X~T~\n}\nnamespace Second[\"Second group\"] {\nclass X~U~\nclass Y\n}\nclass X";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        List<ClassNamespace> groups = Groups(document);
        foreach (ClassNode node in document.Descendants<ClassNode>()) {
            Assert.True(node.TryGetNamespace(out ClassNamespace owner));
            Assert.Equal(groups[1].Node, owner.Node);
            if (node.Id.SequenceEqual("X"))
                Assert.Equal(source.IndexOf("X~T~", StringComparison.Ordinal), node.IdSpan.Start);
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        ScenePart x = Assert.Single(scene.Parts, part => part.Id == "X");
        Assert.Equal("X<T>", x.Text);
        Assert.Equal(source.IndexOf("X~T~", StringComparison.Ordinal), x.SourceSpan!.Value.Start);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void ReusedNamespaceReparenting_DoesNotAllocate() {
        const string source = "classDiagram\nnamespace First {\nclass X\n}\nnamespace Second {\nclass X\nclass Y\n}";
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        Assert.Empty(context.ParseReused(source).Diagnostics.ToArray());
    }

    private static string Source(string header) => "classDiagram\nnamespace " + header + " {\nclass A\n}";
    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
    private static List<ClassNamespace> Groups(MermaidDocument document) {
        var result = new List<ClassNamespace>();
        foreach (ClassNamespace group in document.Descendants<ClassNamespace>())
            result.Add(group);
        return result;
    }
}
