using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>
/// Mermaid 13 keeps <c>$link</c> and <c>$sprite</c> in its C4 model but no renderer reads them (diagram-c4 facet/tables.ts:
/// "Not drawn"); a sprite that is a shape word picks the shape (layout/shapes.ts <c>shapeOf</c>). Probed with Mermaid
/// 13.0.0: an element or relation with <c>$link="https://example.com"</c>, or a sprite such as
/// <c>img:https://example.com/x.png</c>, renders the same SVG as without it, with no <c>&lt;a&gt;</c> and no URL.
/// </summary>
public sealed class C4LinkAndSpriteTests {
    private static string Svg(string source) => SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source), new RasterOptions());

    [Theory]
    [InlineData("Person(a, \"A\", \"d\", $link=\"https://example.com\")", "Person(a, \"A\", \"d\")")]
    [InlineData("System(s, \"S\", \"d\", $sprite=\"img:https://example.com/x.png\")", "System(s, \"S\", \"d\")")]
    [InlineData("Person(a, \"A\")\nSystem(s, \"S\")\nRel(a, s, \"uses\", $link=\"https://example.com\")", "Person(a, \"A\")\nSystem(s, \"S\")\nRel(a, s, \"uses\")")]
    public void LinkAndImageSprite_DrawNothing(string with, string without) {
        string svg = Svg("C4Context\n" + with);
        Assert.DoesNotContain("<a", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("example.com", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("<image", svg, StringComparison.Ordinal);
        Assert.Equal(Svg("C4Context\n" + without), svg);
    }

    [Fact]
    public void Link_IsAcceptedAsMermaidAcceptsIt() {
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused("C4Context\nPerson(a, \"A\", \"d\", $link=\"https://example.com\")").HasErrors);
    }
}
