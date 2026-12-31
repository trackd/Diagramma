using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

[Collection(SerialImaging.Name)]
public sealed class ArchitectureHostIconTests {
    private const string Body = "architecture-beta\ngroup g(pack:group)[Cloud account]\nservice app(pack:service)[Application] in g\nservice db(database)[Data] in g\napp:R --> L:db";

    [Theory]
    [InlineData(false, "\n")]
    [InlineData(true, "\n")]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\r\n")]
    public void HostIcons_RetainSourceIdentityEndpointsAndContainment(bool modern, string newline) {
        string source = ("%% 😀\n" + Body).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver();
        PixelScene scene = Arrange(document, modern, resolver);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(new[] { "pack:group", "pack:service", "database" }, resolver.Calls.Select(call => call.Name));
        Assert.All(resolver.Calls, call => Assert.Equal(call.Name, document.Text(call.Span).ToString()));
        XElement[] glyphs = Svg(scene).Descendants().Where(element => element.Name.LocalName == "text" && element.Value == "\ue001").ToArray();
        Assert.Equal(2, glyphs.Length);
        Assert.All(glyphs, glyph => Assert.Equal("Architecture Test Icons", (string?)glyph.Attribute("font-family")));
        foreach ((string? id, bool largest) in new[] { ("g", false), ("app", true) }) {
            int part = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Id == id);
            XElement glyph = largest ? glyphs.MaxBy(element => Number(element, "font-size"))! : glyphs.MinBy(element => Number(element, "font-size"))!;
            Vector2 point = new(Number(glyph, "x"), Number(glyph, "y"));
            Assert.Equal(part, scene.HitTest(point, 0));
            (Vector2 min, Vector2 max) = scene.PartBounds(part);
            float size = Number(glyph, "font-size"), width = size * resolver.Face.Advance;
            Assert.InRange(point.X - (width / 2), min.X - 0.02f, max.X);
            Assert.InRange(point.X + (width / 2), min.X, max.X + 0.02f);
            Assert.InRange(point.Y - (size / 2), min.Y - 0.02f, max.Y);
            Assert.InRange(point.Y + (size / 2), min.Y, max.Y + 0.02f);
        }
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("app", scene.Parts[edge.From].Id);
        Assert.Equal("db", scene.Parts[edge.To].Id);
        Assert.True(edge.Directed);
        Assert.Equal("Application", Assert.Single(scene.Parts, part => part.Id == "app").Text);
        string before = FlatSvg.EncodeToString(scene, new RasterOptions());
        context.ParseReused("pie\n\"Different\":1");
        Assert.Equal(before, FlatSvg.EncodeToString(scene, new RasterOptions()));
    }

    [Theory]
    [InlineData(false, 0f)]
    [InlineData(true, 0f)]
    [InlineData(false, 0.5f)]
    [InlineData(true, 0.5f)]
    [InlineData(false, 16f)]
    [InlineData(true, 16f)]
    [InlineData(false, 160f)]
    [InlineData(true, 160f)]
    public void WideHostIcons_FitTheDeclaredIconCanvasIncludingZero(bool modern, float side) {
        string source = "%%{init:{'architecture':{'iconSize':" + side.ToString(CultureInfo.InvariantCulture) + "}}}%%\narchitecture-beta\nservice app(pack:service)[Application]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver();
        PixelScene scene = Arrange(document, modern, resolver);
        Assert.Empty(document.Diagnostics.ToArray());
        XElement[] glyphs = Svg(scene).Descendants().Where(element => element.Name.LocalName == "text" && element.Value == "\ue001").ToArray();
        if (side == 0) {
            Assert.Empty(glyphs);
            Assert.Equal("Application", Assert.Single(scene.Parts).Text);
            return;
        }
        XElement glyph = Assert.Single(glyphs);
        float size = Number(glyph, "font-size");
        Assert.InRange(size, 0, side);
        Assert.InRange(size * resolver.Face.Advance, 0, side + 0.02f);
        (Vector2 min, Vector2 max) = scene.PartBounds(0);
        Assert.InRange(Number(glyph, "x"), min.X, max.X);
        Assert.InRange(Number(glyph, "y"), min.Y, max.Y);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingHostAssets_KeepTheExistingQuestionMarkAndOriginalDiagnostic(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\nservice app(pack:missing)[Application]");
        PixelScene baseline = Arrange(document, modern, null);
        PixelScene actual = Arrange(document, modern, new Resolver { Available = false });
        Assert.Equal(FlatSvg.EncodeToString(baseline, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal("pack:missing", document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostCanOverrideBuiltInsAndUnusableAnswersKeepBuiltInPaint(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\nservice app(database)[Database]");
        PixelScene baseline = Arrange(document, modern, null);
        PixelScene invalid = Arrange(document, modern, new Resolver { AllNames = true, Invalid = true });
        Assert.Equal(FlatSvg.EncodeToString(baseline, new RasterOptions()), FlatSvg.EncodeToString(invalid, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene actual = Arrange(document, modern, new Resolver { AllNames = true });
        Assert.Single(Svg(actual).Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
    }

    [Fact]
    public void TextIconsJunctionsAndCells_DoNotCallTheHost() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\nservice app \"cloud\"[Text]\njunction j");
        var resolver = new Resolver { AllNames = true };
        PixelScene scene = Arrange(document, false, resolver);
        Assert.Empty(resolver.Calls);
        Assert.Contains("cloud", Assert.Single(scene.Parts, part => part.Id == "app").Text, StringComparison.Ordinal);
        document = context.ParseReused("architecture-beta\nservice app(server)[Server]");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { IconResolver = resolver, Mode = LayoutMode.Cells }));
        Assert.Empty(resolver.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostAnswers_ArePerRenderAndOldScenesKeepTheirGlyph(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\nservice app(pack:service)[Application]");
        var resolver = new Resolver();
        PixelScene first = Arrange(document, modern, resolver);
        string before = FlatSvg.EncodeToString(first, new RasterOptions());
        resolver.Glyph = "\ue002";
        PixelScene second = Arrange(document, modern, resolver);
        Assert.Single(Svg(second).Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue002");
        Assert.Equal(before, FlatSvg.EncodeToString(first, new RasterOptions()));
        Assert.Equal(2, resolver.Calls.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostIconFace_PaintsItsMeasuredGeometryAtBothRasterScales(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("architecture-beta\nservice app(pack:service)[Application]");
        var resolver = new Resolver();
        PixelScene scene = Arrange(document, modern, resolver);
        XElement glyph = Assert.Single(Svg(scene).Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        int color = int.Parse(glyph.Attribute("fill")!.Value.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        foreach (int scale in new[] { 1, 2 }) {
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = scale });
            int x = (int)(Number(glyph, "x") * scale), y = (int)(Number(glyph, "y") * scale);
            int offset = ((y * raster.Width) + x) * 4;
            Assert.Equal(new byte[] { (byte)(color >> 16), (byte)(color >> 8), (byte)color, 255 }, raster.Pixels.Span.Slice(offset, 4).ToArray());
        }
        Assert.Equal(2, resolver.Face.Paints.Count);
        Assert.All(resolver.Face.Paints, label => {
            Assert.Equal("\ue001", label.Value);
            Assert.Equal(label.FontSize * resolver.Face.Advance, label.Width);
        });
        Assert.Equal(resolver.Face.Paints[0].FontSize * 2, resolver.Face.Paints[1].FontSize);
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern, IDiagramIconResolver? resolver) =>
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            IconResolver = resolver,
        }));

    private static XDocument Svg(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    private sealed class Resolver : IDiagramIconResolver {
        internal readonly List<(string Name, SourceSpan Span)> Calls = [];
        internal readonly Face Face = new();
        internal bool Available = true, AllNames, Invalid;
        internal string Glyph = "\ue001";
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            Calls.Add((reference.ToString(), span));
            icon = new() { Glyph = Invalid ? "invalid" : Glyph, Face = Face };
            return Available && (AllNames || reference.StartsWith("pack:"));
        }
    }

    private sealed class Face : ILabelFontFace {
        internal readonly float Advance = 3.5f;
        internal readonly List<GeometryLabel> Paints = [];
        public string Family => "Architecture Test Icons";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => size * Advance;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            Paints.Add(label);
            coverage.Fill(255);
        }
    }
}
