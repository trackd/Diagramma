using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

/// <summary>
/// Mermaid's xychart asks d3 for ten ticks on a linear axis (diagram-xychart/src/layout/axis.ts:61, scale.ts:10-57), as
/// CartesianLayout.Pixels ReferenceTicks does: the ticks do not follow the plot's height.
/// </summary>
public sealed class CartesianD3TickTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    [Fact]
    public void Mermaid13_YAxisTicksAreD3sTenWhateverTheHeight() {
        const string source = "xychart\nx-axis [a, b, c]\ny-axis 0 --> 11000\nbar [1000, 5000, 11000]";
        foreach (float height in new[] { 300f, 500f }) {
            string svg = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
                "%%{init: {\"xyChart\": {\"height\": " + height.ToString(CultureInfo.InvariantCulture) + "}}}%%\n" + source,
                new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());
            double[] numbers = XDocument.Parse(svg).Descendants(Svg + "text")
                .Select(static text => double.TryParse(text.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : double.NaN)
                .Where(static value => !double.IsNaN(value)).Order().ToArray();
            Assert.Equal(Enumerable.Range(0, 12).Select(static i => i * 1000.0), numbers);
        }
    }
}
