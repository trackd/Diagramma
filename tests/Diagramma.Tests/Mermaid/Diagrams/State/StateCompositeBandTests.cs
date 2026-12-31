using Diagramma.Mermaid;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

/// <summary>
/// A composite state's body, title band and outline as Mermaid 13.0.0 draws them in Edge (diagram-state theme/table.ts,
/// render/render.ts drawComposite), probed in classic, forest, neutral, base, classic-dark and default; and `state B:::hot {`,
/// which Mermaid 13 reads as a second composite.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class StateCompositeBandTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Nested = "stateDiagram-v2\n  state Outer {\n    state Inner {\n      x --> y\n    }\n  }\n";

    public static TheoryData<string, int, int, int, int> ClassicFamily => new() {
        // theme, body (canvasBkg), nested body (nestedBkg), band (canvasNodeBkg), outline (nodeBorder): 13.0.0's computed colours.
        { "default", 0xffffff, 0xf0f0f0, 0xececff, 0x9370db },
        { "forest", 0xffffff, 0xf0f0f0, 0xcde498, 0x13540c },
        { "neutral", 0xffffff, 0xf4f4f4, 0xeeeeee, 0x999999 },
        { "dark", 0x333333, 0x555555, 0x1f2020, 0xcccccc },
    };

    /// <summary>
    /// The classic family draws a composite in the canvas and box colours, not the flowchart's cluster colours: the body is the
    /// canvas (nestedBkg one level down), the band the box fill, the outline nodeBorder (13.0.0 classic: #ffffff, #f0f0f0,
    /// #ececff, #9370db).
    /// </summary>
    [Theory]
    [MemberData(nameof(ClassicFamily))]
    public void ClassicFamily_DrawsCompositesInTheCanvasAndBoxColours(string theme, int body, int nested, int band, int outline) {
        XElement svg = Draw(Nested, ThemeOf(theme));
        // The states x and y are boxes in the box fill too, and lower than any composite.
        XElement[] composites = [.. Rects(svg).Where(static rect => !((string)rect.Attribute("height")!).EndsWith('%') && Number(rect, "height") > 60)];
        string[] fills = [.. composites.Select(static rect => (string?)rect.Attribute("fill") ?? "")];
        Assert.Contains(Hex(body), fills);
        Assert.Contains(Hex(nested), fills);
        Assert.Equal(2, fills.Count(fill => fill == Hex(band)));
        // The frame with its rounded corners, and the square body over it (13.0.0's outer and inner rect).
        Assert.Equal(2, composites.Count(rect => (string?)rect.Attribute("stroke") == Hex(outline) && (string?)rect.Attribute("rx") == "5"));
        Assert.Equal(2, composites.Count(rect => (string?)rect.Attribute("stroke") == Hex(outline) && rect.Attribute("rx") is null));
        Assert.DoesNotContain(Hex(ThemeOf(theme).ClusterFill.Rgb), fills);
    }

    /// <summary>
    /// An authored fill fills the band too (13.0.0 spreads the style over both parts: `style B fill:#f96` draws both #f96), in
    /// the classic family and in default, from `style` and from `class`.
    /// </summary>
    [Theory]
    [InlineData("default", "  style B fill:#ff9966,stroke:#333333\n")]
    [InlineData("default", "  classDef hot fill:#ff9966,stroke:#333333\n  class B hot\n")]
    [InlineData("mermaid13", "  style B fill:#ff9966,stroke:#333333\n")]
    [InlineData("mermaid13", "  classDef hot fill:#ff9966,stroke:#333333\n  class B hot\n")]
    public void AuthoredFill_FillsTheTitleBand(string theme, string styling) {
        XElement svg = Draw("stateDiagram-v2\n  state B {\n    x --> y\n  }\n  A --> B\n" + styling, ThemeOf(theme));
        Assert.Equal(2, Rects(svg).Count(static rect => (string?)rect.Attribute("fill") == "#ff9966"));
    }

    /// <summary>An authored outline alone leaves the band the theme's (13.0.0: classic #ececff, default #f0f1fe), not a tint of the outline.</summary>
    [Theory]
    [InlineData("default", 0xececff)]
    [InlineData("mermaid13", 0xf0f1fe)]
    public void AuthoredStroke_LeavesTheThemeBand(string theme, int band) {
        XElement svg = Draw("stateDiagram-v2\n  state B {\n    x --> y\n  }\n  A --> B\n  style B stroke:#ff0000\n", ThemeOf(theme));
        XElement[] outlined = [.. Rects(svg).Where(static rect => (string?)rect.Attribute("stroke") == "#ff0000")];
        Assert.Equal(2, outlined.Length);
        Assert.Contains(Rects(svg), rect => (string?)rect.Attribute("fill") == Hex(band) && (string?)rect.Attribute("y") == (string?)outlined[0].Attribute("y"));
    }

    /// <summary>
    /// Mermaid 13.0.0's lexer ends a `state` name at a blank or `{`, so `state B:::hot {` opens a second composite drawn
    /// "B:::hot", beside an unstyled B (probed in Edge: five states, the composite titled `B:::hot`). Diagramma reads the
    /// shorthand as the class of B, the composite the author named, and draws one B in its class's colours.
    /// </summary>
    [Fact]
    public void ClassShorthandOnAComposite_ClassesTheNamedState() {
        XElement svg = Draw("stateDiagram-v2\n  classDef hot fill:#ff9966,stroke:#333333\n  A --> B\n  state B:::hot {\n    x --> y\n  }\n", DiagramTheme.Classic);
        string[] texts = [.. svg.Descendants(Svg + "text").Select(static text => text.Value)];
        Assert.Single(texts, static text => text == "B");
        Assert.DoesNotContain(texts, static text => text.Contains(":::", StringComparison.Ordinal));
        Assert.Equal(2, Rects(svg).Count(static rect => (string?)rect.Attribute("fill") == "#ff9966"));
    }

    /// <summary>
    /// The CPU raster paints what the SVG writes: in each theme, the middle of every composite's band, body and nested body, and of
    /// each state box, is the colour its SVG rectangle is filled with, at the SVG's place.
    /// </summary>
    [Theory]
    [InlineData("default")]
    [InlineData("dark")]
    [InlineData("mermaid13")]
    public void SvgAndCpuRaster_PaintTheSameCompositesAtTheSamePlaces(string theme) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Nested + "  style Outer stroke:#ff0000\n", new PixelLayoutOptions { DefaultTheme = ThemeOf(theme) }));
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        int checkedRects = 0;
        // Rounded ones, the frames and the state boxes, near their top, the bodies near their bottom.
        foreach (XElement rect in Rects(svg).Skip(1).Where(static rect => (string?)rect.Attribute("fill") is { Length: 7 })) {
            float x = Number(rect, "x"), y = Number(rect, "y"), width = Number(rect, "width"), height = Number(rect, "height");
            Assert.InRange(x + width, 0, raster.Width);
            Assert.InRange(y + height, 0, raster.Height);
            // Sampled near the left corner, clear of the title, the outline and any nested box.
            int sample = ImagingSamples.Rgb(raster, (int)(x + 14), (int)(rect.Attribute("rx") is null ? y + height - 5 : y + 5));
            Assert.Equal((string?)rect.Attribute("fill"), Hex(sample));
            checkedRects++;
        }
        Assert.True(checkedRects >= 6);
    }

    private static float Number(XElement rect, string name) => float.Parse((string)rect.Attribute(name)!, System.Globalization.CultureInfo.InvariantCulture);

    private static DiagramTheme ThemeOf(string name) => name switch {
        "mermaid13" => DiagramTheme.Default,
        "forest" => DiagramTheme.Forest,
        "neutral" => DiagramTheme.Neutral,
        "dark" => DiagramTheme.ClassicDark,
        _ => DiagramTheme.Classic,
    };

    private static string Hex(int rgb) => "#" + rgb.ToString("x6", System.Globalization.CultureInfo.InvariantCulture);

    private static IEnumerable<XElement> Rects(XElement svg) => svg.Descendants(Svg + "rect");

    private static XElement Draw(string source, DiagramTheme theme) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme })), new RasterOptions())).Root!;
}
