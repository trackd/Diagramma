using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams;

/// <summary>A cardinality's mark is drawn whole, also where its line bends close to the box, as Mermaid 13.0.0 draws it (diagram-er render/edges.ts).</summary>
public sealed partial class ErMarkSizeTests {
    [Fact]
    public void ACrowsFootBesideABend_HasItsFullSize() {
        XDocument svg = Svg("erDiagram\nCAR ||--o{ DRIVER : allows\nPERSON ||--o{ DRIVER : is");
        int halves = 0;
        foreach (XElement path in svg.Descendants().Where(static element => element.Name.LocalName == "path")) {
            Match foot = Foot().Match((string?)path.Attribute("d") ?? string.Empty);
            if (!foot.Success)
                continue;
            halves++;
            Assert.Equal(9, MathF.Abs(Number(foot, 3) - Number(foot, 1)), 0.05f);
            Assert.Equal(18, MathF.Abs(Number(foot, 4) - Number(foot, 2)), 0.05f);
        }
        Assert.Equal(4, halves);

        static float Number(Match match, int group) {
            return float.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
        }
    }

    [Fact]
    public void ACompassLinkToItself_KeepsItsCircleInsideTheDrawing() {
        XDocument svg = Svg("---\nconfig:\n  layout: compass\n---\nerDiagram\nNODE ||--o{ NODE : \"leads to\"");
        XElement circle = Assert.Single(svg.Descendants(), static element => element.Name.LocalName == "circle" && element.Attribute("stroke") is not null);
        float radius = float.Parse((string)circle.Attribute("r")!, CultureInfo.InvariantCulture);
        Assert.Equal(6, radius, 0.05f);
        Assert.True(float.Parse((string)circle.Attribute("cy")!, CultureInfo.InvariantCulture) - radius >= 1);
    }

    /// <summary>A relationship between an entity and the subgraph it stands in is drawn, its label on its line and clear of both marks.</summary>
    [Theory]
    [InlineData("", "A ||--o{ s")]
    [InlineData("", "s ||--o{ A")]
    [InlineData("direction LR\n", "A ||--o{ s")]
    [InlineData("direction LR\n", "s ||--o{ A")]
    public void ARelationshipToTheOwnSubgraph_IsDrawn(string direction, string relationship) {
        XDocument svg = Svg("erDiagram\n" + direction + "subgraph s [Shop]\nA\nB\nend\n" + relationship + " : has");
        Assert.Single(svg.Descendants(), static element => element.Name.LocalName == "text" && element.Value == "has");
        XElement circle = svg.Descendants().Last(static element => element.Name.LocalName == "circle");
        XElement plate = svg.Descendants().Last(static element => element.Name.LocalName == "rect" && element.Attribute("rx") is not null);
        float across = Beyond("cx", "x", "width"), down = Beyond("cy", "y", "height");
        Assert.True(MathF.Max(across, down) >= Of(circle, "r"), $"{across} {down}");

        float Beyond(string center, string start, string size) {
            return MathF.Abs(Of(circle, center) - Of(plate, start) - (Of(plate, size) / 2)) - (Of(plate, size) / 2);
        }

        static float Of(XElement element, string name) {
            return float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);
        }
    }

    // Box sizes read from Mermaid 13.0.0's drawings: it breaks a name between words and after a hyphen, and where an entity has attributes nowhere.
    [Theory]
    [InlineData("erDiagram\nCUSTOMER }|..|{ DELIVERY-ADDRESS : uses", "DELIVERY-ADDRESS", 103.9f, 62.2f)]
    [InlineData("erDiagram\nCUSTOMER }|..|{ DELIVERY-ADDRESS : uses", "CUSTOMER", 110.1f, 46.1f)]
    public void AnEntitysName_WrapsAsInMermaid13(string source, string name, float width, float height) {
        Vector2 size = Size(source, name, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(width, size.X, 0.1f);
        Assert.Equal(height, size.Y, 0.1f);
    }

    [Fact]
    public void AnEntitysName_StaysOnOneLineWithAttributesOrWhereTheHostHasRoom() {
        const string Name = "DELIVERY-ADDRESS";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        float wrapped = Size("erDiagram\n" + Name, Name, options).X;
        Assert.True(Size("erDiagram\n" + Name + " { string id }", Name, options).X > wrapped + 40);
        Assert.True(Size("erDiagram\n" + Name, Name, options with { WrapWidth = 400 }).X > wrapped + 40);
    }

    /// <summary>
    /// An entity has Mermaid 13's size, 100 by 46.1, unless the marks on one of its sides need more: 20 px from one to the next and
    /// 12 at each corner. Ends on two sides do not add up.
    /// </summary>
    [Theory]
    [InlineData("LR", "HUB ||--o{ A : a\nHUB ||--o{ B : b", 100, 46.1f)]
    [InlineData("LR", "HUB ||--o{ A : a\nHUB ||--o{ B : b\nHUB ||--o{ C : c", 100, 64)]
    [InlineData("LR", "A ||--o{ HUB : a\nB ||--o{ HUB : b\nHUB ||--o{ C : c\nHUB ||--o{ D : d", 100, 46.1f)]
    [InlineData("TB", "HUB ||--o{ A : a\nHUB ||--o{ B : b\nHUB ||--o{ C : c", 100, 46.1f)]
    [InlineData("TB", "HUB ||--o{ A : a\nHUB ||--o{ B : b\nHUB ||--o{ C : c\nHUB ||--o{ D : d\nHUB ||--o{ E : e\nHUB ||--o{ F : f", 124, 46.1f)]
    public void AnEntity_GrowsOnlyAsFarAsItsMarksNeed(string direction, string relations, float width, float height) {
        Vector2 size = Size($"erDiagram\ndirection {direction}\n{relations}", "HUB", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(width, size.X, 0.1f);
        Assert.Equal(height, size.Y, 0.1f);
    }

    private static Vector2 Size(string source, string name, PixelLayoutOptions options) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Kind != ScenePartKind.Node || !scene.Parts[i].Text.StartsWith(name, StringComparison.Ordinal))
                continue;
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            return max - min;
        }
        throw new InvalidOperationException(name);
    }

    private static XDocument Svg(string source) =>
        XDocument.Parse(SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions()));

    // One half of a crow's foot: a single curve, from the box to the line.
    [GeneratedRegex(@"^M([-\d.]+),([-\d.]+) C[-\d.]+,[-\d.]+ [-\d.]+,[-\d.]+ ([-\d.]+),([-\d.]+)$")]
    private static partial Regex Foot();
}
