using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// A frame's title midway down its band, where Mermaid 13.0.0 draws it (core/src/layout/layered/index.ts <c>groupModels</c>), at any
/// width and in a frame narrowed to fit a short one, whose padding is 0.6 of the full one but whose title margin is whole.
/// </summary>
public sealed class FlowchartFrameTitleTests {
    private const string Body = "subgraph G[Group]\na --> b\na --> c\na --> d\na --> e\nend\n";

    [Theory]
    [InlineData("default", "nodeSpacing: 50", null, 407, 24.05)]
    [InlineData("classic", "nodeSpacing: 50", null, 463, 25.2)]
    [InlineData("default", "subGraphTitleMargin: {top: 20, bottom: 6}", null, 407, 44.05)]
    [InlineData("default", "nodeSpacing: 50", 420, 361.5, 20.85)]
    [InlineData("classic", "nodeSpacing: 50", 420, 417.5, 22)]
    [InlineData("default", "subGraphTitleMargin: {top: 20, bottom: 6}", 420, 361.5, 40.85)]
    public void AFramesTitle_StandsMidwayDownItsBand(string theme, string setting, int? width, float x, float y) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"---\nconfig:\n  theme: {theme}\n  flowchart:\n    {setting}\n---\nflowchart TB\n{Body}",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }));
        XElement title = Assert.Single(XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants(), static element => element.Name.LocalName == "text" && element.Value == "Group");
        Assert.Equal(x, Number("x"), 0.1f);
        Assert.Equal(y, Number("y"), 0.1f);

        float Number(string name) {
            return float.Parse((string)title.Attribute(name)!, CultureInfo.InvariantCulture);
        }
    }
}
