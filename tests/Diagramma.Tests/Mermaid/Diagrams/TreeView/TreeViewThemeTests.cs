using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.TreeView;

[Collection(SerialImaging.Name)]
public sealed class TreeViewThemeTests {
    private const string Body = "treeView-beta\nsrc/ :::highlight\n  app.js icon(file) ## Entry point\n  other.txt";
    private const string Roles = "'treeViewLabelFontSize':24,'treeViewLabelColor':'#123456','treeViewLineColor':'#234567','treeViewIconColor':'#345678','treeViewDescriptionColor':'#456789','treeViewHighlightBg':'rgba(86,120,154,0.5)','treeViewHighlightStroke':'#6789ab'";

    [Theory]
    [InlineData(false, "\n")]
    [InlineData(true, "\n")]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\r\n")]
    public void ExplicitRoles_ReachTheirIndependentSvgPaintAndMeasuredLabels(bool modern, string newline) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init(Roles, Body).Replace("\n", newline, StringComparison.Ordinal));
        PixelScene actual = Arrange(document, modern);
        XDocument svg = Svg(actual);
        Assert.All(svg.Descendants().Where(element => element.Name.LocalName == "text"), text => Assert.Equal(24, Number(text, "font-size")));
        Assert.Equal("#123456", (string?)Text(svg, "app.js").Attribute("fill"));
        Assert.Equal("#456789", (string?)Text(svg, "Entry point").Attribute("fill"));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "line" && (string?)element.Attribute("stroke") == "#234567");
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "polygon" && (string?)element.Attribute("fill") == "#345678");
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "rect" && (string?)element.Attribute("stroke") == "#6789ab");
        XElement fill = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "#56789a");
        Assert.InRange(Number(fill, "fill-opacity"), 0.49f, 0.51f);
        Assert.Equal(new[] { "/", "src", "app.js\nEntry point", "other.txt" }, actual.Parts.Select(part => part.Text));
        Assert.Equal(2, actual.HitTest(new(Number(Text(svg, "app.js"), "x") + 1, Number(Text(svg, "app.js"), "y")), 0));
        Assert.Equal(2, actual.HitTest(new(Number(Text(svg, "Entry point"), "x") + 1, Number(Text(svg, "Entry point"), "y")), 0));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "24", 24f)]
    [InlineData(true, "24", 24f)]
    [InlineData(false, "'1.5em'", 24f)]
    [InlineData(true, "'1.5em'", 24f)]
    [InlineData(false, "'18pt'", 24f)]
    [InlineData(true, "'18pt'", 24f)]
    [InlineData(false, "'150%'", 24f)]
    [InlineData(true, "'150%'", 24f)]
    [InlineData(false, "'1rem'", 16f)]
    [InlineData(true, "'1rem'", 16f)]
    public void LabelSize_MeasuresNamesDescriptionsRowsAndHitBounds(bool modern, string value, float expected) {
        using var context = new MermaidParserContext();
        PixelScene baseline = Arrange(context.ParseReused(Body), modern);
        MermaidDocument document = context.ParseReused(Init("'treeViewLabelFontSize':" + value, Body));
        PixelScene actual = Arrange(document, modern);
        XDocument svg = Svg(actual);
        Assert.Equal(expected, Number(Text(svg, "app.js"), "font-size"), 3);
        Assert.Equal(expected, Number(Text(svg, "Entry point"), "font-size"), 3);
        if (expected > 16) {
            Assert.True(Number(svg.Root!, "width") > Number(Svg(baseline).Root!, "width"));
            Assert.True(Number(svg.Root!, "height") > Number(Svg(baseline).Root!, "height"));
            Assert.True(actual.PartBounds(2).Max.X > baseline.PartBounds(2).Max.X);
        }
        for (int i = 1; i < actual.Parts.Count; i++) {
            XElement label = Text(svg, actual.Parts[i].Text.Split('\n')[0]);
            Assert.Equal(i, actual.HitTest(new(Number(label, "x") + 1, Number(label, "y")), 0));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("treeViewLabelColor", "'currentColor'")]
    [InlineData("treeViewLineColor", "'var(--line)'")]
    [InlineData("treeViewIconColor", "'not-a-color'")]
    [InlineData("treeViewDescriptionColor", "false")]
    [InlineData("treeViewHighlightBg", "'null'")]
    [InlineData("treeViewHighlightStroke", "'rgba(1,2,3,NaN)'")]
    [InlineData("treeViewLabelFontSize", "0")]
    [InlineData("treeViewLabelFontSize", "257")]
    [InlineData("treeViewLabelFontSize", "-2")]
    [InlineData("treeViewLabelFontSize", "'calc(1px + 2px)'")]
    public void InvalidRoles_RetainDefaultsAndWarnOnceAtTheOriginalValue(string role, string value) {
        using var context = new MermaidParserContext();
        PixelScene baseline = Arrange(context.ParseReused(Init("'ignored':" + value, Body)), true);
        MermaidDocument document = context.ParseReused(Init("'" + role + "':" + value, Body));
        for (int retry = 0; retry < 2; retry++) {
            PixelScene actual = Arrange(document, true);
            Assert.Equal(FlatSvg.EncodeToString(baseline, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(value, document.Text(warning.Span).ToString());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullOverrides_PreserveLowerPriorityYamlValuesAndOriginalMetadata(bool modern) {
        const string prefix = "---\nconfig:\n  themeVariables:\n    treeViewLabelColor: '#123456'\n    treeViewLabelFontSize: 24\n---\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(prefix + Init("'treeViewLabelColor':null,'treeViewLabelFontSize':null", Body));
        XDocument svg = Svg(Arrange(document, modern));
        Assert.Equal("#123456", (string?)Text(svg, "app.js").Attribute("fill"));
        Assert.Equal(24, Number(Text(svg, "app.js"), "font-size"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceThemeOptOut_SkipsRoleResolutionAndTheHost(bool modern) {
        using var context = new MermaidParserContext();
        var host = new ThemeHost();
        PixelScene baseline = Arrange(context.ParseReused(Body), modern);
        MermaidDocument document = context.ParseReused(Init("'treeViewLabelColor':'currentColor','treeViewLabelFontSize':'var(--size)'", Body));
        PixelScene actual = Arrange(document, modern, new PixelLayoutOptions { Theme = modern ? DiagramTheme.Default : DiagramTheme.Classic, ThemeValueResolver = host });
        Assert.Equal(FlatSvg.EncodeToString(baseline, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
        Assert.Empty(host.Calls);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostThemeAnswers_KeepSourceSpansAndResolveAgainPerRender(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'treeViewLabelColor':'currentColor','treeViewLabelFontSize':'var(--size)'", Body));
        var host = new ThemeHost();
        var options = new PixelLayoutOptions { ThemeValueResolver = host };
        PixelScene first = Arrange(document, modern, options);
        Assert.Equal(new[] { "treeViewLabelColor", "treeViewLabelFontSize" }, host.Calls.Select(call => call.Name));
        Assert.Equal(new[] { "'currentColor'", "'var(--size)'" }, host.Calls.Select(call => document.Text(call.Span).ToString()));
        Assert.Equal("#123456", (string?)Text(Svg(first), "app.js").Attribute("fill"));
        Assert.Equal(24, Number(Text(Svg(first), "app.js"), "font-size"));
        string before = FlatSvg.EncodeToString(first, new RasterOptions());
        host.Color = "#abcdef";
        host.Size = "32px";
        PixelScene second = Arrange(document, modern, options);
        Assert.Equal("#abcdef", (string?)Text(Svg(second), "app.js").Attribute("fill"));
        Assert.Equal(32, Number(Text(Svg(second), "app.js"), "font-size"));
        Assert.Equal(before, FlatSvg.EncodeToString(first, new RasterOptions()));
        Assert.Equal(4, host.Calls.Count);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LabelClasses_OverrideOnlyTheirExplicitPaintProperties(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'treeViewLabelColor':'rgba(1,2,3,0.5)','treeViewDescriptionColor':'#456789'", "treeView-beta\na :::colored ## Description\nb :::bold"));
        PixelScene actual = Arrange(document, modern, new PixelLayoutOptions { ClassResolver = new LabelClasses() });
        XDocument svg = Svg(actual);
        Assert.Equal("#123456", (string?)Text(svg, "a").Attribute("fill"));
        Assert.Null(Text(svg, "a").Attribute("fill-opacity"));
        Assert.Equal("#010203", (string?)Text(svg, "b").Attribute("fill"));
        Assert.InRange(Number(Text(svg, "b"), "fill-opacity"), 0.49f, 0.51f);
        Assert.Equal("bold", (string?)Text(svg, "b").Attribute("font-weight"));
        Assert.Equal("#456789", (string?)Text(svg, "Description").Attribute("fill"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HighlightAlpha_CompositesActualCpuPixelsAtBothScales(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'treeViewHighlightBg':'#ff000080'", "treeView-beta\na :::highlight"));
        PixelScene actual = Arrange(document, modern);
        XElement rect = Assert.Single(Svg(actual).Descendants(), element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "#ff0000");
        foreach (int scale in new[] { 1, 2 }) {
            var raster = new RgbaRaster();
            actual.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = scale, Background = 0xffffff });
            int x = (int)((Number(rect, "x") + 2) * scale), y = (int)((Number(rect, "y") + (Number(rect, "height") / 2)) * scale);
            int offset = ((y * raster.Width) + x) * 4;
            Assert.Equal(new byte[] { 255, 127, 127, 255 }, raster.Pixels.Span.Slice(offset, 4).ToArray());
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("transparent")]
    [InlineData("rgba(0,0,0,0)")]
    public void TransparentHighlight_RemainsValidAndRetainsItsHitArea(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'treeViewHighlightBg':'" + value + "'", "treeView-beta\na :::highlight"));
        PixelScene actual = Arrange(document, true);
        (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = actual.PartBounds(1);
        Assert.Equal(1, actual.HitTest((min + max) / 2, 0));
        Assert.DoesNotContain(Svg(actual).Descendants(), element => element.Name.LocalName == "rect" && element.Attribute("x") is not null
            && element.Attribute("fill") is { Value: not "none" } && element.Attribute("fill-opacity") is not { Value: "0" });
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WarmedPaintLookup_DoesNotAllocateAndRelativeSizesUseTheCurrentFont() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'treeViewLabelFontSize':'1.5em','treeViewLabelColor':'#123456'", Body));
        var options = new PixelLayoutOptions();
        TreeViewAppearance paint = TreeViewConfiguration.TreeViewPaint(document, options);
        Assert.Equal(24, paint.FontSize);
        Assert.Equal(0, Allocations.Measure(() => paint = TreeViewConfiguration.TreeViewPaint(document, options)));
        Assert.Equal(0x123456, paint[TreeViewAppearance.Role.Label]!.Value.Rgb);
        paint = TreeViewConfiguration.TreeViewPaint(document, options with { Font = options.Font with { Size = 24 } });
        Assert.Equal(36, paint.FontSize);
        document = context.ParseReused(Body);
        paint = TreeViewConfiguration.TreeViewPaint(document, options);
        Assert.Null(paint.FontSize);
        Assert.Null(paint[TreeViewAppearance.Role.Label]);
    }

    [Fact]
    public void UnrelatedConfiguration_KeepsAbsentRolesAllocationFreeAfterWarmup() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'treeView':{'showIcons':true}}}%%\n" + Body);
        var options = new PixelLayoutOptions();
        TreeViewAppearance paint = TreeViewConfiguration.TreeViewPaint(document, options);
        Assert.Null(paint.FontSize);
        Assert.Null(paint[TreeViewAppearance.Role.Label]);
        Assert.Equal(0, Allocations.Measure(() => paint = TreeViewConfiguration.TreeViewPaint(document, options)));
        Assert.Null(paint[TreeViewAppearance.Role.Icon]);
    }

    [Fact]
    public void FamilyTheme_OverridesRootThemeWhileUnrelatedFamilyThemeDoesNot() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'theme':'dark','treeView':{'theme':'default'}}}%%\n" + Body);
        // Mermaid 13's default (indigo) theme writes file names in its text ink.
        Assert.Equal("#1f2240", (string?)Text(Svg(Arrange(document, true)), "app.js").Attribute("fill"));
        document = context.ParseReused("%%{init:{'theme':'dark','flowchart':{'theme':'default'}}}%%\n" + Body);
        Assert.NotEqual("#1f2240", (string?)Text(Svg(Arrange(document, true)), "app.js").Attribute("fill"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LabelSizeRole_SizesLabelsAndDrawsNoTitle(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\ntitle: Tree title\nconfig:\n  themeVariables:\n    treeViewLabelFontSize: 32\n---\n" + Body);
        XDocument svg = Svg(Arrange(document, modern));
        Assert.DoesNotContain(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Tree title");
        Assert.Equal(32, Number(Text(svg, "app.js"), "font-size"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlphaRoles_ReachLabelsConnectorsBuiltinsAndHostGlyphs(bool modern) {
        using var context = new MermaidParserContext();
        string roles = "'treeViewLabelColor':'#01020340','treeViewLineColor':'#01020340','treeViewIconColor':'#01020340','treeViewDescriptionColor':'#01020340','treeViewHighlightStroke':'#01020340'";
        MermaidDocument document = context.ParseReused(Init(roles, "treeView-beta\na :::highlight icon(file) ## Description\nb icon(host:star)"));
        XDocument svg = Svg(Arrange(document, modern, new PixelLayoutOptions { IconResolver = new HostIcon() }));
        foreach (string value in new[] { "a", "Description", "*" })
            Assert.InRange(Number(Text(svg, value), "fill-opacity"), 0.24f, 0.26f);
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "line" && element.Attribute("stroke-opacity") is not null && Number(element, "stroke-opacity") is >= 0.24f and <= 0.26f);
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "polygon" && element.Attribute("fill-opacity") is not null && Number(element, "fill-opacity") is >= 0.24f and <= 0.26f);
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "rect" && element.Attribute("stroke-opacity") is not null && Number(element, "stroke-opacity") is >= 0.24f and <= 0.26f);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void MinimumLabelSize_KeepsRowGraphicsInsidePositiveRowBounds(bool modern, bool icon) {
        using var context = new MermaidParserContext();
        string source = "%%{init:{'treeView':{'paddingY':0},'themeVariables':{'treeViewLabelFontSize':1}}}%%\ntreeView-beta\na :::highlight" + (icon ? " icon(file)" : "");
        PixelScene actual = Arrange(context.ParseReused(source), modern);
        XDocument svg = Svg(actual);
        (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = actual.PartBounds(1);
        foreach (XElement? polygon in svg.Descendants().Where(element => element.Name.LocalName == "polygon")) {
            foreach (string point in polygon.Attribute("points")!.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
                float y = float.Parse(point.Split(',')[1], CultureInfo.InvariantCulture);
                Assert.InRange(y, min.Y - 0.01f, max.Y + 0.01f);
            }
        }
        Assert.All(svg.Descendants().Where(element => element.Name.LocalName == "rect" && element.Attribute("x") is not null), rect => Assert.True(Number(rect, "height") > 0));
    }

    private static string Init(string variables, string body) => "%%{init:{'themeVariables':{" + variables + "}}}%%\n" + body;
    private static PixelScene Arrange(MermaidDocument document, bool modern, PixelLayoutOptions? options = null) =>
        Assert.IsType<PixelScene>(OrNull.Arrange(document, (options ?? new PixelLayoutOptions()) with { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    /// <summary>An icon nothing draws is v12's `?` square in the icon's slot (13.0.0 render/assets.ts `drawIcon`).</summary>
    [Fact]
    public void UnknownIcon_IsTheQuestionMarkSquare() {
        XDocument svg = Svg(Assert.IsType<PixelScene>(MermaidDiagram.Arrange("treeView-beta\n  \"a\" icon(pack:name)\n  \"b\" icon(file)")));
        XElement square = Assert.Single(svg.Descendants(), static element => (string?)element.Attribute("fill") == "#087ebf");
        Assert.Equal("14", (string?)square.Attribute("width"));
        Assert.Single(svg.Descendants(), static element => element.Name.LocalName == "text" && element.Value == "?");
    }

    private static XDocument Svg(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
    private static XElement Text(XDocument svg, string value) => Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    private sealed class ThemeHost : IThemeValueResolver {
        internal readonly List<(string Name, SourceSpan Span)> Calls = [];
        internal string Color = "#123456", Size = "24px";
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            Calls.Add((name, span));
            resolved = name == "treeViewLabelFontSize" ? Size : Color;
            return true;
        }
    }
    private sealed class LabelClasses : IDiagramClassResolver {
        public bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style) {
            style = name is "colored" ? new() { Color = TextColor.FromRgb(0x123456) } : new() { Decoration = LabelDecoration.Bold };
            return true;
        }
    }
    private sealed class HostIcon : IDiagramIconResolver {
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            icon = new() { Glyph = "*" };
            return reference.SequenceEqual("host:star");
        }
    }
}
