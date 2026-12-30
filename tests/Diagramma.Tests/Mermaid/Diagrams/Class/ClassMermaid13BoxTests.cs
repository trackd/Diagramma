using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;
/// <summary>
/// Class box padding, compartments and text ink as Mermaid 13.0.0 draws them in Edge (diagram-class layout/box.ts,
/// theme/table.ts), probed in classic and default.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class ClassMermaid13BoxTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>
    /// The name of a class is bold, the annotation over it is not, and words with a style in a member have it, by tags or in a member that
    /// is a markdown string behind its visibility (diagram-class layout/box.ts measureBox, readMember). A lollipop's interface and the
    /// title have the size of the class text, 14 px. Probed: 13.0.0 draws the same words so.
    /// </summary>
    [Fact]
    public void Words_HaveMermaidsWeightAndSize() {
        XElement svg = Draw("---\ntitle: Shapes\n---\nclassDiagram\nclass Box~T~ {\n<<service>>\n+\"`**x** _y_ z`\"\na <b>q</b> r\n**plain** end\n}\nBox --() Named", false);
        Assert.Equal((null, null, "14"), Look("«service»"));
        Assert.Equal(("bold", null, "14"), Look("Box<T>"));
        Assert.Equal(("bold", null, "14"), Look("x"));
        Assert.Equal((null, "italic", "14"), Look("y"));
        Assert.Equal(("bold", null, "14"), Look("q"));
        Assert.Equal((null, null, "14"), Look("**plain** end"));
        Assert.Equal((null, null, "14"), Look("Named"));
        Assert.Equal((null, null, "14"), Look("Shapes"));

        (string? Weight, string? Style, string? Size) Look(string text) {
            XElement word = Assert.Single(svg.Descendants(Svg + "text"), element => element.Value.Trim() == text);
            return ((string?)word.Attribute("font-weight"), (string?)word.Attribute("font-style"), (string?)word.Attribute("font-size"));
        }
    }

    /// <summary>
    /// `class.padding` is the room around each part of a box: 30 widens a box by 36 over the default 12 (13.0.0: 62.69 to 98.69)
    /// and each compartment by the same 36.
    /// </summary>
    [Fact]
    public void Padding_IsTheRoomAroundEachPart() {
        const string body = "classDiagram\n  class A {\n    +int x\n  }\n";
        XElement plain = Draw(body, true), padded = Draw("---\nconfig:\n  class:\n    padding: 30\n---\n" + body, true);
        Assert.Equal(36, Box(padded).Width - Box(plain).Width, 1);
        Assert.Equal(3 * 36, Box(padded).Height - Box(plain).Height, 1);
    }

    /// <summary>
    /// class.padding pads notes and namespaces too, 6 and 16 when unset (diagram-class layout/prepare.ts NOTE_PAD, GROUP_PAD): a
    /// namespace is its members and the padding round them, its title's band the title and the padding; a note is its text and the
    /// padding, a plain box. Probed in Edge: 13.0.0 draws the namespace 107 by 140 and 171 by 258 at 30, the note 67 by 44 and 115 by 92.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Padding_PadsNotesAndNamespaces(bool classic) {
        const string config = "---\nconfig:\n  class:\n    padding: 30\n---\n";
        const string space = "classDiagram\n  namespace Shapes {\n    class Point\n  }\n", note = "classDiagram\n  note \"a note\"\n";
        (float Width, float Height) plain = Size(Draw(space, classic)), padded = Size(Draw(config + space, classic));
        // The class box widens by 36 and grows 3 × 36, the namespace round it by 2 × 14 each way: 13.0.0's 64 and 118.
        Assert.Equal(36 + (2 * (30 - 16)), padded.Width - plain.Width, 1);
        Assert.Equal((3 * 36) + (30 - 16) + (30 - 16) - 18, padded.Height - plain.Height, 1);
        Assert.InRange(plain.Width, 103, 115);
        Assert.InRange(plain.Height, 136, 148);
        (float Width, float Height) small = Size(Draw(note, classic)), large = Size(Draw(config + note, classic));
        Assert.Equal(2 * (30 - 6), large.Width - small.Width, 1);
        Assert.Equal(2 * (30 - 6), large.Height - small.Height, 1);
        // No folded corner: the note is one rectangle.
        Assert.Empty(Draw(note, classic).Descendants(Svg + "polygon"));
    }

    private static (float Width, float Height) Size(XElement svg) {
        string[] box = ((string)svg.Attribute("viewBox")!).Split(' ');
        return (float.Parse(box[2], CultureInfo.InvariantCulture), float.Parse(box[3], CultureInfo.InvariantCulture));
    }

    /// <summary>Methods under an empty attributes compartment are padded as attributes are, P above and below (layout/box.ts, D822).</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MethodsUnderEmptyAttributes_ArePaddedAlike(bool classic) {
        float methods = Box(Draw("classDiagram\n  class A {\n    +run()\n  }\n", classic)).Height;
        float attributes = Box(Draw("classDiagram\n  class A {\n    +int x\n  }\n", classic)).Height;
        Assert.Equal(attributes, methods, 1);
    }

    /// <summary>
    /// The classic family inks class text, multiplicities included, in primaryTextColor (theme/table.ts classText): classic #131300,
    /// forest #321b67.
    /// </summary>
    [Theory]
    [InlineData("default", "#131300")]
    [InlineData("forest", "#321b67")]
    [InlineData("neutral", "#111111")]
    public void ClassicFamily_InksClassTextInPrimaryTextColor(string theme, string ink) {
        DiagramTheme chosen = theme switch { "forest" => DiagramTheme.Forest, "neutral" => DiagramTheme.Neutral, _ => DiagramTheme.Classic };
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange("classDiagram\n  class A {\n    +int x\n  }\n  A \"1\" --> \"many\" B\n",
            new PixelLayoutOptions { DefaultTheme = chosen })), new RasterOptions())).Root!;
        Assert.All(svg.Descendants(Svg + "text").Where(static t => t.Value is "A" or "+int x" or "1" or "many"), t => Assert.Equal(ink, (string?)t.Attribute("fill")));
    }

    private static (float Width, float Height) Box(XElement svg) {
        XElement rect = svg.Descendants(Svg + "rect").Skip(1).First();
        return (float.Parse((string)rect.Attribute("width")!, CultureInfo.InvariantCulture), float.Parse((string)rect.Attribute("height")!, CultureInfo.InvariantCulture));
    }

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;

    /// <summary>An annotation is not bold as the name under it is (diagram-class layout/box.ts): the sizes 13.0.0 draws.</summary>
    [Theory]
    [InlineData("class Shape <<interface>>", 93.3f, 92.2f)]
    [InlineData("class Shape\n<<interface>> Shape\nShape : noOfVertices\nShape : draw()", 104.9f, 136.4f)]
    public void Annotation_IsMeasuredInTheRegularWeight(string body, float width, float height) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("classDiagram\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        int part = 0;
        while (scene.Parts[part].Id != "Shape")
            part++;
        (Vector2 min, Vector2 max) = scene.PartBounds(part);
        Assert.Equal(width, max.X - min.X, 0.1f);
        Assert.Equal(height, max.Y - min.Y, 0.1f);
    }

    /// <summary>The interface of a lollipop is its name with a label's room round it (diagram-class layout/prepare.ts): 13.0.0 draws a page of 61.8 by 167.</summary>
    [Fact]
    public void LollipopInterface_IsItsNameAndTheRoomOfALabel() =>
        Assert.Equal((62, 167), Assert.IsType<PixelScene>(MermaidDiagram.Arrange("classDiagram\n  bar ()-- foo", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })).GetSize());
}
