using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

public sealed class StateUrlLinkTests {
    [Theory]
    [InlineData("A --> B\nclick Missing href \"https://example.test/a\"")]
    [InlineData("state Group {\nA --> B\n}\nclick Group href \"https://example.test/a\"")]
    [InlineData("state Group {\nA --> B\n}\nclick A href \"https://example.test/a\"")]
    [InlineData("state Group {\nA --> B\nclick A href \"https://example.test/a\"\n}")]
    [InlineData("A --> B\nclick A handler \"Details\"")]
    [InlineData("A --> B\nclick A href \"https://example.test/a\" \"Details\"")]
    [InlineData("A --> B\nclick A \"https://example.test/a\"")]
    [InlineData("A --> B\nclick A href \"https://example.test/a\" _self")]
    public void StateUrlLinks_UnsupportedCompatibilityDeclarationsStayExplicitAndDeduplicate(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\n" + body);
        Assert.False(document.HasErrors);
        foreach (bool modern in new[] { false, true }) {
            PixelScene scene = Render(document, modern);
            Assert.All(scene.Parts, part => {
                Assert.Null(part.Link);
                Assert.Empty(part.Callbacks);
            });
            Assert.DoesNotContain(Xml(scene).Descendants(), element => element.Name.LocalName == "a");
        }
        Diagnostic omitted = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, omitted.Code);
        Assert.Equal(DiagnosticSeverity.Info, omitted.Severity);
        Assert.Contains("click ", document.Text(omitted.Span).ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StateUrlLinks_RetainIndependentTargetsAndSurviveParserReuse(bool modern) {
        string source = "stateDiagram-v2\nA --> B\nclick A \"https://example.test/first\" \"Details\"\nclick B href \"https://example.test/second\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Render(document, modern);
        ScenePart a = Assert.Single(scene.Parts, part => part.Id == "A");
        ScenePart b = Assert.Single(scene.Parts, part => part.Id == "B");
        Assert.Equal("https://example.test/first", a.Link?.Url);
        Assert.Equal("https://example.test/second", b.Link?.Url);
        Assert.Equal(2, Xml(scene).Descendants().Count(element => element.Name.LocalName == "a"));
        Assert.Empty(document.Diagnostics.ToArray());
        context.ParseReused("stateDiagram-v2\nChanged --> Other");
        Assert.Equal("https://example.test/first", a.Link?.Url);
        Assert.Contains("click A", source.Substring(a.Link!.SourceSpan!.Value.Start, a.Link.SourceSpan.Value.Length), StringComparison.Ordinal);
        Assert.Contains("https://example.test/second", Xml(scene).ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void StateUrlLinks_RetainTargetsTooltipsAndOriginalUtf16Ranges(bool modern, bool href, bool crlf) {
        string declaration = href ? "click A href \"https://example.test/a?x=1&y=two\"" : "click A \"https://example.test/a?x=1&y=two\" \"Details & more\"";
        string source = "%% 😀\nstateDiagram-v2\nA --> B\n" + declaration;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Render(document, modern);
        ScenePart part = Assert.Single(scene.Parts, part => part.Id == "A");
        SceneLink link = Assert.IsType<SceneLink>(part.Link);
        Assert.Equal("https://example.test/a?x=1&y=two", link.Url);
        Assert.Equal("_blank", link.Target);
        Assert.Equal(declaration, document.Text(link.SourceSpan!.Value).ToString());
        Assert.Equal(href ? null : "Details & more", part.Tooltip);
        if (!href)
            Assert.Equal("Details & more", document.Text(part.TooltipSourceSpan!.Value).ToString());
        XDocument svg = Xml(scene);
        XElement anchor = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "a");
        Assert.Equal(link.Url, anchor.Attributes().Single(attribute => attribute.Name.LocalName == "href").Value);
        Assert.Equal("_blank", (string?)anchor.Attribute("target"));
        if (!href)
            Assert.Contains(anchor.Descendants(), element => element.Name.LocalName == "title" && element.Value == part.Tooltip);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void StateUrlLinks_BindForwardDeclarationsWithoutInventingStates() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nclick A \"https://example.test/a\" \"Details\"\nA --> B");
        PixelScene scene = Render(document, true);
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal("https://example.test/a", Assert.Single(scene.Parts, part => part.Id == "A").Link?.Url);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void StateUrlLinks_LastDeclarationReplacesUrlAndClearsEarlierTooltip(bool modern, bool emptyTooltip) {
        string last = emptyTooltip ? "click A \"https://example.test/last\" \"\"" : "click A href \"https://example.test/last\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA --> B\nclick A \"https://example.test/first\" \"First tip\"\n" + last);
        PixelScene scene = Render(document, modern);
        ScenePart part = Assert.Single(scene.Parts, part => part.Id == "A");
        Assert.Equal("https://example.test/last", part.Link?.Url);
        Assert.Equal(emptyTooltip ? "" : null, part.Tooltip);
        Assert.Equal(last, document.Text(part.Link!.SourceSpan!.Value).ToString());
        Assert.Single(Xml(scene).Descendants(), element => element.Name.LocalName == "a");
        Assert.DoesNotContain("First tip", Xml(scene).ToString(), StringComparison.Ordinal);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StateUrlLinks_EmptyUrlResetsTheActiveInteraction(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA --> B\nclick A \"https://example.test/first\" \"First tip\"\nclick A \"\" \"Details\"");
        PixelScene scene = Render(document, modern);
        ScenePart part = Assert.Single(scene.Parts, part => part.Id == "A");
        Assert.Null(part.Link);
        Assert.Null(part.Tooltip);
        Assert.DoesNotContain(Xml(scene).Descendants(), element => element.Name.LocalName == "a");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static PixelScene Render(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document,
        new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static XDocument Xml(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
}
