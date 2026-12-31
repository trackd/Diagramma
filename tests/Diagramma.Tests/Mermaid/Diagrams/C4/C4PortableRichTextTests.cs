using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4PortableRichTextTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlwaysOnMarkdown_StylesAuthoredFieldsAndRetainsRelationSemantics(bool modern) {
        const string source = "%%{init:{\"markdownAlwaysOn\":true}}%%\nC4Container\ntitle *Heading*\nEnterprise_Boundary(scope,\"*Scope*\") {\nContainer(a,\"*Name*\",\"*Technology*\",\"**Description**\")\nSystem(b,\"Other\")\n}\nRel(a,b,\"**Uses**\",\"*Transport*\",\"**Details**\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, modern);
        Assert.Empty(document.Diagnostics.ToArray());
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XElement[] text = svg.Descendants().Where(element => element.Name.LocalName == "text").ToArray();
        foreach (string value in new[] { "Heading", "Scope", "Name", "Technology", "[Transport]" })
            Assert.Contains(text, element => element.Value == value && (string?)element.Attribute("font-style") == "italic");
        foreach (string value in new[] { "Description", "Uses" })
            Assert.Contains(text, element => element.Value == value && (string?)element.Attribute("font-weight") == "bold");
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.DoesNotContain(text, element => element.Value == "Details"); // a relation's description is not drawn
        Assert.Equal(("a", "b", "Uses [Transport]"), (scene.Parts[edge.From].Id, scene.Parts[edge.To].Id, edge.Text));
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScopedFalse_KeepsPlainMarkersAndExplicitMarkdownStillStyles(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"markdownAlwaysOn\":true,\"c4\":{\"markdownAlwaysOn\":false}}}%%\nC4Context\nPerson(a,\"**Literal**\")\nPerson(b,\"`*Styled*`\")");
        PixelScene scene = Scene(document, modern);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Text.StartsWith("**Literal**\n", StringComparison.Ordinal));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Styled" && (string?)element.Attribute("font-style") == "italic");
        // Mermaid 13 draws markdown outside a markdown string as written and warns MARKDOWN_NOT_READ once.
        Assert.Equal(DiagnosticCode.MarkdownNotRead, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
