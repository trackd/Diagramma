using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Xunit;

namespace Diagramma.Fonts.Windows.Tests;

public sealed class WindowsFontResolverTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ZenUml_UsesInstalledFontForWrappedSvgAndCpuText(bool modern, bool sourceFamily) {
        string source = (sourceFamily ? "%%{init:{\"fontFamily\":\"Arial\"}}%%\n" : string.Empty)
            + "zenuml\n@Actor Client as \"Client Å\"\nClient->Api: العربية request\nRecord result = Api.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions {
            Theme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
            FontResolver = new WindowsFontResolver(),
        }));
        Assert.False(document.HasErrors);
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(new ImageRenderer().RenderSvg(scene)).Root!;
        XElement[] labels = root.Descendants(svg + "text").ToArray();
        Assert.NotEmpty(labels);
        Assert.All(labels, label => Assert.StartsWith("\"Arial\"", Inherited(label, "font-family"), StringComparison.Ordinal));
        string content = string.Join(' ', labels.Select(label => label.Value));
        Assert.Contains("العربية", content, StringComparison.Ordinal);
        Assert.Contains("request", content, StringComparison.Ordinal);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "result:Record");
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Pixels.Span.IndexOfAnyExcept(raster.Pixels.Span[0]) >= 0);
    }

    /// <summary>What an SVG viewer uses for a text: its own attribute, or that of the nearest element around it.</summary>
    private static string? Inherited(XElement text, string attribute) =>
        text.AncestorsAndSelf().Select(element => (string?)element.Attribute(attribute)).FirstOrDefault(value => value is not null);

    private static ILabelFontFace Arial => Assert.IsAssignableFrom<ILabelFontFace>(
        new WindowsFontResolver().Resolve("Arial", LabelFontKind.Sans));

    [Theory]
    [InlineData("No Such Diagramma Font, 'Arial'")]
    [InlineData("\"No Such Diagramma Font\", Ar\\69 al")]
    [InlineData("sans-serif")]
    public void Resolve_UsesFirstInstalledFamily(string families) {
        ILabelFontFace face = Assert.IsAssignableFrom<ILabelFontFace>(new WindowsFontResolver().Resolve(families, LabelFontKind.Sans));
        Assert.True(face.Measure("Hello", 20, LabelDecoration.None) > 0);
        Assert.StartsWith("\"", face.Family, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("No Such Diagramma Font")]
    [InlineData("'Arial")]
    [InlineData("Arial,")]
    [InlineData("'Arial' junk")]
    public void Resolve_UnavailableOrMalformedFamiliesReturnsNull(string families) =>
        Assert.Null(new WindowsFontResolver().Resolve(families, LabelFontKind.Sans));

    [Fact]
    public void Resolve_PreservesAvailableFallbackFamiliesInSvgIdentity() {
        ILabelFontFace face = Assert.IsAssignableFrom<ILabelFontFace>(
            new WindowsFontResolver().Resolve("Arial, No Such Diagramma Font, 'Segoe UI'", LabelFontKind.Sans));
        Assert.Equal("\"Arial\", \"Segoe UI\"", face.Family);
    }

    [Fact]
    public void Measure_UsesShapingWeightAndTrailingSpaces() {
        ILabelFontFace face = Arial;
        Assert.True(face.Measure("AV", 32, LabelDecoration.None) < face.Measure("A", 32, LabelDecoration.None) + face.Measure("V", 32, LabelDecoration.None));
        Assert.True(face.Measure("Text ", 32, LabelDecoration.None) > face.Measure("Text", 32, LabelDecoration.None));
        Assert.NotEqual(face.Measure("Text", 32, LabelDecoration.None), face.Measure("Text", 32, LabelDecoration.Bold));
    }

    [Theory]
    [InlineData(0, LabelDecoration.None, "Hello")]
    [InlineData(35, LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline | LabelDecoration.Strikethrough, "Hello")]
    [InlineData(-30, LabelDecoration.None, "日本語 العربية")]
    public void Rasterize_RespectsInkBoundsAndDrawsText(float rotation, LabelDecoration decoration, string value) {
        ILabelFontFace face = Arial;
        var label = new GeometryLabel {
            Color = 0,
            X = 160,
            Y = 160,
            Anchor = GeometryAnchor.Middle,
            Width = face.Measure(value, 30, decoration),
            FontSize = 30,
            LineHeight = 45,
            Value = value,
            FontFamily = face.Family,
            Decoration = decoration,
            Rotation = rotation,
        };
        LabelInkBounds ink = face.GetInkBounds(label);
        (Vector2 min, Vector2 max) = (ink.Min, ink.Max);
        byte[] coverage = new byte[320 * 320];
        face.Rasterize(label, coverage, 320, 320);
        Assert.Contains(coverage, x => x > 0);
        for (int y = 0; y < 320; y++) {
            for (int x = 0; x < 320; x++) {
                if (coverage[(y * 320) + x] != 0)
                    Assert.True(x + 1 >= min.X && x <= max.X && y + 1 >= min.Y && y <= max.Y);
            }
        }
    }

    [Fact]
    public void EventModeling_UsesSystemFontForSvgAndRaster() {
        const string source = "%%{init: {'fontFamily': 'Arial'}}%%\neventmodeling tf 1 evt Order {payload}";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            FontResolver = new WindowsFontResolver(),
        }));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(new ImageRenderer().RenderSvg(scene)).Root!;
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "Order" &&
            Inherited(text, "font-family") == "\"Arial\"");
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "payload" &&
            Inherited(text, "font-family") == "\"Consolas\"");
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Scale = 2 });
        Assert.Contains(raster.Pixels.ToArray(), value => value != 0);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(999999)]
    public void EventModeling_LargeSourceFontUsesSystemFace(int size) {
        string source = $"%%{{init: {{'fontFamily': 'Arial', 'themeVariables': {{'fontSize': '{size}px'}}}}}}%%\neventmodeling tf 1 evt A {{B}}";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            FontResolver = new WindowsFontResolver(),
        }));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(new ImageRenderer().RenderSvg(scene)).Root!;
        XElement label = Assert.Single(root.Descendants(svg + "text"), text => text.Value == "A");
        Assert.Equal(size, float.Parse(Inherited(label, "font-size")!, CultureInfo.InvariantCulture));
        Assert.Equal("\"Arial\"", Inherited(label, "font-family"));
        XElement data = Assert.Single(root.Descendants(svg + "text"), text => text.Value == "B");
        Assert.Equal(size, float.Parse(Inherited(data, "font-size")!, CultureInfo.InvariantCulture));
        if (size == 300) {
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.Contains(raster.Pixels.ToArray(), value => value != 0);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    public void LargeFont_ScalesInkBoundsAndRotation(float rotation) {
        ILabelFontFace face = Arial;
        var smaller = new GeometryLabel {
            Color = 0,
            X = 250,
            Y = 300,
            Value = "AV",
            FontSize = 32000,
            LineHeight = 48000,
            Width = face.Measure("AV", 32000, LabelDecoration.Bold),
            FontFamily = face.Family,
            Decoration = LabelDecoration.Bold,
            Rotation = rotation,
        };
        GeometryLabel larger = smaller with {
            X = smaller.X * 2,
            Y = smaller.Y * 2,
            FontSize = smaller.FontSize * 2,
            LineHeight = smaller.LineHeight * 2,
            Width = face.Measure("AV", 64000, LabelDecoration.Bold),
        };
        Assert.Equal(smaller.Width * 2, larger.Width);
        LabelInkBounds ink = face.GetInkBounds(smaller), scaled = face.GetInkBounds(larger);
        (Vector2 min, Vector2 max) = (ink.Min, ink.Max);
        (Vector2 scaledMin, Vector2 scaledMax) = (scaled.Min, scaled.Max);
        Assert.True(Vector2.Distance(min * 2, scaledMin) < 0.1f);
        Assert.True(Vector2.Distance(max * 2, scaledMax) < 0.1f);
    }

    [Fact]
    public void LargeFont_RasterizesIntoClippedMask() {
        ILabelFontFace face = Arial;
        var label = new GeometryLabel {
            Color = 0,
            X = 0,
            Y = 0,
            Value = "I",
            FontSize = 64000,
            LineHeight = 96000,
            Width = face.Measure("I", 64000, LabelDecoration.Bold),
            FontFamily = face.Family,
            Decoration = LabelDecoration.Bold,
        };
        Vector2 min = face.GetInkBounds(label).Min;
        label = label with { X = label.X - min.X + 5, Y = label.Y - min.Y + 5 };
        byte[] coverage = new byte[128 * 128];
        face.Rasterize(label, coverage, 128, 128);
        Assert.Contains(coverage, value => value != 0);
    }

    [Fact]
    public void EventModeling_UsesInstalledDefaultFamilyWithoutSourceOverride() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("eventmodeling tf 1 evt Order",
            new PixelLayoutOptions { FontResolver = new WindowsFontResolver() }));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(new ImageRenderer().RenderSvg(scene)).Root!;
        XElement label = Assert.Single(root.Descendants(svg + "text"), text => text.Value == "Order");
        Assert.StartsWith("\"Arial\"", Inherited(label, "font-family"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RetainedFace_CanBeUsedFromMultipleThreads() {
        ILabelFontFace face = Arial;
        Task<float>[] tasks = Enumerable.Range(0, 4).Select(_ => Task.Run(() => {
            float width = face.Measure("AV日本語", 24, LabelDecoration.Bold);
            var label = new GeometryLabel {
                Color = 0,
                X = 10,
                Y = 40,
                Width = width,
                Value = "AV日本語",
                FontSize = 24,
                LineHeight = 36,
                FontFamily = face.Family,
                Decoration = LabelDecoration.Bold,
            };
            byte[] mask = new byte[200 * 80];
            face.Rasterize(label, mask, 200, 80);
            Assert.Contains(mask, x => x > 0);
            return width;
        })).ToArray();
        float[] widths = await Task.WhenAll(tasks);
        Assert.All(widths, width => Assert.Equal(widths[0], width));
    }
}
