using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

[Collection(SerialImaging.Name)]
public sealed class FlowchartImageTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    [Theory]
    [InlineData("flowchart LR", false, false)]
    [InlineData("flowchart LR", false, true)]
    [InlineData("flowchart LR", true, false)]
    [InlineData("flowchart LR", true, true)]
    [InlineData("swimlane-beta LR", false, false)]
    [InlineData("swimlane-beta LR", false, true)]
    [InlineData("swimlane-beta LR", true, false)]
    [InlineData("swimlane-beta LR", true, true)]
    public void HostPixels_ReachSvgCpuLabelsAndSourceOwnedHits(string header, bool modern, bool above) {
        string source = header + "\nA@{ img: \"asset:flag\", label: \"Photo\", pos: \"" + (above ? "t" : "b") + "\", w: 120, h: 60 } --> B[Done]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Images();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            ImageResolver = resolver,
        }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(1, resolver.Calls);
        Assert.Equal("asset:flag", source.Substring(resolver.Span.Start, resolver.Span.Length));
        var xml = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XElement image = Assert.Single(xml.Descendants(Svg + "image"));
        Assert.Equal(120, Number(image, "width"));
        Assert.Equal(60, Number(image, "height"));
        float x = Number(image, "x"), y = Number(image, "y");
        XElement label = Assert.Single(xml.Descendants(Svg + "text"), label => label.Value == "Photo");
        Assert.True(above ? Number(label, "y") < y : Number(label, "y") > y + 60);
        int hit = scene.HitTest(new Vector2(x + 60, y + 30), 0);
        Assert.InRange(hit, 0, scene.Parts.Count - 1);
        Assert.Equal("A", scene.Parts[hit].Id);
        Assert.Equal("Photo", scene.Parts[hit].Text);
        SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[hit].SourceSpan);
        // Node hits navigate the identifier; the resolver separately owns the exact image scalar range.
        Assert.Equal("A", source.Substring(span.Start, span.Length));
        var raster = new RgbaRaster();
        scene.Rasterize(raster);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(raster, (int)(x + 25), (int)(y + 30)));
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, Pixel(raster, (int)(x + 95), (int)(y + 30)));
        (int Width, int Height) dimensions = scene.GetSize();
        Assert.True(x >= 0 && y >= 0 && x + 120 <= dimensions.Width && y + 60 <= dimensions.Height);
    }

    [Theory]
    [InlineData("", 80, 40)]
    [InlineData("w: 120, h: 90", 120, 90)]
    [InlineData("w: 120, h: 90, constraint: \"on\"", 180, 90)]
    [InlineData("h: 60", 80, 60)]
    [InlineData("h: 60, constraint: \"on\"", 120, 60)]
    [InlineData("w: 120", 120, 40)]
    [InlineData("w: 120, constraint: \"on\"", 120, 60)]
    public void Dimensions_UseNaturalPixelsAndPreserveAuthoredAspectConstraints(string fields, float width, float height) {
        string source = "flowchart LR\nA@{ img: \"asset:flag\"" + (fields.Length > 0 ? ", " + fields : "") + " }";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { ImageResolver = new Images() }));
        var xml = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XElement image = Assert.Single(xml.Descendants(Svg + "image"));
        Assert.Equal(width, Number(image, "width"));
        Assert.Equal(height, Number(image, "height"));
        Assert.DoesNotContain(xml.Descendants(Svg + "text"), label => label.Value == "A");
        Assert.Empty(Assert.Single(scene.Parts).Text);
    }

    [Fact]
    public void Reopening_IgnoresFalsyAssignmentsAndRetainsLastFiniteDimensions() {
        const string source = "flowchart LR\nA@{ img: \"asset:flag\", label: \"Photo\", w: 120, h: 60 }\nA@{ img: null, w: 0, h: \"bad\" }";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Images();
        for (int attempt = 0; attempt < 3; attempt++) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { ImageResolver = resolver }));
            XElement image = Assert.Single(XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "image"));
            Assert.Equal(120, Number(image, "width"));
            Assert.Equal(60, Number(image, "height"));
        }
        Assert.Equal(3, resolver.Calls);
        Assert.Equal("asset:flag", source.Substring(resolver.Span.Start, resolver.Span.Length));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidValue, warning.Code);
        Assert.Equal("bad", source.Substring(warning.Span.Start, warning.Span.Length));
    }

    [Fact]
    public void EscapedReferences_ResolveDecodedTextWithOriginalUtf16RangesPerRender() {
        const string source = "flowchart LR\nA@{ img: \"asset\\u003aflag\", label: \"Photo\" }";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var red = new Images();
        var blue = new Images(solidBlue: true);
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { ImageResolver = red }));
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { ImageResolver = blue }));
        Assert.Equal(1, red.Calls);
        Assert.Equal(1, blue.Calls);
        Assert.Equal(red.Span, blue.Span);
        Assert.Equal("asset\\u003aflag", source.Substring(red.Span.Start, red.Span.Length));
        Assert.NotEqual(SvgEncoder.EncodeToString(first, new RasterOptions()), SvgEncoder.EncodeToString(second, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingPixels_KeepReadableLabelsAndOneSourceOwnedWarning(bool unusableAnswer) {
        const string source = "flowchart LR\nA@{ img: \"missing\", label: \"Photo\", w: 120, h: 60 } --> B[Done]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Images? resolver = unusableAnswer ? new Images(unavailable: true) : null;
        for (int attempt = 0; attempt < 3; attempt++) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { ImageResolver = resolver }));
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            Assert.Empty(svg.Descendants(Svg + "image"));
            Assert.Contains(svg.Descendants(Svg + "text"), label => label.Value == "Photo");
            Assert.Equal("Photo", Assert.Single(scene.Parts, part => part.Id == "A").Text);
        }
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal("missing", source.Substring(warning.Span.Start, warning.Span.Length));
    }

    [Fact]
    public void Agentflow_DoesNotPromoteIgnoredImageMetadataIntoAnAsset() {
        const string source = "agentflow LR\nA@{ img: \"asset:flag\", label: \"Photo\" } --> B[Done]";
        var resolver = new Images();
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { ImageResolver = resolver }));
        Assert.Equal(0, resolver.Calls);
        Assert.Empty(XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "image"));
    }

    private static float Number(XElement element, string attribute) => float.Parse(element.Attribute(attribute)!.Value, CultureInfo.InvariantCulture);
    private static byte[] Pixel(RgbaRaster raster, int x, int y) => raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4).ToArray();

    private sealed class Images : IDiagramImageResolver {
        private readonly GeometryImage _image;
        internal int Calls { get; private set; }
        internal SourceSpan Span { get; private set; }

        internal Images(bool solidBlue = false, bool unavailable = false) {
            if (unavailable)
                return;
            byte[] pixels = new byte[80 * 40 * 4];
            for (int y = 0; y < 40; y++) {
                for (int x = 0; x < 80; x++) {
                    int at = ((y * 80) + x) * 4;
                    pixels[at + (x < 40 && !solidBlue ? 0 : 2)] = 255;
                    pixels[at + 3] = 255;
                }
            }

            _image = new(80, 40, pixels);
        }

        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
            Assert.True(reference.SequenceEqual(_image.Available ? "asset:flag" : "missing"));
            Calls++;
            Span = span;
            image = _image;
            return true;
        }
    }
}
