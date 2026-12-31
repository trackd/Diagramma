using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Tests.Imaging;
using Diagramma.Tests.Sixel;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

[Collection(SerialImaging.Name)]
public sealed class FlowchartTransparencyTests {
    private const string Labeled = "flowchart TD\nA[Start] -->|yes| B[End]";
    private const string Filled = "flowchart TD\nsubgraph s [Sub]\nA[Start] -->|yes| B[End]\nend\nstyle s fill:#112233";
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static RgbaRaster Draw(string source, RasterOptions options) {
        var raster = new RgbaRaster();
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Rasterize(raster, options);
        return raster;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void EdgeLabels_LeaveNoBoxOnATransparentImage(int scale) {
        RgbaRaster raster = Draw(Labeled, new RasterOptions { Scale = scale });
        // Everything inked is the foreground, at some alpha: no guessed backdrop color.
        for (int y = 0; y < raster.Height; y++) {
            for (int x = 0; x < raster.Width; x++) {
                if (ImagingSamples.Alpha(raster, x, y) > 0)
                    Assert.Equal(0xd4d4d4, ImagingSamples.Rgb(raster, x, y));
            }
        }
    }

    [Fact]
    public void Transparent_DiffersFromOpaqueOnlyAtLabelBoxEdges() {
        RgbaRaster clear = Draw(Labeled, new RasterOptions()), opaque = Draw(Labeled, new RasterOptions { Background = 0x203040 });
        int different = 0;
        for (int y = 0; y < clear.Height; y++) {
            for (int x = 0; x < clear.Width; x++) {
                int alpha = ImagingSamples.Alpha(clear, x, y);
                int over = ((ImagingSamples.Rgb(clear, x, y) & 255) * alpha + (0x40 * (255 - alpha))) / 255;
                different += Math.Abs(over - (ImagingSamples.Rgb(opaque, x, y) & 255)) > 4 ? 1 : 0;
            }
        }
        // A box edge between pixels is soft when painted and whole when erased, where the one edge crosses it.
        Assert.InRange(different, 0, 8);
    }

    [Fact]
    public void Svg_ErasesLabelBoxesWithTheMask() {
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Labeled, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions())).Root!;
        Assert.Single(root.Descendants(Svg + "mask").Elements(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#000");
        Assert.Equal(3, root.Descendants(Svg + "text").Count());
        Assert.Contains(root.Descendants(Svg + "g"), static g => g.Attribute("mask") is not null && g.Elements().Count() >= 4);
    }

    [Fact]
    public void Svg_WithoutLabelsOrWithABackground_HasNoMask() {
        Assert.DoesNotContain("<mask", SvgEncoder.EncodeToString(MermaidDiagram.Arrange("flowchart TD\nA --> B", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions()), StringComparison.Ordinal);
        Assert.DoesNotContain("<mask", SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Labeled, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions { Background = 0 }), StringComparison.Ordinal);
    }

    [Fact]
    public void EdgeLabels_InAFilledSubgraph_KeepItsFill() {
        RgbaRaster raster = Draw(Filled, new RasterOptions());
        (int left, int right, int top, int bottom) = (raster.Width, 0, raster.Height, 0);
        for (int y = 0; y < raster.Height; y++) {
            for (int x = 0; x < raster.Width; x++) {
                if (ImagingSamples.Alpha(raster, x, y) > 200)
                    (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x), Math.Min(top, y), Math.Max(bottom, y));
            }
        }
        for (int y = top + 2; y < bottom - 1; y++) {
            for (int x = left + 2; x < right - 1; x++)
                Assert.Equal(255, ImagingSamples.Alpha(raster, x, y));
        }
    }

    [Fact]
    public void Matte_SoftensSixelEdgesWithoutPaintingTheBackground() {
        var renderer = new ImageRenderer();
        PixelScene scene = MermaidDiagram.Arrange(Labeled, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        SixelImage hard = Render(null), soft = Render(0x0c0c0c);
        Assert.Single(hard.Registers);
        Assert.True(soft.Registers.Count > 20, $"{soft.Registers.Count} colors");
        Assert.Equal(0, soft.Pixels[0]);
        Assert.Equal(0, soft.Pixels[^1]);
        Assert.DoesNotContain(0, soft.Registers.Keys);

        SixelImage Render(int? matte) => SixelDecoder.Decode(renderer.RenderTerminal(scene, new ImageOptions { Raster = new RasterOptions { Matte = matte } }));
    }

    [Fact]
    public void Matte_LeavesRgbaAlone_AndIsValidated() {
        Assert.True(Draw(Labeled, new RasterOptions()).Pixels.Span.SequenceEqual(Draw(Labeled, new RasterOptions { Matte = 0x0c0c0c }).Pixels.Span));
        Assert.Throws<ArgumentOutOfRangeException>(() => Draw(Labeled, new RasterOptions { Matte = 0x1000000 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Draw(Labeled, new RasterOptions { Matte = -2 }));
    }

    [Fact]
    public void Transparent_AllocatesNothing() {
        PixelScene scene = MermaidDiagram.Arrange(Labeled, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        var raster = new RgbaRaster();
        var options = new RasterOptions { Matte = 0x0c0c0c };
        Assert.Equal(0, Allocations.Measure(() => scene.Rasterize(raster, options)));
    }

    /// <summary>
    /// An authored <c>opacity</c> fades a node, a subgraph and a link with their text, whatever gives it, and reports nothing
    /// (diagram-flowchart render/render.ts); the rest of the drawing keeps its ink, and so does the text drawing.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\n", "style A opacity:0.4", "Alpha", 102)]
    [InlineData("flowchart LR\n", "classDef c opacity:0.4\nclass A c", "Alpha", 102)]
    [InlineData("flowchart LR\n", "style g opacity:40%", "Group", 102)]
    [InlineData("flowchart LR\n", "linkStyle 0 opacity:0.4", "word", 102)]
    [InlineData("swimlane-beta LR\n", "style A opacity:0.4", "Alpha", 102)]
    [InlineData("swimlane-beta LR\n", "linkStyle 0 opacity:0.4", "word", 102)]
    public void Opacity_FadesAShapeAndItsText(string head, string style, string faded, int alpha) {
        const string body = "subgraph g[Group]\nA[Alpha] -- word --> B[Beta]\nend\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(head + body + style);
        Assert.True(((Diagramma.Mermaid.IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out var scene, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.All(scene.Labels, label => Assert.Equal(label.Value == faded ? alpha : 255, label.Alpha ?? 255));
        Assert.Contains(scene.Commands, command => command.Ink.Alpha == alpha);
        Assert.Contains(scene.Commands, command => command.Ink.Alpha == 255);
        Assert.Equal(Cells(head + body), Cells(head + body + style));

        static string Cells(string source) {
            using var context = new MermaidParserContext();
            return MermaidDiagram.ArrangeText(context.ParseReused(source)).ToText(CellCharset.Unicode);
        }
    }

    /// <summary><c>classDef default</c> styles the vertices and no group (layout/prepare.ts: a group has its own classes only).</summary>
    [Theory]
    [InlineData("flowchart LR\nsubgraph g[Group]\nA\nend\n")]
    [InlineData("agentflow-beta\nflow g[\"Group\"]\nA[\"a\"]\nend\n")]
    [InlineData("agentflow-beta\nflow g[\"Group\"]@{ view: collapsed }\nend\nA[\"a\"]\n")]
    [InlineData("classDiagram\nnamespace g {\nclass A\n}\n")]
    public void TheDefaultClass_LeavesTheGroupsAsTheyAre(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source + "classDef default fill:#123456");
        Assert.True(((Diagramma.Mermaid.IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out var scene, out var size));
        var painted = scene.Commands.Where(command => command.Ink.Rgb == 0x123456 && command.Kind is not (Diagramma.Rendering.PixelCommandKind.StrokeLine)).ToArray();
        Assert.Single(painted);
    }

    /// <summary>A <c>linkStyle</c>'s bold and italic reach the link's label, which is measured bold (diagram-flowchart layout, shared svg/graph.ts textStyle).</summary>
    [Theory]
    [InlineData("flowchart LR", "linkStyle 0 font-weight:bold", LabelDecoration.Bold)]
    [InlineData("flowchart LR", "linkStyle default font-weight:bold\nlinkStyle 0 font-size:18px,font-style:italic", LabelDecoration.Bold | LabelDecoration.Italic)]
    [InlineData("swimlane-beta LR", "linkStyle 0 font-weight:bold", LabelDecoration.Bold)]
    [InlineData("agentflow-beta LR", "linkStyle 0 font-weight:bold", LabelDecoration.Bold)]
    public void LinkStyles_SetTheFontOfTheLabel(string head, string style, LabelDecoration decoration) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(head + "\nA -->|word| B\n" + style);
        Assert.True(((Diagramma.Mermaid.IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out var scene, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel label = Assert.Single(scene.Labels, label => label.Value == "word");
        Assert.Equal(decoration, label.Decoration);
        Assert.Equal(new LabelFont { Size = label.FontSize }.Measure("word", bold: true), label.Width, 0.05f);
    }

    /// <summary>What Mermaid 13 refuses and we read by a ruling (deliberate-differences.json, Accepted input) means what the plain form means.</summary>
    [Theory]
    [InlineData("flowchart LR;subgraph g [Mail];  direction TB;  A --> B;end", "flowchart LR\nsubgraph g [Mail]\ndirection TB\nA --> B\nend")]
    [InlineData("swimlane-beta LR;subgraph g [Mail];  direction TB;  A --> B;end", "swimlane-beta LR\nsubgraph g [Mail]\ndirection TB\nA --> B\nend")]
    [InlineData("flowchart LR\nA((-)) --> B", "flowchart LR\nA((\"-\")) --> B")]
    [InlineData("usecase\nsystemBoundary S\nPay\naccTitle: Shop\naccDescr: All of it\nend", "usecase\naccTitle: Shop\naccDescr: All of it\nsystemBoundary S\nPay\nend")]
    [InlineData("stateDiagram-v2\nIdle:::hot\nstate Box {\nInner:::hot --> Other\n}\nclassDef hot fill:#fdd", "stateDiagram-v2\nIdle\nstate Box {\nInner --> Other\n}\nclassDef hot fill:#fdd\nclass Idle,Inner hot")]
    public void FormsOnlyWeRead_AreDrawnAsTheirPlainForm(string source, string plain) {
        using var context = new MermaidParserContext();
        string drawn = Svg(source);
        Assert.Equal(Svg(plain), drawn);
        Assert.Contains("<text", drawn, StringComparison.Ordinal);

        string Svg(string text) {
            MermaidDocument document = context.ParseReused(text);
            PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
            Assert.Empty(document.Diagnostics.ToArray());
            return SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(scene), new RasterOptions());
        }
    }

    /// <summary>A backtick inside a Markdown string marks code; the string goes on to the backtick and quote that close it.</summary>
    [Theory]
    [InlineData("flowchart LR")]
    [InlineData("swimlane-beta LR")]
    public void CodeInAMarkdownString_IsDrawnAsItsText(string head) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(head + "\nA[\"`one `x` two`\"] --> B");
        Assert.True(((Diagramma.Mermaid.IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out var scene, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("one x twoB", string.Concat(scene.Labels.Select(label => label.Value)));
    }

    /// <summary>A filled circle, a framed circle, a fork and a small circle show no label (shared/src/shapes/extended.ts), styled or on two lines as well.</summary>
    [Theory]
    [InlineData("f-circ")]
    [InlineData("fr-circ")]
    [InlineData("fork")]
    [InlineData("sm-circ")]
    public void SymbolShapes_ShowNoLabel(string shape) {
        foreach (string label in new[] { "one", "two<br/>lines", "`**bold**`" }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("flowchart LR\nA@{ shape: " + shape + ", label: \"" + label + "\" } --> B");
            Assert.True(((Diagramma.Mermaid.IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out var scene, out _));
            Assert.Equal("B", Assert.Single(scene.Labels).Value);
        }
    }
}
