using System.Globalization;
using Diagramma.Text;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

/// <summary>Crowded xycharts keep every label Mermaid 13 draws: bar values on thin bars, and turned category names.</summary>
[Collection(SerialImaging.Name)]
public sealed class CartesianCrowdedLabelTests {
    private const string Values = "5000, 6000, 7500, 8200, 9500, 10500, 11000, 10200, 9200, 8500, 7000, 6000, 3000, 2000, 500, 2000, 3000, 11000, 5000, 6000";

    private static string[] Texts(string source) {
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.True(CartesianLayout.Arrange(document, options, null, out var builder, out _));
        return [.. builder.Labels.Select(static label => label.Value)];
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThinBars_StillCarryTheirValues(bool horizontal) {
        string source = "---\nconfig:\n  xyChart:\n    showDataLabel: true\n" + (horizontal ? "    chartOrientation: horizontal\n" : "")
            + "---\nxychart\n  x-axis Months [jan,a,b,c,d,e,f,g,h,i,j,k,l,m,n,o,p,q,r,s]\n  y-axis \"Revenue\" 4000 --> 12000\n  bar [" + Values + "]";
        string[] texts = Texts(source);
        // Every bar inside the axis range has a label; 500, 2000 and 3000 end below the axis start and have no bar to label.
        foreach (string value in new[] { "5000", "7500", "8200", "9500", "10500", "11000", "10200", "9200", "8500", "7000", "6000" })
            Assert.Contains(value, texts);
    }

    [Fact]
    public void TurnedCategoryNames_AreAllKeptWhenTheirLinesClear() {
        string[] months = ["2023-04", "2023-05", "2023-06", "2023-07", "2023-08", "2023-09", "2023-10", "2023-11", "2023-12", "2024-01",
            "2024-02", "2024-03", "2024-04", "2024-05", "2024-06", "2024-07", "2024-08", "2024-09", "2024-10"];
        string source = "---\nconfig:\n  xyChart:\n    xAxis:\n      labelRotation: 45\n---\nxychart\n  x-axis \"Date\" [" + string.Join(", ", months)
            + "]\n  y-axis \"Commits\"\n  bar [344, 523, 81, 7, 3, 3, 5, 17, 5, 2, 7, 6, 4, 2, 9, 31, 79, 70, 50]";
        string[] texts = Texts(source);
        foreach (string month in months)
            Assert.Contains(month, texts);
    }

    /// <summary>The canvas keeps its size, so a last category's long label moves in from its edge.</summary>
    [Fact]
    public void LongLastCategory_StaysInsideTheCanvas() {
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange("xychart\nx-axis [c0, \"Averyveryverylongwordwithoutanyplacetobreakitanywhere\"]\nline [41, 49]\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        XElement label = svg.Descendants().Single(static element => element.Name.LocalName == "text" && element.Value.StartsWith("Avery", StringComparison.Ordinal));
        Assert.Equal("0 0 700 500", (string?)svg.Attribute("viewBox"));
        float size = float.Parse(label.Attribute("font-size")!.Value, CultureInfo.InvariantCulture), width = new LabelFont { Size = size }.Measure(label.Value);
        Assert.InRange(float.Parse(label.Attribute("x")!.Value, CultureInfo.InvariantCulture) + (label.Attribute("text-anchor") is null ? width : width / 2), 0, 701);
    }
}
