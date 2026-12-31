using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Pie;

public sealed class ClassicPieLegendPositionTests {
    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    [InlineData("top")]
    [InlineData("bottom")]
    [InlineData("center")]
    public void AuthoredLegendPosition_MovesTheClassicLegendAndPreservesTheSlices(string position) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"pie\":{\"legendPosition\":\"" + position + "\"}}}%%\npie\n\"Alpha\": 60\n\"Beta\": 40");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }));
        XElement[] labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").ToArray();
        XElement alpha = Assert.Single(labels, element => element.Value == "Alpha");
        float x = float.Parse(alpha.Attribute("x")!.Value, CultureInfo.InvariantCulture);
        float y = float.Parse(alpha.Attribute("y")!.Value, CultureInfo.InvariantCulture);
        (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.Chart!.Plot;
        switch (position) {
            case "left":
                Assert.True(x < min.X);
                break;
            case "right":
                Assert.True(x > max.X);
                break;
            case "top":
                Assert.True(y < min.Y);
                break;
            case "bottom":
                Assert.True(y > max.Y);
                break;
            default:
                Assert.InRange(x, min.X, max.X);
                Assert.InRange(y, min.Y, max.Y);
                break;
        }
        Assert.Contains(labels, element => element.Value == "Beta");
        Assert.Contains(labels, element => element.Value == "60%");
        Assert.Contains(labels, element => element.Value == "40%");
        (int Width, int Height) size = scene.GetSize();
        Assert.InRange(x, 0, size.Width);
        Assert.InRange(y, 0, size.Height);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
