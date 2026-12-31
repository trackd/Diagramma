using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams;

/// <summary>
/// The text of notes as Mermaid 13.0.0 draws it: in the theme's text size, a class note's lines from one edge (diagram-class
/// render/render.ts <c>drawNote</c>), a state note's about the middle of its box. The drawings' sizes are 13.0.0's.
/// </summary>
public sealed class NoteTextTests {
    [Theory]
    [InlineData("default", "one line", 78, 171)]
    [InlineData("classic", "one line", 85, 175)]
    [InlineData("default", "a long first line<br/>two<br/>three", 119, 203)]
    [InlineData("classic", "a long first line<br/>two<br/>three", 132, 212)]
    public void AClassNote_HasTheThemesTextSize(string theme, string note, int width, int height) {
        string[] view = ((string)Svg($"---\nconfig:\n  theme: {theme}\n---\nclassDiagram\nclass A\nnote for A \"{note}\"").Root!.Attribute("viewBox")!).Split(' ');
        Assert.Equal(width, float.Parse(view[2], CultureInfo.InvariantCulture), 1f);
        Assert.Equal(height, float.Parse(view[3], CultureInfo.InvariantCulture), 1f);
    }

    [Fact]
    public void AClassNotesLines_StartAtOneEdge() {
        XDocument svg = Svg("classDiagram\nclass A\nnote for A \"a long first line<br/>two\"");
        XElement first = Text(svg, "a long first line"), second = Text(svg, "two");
        Assert.Equal((string)first.Attribute("x")!, (string)second.Attribute("x")!);
        Assert.NotEqual("middle", (string?)first.Attribute("text-anchor"));
    }

    [Fact]
    public void AMarkdownClassNote_KeepsItsStyles() {
        XDocument svg = Svg("classDiagram\nclass A\nnote for A \"`**bold** first`\"");
        Assert.Contains(svg.Descendants(), static element => (string?)element.Attribute("font-weight") is "bold" or "700" && element.Value.Trim() == "bold");
    }

    [Fact]
    public void AStateNotesText_StandsInTheMiddleOfItsBox() {
        XDocument svg = Svg("stateDiagram-v2\nA --> B\nnote right of A : one line");
        XElement text = Text(svg, "one line");
        XElement box = Assert.Single(svg.Descendants(), static element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "#fff5ad");
        Assert.Equal(Number(box, "x") + (Number(box, "width") / 2), Number(text, "x"), 0.1f);
    }

    private static XElement Text(XDocument svg, string value) => Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);

    private static float Number(XElement element, string name) => float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);

    private static XDocument Svg(string source) =>
        XDocument.Parse(SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions()));
}
