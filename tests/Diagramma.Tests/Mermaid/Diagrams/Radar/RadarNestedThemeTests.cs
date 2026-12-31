using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Radar;

/// <summary>The nested <c>themeVariables.radar</c> block Mermaid 13's radar page documents.</summary>
public sealed class RadarNestedThemeTests {
    private const string Body = "radar-beta\naxis A,B,C\ncurve a{1,2,3}";

    private static PixelSceneBuilder Arrange(string source) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(RadarLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }

    [Fact]
    public void NestedCurveOpacityZero_DrawsOutlinesOnly() {
        PixelSceneBuilder scene = Arrange("---\nconfig:\n  themeVariables:\n    radar:\n      curveOpacity: 0\n---\n" + Body);
        Assert.DoesNotContain(scene.Commands, static command => command.Kind == PixelCommandKind.FillPolygon && command.Ink.Rgb == 0xf4a8ff && command.Ink.Alpha > 0);
    }

    [Fact]
    public void FlatVariable_WinsOverTheNestedOne() {
        PixelSceneBuilder scene = Arrange("%%{init: {'themeVariables': {'radarCurveOpacity': 1, 'radar': {'curveOpacity': 0}}}}%%\n" + Body);
        Assert.Contains(scene.Commands, static command => command.Kind == PixelCommandKind.FillPolygon && command.Ink.Rgb == 0xf4a8ff && command.Ink.Alpha == 255);
    }

    [Fact]
    public void NestedColors_PaintAxesAndGraticule() {
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("%%{init: {'themeVariables': {'radar': {'axisColor': '#ff0000', 'graticuleColor': '#00ff00'}}}}%%\n" + Body,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Equal(4, svg.Split("#ff0000").Length);
        Assert.Contains("#00ff00", svg, StringComparison.Ordinal);
    }
}
