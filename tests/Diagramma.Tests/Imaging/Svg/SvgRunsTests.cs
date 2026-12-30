using System.Text;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Imaging.Svg;

/// <summary>What a run of elements is painted with, which a group says once (<c>SvgRuns</c>).</summary>
public class SvgRunsTests {
    private static string States(int count, string style = "") =>
        "stateDiagram-v2\n" + string.Concat(Enumerable.Range(0, count).Select(static n => $"s{n}\n")) + style;

    [Fact]
    public void LikeShapesAndLabels_SayTheirPaintOnce() {
        string svg = MermaidDiagram.ToSvg(States(200));
        Assert.Equal(1, svg.AsSpan().Count("font-family="));
        Assert.Equal(1, svg.AsSpan().Count("text-anchor="));
        Assert.Equal(1, svg.AsSpan().Count("stroke-width="));
        // The words, the numbers, the shadow and little else are left of a state.
        Assert.InRange(svg.Length / 200, 60, 160);
    }

    [Theory]
    [InlineData("flowchart LR\nA --> B\nB --> C\nC --> D\nD --> E\nstyle C fill:#f00,stroke-dasharray:4 2\nstyle E stroke-width:7px,color:#0a0")]
    [InlineData("classDiagram\nclass A{\n+int x\n+go()$\n}\nclass B{\n+go()*\n}\nA <|-- B")]
    [InlineData("sequenceDiagram\nA->>B: one\nB-->>A: two\nNote over A,B: three\nrect rgb(200,220,255)\nA-xB: four\nend")]
    [InlineData("pie\ntitle P\n\"a\": 1\n\"b\": 2")]
    [InlineData("json\n{\"a\":[1,true,null,\"x\"]}")]
    public void EveryElement_HasItsPaintFromItselfOrAGroup(string source) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XElement[] flat = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()];
        XElement[] texts = [.. flat.Where(static element => element.Name.LocalName == "text")];
        Assert.NotEmpty(texts);
        Assert.All(texts, static text => Assert.All(["font-family", "font-size", "fill"], name => Assert.NotNull(text.Attribute(name))));
        Assert.All(flat.Where(static element => element.Name.LocalName is "rect" or "polygon" or "path" or "circle"), static shape => Assert.NotNull(shape.Attribute("fill")));
    }

    [Fact]
    public void TextInALink_SaysItsPaintItself() {
        var buffer = new ByteBuffer();
        var writer = new SvgWriter(buffer, "serif");
        writer.BeginFrame(new GeometryFrame(100, 100, 0xffffff, false));
        GeometryLabel label = new() { X = 1, Y = 2, FontFamily = "serif", FontSize = 12, LineHeight = 14, Width = 20, Color = 0x123456, Value = "a", Anchor = GeometryAnchor.Middle };
        writer.DrawLabel(label);
        writer.DrawLabel(label with { Link = new LabelLink("https://example.org", "_blank", null) });
        writer.DrawLabel(label with { Anchor = GeometryAnchor.Start, Link = new LabelLink("https://example.org", "_blank", null) });
        writer.EndFrame();
        XElement[] texts = [.. XDocument.Parse(Encoding.UTF8.GetString(buffer.Span)).Descendants().Where(static element => element.Name.LocalName == "text")];
        Assert.Null(texts[0].Attribute("font-family"));
        Assert.Equal(["serif 12 #123456 middle", "serif 12 #123456 start"], texts[1..].Select(static text =>
            $"{text.Attribute("font-family")?.Value} {text.Attribute("font-size")?.Value} {text.Attribute("fill")?.Value} {text.Attribute("text-anchor")?.Value}"));
    }
}
