using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianLineContrastTests {
    [Theory]
    [InlineData(0xffffff)]
    [InlineData(0x28253d)]
    [InlineData(0x808080)]
    public void BuiltInModernLines_AreVisibleAgainstTheActualCanvasAndMatchTheirLegend(int background) {
        using var context = new MermaidParserContext();
        var source = new StringBuilder("xychart\nx-axis [A,B]\ny-axis 0 --> 20\n");
        for (int i = 0; i < 10; i++)
            source.Append("line \"S").Append(i).Append("\" [").Append(i).Append(',').Append(i + 1).Append("]\n");
        DiagramTheme theme = DiagramTheme.Default with { Background = background };
        var options = new PixelLayoutOptions { DefaultTheme = theme };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source.ToString()), options));
        Assert.True(CartesianLayout.Arrange(context.ParseReused(source.ToString()), options, null, out PixelSceneBuilder? builder, out _));
        PixelCommand[] lines = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokePolyline).ToArray();
        Assert.Equal(10, lines.Length);
        for (int i = 0; i < 10; i++) {
            int color = scene.Chart!.Model.Series[i].Color!.Value.Rgb;
            Assert.True(Contrast(color, background) >= 3, $"Series {i}, color {color:x6}, backdrop {background:x6}");
            Assert.Equal(color, lines[i].Ink.Rgb);
            // Mermaid 13 keys a line plot in its legend with a stroke of the line's colour.
            Assert.Contains(builder.Commands, command => command.Kind == PixelCommandKind.StrokeLine && command.Ink.Rgb == color);
        }
    }

    [Fact]
    public void ReadableBuiltInColors_AndBarsKeepTheirOriginalInk() {
        using var context = new MermaidParserContext();
        const string source = "xychart\nx-axis [A,B]\ny-axis 0 --> 10\nbar [2,8]\nline [3,7]";
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        // Mermaid 13's plotColorArray: a bar keeps its slot; a line too faint on the canvas is deepened until it reads.
        IReadOnlyList<RgbaColor> plot = DiagramTheme.Default.XyChartPlotColors!;
        Assert.Equal(plot[0], scene.Chart!.Model.Series[0].Color);
        Assert.NotEqual(plot[1], scene.Chart.Model.Series[1].Color);
        string darkSource = "xychart\nline [2,8]";
        PixelScene dark = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(darkSource), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default with { Background = 0x28253d } }));
        Assert.Equal(plot[0], dark.Chart!.Model.Series[0].Color);
    }

    [Theory]
    [InlineData("'xyChartPlotColorPalette':'#fff4dd'")]
    [InlineData("'xyChart':{'plotColorPalette':'#fff4dd'}")]
    [InlineData("'plotColorArray':['#fff4dd']")]
    public void AuthoredPalettes_RetainTheirExactColorsEvenWhenFaint(string setting) {
        using var context = new MermaidParserContext();
        string source = "%%{init:{'themeVariables':{" + setting + "}}}%%\nxychart\nline [2,8]";
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(0xfff4dd, scene.Chart!.Model.Series[0].Color);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void HostPalettesAndClassicAppearance_KeepTheirInk() {
        using var context = new MermaidParserContext();
        const string source = "xychart\nline [2,8]";
        DiagramTheme host = DiagramTheme.Default with { Series = [0xfff4dd] };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = host }));
        Assert.Equal(0xfff4dd, scene.Chart!.Model.Series[0].Color);
        PixelScene classic = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }));
        Assert.Equal(DiagramTheme.Classic.Series[0], classic.Chart!.Model.Series[0].Color);
    }

    private static double Contrast(int a, int b) {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }
    private static double Luminance(int rgb) {
        static double Linear(int channel) {
            return channel <= 10 ? channel / 3294.6 : Math.Pow(((channel / 255d) + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linear((rgb >> 16) & 255)) + (0.7152 * Linear((rgb >> 8) & 255)) + (0.0722 * Linear(rgb & 255));
    }
}
