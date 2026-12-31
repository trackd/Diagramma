using Diagramma.Mermaid;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Block;

/// <summary>
/// A composite's paint, as Mermaid 13.0.0 draws it in Edge (diagram-block render/paint.ts, render.ts basePaint, theme/table.ts):
/// the default theme's palette slot by declaration order; in the classic family, with <c>blockCompositeClusterPaint</c> on (its
/// token), the cluster colours, the fill at half opacity and the border at a fifth; off, the leaves' colours. Authored styles win.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class BlockCompositePaintTests {
    private const string Body = "block-beta\n  columns 3\n  block:g\n    a b\n  end\n  block:h\n    c\n  end\n  d\n";

    /// <summary>A see-through fill has the block's own outline: as many corners as it, and none for the rounded block's rectangle.</summary>
    [Theory]
    [InlineData("a{{\"x\"}}", "polygon")]
    [InlineData("a[(\"x\")]", "path")]
    [InlineData("a(\"x\")", "rect")]
    public void ASeeThroughFill_KeepsToTheShape(string block, string element) {
        PixelScene scene = MermaidDiagram.Arrange($"block\n{block}\nstyle a fill:#f00,fill-opacity:0.4", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string fill = FlatSvg.Of(new ImageRenderer().RenderSvg(scene)).Split('<').Single(static tag => tag.Contains("fill=\"#ff0000\"", StringComparison.Ordinal));
        Assert.StartsWith(element, fill);
        Assert.Contains("fill-opacity=\"0.4\"", fill);
        Assert.Equal(element == "rect", fill.Contains(" rx=", StringComparison.Ordinal));
    }

    [Fact]
    public void DefaultTheme_PaintsEachCompositeInItsPaletteSlot() {
        XElement svg = Draw(Body, classic: false);
        // Slot 0 fuchsia, slot 1 teal: bkgColorArray and borderColorArray (core/src/theme/specs/palettes.ts).
        Assert.Equal(["#fdf4ff/#e879f9", "#f0fdfa/#2dd4bf"], Boxes(svg).Where(static b => b.Width > 100).Take(2).Select(static b => b.Fill + "/" + b.Stroke));
    }

    [Fact]
    public void Classic_PaintsCompositesInTheClusterColoursFaded() {
        XElement svg = Draw(Body, classic: true);
        // clusterBkg #ffffde at half opacity; clusterBorder #aaaa33 at a fifth over the white page.
        Assert.Equal(["#ffffde/#eeeed6/0.5", "#ffffde/#eeeed6/0.5"], Boxes(svg).Where(static b => b.Width > 100).Take(2).Select(static b => b.Fill + "/" + b.Stroke + "/" + b.Opacity));
    }

    [Fact]
    public void Classic_CompositeClusterPaintOff_TakesTheLeavesColours() {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    blockCompositeClusterPaint: false\n---\n" + Body, classic: true);
        Assert.DoesNotContain(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#ffffde");
        // Four leaves and two composites, each #ececff outlined #9370db.
        Assert.Equal(6, Boxes(svg).Count(static b => b.Fill == "#ececff" && b.Stroke == "#9370db" && b.Opacity is null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AuthoredStyle_WinsAndAnAuthoredFillIsOpaque(bool classic) {
        XElement svg = Draw(Body + "  style g fill:#123456,stroke:#654321\n", classic);
        Assert.Single(Boxes(svg), static b => b.Fill == "#123456" && b.Stroke == "#654321" && b.Opacity is null);
    }

    /// <summary>Each outlined box: its fill rectangle and the outline drawn over it at the same place.</summary>
    private static List<(string? Fill, string? Stroke, string? Opacity, double Width)> Boxes(XElement svg) {
        XElement[] rects = [.. svg.Descendants().Where(static e => e.Name.LocalName == "rect" && e.Attribute("x") is not null)];
        var boxes = new List<(string?, string?, string?, double)>();
        for (int i = 0; i < rects.Length; i++) {
            if ((string?)rects[i].Attribute("fill") is null or "none")
                continue;
            // A shadowed box is one element, filled and outlined, as 13.0.0 writes it.
            if (rects[i].Attribute("stroke") is { } own) {
                boxes.Add(((string?)rects[i].Attribute("fill"), (string?)own, (string?)rects[i].Attribute("fill-opacity"),
                    double.Parse((string)rects[i].Attribute("width")!, System.Globalization.CultureInfo.InvariantCulture)));
                continue;
            }
            XElement? outline = rects.Skip(i + 1).FirstOrDefault(r => (string?)r.Attribute("fill") == "none" && Same(r, rects[i]));
            if (outline is not null)
                boxes.Add(((string?)rects[i].Attribute("fill"), (string?)outline.Attribute("stroke"), (string?)rects[i].Attribute("fill-opacity"),
                    double.Parse((string)rects[i].Attribute("width")!, System.Globalization.CultureInfo.InvariantCulture)));
        }
        return boxes;

        static bool Same(XElement a, XElement b) => (string?)a.Attribute("x") == (string?)b.Attribute("x") && (string?)a.Attribute("y") == (string?)b.Attribute("y")
            && (string?)a.Attribute("width") == (string?)b.Attribute("width");
    }

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;

    private static int Graded(XElement svg) => svg.Descendants().Count(static e => ((string?)e.Attribute("stroke"))?.StartsWith("url(#", StringComparison.Ordinal) == true);

    /// <summary>Under neo every block and composite is stroked with the theme's gradient, whole where a composite's border is otherwise a fifth opaque (diagram-block render/paint.ts).</summary>
    [Fact]
    public void Neo_OutlinesBlocksInTheGradient() {
        XElement svg = Draw("---\nconfig:\n  theme: neo\n---\nblock-beta\n  columns 2\n  a b\n  block:g:2\n    c\n  end\n  style b stroke:#ff0000\n", false);
        Assert.Equal(3, Graded(svg));
        Assert.DoesNotContain(svg.Descendants(), static e => e.Attribute("stroke-opacity") is not null);
    }
}
