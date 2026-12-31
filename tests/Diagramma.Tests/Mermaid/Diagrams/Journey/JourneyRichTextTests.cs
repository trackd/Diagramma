using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

public sealed class JourneyRichTextTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActorIdentity_RemainsDistinctWhenFormattingProducesTheSameVisibleName(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"markdownAlwaysOn\":true}}%%\njourney\nsection Work\nTask: 3: *Alice*,Alice,*Alice*");
        PixelScene scene = Scene(document, modern);
        // Mermaid 13 draws each person as written on the task, a repeated one too; the legend lists each identity once.
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Text == "Task: 3 (Alice, Alice, Alice)");
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal(2, svg.Descendants().Count(element => element.Name.LocalName == "text" && element.Value == "Alice"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlwaysOnMarkdown_StylesTitleSectionTaskAndActorWithoutLosingScore(bool modern) {
        const string source = "%%{init: {\"markdownAlwaysOn\":true}}%%\njourney\ntitle *Heading*\nsection **Section**\n**Important** and *italic*: 3: *Alice*";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, modern);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Text == "Important and italic: 3 (Alice)");
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Group && part.Text == "Section");
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XElement[] text = svg.Descendants().Where(element => element.Name.LocalName == "text").ToArray();
        Assert.Contains(text, element => element.Value == "Important" && (string?)element.Attribute("font-weight") == "bold");
        foreach (string value in new[] { "Heading", "italic", "Alice" })
            Assert.Contains(text, element => element.Value == value && (string?)element.Attribute("font-style") == "italic");
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void ScopedFalse_KeepsTaskMarkersLiteral() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"markdownAlwaysOn\":true,\"journey\":{\"markdownAlwaysOn\":false}}}%%\njourney\nsection Work\n**Literal**: 5: Alice");
        PixelScene scene = Scene(document, true);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Text == "**Literal**: 5 (Alice)");
        // Mermaid 13 draws markdown outside a markdown string as written and warns MARKDOWN_NOT_READ once.
        Assert.Equal(DiagnosticCode.MarkdownNotRead, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
