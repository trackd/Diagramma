using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>
/// Mermaid 13's image labels (core/src/text/image-label.ts): with the integrator-only <c>ImageLabels</c> on, an <c>&lt;img&gt;</c>
/// and a markdown image are drawn inline; with it off, an <c>&lt;img&gt;</c> is shown as written but for a <c>data:</c> URI's payload.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class LabelImageTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly PixelLayoutOptions On = new() { DefaultTheme = DiagramTheme.Terminal, ImageLabels = true };
    private const string Payload = "iVBORw0KGgoiVBORw0KGgoiVBORw0KGgoiVBORw0KGgoiVBORw0KGgoiVBORw0KGgo";

    private static (MermaidDocument Document, PixelScene Scene) Arrange(string source, PixelLayoutOptions options) {
        var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        return (document, Assert.IsType<PixelScene>(OrNull.Arrange(document, options)));
    }

    private static XDocument SvgOf(PixelScene scene, SvgOptions svg = default) =>
        XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions(), svg));

    private static float Number(XElement element, string attribute) => float.Parse(element.Attribute(attribute)!.Value, CultureInfo.InvariantCulture);

    private static string Texts(XDocument svg) => string.Concat(svg.Descendants(Svg + "text").Select(text => text.Value));

    // The text drawn, wrapped or boxed, without its white space and box drawing.
    private static string Bare(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character) && character is < '\u2500' or > '\u257f'));

    [Fact]
    public void ImgTag_IsAnSvgImageSizedByItsAttributes_WithItsAltAndTitle() {
        (MermaidDocument document, PixelScene scene) = Arrange(
            "flowchart LR\nA[\"<img src='https://example.com/a.png' width='40' height='30px' alt='Logo &amp; co' title='The logo'> Store\"]", On);
        Assert.Empty(document.Diagnostics.ToArray());
        XDocument svg = SvgOf(scene);
        XElement image = Assert.Single(svg.Descendants(Svg + "image"));
        Assert.Equal("https://example.com/a.png", image.Attribute("href")!.Value);
        Assert.Equal(40, Number(image, "width"));
        Assert.Equal(30, Number(image, "height"));
        Assert.Equal("xMidYMid meet", image.Attribute("preserveAspectRatio")!.Value);
        Assert.Equal("Logo & co", image.Attribute("aria-label")!.Value);
        Assert.Equal("The logo", image.Element(Svg + "title")!.Value);
        Assert.Contains("Store", Texts(svg), StringComparison.Ordinal);
        Assert.DoesNotContain("img", Texts(svg), StringComparison.Ordinal);
    }

    // core/src/svg/writer.ts writeImage: the anchor of a linked image is around the image alone, without an underline.
    [Theory]
    [InlineData("flowchart LR\nA[\"<a href='/r'><img src='a.png' width='30'></a> t\"]")]
    [InlineData("flowchart LR\nA[\"`[![pic](a.png)](/r) t`\"]")]
    [InlineData("venn-beta\nset A[\"<a href='/r'><img src='a.png' width='30'></a> t\"]")]
    public void ALinkedImage_IsInItsAnchor(string source) {
        (MermaidDocument document, PixelScene scene) = Arrange(source, On);
        Assert.Empty(document.Diagnostics.ToArray());
        XElement image = Assert.Single(SvgOf(scene).Descendants(Svg + "image"));
        Assert.Equal("a", image.Parent!.Name.LocalName);
        Assert.Equal("/r", (string?)image.Parent.Attribute("href"));
        Assert.DoesNotContain("href=\"/r\"", SvgEncoder.EncodeToString(scene, new RasterOptions(), new SvgOptions { Links = LinkPolicy.None }), StringComparison.Ordinal);
        (_, scene) = Arrange(source, On with { Security = SecurityProfile.Standard with { Links = LinkPolicy.None, KeepUncheckedLinks = false } });
        Assert.Equal("g", Assert.Single(SvgOf(scene).Descendants(Svg + "image")).Parent!.Name.LocalName);
    }

    [Theory]
    [InlineData("", 80, 80)]
    [InlineData(" width='24'", 24, 24)]
    [InlineData(" height='24'", 24, 24)]
    [InlineData(" width='4000.5' height='12'", 12, 12)]
    [InlineData(" width='0' height='-3'", 80, 80)]
    [InlineData(" width='12em'", 80, 80)]
    public void ImageSize_IsWrittenOrA5EmSquare_AtMost4000(string attributes, float width, float height) {
        (_, PixelScene scene) = Arrange("flowchart LR\nA[\"<img src='a.png'" + attributes + ">\"]", On);
        XElement image = Assert.Single(SvgOf(scene).Descendants(Svg + "image"));
        Assert.Equal(width, Number(image, "width"));
        Assert.Equal(height, Number(image, "height"));
    }

    [Fact]
    public void TallImage_GrowsItsLine_AndTheNode() {
        (_, PixelScene small) = Arrange("flowchart LR\nA[\"<img src='a.png' width='10' height='10'> x\"]", On);
        (_, PixelScene tall) = Arrange("flowchart LR\nA[\"<img src='a.png' width='10' height='120'> x\"]", On);
        Assert.True(tall.GetSize().Height >= small.GetSize().Height + 100);
        XDocument svg = SvgOf(tall);
        XElement image = Assert.Single(svg.Descendants(Svg + "image"));
        XElement text = Assert.Single(svg.Descendants(Svg + "text"), text => text.Value.Contains('x', StringComparison.Ordinal));
        // The text is centered on the grown line, as the image is.
        float middle = Number(image, "y") + 60;
        Assert.InRange(Number(text, "y"), middle - 12, middle + 12);
    }

    [Theory]
    [InlineData("https://example.com/a.png", true)]
    [InlineData("http://example.com/a.png", true)]
    [InlineData("a/b.png", true)]
    [InlineData("data:image/png;base64,AAAA", true)]
    [InlineData("DATA:image/webp,AAAA", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("java&#115;cript:alert(1)", false)]
    [InlineData("data:image/svg+xml;base64,AAAA", false)]
    [InlineData("data:text/html,x", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("mailto:a@b.c", false)]
    [InlineData("ftp://example.com/a.png", false)]
    [InlineData("//example.com/a.png", false)]
    public void ImageUrl_FollowsCheckImageUrl_AndARefusedOneDrawsItsAlt(string url, bool drawn) {
        (MermaidDocument document, PixelScene scene) = Arrange("flowchart LR\nA[\"<img src='" + url + "' alt='Fallback'>\"]", On);
        XDocument svg = SvgOf(scene);
        if (drawn) {
            Assert.Equal(url, Assert.Single(svg.Descendants(Svg + "image")).Attribute("href")!.Value);
            Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.UrlRefused);
            return;
        }
        Assert.Empty(svg.Descendants(Svg + "image"));
        Assert.Contains("Fallback", Texts(svg), StringComparison.Ordinal);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.UrlRefused);
        Assert.Equal("URL_REFUSED", warning.MermaidCode);
        Assert.Equal("The image \"" + url.Replace("&#115;", "s", StringComparison.Ordinal) + "\" was removed: only http, https, relative and data:image (png, jpeg, gif, webp) sources are allowed.", warning.Message);
    }

    [Fact]
    public void RelativeLinksOnly_KeepsOnlyRelativeAndDataImages_AsStricterDoes() {
        (_, PixelScene scene) = Arrange("flowchart LR\nA[\"<img src='https://example.com/a.png'> <img src='b.png'> <img src='data:image/gif,AAAA'>\"]", On);
        string[] hrefs = SvgOf(scene, new SvgOptions { Links = LinkPolicy.RelativeOnly }).Descendants(Svg + "image").Select(image => image.Attribute("href")!.Value).ToArray();
        Assert.Equal(["b.png", "data:image/gif,AAAA"], hrefs);
    }

    [Fact]
    public void MarkdownImage_IsDrawnInAMarkdownString_AndWarnsMarkdownNotReadInAPlainLabel() {
        (MermaidDocument document, PixelScene scene) = Arrange("flowchart LR\nA[\"`![The *alt*](https://example.com/a.png 'Title') **x**`\"]", On);
        Assert.Empty(document.Diagnostics.ToArray());
        XDocument svg = SvgOf(scene);
        XElement image = Assert.Single(svg.Descendants(Svg + "image"));
        Assert.Equal("https://example.com/a.png", image.Attribute("href")!.Value);
        Assert.Equal("The *alt*", image.Attribute("aria-label")!.Value);
        Assert.Equal("Title", image.Element(Svg + "title")!.Value);
        (MermaidDocument plain, PixelScene written) = Arrange("flowchart LR\nA[\"![pic](https://example.com/a.png)\"]", On);
        Assert.Empty(SvgOf(written).Descendants(Svg + "image"));
        Assert.Single(plain.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.MarkdownNotRead);
    }

    [Fact]
    public void ImageLabelsOff_ShowsAMarkdownImageAsWritten() {
        (MermaidDocument document, PixelScene scene) = Arrange("flowchart LR\nA[\"`![pic](https://example.com/a.png) and [link](https://example.com)`\"]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        XDocument svg = SvgOf(scene);
        Assert.Empty(svg.Descendants(Svg + "image"));
        Assert.Equal("![pic](https://example.com/a.png)andlink", Bare(Texts(svg)));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("<img src='data:image/png;base64,{0}' width='40' height='40'/>", "<img src='data:image/png;base64,…' width='40' height='40'/>")]
    [InlineData("<img src=data:image/png;base64,{0} width=4>", "<img src=data:image/png;base64,… width=4>")]
    [InlineData("<img/src='data:image/png;base64,{0}'>", "<img/src='data:image/png;base64,…'>")]
    [InlineData("<IMG SRC='DATA:image/png;base64,{0}'>", "<IMG SRC='DATA:image/png;base64,…'>")]
    [InlineData("<img src='data:{0}'>", "<img src='data:…'>")]
    [InlineData("<img src='data:image/png;base64,'>", "<img src='data:image/png;base64,'>")]
    [InlineData("<img src='https://example.com/a.png' title='data:x,keep'>", "<img src='https://example.com/a.png' title='data:x,keep'>")]
    [InlineData("<img alt='use src=data:x,y' src='data:image/png;base64,{0}'/>", "<img alt='use src=data:x,y' src='data:image/png;base64,…'/>")]
    public void ImageLabelsOff_DrawsADataUriPayloadAsAnEllipsis(string written, string drawn) {
        string label = string.Format(CultureInfo.InvariantCulture, written, Payload);
        (MermaidDocument document, PixelScene scene) = Arrange("flowchart LR\nA[\"" + label + "\"]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        XDocument svg = SvgOf(scene);
        Assert.Empty(svg.Descendants(Svg + "image"));
        Assert.Equal(Bare(drawn), Bare(Texts(svg)));
        Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
    }

    [Fact]
    public void TextOutput_ShowsAPayloadAsAnEllipsis() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart LR\nA[\"<img src='data:image/png;base64," + Payload + "'/> Reader\"]", new TextLayoutOptions { Width = 200 });
        string text = Bare(scene.ToText(CellCharset.Unicode));
        Assert.DoesNotContain("iVBORw0KGgo", text, StringComparison.Ordinal);
        Assert.Contains("<imgsrc='data:image/png;base64,…'/>Reader", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Png_DrawsTheHostPixelsFittedInTheBox_AndNothingWithoutThem() {
        const string Source = "flowchart LR\nA[\"<img src='https://example.com/a.png' width='60' height='60'>\"]";
        var resolver = new Blue();
        (_, PixelScene scene) = Arrange(Source, On with { ImageResolver = resolver });
        Assert.Equal(["https://example.com/a.png"], resolver.Asked);
        XElement image = Assert.Single(SvgOf(scene).Descendants(Svg + "image"));
        // SVG writes the URL, never the pixels.
        Assert.Equal("https://example.com/a.png", image.Attribute("href")!.Value);
        int x = (int)(Number(image, "x") + 30), y = (int)(Number(image, "y") + 30);
        var raster = new RgbaRaster();
        scene.Rasterize(raster);
        Assert.Equal([0, 0, 255, 255], Pixel(raster, x, y));
        // The 2:1 pixels keep their aspect: the top of the square box is left clear.
        Assert.NotEqual([0, 0, 255, 255], Pixel(raster, x, (int)Number(image, "y") + 2));
        (_, PixelScene missing) = Arrange(Source, On with { ImageResolver = new Blue(available: false) });
        var empty = new RgbaRaster();
        missing.Rasterize(empty);
        Assert.NotEqual([0, 0, 255, 255], Pixel(empty, x, y));
        // A refused URL never reaches the host.
        var refused = new Blue();
        Arrange("flowchart LR\nA[\"<img src='javascript:x'>\"]", On with { ImageResolver = refused });
        Assert.Empty(refused.Asked);
    }

    [Fact]
    public void CellsOutput_ShowsTheAltText_WithOneAsciiDropped() {
        (MermaidDocument document, PixelScene scene) = Arrange(
            "flowchart TB\nA[\"<img src='a.png' alt='Logo'> one\"] --> B[\"<img src='b.png'> two\"]", On with { Mode = LayoutMode.Cells });
        string text = Bare(scene.Cells!.ToText(CellCharset.Unicode));
        Assert.Contains("Logoone", text, StringComparison.Ordinal);
        Assert.Contains("<imgsrc='b.png'>two", text, StringComparison.Ordinal);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AsciiDropped);
        Assert.Equal("Text output has no images (<img>): shown as alt text or as written.", warning.Message);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
    }

    [Theory]
    [InlineData("sequenceDiagram\nA->>B: <img src='a.png' width='20'> hi")]
    [InlineData("sequenceDiagram\nNote over A: <img src='a.png' width='20'> hi")]
    [InlineData("classDiagram\nclass A[\"<img src='a.png' width='20'> hi\"]")]
    [InlineData("stateDiagram-v2\nA : <img src='a.png' width='20'> hi")]
    [InlineData("mindmap\nroot((<img src='a.png' width='20'> hi))")]
    public void EveryLabelReader_DrawsTheImage(string source) {
        (MermaidDocument document, PixelScene scene) = Arrange(source, On);
        XDocument svg = SvgOf(scene);
        XElement image = Assert.Single(svg.Descendants(Svg + "image"));
        Assert.Equal("a.png", image.Attribute("href")!.Value);
        Assert.Equal(20, Number(image, "width"));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
        Assert.DoesNotContain("<img", Texts(svg), StringComparison.Ordinal);
    }

    [Fact]
    public void ZenUml_ShowsAnImageAsItsAltText() {
        (MermaidDocument document, PixelScene scene) = Arrange("zenuml\nA\nB\nA->B: <img src='a.png' alt='Logo'> hi", On);
        XDocument svg = SvgOf(scene);
        Assert.Empty(svg.Descendants(Svg + "image"));
        Assert.Contains("Logo hi", Texts(svg), StringComparison.Ordinal);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
    }

    [Fact]
    public void Wardley_DrawnTextWithMarkdown_WarnsMarkdownNotReadOnce() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("wardley-beta\ncomponent \"**Core**\" [0.5, 0.5]\ncomponent \"__Edge__\" [0.4, 0.6]");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.MarkdownNotRead);
        Assert.Contains("**Core**", document.Text(warning.Span).ToString(), StringComparison.Ordinal);
    }

    private static byte[] Pixel(RgbaRaster raster, int x, int y) => raster.Pixels.Span.Slice((y * raster.Width + x) * 4, 4).ToArray();

    private sealed class Blue(bool available = true) : IDiagramImageResolver {
        internal List<string> Asked { get; } = [];

        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
            Asked.Add(reference.ToString());
            image = default;
            if (!available)
                return false;
            byte[] pixels = new byte[20 * 10 * 4];
            for (int at = 0; at < pixels.Length; at += 4)
                (pixels[at + 2], pixels[at + 3]) = (255, 255);
            image = new GeometryImage(20, 10, pixels);
            return true;
        }
    }
}
