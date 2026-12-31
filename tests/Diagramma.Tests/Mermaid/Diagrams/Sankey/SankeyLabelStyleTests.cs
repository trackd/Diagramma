using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sankey;

/// <summary><c>sankey.labelStyle</c>: <c>legacy</c> places a label by canvas half, <c>outlined</c> by layer against the largest node's.</summary>
public sealed class SankeyLabelStyleTests {
    private const string Flows = "sankey\n\nElectricity grid,Heating and cooling - homes,113.726\nElectricity grid,Industry,342.165\nElectricity grid,Losses,56.691";

    private static (float Label, float Right) Place(string style, string name) {
        // Right is where the label ends, against the drawing's width.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  sankey:\n    showValues: false\n" + style + "---\n" + Flows);
        Assert.True(SankeyLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel found = builder.Labels.Single(label => label.Value == name);
        return (found.Left, size.X - (found.Left + found.Width));
    }

    [Fact]
    public void Outlined_PutsTheLastLayersLabelsRightOfTheirNodes() {
        // The largest node is in the first layer, so every label stands right of its node: the targets' outside the flows.
        const string widest = "Heating and cooling - homes";
        (_, float room) = Place("    labelStyle: outlined\n", widest);
        (_, float legacyRoom) = Place("", widest);
        // Legacy ends the label before its node (node and gap still to come); outlined after it, and the plot makes room
        // for it inside the drawing.
        Assert.InRange(room, -0.5f, 20);
        Assert.True(legacyRoom > room + 10);
    }

    [Fact]
    public void Outlined_KeepsTheSourceLabelRightOfTheFirstLayer() {
        (float outlined, _) = Place("    labelStyle: outlined\n", "Electricity grid");
        (float legacy, _) = Place("    labelStyle: legacy\n", "Electricity grid");
        Assert.Equal(legacy, outlined, 0.5f);
    }

    [Fact]
    public void UnknownStyle_WarnsAndKeepsLegacy() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  sankey:\n    labelStyle: fancy\n---\n" + Flows);
        Assert.False(SankeyConfiguration.SankeyOutlinedLabels(document));
        Assert.NotEmpty(document.Diagnostics.ToArray());
    }
    private const string Energy = "sankey\n\nAgricultural waste,Bio-conversion,124.729\nBio-conversion,Liquid,0.597\nBio-conversion,Losses,26.862\nBio-conversion,Solid,280.322\nBio-conversion,Gas,81.144\nBiofuel imports,Liquid,35\nBiomass imports,Solid,35\nCoal imports,Coal,11.606\nCoal reserves,Coal,63.965\nCoal,Solid,75.571\nGas,Heating and cooling - commercial,22.505\nGas,Industry,46.184\nSolid,Industry,280.322\nLiquid,Industry,36.597\nLosses,Wasted,26.862";

    private static XElement Svg(string config) {
        string source = config.Length == 0 ? Energy : "---\nconfig:\n  sankey:\n" + config + "---\n" + Energy;
        return XDocument.Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
    }

    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    /// <summary>
    /// Mermaid 13 keeps the plot at its width and grows the view box over the labels outside it (diagram-sankey layout/layout.ts
    /// bounds): 13.0.0 draws the energy sample outlined 1,020 px wide and at a width of 100 px 348 px wide.
    /// </summary>
    [Theory]
    [InlineData("    labelStyle: outlined\n", 1020)]
    [InlineData("    width: 100\n    height: 60\n", 348)]
    [InlineData("", 600)]
    public void LabelsOutsideThePlot_GrowTheViewBox(string config, float width) {
        XElement svg = Svg(config);
        string[] box = svg.Attribute("viewBox")!.Value.Split(' ');
        Assert.InRange(MathF.Abs(float.Parse(box[2], CultureInfo.InvariantCulture) - width), 0, 1);
    }

    /// <summary>13.0.0 writes a one-line label's baseline at its node's middle (y 37.15 beside the 74.3 px first node), 0.35 em lower without values.</summary>
    [Theory]
    [InlineData("", 0)]
    [InlineData("    showValues: false\n", 0.35f * 14)]
    public void OneLineLabel_SitsOnTheNodesMiddle(string config, float shift) {
        XElement svg = Svg(config);
        XElement label = svg.Descendants().Single(element => element.Name.LocalName == "text" && element.Value.StartsWith("Agricultural waste", StringComparison.Ordinal));
        XElement node = svg.Descendants().First(element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "#4e79a7");
        float middle = Number(node, "y") + (Number(node, "height") / 2);
        if (shift == 0)
            Assert.InRange(MathF.Abs(middle - 37.15f), 0, 0.05f);
        // A line is written about its middle: LineHeight / 2 - Ascent from its baseline (14 px Arimo: 1.15 and 0.905 em).
        Assert.InRange(MathF.Abs(Number(label, "y") - (middle + shift - (14 * 0.905f) + (14 * 1.15f / 2))), 0, 0.5f);
    }

    /// <summary>13.0.0 reads tags, entities, line breaks and markdown strings in a name (layout/layout.ts nodeLabel); the value follows the last line.</summary>
    [Fact]
    public void Name_IsReadAsALabel() {
        XElement svg = Drawn("sankey\n\"three<br>lines\",b,10\n\"`**bold** two`\",b,50\na &amp; <b>c</b>,b,50\n");
        XElement[] texts = [.. svg.Descendants().Where(static element => element.Name.LocalName == "text")];
        Assert.Equal(["three", "lines 10", "b 110", "bold", " two 50", "a & ", "c", " 50"], texts.Select(static element => element.Value));
        Assert.Equal(["bold", "c"], texts.Where(static element => (string?)element.Attribute("font-weight") == "bold").Select(static element => element.Value));
        Assert.Equal(Number(texts[0], "x"), Number(texts[1], "x"));
    }

    /// <summary>A link under a pixel wide is a line of one pixel all along its curve (metrics.ts minLinkWidth), and a label over the first node has its room.</summary>
    [Fact]
    public void ThinLink_IsAPixelWide_AndTheViewBoxHoldsItsLabel() {
        XElement svg = Drawn("sankey\na,b,10\na,\"x<br/>y\",0.01\nb,c,10\n");
        Assert.Equal("0 0 600 416", (string?)svg.Attribute("viewBox"));
        Vector2[][] bands = Bands(svg);
        Assert.Equal(3, bands.Length);
        Vector2[] band = bands[1];
        for (int i = 0; i < band.Length / 2; i++)
            Assert.InRange(Vector2.Distance(band[i], band[^(i + 1)]), 0.97f, 1.03f);
    }

    /// <summary>A link wider than its bend is round is still one band: its edges go from left to right without folding back.</summary>
    [Fact]
    public void WideSteepLink_DoesNotFold() {
        XElement svg = Drawn("---\nconfig:\n  sankey:\n    width: 120\n---\nsankey\na,b,10\nc,b,1\na,d,1\nc,d,10\n");
        Assert.Equal(4, Bands(svg).Length);
        foreach (Vector2[] band in Bands(svg)) {
            for (int i = 1; i < band.Length / 2; i++)
                Assert.True(band[i].X >= band[i - 1].X && band[^(i + 1)].X >= band[^i].X && band[i].Y < band[^(i + 1)].Y);
        }
    }

    /// <summary>A label that reaches the next column's parts from the label there, and each stays nearer to its own bar than to the next.</summary>
    [Fact]
    public void LabelsOfTwoColumns_Part() {
        XElement svg = Drawn("sankey\nA place with a name that is quite long,middle,40\nmiddle,b,40\nb,c,40\nc,d,40\nd,e,40\n");
        XElement[] texts = [.. svg.Descendants().Where(static element => element.Name.LocalName == "text")];
        XElement first = texts.Single(static text => text.Value.StartsWith("A place", StringComparison.Ordinal)), second = texts.Single(static text => text.Value.StartsWith("middle", StringComparison.Ordinal));
        Assert.True(Number(second, "x") < Number(first, "x") + 190, "the first label reaches the second");
        Assert.InRange(MathF.Abs(Number(first, "y") - Number(second, "y")), 14 * 1.15f * 0.9f, 14 * 1.15f * 1.5f);
    }

    /// <summary>A label over a bar of nearly its own colour has the page's colour behind it; one over a bar it can be read on has none.</summary>
    [Fact]
    public void LabelOverFaintBar_HasThePageBehindIt() {
        const string Source = "---\nconfig:\n  sankey:\n    width: 200\n    showValues: false\n    nodeColors:\n      b: '#ffffcc'\n      a: '#111133'\n---\nsankey\na long name over the bar,b,10\nb,c,10\nc,d,10\n";
        static int Plates(string source, DiagramTheme theme) {
            return XDocument.Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions()))
            .Descendants().Count(static element => element.Name.LocalName == "rect" && (string?)element.Attribute("rx") == "2");
        }

        Assert.True(Plates(Source, DiagramTheme.Dark) > 0);
        Assert.Equal(0, Plates(Source, DiagramTheme.Default));
    }

    /// <summary>Bands darken each other on a light page, as Mermaid's do; multiplied with a dark one they could hardly be seen.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("---\nconfig:\n  sankey:\n    linkColor: source\n---\n")]
    public void Bands_AreNotMultipliedWithADarkPage(string config) {
        static bool Multiplies(string source, DiagramTheme theme) {
            return MermaidDiagram.ToSvg(source, theme).Contains("mix-blend-mode", StringComparison.Ordinal);
        }

        string source = config + "sankey\na,b,10\nb,c,4\n";
        Assert.True(Multiplies(source, DiagramTheme.Default));
        Assert.False(Multiplies(source, DiagramTheme.Dark));
    }

    /// <summary>The links' outlines as the SVG has them: the upper edge from left to right, then the lower one back.</summary>
    private static Vector2[][] Bands(XElement svg) => [.. svg.Descendants().Where(static element => element.Name.LocalName == "polygon")
        .Select(static element => element.Attribute("points")!.Value.Split(' ').Select(static point => point.Split(',')).Select(static point =>
            new Vector2(float.Parse(point[0], CultureInfo.InvariantCulture), float.Parse(point[1], CultureInfo.InvariantCulture))).ToArray())];

    private static XElement Drawn(string source) => XDocument.Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;

    /// <summary>A long label that needs room left of a narrow plot moves the plot, but no label of the first column to its other side: it was cut there.</summary>
    [Fact]
    public void NarrowPlot_LabelsStayOnTheirOwnSide() {
        const string source = "sankey\nAveryveryverylongwordwithoutanyplacetobreakitanywhere 0,Cache,76\nAveryveryverylongwordwithoutanyplacetobreakitanywhere 0,Billing,71\nBilling,Averyveryverylongwordwithoutanyplacetobreakitanywhere,104\nAveryveryverylongwordwithoutanyplacetobreakitanywhere,Cache,19\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SankeyLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.All(builder.Labels, label => Assert.True(label.Left >= 0 && label.Left + label.Width <= size.X, $"{label.Value} at {label.Left}"));
    }
}
