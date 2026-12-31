using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlCollectionHeaderTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CollectionHeader_LeavesItsStackVisibleInsideTheParticipantBounds(bool modern) {
        const string source = "zenuml\n@Collections Cache\nCache.read()";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        int participant = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Cache");
        Assert.Equal("@Collections Cache", source.AsSpan(scene.Parts[participant].SourceSpan!.Value.Start,
            scene.Parts[participant].SourceSpan!.Value.Length).ToString());
        (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(participant);
        var xml = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XElement[] cards = xml.Descendants().Where(element => element.Name.LocalName == "rect"
            && element.Attribute("stroke") is not null && element.Attribute("x") is not null
            && Number(element, "width") > 40 && Number(element, "height") > 30
            && Number(element, "x") >= min.X && Number(element, "y") >= min.Y
            && Number(element, "x") + Number(element, "width") <= max.X + 0.01f
            && Number(element, "y") + Number(element, "height") <= max.Y + 0.01f).ToArray();
        Assert.Equal(2, cards.Length);
        XElement back = cards[0];
        XElement front = cards[1];
        Assert.True(Number(back, "x") > Number(front, "x"));
        // Mermaid 13 sets the back card up and to the right.
        Assert.True(Number(back, "y") < Number(front, "y"));
        Assert.True(Number(back, "x") + Number(back, "width") > Number(front, "x") + Number(front, "width"));
        Assert.True(Number(back, "y") + Number(back, "height") < Number(front, "y") + Number(front, "height"));
    }

    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
}
