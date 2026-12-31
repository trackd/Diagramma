using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.TreeView;

/// <summary>
/// A node's <c>:::name</c> annotations, as Mermaid 13.0.0 reads and draws them in Edge (diagram-treeview parser, render): the
/// last one written is the node's class, and only <c>highlight</c> draws a highlighted row.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class TreeViewClassAnnotationTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>13.0.0 gives a.txt the class <c>other</c> and highlights b.txt and c.txt alone.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LastAnnotation_IsTheClassThatHighlights(bool modern) {
        const string source = "treeView\n  a.txt :::highlight :::other\n  b.txt :::other :::highlight\n  c.txt :::highlight\n";
        XElement svg = XDocument.Parse(SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic })), new RasterOptions())).Root!;
        float[] rows = [.. svg.Descendants(Svg + "rect").Where(static e => (string?)e.Attribute("stroke") == "#ffc107")
            .Select(static e => float.Parse((string)e.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture))];
        float[] labels = [.. ((string[])["a.txt", "b.txt", "c.txt"]).Select(name => float.Parse((string)svg.Descendants(Svg + "text")
            .First(e => e.Value == name).Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture))];
        Assert.Equal(2, rows.Length);
        Assert.True(rows[0] > labels[0] && rows[0] < labels[1], "b.txt's row is highlighted");
        Assert.True(rows[1] > labels[1] && rows[1] < labels[2], "c.txt's row is highlighted");
    }

    /// <summary>
    /// Each highlight box runs 8 px past the width so far, and the width then grows to 2 px past it, so a later box is
    /// 10 px wider (13.0.0 layout.ts addHighlights): the boxes end at 180.19 and 190.19 and the canvas is 191.69 wide,
    /// as Mermaid 13's from -0.5.
    /// </summary>
    [Fact]
    public void Highlights_RunPastTheWidthAndWidenIt() {
        const string source = "treeView-beta\n  src/\n    App.tsx :::highlight\n    index.js ## entry\n  README.md :::highlight\n";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        static float Read(XElement e, string name) {
            return float.Parse((string)e.Attribute(name)!, System.Globalization.CultureInfo.InvariantCulture);
        }

        float[] ends = [.. svg.Descendants(Svg + "rect").Where(static e => (string?)e.Attribute("stroke") == "#ffc107")
            .Select(static e => Read(e, "x") + Read(e, "width"))];
        Assert.Equal(2, ends.Length);
        Assert.Equal(180.19f, ends[0], 0.02f);
        Assert.Equal(190.19f, ends[1], 0.02f);
        Assert.Equal(192, scene.GetSize().Width);
    }

    /// <summary>
    /// The canvas is 13.0.0's, rounded up to whole pixels: a name of several lines has a row a line height higher for each
    /// (102.02 high for a name over two lines), an empty one a row of padding only (25 x 37.87).
    /// </summary>
    [Theory]
    [InlineData("treeView-beta\n  a", 34, 56)]
    [InlineData("treeView-beta\n  \"a\n  b\"\n  c", 34, 103)]
    [InlineData("treeView-beta\n  a<br>b", 34, 75)]
    [InlineData("treeView-beta\n  /", 25, 38)]
    [InlineData("%%{init:{\"treeView\":{\"lineThickness\":3,\"paddingX\":1}}}%%\ntreeView-beta\n  a :::highlight\n  b ## desc", 82, 84)]
    public void Canvas_IsMermaids(string source, int width, int height) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal((width, height), scene.GetSize());
    }

    /// <summary>A description is on its name's line, as 13.0.0 centres both on the row (index.js and entry at y 97.55 there).</summary>
    [Fact]
    public void Description_SitsOnItsNamesLine() {
        const string source = "treeView-beta\n  src/\n    index.js ## entry\n";
        XElement svg = XDocument.Parse(SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions())).Root!;
        float Y(string text) {
            return float.Parse((string)svg.Descendants(Svg + "text").First(e => e.Value == text).Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture);
        }

        Assert.Equal(Y("index.js"), Y("entry"), 0.6f);
    }
}
