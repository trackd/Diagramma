using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyFontFamilyTests {
    private const string Body = "journey\ntitle Working day\nsection Work\nPlan: 5: User\nBuild: 2: Reviewer";
    private static string Init(string settings, string body = Body) => "%%{init:{\"journey\":{" + settings + "}}}%%\n" + body;
    private static (PixelScene Scene, XElement Svg, MermaidDocument Document) Render(MermaidParserContext context, string source, bool modern, ILabelFontResolver? resolver = null, LabelFont? font = null) {
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, FontResolver = resolver, Font = font ?? new LabelFont() });
        Assert.NotNull(scene);
        return (scene, XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!, document);
    }
    private static XElement Text(XElement svg, string value) => Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
    private static float Number(XElement element, string key) => float.Parse(element.Attribute(key)!.Value, CultureInfo.InvariantCulture);
    private static string Family(XElement svg, string value) => Text(svg, value).Attribute("font-family")!.Value;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TaskFamily_ChangesTasksAndSectionsWithoutChangingLegendOrTitle(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) baseline = Render(context, Body, modern);
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("\"taskFontFamily\":\"monospace\""), modern);
        foreach (string value in new[] { "Work", "Plan", "Build" })
            Assert.Contains("monospace", Family(actual.Svg, value), StringComparison.OrdinalIgnoreCase);
        foreach (string value in new[] { "Working day", "User", "Reviewer" })
            Assert.Equal(Family(baseline.Svg, value), Family(actual.Svg, value));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TitleFamily_ChangesOnlyTheHeading(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) baseline = Render(context, Body, modern);
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("\"titleFontFamily\":\"monospace\""), modern);
        Assert.Contains("monospace", Family(actual.Svg, "Working day"), StringComparison.OrdinalIgnoreCase);
        foreach (string value in new[] { "Work", "Plan", "User" })
            Assert.Equal(Family(baseline.Svg, value), Family(actual.Svg, value));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    private sealed class HostFace(string family, float advance) : ILabelFontFace {
        internal int RasterCalls;
        public string Family => family;
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size * advance * ((decoration & LabelDecoration.Bold) != 0 ? 1.1f : 1);
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            RasterCalls++;
            int left = Math.Clamp((int)MathF.Ceiling(label.Left), 0, width);
            int right = Math.Clamp((int)MathF.Floor(label.Left + label.Width), left, width);
            int top = Math.Clamp((int)MathF.Ceiling(label.Y - (label.FontSize / 2)), 0, height);
            int bottom = Math.Clamp((int)MathF.Floor(label.Y + (label.FontSize / 2)), top, height);
            for (int y = top; y < bottom; y++)
                coverage.Slice((y * width) + left, right - left).Fill(255);
        }
    }
    private sealed class HostResolver : ILabelFontResolver {
        internal readonly HostFace Wide = new("Journey Wide", 3);
        internal readonly HostFace Heading = new("Journey Heading", 1.2f);
        internal readonly List<string> Requests = [];
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) {
            Requests.Add(family);
            return family switch { "Wide" => Wide, "Heading" => Heading, _ => null };
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostFamilies_DriveMeasurementSvgIdentityAndCpuRasterization(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) baseline = Render(context, Body, modern);
        var host = new HostResolver();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("\"taskFontFamily\":\"Wide\",\"titleFontFamily\":\"Heading\""), modern, host);
        Assert.Equal(host.Wide.Family, Family(actual.Svg, "Plan"));
        Assert.Equal(host.Wide.Family, Family(actual.Svg, "Work"));
        Assert.Equal(host.Heading.Family, Family(actual.Svg, "Working day"));
        Assert.Equal(Family(baseline.Svg, "User"), Family(actual.Svg, "User"));
        static XElement Task(XElement svg) {
            return svg.Descendants().Where(element => element.Name.LocalName == "rect" && element.Attribute("fill") is { Value: not "none" } && (string?)element.Attribute("width") != "100%").Skip(1).First();
        }

        Assert.True(Number(Task(actual.Svg), "width") > Number(Task(baseline.Svg), "width"));
        Assert.Equal(1, host.Requests.Count(value => value == "Wide"));
        Assert.Equal(1, host.Requests.Count(value => value == "Heading"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(host.Wide.RasterCalls >= 3);
        Assert.True(host.Heading.RasterCalls >= 1);
        Assert.Equal(2, actual.Scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
    }

    [Fact]
    public void EffectiveFamilies_ResolveAfterMergeAndShareAHostLookup() {
        using var context = new MermaidParserContext();
        var host = new HostResolver();
        string source = "---\nconfig:\n  journey:\n    taskFontFamily: Unused\n---\n" + Init("\"taskFontFamily\":\"Wide\",\"titleFontFamily\":\"Wide\"");
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, source, true, host);
        Assert.DoesNotContain("Unused", host.Requests);
        Assert.Equal(1, host.Requests.Count(value => value == "Wide"));
        Assert.Equal(host.Wide.Family, Family(actual.Svg, "Working day"));
        Assert.Equal(host.Wide.Family, Family(actual.Svg, "Plan"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("taskFontFamily", "12")]
    [InlineData("taskFontFamily", "{}")]
    [InlineData("taskFontFamily", "\"url(secret)\"")]
    [InlineData("taskFontFamily", "\"Arial; color:red\"")]
    [InlineData("titleFontFamily", "12")]
    [InlineData("titleFontFamily", "{}")]
    [InlineData("titleFontFamily", "\"url(secret)\"")]
    [InlineData("titleFontFamily", "\"Arial; color:red\"")]
    public void InvalidFamilies_WarnAtSourceAndNeverReachTheHost(string key, string value) {
        using var context = new MermaidParserContext();
        var host = new HostResolver();
        string source = Init("\"" + key + "\":" + value);
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, source, true, host);
        Assert.DoesNotContain(host.Requests, request => request == value || request.Contains("secret", StringComparison.Ordinal) || request.Contains(';'));
        Diagnostic warning = Assert.Single(actual.Document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(value, source[warning.Span.Start..warning.Span.End]);
        Assert.Equal(LabelFont.SansFamily, Family(actual.Svg, key == "taskFontFamily" ? "Plan" : "Working day"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingNamedFamilies_AreNamedAheadOfTheFallback(bool modern) {
        using var context = new MermaidParserContext();
        var host = new HostResolver();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("\"taskFontFamily\":\"Missing\",\"titleFontFamily\":\"Missing\""), modern, host);
        Assert.Equal("Missing, " + LabelFont.SansFamily, Family(actual.Svg, "Plan"));
        Assert.Equal(1, host.Requests.Count(value => value == "Missing"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        _ = OrNull.Arrange(actual.Document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, FontResolver = host });
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void FamilyMerge_NullPreservesAndEmptyResetsWhileKeepingSource(string newline) {
        string source = ("---\nconfig:\n  journey:\n    taskFontFamily: monospace\n    titleFontFamily: monospace\n---\n" + Init("\"taskFontFamily\":null,\"titleFontFamily\":null")).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, source, true);
        Assert.Contains("monospace", Family(actual.Svg, "Plan"));
        Assert.Contains("monospace", Family(actual.Svg, "Working day"));
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        (PixelScene Scene, XElement Svg, MermaidDocument Document) reset = Render(context, source.Replace("\"taskFontFamily\":null", "\"taskFontFamily\":\"\"", StringComparison.Ordinal), true);
        Assert.Equal(LabelFont.SansFamily, Family(reset.Svg, "Plan"));
        Assert.Contains("monospace", Family(reset.Svg, "Working day"));
        Assert.Empty(reset.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void EscapedFamilyKeysAndValues_ReachTheHostAsDecodedNames() {
        using var context = new MermaidParserContext();
        var host = new HostResolver();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("\"task\\u0046ontFamily\":\"Wi\\u0064e\""), true, host);
        Assert.Contains("Wide", host.Requests);
        Assert.Equal(host.Wide.Family, Family(actual.Svg, "Plan"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FamilyLists_UseAnEmbeddedFallbackWhenNamedFacesAreUnavailable(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("\"taskFontFamily\":\"\\u0027Missing Name\\u0027, monospace\""), modern);
        Assert.Contains("monospace", Family(actual.Svg, "Plan"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void YamlQuotedFamilyLists_DecodeDoubledQuotesBeforeResolution(string newline) {
        string source = ("---\nconfig:\n  journey:\n    taskFontFamily: '''Missing Name'', monospace'\n---\n" + Body).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, source, true);
        Assert.Contains("monospace", Family(actual.Svg, "Plan"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        Assert.Equal(source, actual.Document.SourceText);
    }

    [Fact]
    public void BuiltinFamilyParsingAndSettingWrites_DoNotAllocate() {
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        var span = new SourceSpan(20, 11);
        for (int i = 0; i < 10; i++) {
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyTaskFontFamily, "monospace", true, span);
            ConfigurationFontFamily.Valid("monospace");
            ConfigurationFontFamily.TryBuiltin("monospace", out _);
        }
        LabelFontKind kind = default;
        bool valid = false;
        long bytes = Allocations.Measure(() => {
            kind = default;
            valid = false;
            for (int i = 0; i < 100; i++) {
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyTaskFontFamily, "monospace", true, span);
                valid = ConfigurationFontFamily.Valid("monospace");
                ConfigurationFontFamily.TryBuiltin("monospace", out kind);
            }
        });
        Assert.Equal(0, bytes);
        Assert.True(valid);
        Assert.Equal(LabelFontKind.Monospace, kind);
        Assert.Equal(span, settings[(int)ConfigurationNumbers.Key.JourneyTaskFontFamily].Span);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WideWords_KeepPaddingInsideConfiguredTaskCards(bool modern) {
        using var context = new MermaidParserContext();
        const string word = "Unbreakable";
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("\"taskFontFamily\":\"monospace\",\"taskFontSize\":24", Body.Replace("Plan:", word + ":", StringComparison.Ordinal)), modern);
        XElement card = actual.Svg.Descendants().Where(element => element.Name.LocalName == "rect" && element.Attribute("fill") is { Value: not "none" } && (string?)element.Attribute("width") != "100%").Skip(1).First();
        XElement label = Text(actual.Svg, word);
        var font = new LabelFont { Kind = LabelFontKind.Monospace, Size = Number(label, "font-size") };
        Assert.True(Number(label, "x") - Number(card, "x") >= 3.99f);
        Assert.True(Number(card, "x") + Number(card, "width") - Number(label, "x") - font.Measure(word) >= 3.99f);
    }

    [Fact]
    public void MissingFamilies_PreserveTheHostsExistingFace() {
        using var context = new MermaidParserContext();
        var face = new HostFace("Existing host", 0.8f);
        var font = new LabelFont { Face = face };
        (PixelScene Scene, XElement Svg, MermaidDocument Document) baseline = Render(context, Body, true, font: font);
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Init("\"taskFontFamily\":\"Missing\",\"titleFontFamily\":\"Missing\""), true, font: font);
        // The family is named ahead of the host's face, which measures it: nothing else differs.
        Assert.Equal(baseline.Svg.ToString(), actual.Svg.ToString().Replace("Missing, ", "", StringComparison.Ordinal));
        Assert.Equal("Missing, " + face.Family, Family(actual.Svg, "Plan"));
        Assert.Equal("Missing, " + face.Family, Family(actual.Svg, "Working day"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }
}
