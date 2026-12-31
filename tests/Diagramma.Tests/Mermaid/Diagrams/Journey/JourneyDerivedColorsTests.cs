using System.Text.Json;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyDerivedColorsTests {
    private static readonly string Body = "journey\n" + string.Join('\n', Enumerable.Range(0, 8).Select(index => $"section Section{index}\nTask{index}: 4: User"));
    private static readonly int[] Derived = [0x123456, 0xaabbcc, 0x391256, 0xbdaacc, 0x12562f, 0xaaccb9, 0x56122b, 0xccaab6];

    public static TheoryData<bool, string> ClassicThemes() {
        var data = new TheoryData<bool, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string name in new[] { "default", "dark", "forest", "neutral", "base" })
                // Mermaid 13's own default and dark take their fills from a palette, whatever the primary colour; its classic ones derive them.
                data.Add(modern, !modern ? name : name switch { "default" => "classic", "dark" => "classic-dark", _ => name });
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ClassicThemes))]
    public void ClassicThemeFills_DeriveFromEffectivePrimaryAndSecondaryRoles(bool modern, string name) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Source(name, new() { ["primaryColor"] = "#123456", ["secondaryColor"] = "#aabbcc" }), modern);
        for (int slot = 0; slot < Derived.Length; slot++) {
            Assert.Equal(Derived[slot], actual.Scene.Theme!.Journey.Fill(slot));
            Assert.Equal(2, Rectangles(actual.Svg, Derived[slot]));
        }
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    // specs/redux-dark-color.ts and specs/dark.ts: series 12–19 of the dark item palette.
    [Theory]
    [InlineData("dark")]
    [InlineData("redux-dark-color")]
    public void DarkPaletteThemes_FillSectionsFromTheirSeries(string name) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Source(name, new() { ["primaryColor"] = "#123456" }), true);
        int[] series = [0x701a75, 0x134e4a, 0x7c2d12, 0x581c87, 0x14532d, 0x4c1d95, 0x7f1d1d, 0x713f12];
        for (int slot = 0; slot < series.Length; slot++)
            Assert.Equal(2, Rectangles(actual.Svg, series[slot]));
    }

    [Theory]
    [MemberData(nameof(ClassicThemes))]
    public void ExplicitFill_WinsWithoutChangingOtherDerivedSlotsOrActorPaint(bool modern, string name) {
        using var context = new MermaidParserContext();
        var variables = new Dictionary<string, string> { ["primaryColor"] = "#123456", ["secondaryColor"] = "#aabbcc" };
        (PixelScene Scene, XElement Svg, MermaidDocument Document) baseline = Render(context, Source(name, variables), modern);
        variables["fillType2"] = "#abcdef";
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Source(name, variables), modern);
        for (int slot = 0; slot < Derived.Length; slot++)
            Assert.Equal(slot == 2 ? 0xabcdef : Derived[slot], actual.Scene.Theme!.Journey.Fill(slot));
        Assert.Equal(2, Rectangles(actual.Svg, 0xabcdef));
        Assert.Equal(CircleFills(baseline.Svg), CircleFills(actual.Svg));
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(HasPixel(raster, 0xabcdef));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [MemberData(nameof(ClassicThemes))]
    public void NodeBackgrounds_DoNotSeedJourneySectionFills(bool modern, string name) {
        using var context = new MermaidParserContext();
        var variables = new Dictionary<string, string> { ["primaryColor"] = "#123456", ["secondaryColor"] = "#aabbcc" };
        (PixelScene Scene, XElement Svg, MermaidDocument Document) baseline = Render(context, Source(name, variables), modern);
        variables["mainBkg"] = "#ff0000";
        variables["secondBkg"] = "#00ff00";
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Source(name, variables), modern);
        for (int slot = 0; slot < 8; slot++)
            Assert.Equal(baseline.Scene.Theme!.Journey.Fill(slot), actual.Scene.Theme!.Journey.Fill(slot));
        Assert.Equal(baseline.Svg.ToString(), actual.Svg.ToString());
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BaseTheme_DerivesSecondaryFromTheAuthoredPrimary(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Source("base", new() { ["primaryColor"] = "#ff0000" }), modern);
        Assert.Equal(0xff0000, actual.Scene.Theme!.Journey.Fill0);
        Assert.Equal(0x0000ff, actual.Scene.Theme.Journey.Fill1);
        Assert.Equal(2, Rectangles(actual.Svg, 0x0000ff));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DerivedDarkFills_KeepReadableLabelsAndHonorExplicitTextRoles(bool modern) {
        using var context = new MermaidParserContext();
        var variables = new Dictionary<string, string> { ["primaryColor"] = "#101010", ["secondaryColor"] = "#202020" };
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Source("dark", variables), modern);
        Assert.Equal(modern ? "#e8e9f7" : "#ffffff", TextFill(actual.Svg, "Section0"));
        if (modern)
            Assert.Equal("#e8e9f7", TextFill(actual.Svg, "Task0"));
        variables["textColor"] = "#abcdef";
        (PixelScene Scene, XElement Svg, MermaidDocument Document) authored = Render(context, Source("dark", variables), modern);
        Assert.Equal("#abcdef", TextFill(authored.Svg, "Section0"));
        string source = "---\nconfig: {journey: {sectionColours: ['#112233']}}\n---\n" + Source("dark", variables);
        (PixelScene Scene, XElement Svg, MermaidDocument Document) section = Render(context, source, modern);
        Assert.Equal("#112233", TextFill(section.Svg, "Section0"));
        Assert.Equal("#112233", TextFill(section.Svg, "Task0"));
        Assert.Empty(section.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DisabledSourceThemes_PreserveTheHostPalette(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) baseline = Render(context, Body, modern, useSourceTheme: false);
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Source("forest", new() { ["primaryColor"] = "#123456", ["secondaryColor"] = "#aabbcc" }), modern, useSourceTheme: false);
        Assert.Equal(baseline.Svg.ToString(), actual.Svg.ToString());
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("default")]
    public void ImplicitModernPalette_DoesNotStartFollowingClassicPrimaryRoles(string? name) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) baseline = Render(context, Body, true);
        var variables = new Dictionary<string, string> { ["primaryColor"] = "#123456", ["secondaryColor"] = "#aabbcc" };
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Source(name, variables), true);
        Assert.Equal(RectangleFills(baseline.Svg), RectangleFills(actual.Svg));
        Assert.Equal(0, Rectangles(actual.Svg, 0x123456));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        // Mermaid 13 still lets an explicit section fill replace its slot on the modern palette.
        variables["fillType2"] = "#abcdef";
        (PixelScene Scene, XElement Svg, MermaidDocument Document) authored = Render(context, Source(name, variables), true);
        Assert.Equal(2, Rectangles(authored.Svg, 0xabcdef));
        Assert.Equal(2, Rectangles(authored.Svg, 0xfdf4ff));
        Assert.Empty(authored.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("default")]
    [InlineData("dark")]
    [InlineData("forest")]
    [InlineData("neutral")]
    [InlineData("base")]
    public void SourceAndHostClassicThemes_UseTheSameDefaultFills(string name) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) source = Render(context, Source(name, new()), false);
        PixelScene host = MermaidDiagram.Arrange(Body, new PixelLayoutOptions { Theme = ThemeVariables.Calculate(name) });
        Assert.NotNull(host);
        for (int slot = 0; slot < 8; slot++) {
            Assert.NotNull(host.Theme!.Journey.Fill(slot));
            Assert.Equal(host.Theme.Journey.Fill(slot), source.Scene.Theme!.Journey.Fill(slot));
        }
        Assert.Empty(source.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidExplicitFill_FallsBackToItsDerivedRoleAndKeepsTheValueSpan(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Source("forest", new() {
            ["primaryColor"] = "#123456",
            ["secondaryColor"] = "#aabbcc",
            ["fillType2"] = "bad-color"
        }), modern);
        Assert.Equal(0x391256, actual.Scene.Theme!.Journey.Fill2);
        Assert.Equal(2, Rectangles(actual.Svg, 0x391256));
        Diagnostic diagnostic = Assert.Single(actual.Document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("\"bad-color\"", actual.Document.Text(diagnostic.Span).ToString());
    }

    private sealed class Resolver : IThemeValueResolver {
        internal readonly List<(string Key, string Value, SourceSpan Span)> Requests = [];
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            Requests.Add((name, value, span));
            resolved = name == "primaryColor" ? "#123456" : "#aabbcc";
            return value is "var(--primary)" or "var(--secondary)";
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResolvedPrimaryRoles_KeepTheirOriginalSourceSpans(bool modern) {
        using var context = new MermaidParserContext();
        string source = Source("base", new() { ["primaryColor"] = "var(--primary)", ["secondaryColor"] = "var(--secondary)" });
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver();
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            ThemeValueResolver = resolver
        });
        Assert.NotNull(scene);
        Assert.Equal(0x123456, scene.Theme!.Journey.Fill0);
        Assert.Equal(0xaabbcc, scene.Theme.Journey.Fill1);
        Assert.Equal(0x391256, scene.Theme.Journey.Fill2);
        Assert.Equal(2, resolver.Requests.Count);
        foreach ((string Key, string Value, SourceSpan Span) request in resolver.Requests)
            Assert.Equal("\"" + request.Value + "\"", document.Text(request.Span).ToString());
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static string Source(string? name, Dictionary<string, string> variables) =>
        "%%{init:" + JsonSerializer.Serialize(new { theme = name, themeVariables = variables }) + "}%%\n" + Body;

    private static (PixelScene Scene, XElement Svg, MermaidDocument Document) Render(MermaidParserContext context, string source, bool modern, bool useSourceTheme = true) {
        MermaidDocument document = context.ParseReused(source);
        DiagramTheme host = modern ? DiagramTheme.Default : DiagramTheme.Classic;
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { Theme = useSourceTheme ? null : host, DefaultTheme = host });
        Assert.NotNull(scene);
        return (scene, XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!, document);
    }

    private static string Hex(int color) => "#" + color.ToString("x6", System.Globalization.CultureInfo.InvariantCulture);
    private static int Rectangles(XElement svg, int color) => svg.Descendants().Count(element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == Hex(color));
    private static string[] RectangleFills(XElement svg) => svg.Descendants().Where(element => element.Name.LocalName == "rect").Select(element => (string?)element.Attribute("fill") ?? "").ToArray();
    private static string[] CircleFills(XElement svg) => svg.Descendants().Where(element => element.Name.LocalName == "circle").Select(element => (string?)element.Attribute("fill") ?? "").ToArray();
    private static string? TextFill(XElement svg, string value) => (string?)Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value).Attribute("fill");
    private static bool HasPixel(RgbaRaster raster, int color) {
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i + 3 < pixels.Length; i += 4) {
            if (pixels[i] == ((color >> 16) & 255) && pixels[i + 1] == ((color >> 8) & 255) && pixels[i + 2] == (color & 255) && pixels[i + 3] == 255)
                return true;
        }

        return false;
    }
}
