using System.Text.Json;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyThemeTests {
    private static readonly string Body = "journey\ntitle Working day\n" + string.Join('\n', Enumerable.Range(0, 9).Select(index => $"section Section{index}\nTask{index}: {(index % 5) + 1}: Actor{index}"));
    private static string Init(string key, string value) => "%%{init:" + JsonSerializer.Serialize(new { themeVariables = new Dictionary<string, string> { [key] = value } }) + "}%%\n" + Body;
    private static string Baseline => "%%{init:{\"theme\":\"default\"}}%%\n" + Body;
    private static (PixelScene Scene, XElement Svg, MermaidDocument Document) Render(MermaidParserContext context, string source, bool modern, IThemeValueResolver? resolver = null) {
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, ThemeValueResolver = resolver });
        Assert.NotNull(scene);
        return (scene, XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!, document);
    }
    private static int PaintCount(XElement svg, string element, string color) => svg.Descendants().Count(node => node.Name.LocalName == element && (string?)node.Attribute("fill") == color);
    private static XElement Text(XElement svg, string value) => Assert.Single(svg.Descendants(), node => node.Name.LocalName == "text" && node.Value == value);

    public static TheoryData<bool, int> FillSlots() {
        var data = new TheoryData<bool, int>();
        foreach (bool modern in new[] { false, true }) {
            for (int slot = 0; slot < 8; slot++)
                data.Add(modern, slot);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(FillSlots))]
    public void SectionFillSlots_CycleByEightInBothAppearances(bool modern, int slot) {
        using var context = new MermaidParserContext();
        // Mermaid 13 builds variables with no theme named on its modern default, so the modern baseline names none.
        (PixelScene Scene, XElement Svg, MermaidDocument Document) baseline = Render(context, modern ? Body : Baseline, modern);
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("fillType" + slot, "#123456"), modern);
        Assert.Equal(slot == 0 ? 4 : 2, PaintCount(actual.Svg, "rect", "#123456"));
        Assert.Equal(0, PaintCount(actual.Svg, "circle", "#123456"));
        Assert.Equal((string?)Text(baseline.Svg, "Working day").Attribute("fill"), (string?)Text(actual.Svg, "Working day").Attribute("fill"));
        Assert.Equal((string?)Text(baseline.Svg, "Actor0").Attribute("fill"), (string?)Text(actual.Svg, "Actor0").Attribute("fill"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    public static TheoryData<bool, int> ActorSlots() {
        var data = new TheoryData<bool, int>();
        foreach (bool modern in new[] { false, true }) {
            for (int slot = 0; slot < 6; slot++)
                data.Add(modern, slot);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ActorSlots))]
    public void ActorSlots_OverrideConfiguredPaletteWithoutCyclingPastSix(bool modern, int slot) {
        using var context = new MermaidParserContext();
        string prefix = "---\nconfig: {journey: {actorColours: ['#abcdef']}}\n---\n";
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, prefix + Init("actor" + slot, "#123456"), modern);
        Assert.Equal(2, PaintCount(actual.Svg, "circle", "#123456"));
        Assert.Equal(16, PaintCount(actual.Svg, "circle", "#abcdef"));
        Assert.Equal(0, PaintCount(actual.Svg, "rect", "#123456"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FaceColor_ChangesEveryScoreFaceWithoutChangingDotsOrBoxes(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("faceColor", "#123456"), modern);
        Assert.Equal(9, PaintCount(actual.Svg, "circle", "#123456"));
        Assert.Equal(0, PaintCount(actual.Svg, "rect", "#123456"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("fillType0", false)]
    [InlineData("fillType7", true)]
    [InlineData("actor0", false)]
    [InlineData("actor5", true)]
    [InlineData("faceColor", false)]
    [InlineData("faceColor", true)]
    public void InvalidRoleColors_WarnAtTheirSourceAndRetainFallback(string key, bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) baseline = Render(context, Init("background", "#ffffff"), modern);
        string source = Init(key, "bad-color");
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, source, modern);
        Assert.Equal(baseline.Svg.ToString(), actual.Svg.ToString());
        Assert.Equal("\"bad-color\"", actual.Document.Text(Assert.Single(actual.Document.Diagnostics.ToArray()).Span).ToString());
        _ = OrNull.Arrange(actual.Document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.Single(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "faceColor", "circle", 9)]
    [InlineData(true, "faceColor", "circle", 9)]
    [InlineData(false, "fillType7", "rect", 2)]
    [InlineData(true, "fillType7", "rect", 2)]
    [InlineData(false, "actor5", "circle", 2)]
    [InlineData(true, "actor5", "circle", 2)]
    public void RoleColors_ArePaintedIntoCpuPixels(bool modern, string key, string element, int count) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init(key, "rgba(255, 0, 0, 0.5)"), modern);
        Assert.Equal(count, PaintCount(actual.Svg, element, "#ff8080"));
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        bool found = false;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i + 3 < pixels.Length; i += 4)
            found |= pixels[i] == 255 && pixels[i + 1] == 128 && pixels[i + 2] == 128 && pixels[i + 3] == 255;
        Assert.True(found);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    private sealed class Resolver : IThemeValueResolver {
        internal readonly List<(string Key, string Value, SourceSpan Span)> Requests = [];
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            Requests.Add((name, value, span));
            resolved = "#123456";
            return value == "var(--accent)";
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostThemeResolver_SeesEffectiveValuesAndOriginalSpans(bool modern) {
        using var context = new MermaidParserContext();
        var resolver = new Resolver();
        string source = "---\nconfig: {themeVariables: {faceColor: bad-color}}\n---\n" + Init("faceColor", "var(--accent)");
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, source, modern, resolver);
        Assert.Equal(9, PaintCount(actual.Svg, "circle", "#123456"));
        (string Key, string Value, SourceSpan Span) request = Assert.Single(resolver.Requests);
        Assert.Equal("faceColor", request.Key);
        Assert.Equal("var(--accent)", request.Value);
        Assert.Equal("\"var(--accent)\"", actual.Document.Text(request.Span).ToString());
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void NullPreservesAnEarlierRoleColorWhileLaterColorsReplaceIt(string newline) {
        using var context = new MermaidParserContext();
        string prefix = "---\nconfig: {themeVariables: {faceColor: '#123456'}}\n---\n";
        string source = (prefix + "%%{init:{\"themeVariables\":{\"faceColor\":null}}}%%\n" + Body).Replace("\n", newline, StringComparison.Ordinal);
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, source, true);
        Assert.Equal(9, PaintCount(actual.Svg, "circle", "#123456"));
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        (PixelScene Scene, XElement Svg, MermaidDocument Document) replacement = Render(context, prefix + Init("faceColor", "#abcdef"), true);
        Assert.Equal(9, PaintCount(replacement.Svg, "circle", "#abcdef"));
        Assert.Equal(0, PaintCount(replacement.Svg, "circle", "#123456"));
        Assert.Empty(replacement.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void DisabledSourceThemes_KeepHostColorsAndDoNotEmitRoleWarnings() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("faceColor", "bad-color"));
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default });
        Assert.NotNull(scene);
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(9, PaintCount(svg, "circle", "#fff8dc"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DarkFills_UseContrastingLabelsUnlessTextColorsAreAuthored(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("fillType0", "#101010"), modern);
        Assert.Equal("#ffffff", (string?)Text(actual.Svg, "Section0").Attribute("fill"));
        if (modern)
            Assert.Equal("#ffffff", (string?)Text(actual.Svg, "Task0").Attribute("fill"));
        string source = "%%{init:{\"themeVariables\":{\"fillType0\":\"#101010\",\"textColor\":\"#abcdef\"}}}%%\n" + Body;
        (PixelScene Scene, XElement Svg, MermaidDocument Document) authored = Render(context, source, modern);
        Assert.Equal("#abcdef", (string?)Text(authored.Svg, "Section0").Attribute("fill"));
        (PixelScene Scene, XElement Svg, MermaidDocument Document) section = Render(context, "---\nconfig: {journey: {sectionColours: ['#112233']}}\n---\n" + source, modern);
        Assert.Equal("#112233", (string?)Text(section.Svg, "Section0").Attribute("fill"));
        Assert.Equal("#112233", (string?)Text(section.Svg, "Task0").Attribute("fill"));
        Assert.Empty(section.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("#ff0000")]
    [InlineData("#00ff00")]
    public void Mermaid13_AnAuthoredSlotKeepsTheThemeInkWhereItReads(string fill) {
        // Rendered against Mermaid 13.0.0: an authored fillType slot's section and tasks stay in the theme's #1f2240.
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("fillType0", fill), true);
        Assert.Equal("#1f2240", (string?)Text(actual.Svg, "Section0").Attribute("fill"));
        Assert.Equal("#1f2240", (string?)Text(actual.Svg, "Task0").Attribute("fill"));
    }

    [Fact]
    public void DarkTheme_LeavesDerivedDarkCardsReadable() {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, "%%{init:{\"theme\":\"dark\"}}%%\n" + Body, true);
        Assert.Equal("#e8e9f7", (string?)Text(actual.Svg, "Section0").Attribute("fill"));
        Assert.Equal("#e8e9f7", (string?)Text(actual.Svg, "Task0").Attribute("fill"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }
}
