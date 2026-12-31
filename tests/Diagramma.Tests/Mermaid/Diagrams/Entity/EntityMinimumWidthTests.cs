using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

public sealed class EntityMinimumWidthTests {
    /// <summary>The page widths of 13.0.0: only an entity without attributes has a least width, but an author's holds for both.</summary>
    [Theory]
    [InlineData("", "E {\nint a\n}", 123)]
    [InlineData("  themeVariables:\n    fontSize: 16px\n", "E {\nint a\n}", 126)]
    [InlineData("  themeVariables:\n    fontSize: 20px\n", "E {\nint a\n}", 133)]
    [InlineData("", "E", 140)]
    [InlineData("  er:\n    minEntityWidth: 200\n", "E {\nint a\n}", 240)]
    public void AnEntityWithAttributes_IsAsWideAsItsColumns(string config, string body, int width) {
        string source = (config.Length == 0 ? "" : "---\nconfig:\n" + config + "---\n") + "erDiagram\n" + body + "\n";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(width, (int)root.Attribute("width")!);
    }

    [Theory]
    [InlineData("TB", 3)]
    [InlineData("BT", 3)]
    [InlineData("LR", 3)]
    [InlineData("RL", 3)]
    [InlineData("TB", 5)]
    [InlineData("BT", 5)]
    [InlineData("LR", 5)]
    [InlineData("RL", 5)]
    public void CardinalityBars_KeepClearInkSpaceInEveryDirection(string direction, int children) {
        string source = "erDiagram\ndirection " + direction + "\n" + string.Join('\n', Enumerable.Range(0, children).Select(index => "A ||--o{ " + (char)('B' + index) + " : has"));
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XElement parent = Assert.Single(root.Descendants(ns + "rect"), rect => (string?)rect.Attribute("stroke") == "#e879f9");
        bool vertical = direction is "TB" or "BT";
        string fixedAxis = vertical ? "y" : "x";
        string crossAxis = vertical ? "x" : "y";
        float anchor = (float)parent.Attribute(fixedAxis)!;
        if (direction is "TB" or "LR")
            anchor += (float)parent.Attribute(vertical ? "height" : "width")! + 9;
        else
            anchor -= 9;
        (float Low, float High)[] bars = root.Descendants(ns + "line").Where(line => Math.Abs((float)line.Attribute(fixedAxis + "1")! - anchor) < 0.1f
            && (float)line.Attribute(fixedAxis + "1")! == (float)line.Attribute(fixedAxis + "2")!)
            .Select(line => (Low: MathF.Min((float)line.Attribute(crossAxis + "1")!, (float)line.Attribute(crossAxis + "2")!),
                High: MathF.Max((float)line.Attribute(crossAxis + "1")!, (float)line.Attribute(crossAxis + "2")!)))
            .OrderBy(bar => bar.Low).ToArray();
        Assert.Equal(children, bars.Length);
        for (int i = 1; i < bars.Length; i++)
            Assert.True(bars[i].Low - bars[i - 1].High >= 2 - 0.1f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(80)]
    [InlineData(200)]
    public void AuthoredMinimumWidths_RemainLowerBounds(int minimum) {
        string source = "%%{init:{\"er\":{\"minEntityWidth\":" + minimum + "}}}%%\nerDiagram\nA ||--o{ B : owns\nA ||--o{ C : uses\nA ||--o{ D : has";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Assert.IsType<PixelGraph>(EntityLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }));
        foreach (LayeredGraph.Item item in graph.Graph.Items)
            Assert.True(item.Width >= minimum);
        Assert.All(graph.Boxes, box => Assert.Equal(14, box.Text.Font.Size));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(3, null)]
    [InlineData(3, 300)]
    [InlineData(5, null)]
    [InlineData(5, 300)]
    public void CompactedEmptyTables_KeepEveryCrowFootBarSeparate(int children, int? width) {
        string source = "erDiagram\n" + string.Join('\n', Enumerable.Range(0, children).Select(index => "A ||--o{ " + (char)('B' + index) + " : has"));
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XElement parent = Assert.Single(root.Descendants(ns + "rect"), rect => (string?)rect.Attribute("stroke") == "#e879f9");
        float bottom = (float)parent.Attribute("y")! + (float)parent.Attribute("height")!;
        XElement[] bars = root.Descendants(ns + "line").Where(line => Math.Abs((float)line.Attribute("y1")! - bottom - 9) < 0.1f
            && (float)line.Attribute("y1")! == (float)line.Attribute("y2")!).OrderBy(line => (float)line.Attribute("x2")!).ToArray();
        Assert.Equal(children, bars.Length);
        for (int i = 1; i < bars.Length; i++)
            Assert.True((float)bars[i - 1].Attribute("x1")! < (float)bars[i].Attribute("x2")!);
    }

    [Fact]
    public void TableContent_RetainsItsMeasuredColumnsAndSourceText() {
        const string source = "erDiagram\nA {\nstring very_long_required_name \"Retained comment\"\n}\nA ||--o{ B : owns\nA ||--o{ C : uses";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(EntityLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        int table = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "A");
        (Vector2 min, Vector2 max) = scene.PartBounds(table);
        foreach (string value in new[] { "string", "very_long_required_name", "Retained comment" }) {
            GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value.Contains(value, StringComparison.Ordinal));
            Assert.True(label.Left >= min.X && label.Left + label.Width <= max.X + 0.1f);
            Assert.Contains(value, scene.Parts[table].Text);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(3, 420)]
    [InlineData(5, 700)]
    public void EmptyForkTables_UseMeasuredMinimaWithoutReducingFonts(int children, int maximumWidth) {
        string source = "erDiagram\n" + string.Join('\n', Enumerable.Range(0, children).Select(index => "A ||--o{ " + (char)('B' + index) + " : has"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Assert.IsType<PixelGraph>(EntityLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }));
        Assert.True(graph.Graph.Width <= maximumWidth, $"The implicit empty tables should retain readable content; actual {graph.Graph.Width}.");
        Assert.All(graph.Boxes, box => Assert.Equal(14, box.Text.Font.Size));
        Assert.Equal(children, graph.Lines.Count);
        Assert.All(graph.Lines, line => Assert.Equal(EdgeMarker.ZeroOrMore, line.End));
        for (int i = 0; i < graph.Boxes.Count; i++)
            Assert.True(graph.Graph.Items[i].Width >= graph.Boxes[i].Text.Size.X + 30);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
