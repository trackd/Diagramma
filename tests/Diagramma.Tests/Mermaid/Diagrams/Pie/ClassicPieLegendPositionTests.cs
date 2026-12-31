using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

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
        var document = context.ParseReused("%%{init:{\"pie\":{\"legendPosition\":\"" + position + "\"}}}%%\npie\n\"Alpha\": 60\n\"Beta\": 40");
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }));
        var labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").ToArray();
        var alpha = Assert.Single(labels, element => element.Value == "Alpha");
        float x = float.Parse(alpha.Attribute("x")!.Value, CultureInfo.InvariantCulture);
        float y = float.Parse(alpha.Attribute("y")!.Value, CultureInfo.InvariantCulture);
        var (min, max) = scene.Chart!.Plot;
        switch (position) {
            case "left": Assert.True(x < min.X); break;
            case "right": Assert.True(x > max.X); break;
            case "top": Assert.True(y < min.Y); break;
            case "bottom": Assert.True(y > max.Y); break;
            default:
                Assert.InRange(x, min.X, max.X);
                Assert.InRange(y, min.Y, max.Y);
                break;
        }
        Assert.Contains(labels, element => element.Value == "Beta");
        Assert.Contains(labels, element => element.Value == "60%");
        Assert.Contains(labels, element => element.Value == "40%");
        var size = scene.GetSize();
        Assert.InRange(x, 0, size.Width);
        Assert.InRange(y, 0, size.Height);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
