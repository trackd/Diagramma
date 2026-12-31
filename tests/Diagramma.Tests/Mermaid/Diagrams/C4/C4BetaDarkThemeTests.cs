using System.Globalization;
using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4BetaDarkThemeTests {
    [Fact]
    public void ActualBackground_IsResolvedPerRenderWithoutCachingTheHostTheme() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nlegend off\nperson item \"Item\"");
        var light = new PixelLayoutOptions { Theme = DiagramTheme.Default };
        PixelLayoutOptions dark = light with { Theme = DiagramTheme.Default with { Background = 0x101418, NodeStroke = 0xaabbcc } };
        foreach (PixelLayoutOptions? options in new[] { light, dark, light }) {
            string? title = null;
            PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, options, ref title));
            PixelGraph.Box box = Assert.Single(graph.Boxes);
            // Mermaid 13 (beta/paint.ts) fills a card with the page's background.
            Assert.Equal(options == dark ? 0x101418 : DiagramTheme.Default.Background.Rgb, box.Fill);
            Assert.Equal(options == dark ? 0x449ff4 : 0x08427b, box.Style.Color.Rgb);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedDefaultPaintReads_AllocateNothing(bool dark) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nperson item \"Item\"");
        var options = new PixelLayoutOptions { DefaultTheme = dark ? DiagramTheme.Default with { Background = 0x101418 } : DiagramTheme.Default };
        for (int i = 0; i < 128; i++)
            C4Configuration.C4BetaPaint(document, options);
        int observed = 0;
        Assert.Equal(0, Allocations.Measure(() => {
            observed = 0;
            for (int i = 0; i < 512; i++)
                observed += C4Configuration.C4BetaPaint(document, options)[C4BetaThemeColors.Role.Person].IsDefault ? 1 : 2;
        }));
        Assert.Equal(1024, observed); // The light theme has colours of its own, as in Mermaid 13.
    }

    [Theory]
    [InlineData("person", 0x449ff4, 0x0a7fe5)]
    [InlineData("softwareSystem", 0x51a0ec, 0x3d84c7)]
    [InlineData("container", 0x60a0dc, 0x62a3e0)]
    [InlineData("component", 0x6eaeed, 0x96c7f7)]
    [InlineData("infrastructureNode", 0x9e9e9e, 0x8d8d8d)]
    [InlineData("person :::external", 0xbfbfbf, 0xb0b0b0)]
    public void DarkDefaults_KeepActualThemeSurfacesAndReadableKindRoles(string declaration, int text, int border) {
        bool external = declaration.Contains(":::external", StringComparison.Ordinal);
        string kind = external ? "person" : declaration;
        string source = "%%{init:{\"theme\":\"dark\"}}%%\nc4-beta\nlegend off\n" + kind + " item \"Item\"" + (external ? " :::external" : "");
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
            string? caption = null;
            PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, options, ref caption));
            PixelGraph.Box box = Assert.Single(graph.Boxes);
            Assert.Equal(options.Theme!.Background.Rgb, box.Fill);
            Assert.Equal(text, box.Style.Color.Rgb);
            Assert.Equal(border, box.Stroke);
            Assert.True(Contrast(text, Assert.IsType<int>(box.Fill)) > 3, "Default kind text must remain readable on its actual dark surface.");
            Assert.True(C4BetaLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
            Assert.Contains(builder.Labels, label => label.Value == "Item" && label.Color == text);
            PixelScene scene = builder.Build(size.X, size.Y);
            Assert.Contains("#" + text.ToString("x6", CultureInfo.InvariantCulture), SvgEncoder.EncodeToString(scene, new RasterOptions()));
            Assert.Contains("item", document.Text(Assert.Single(scene.Parts).SourceSpan!.Value).ToString());
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredPaint_StillOverridesDarkDefaultsAndReadableFillFallback(bool modern) {
        const string source = "%%{init:{\"theme\":\"dark\",\"themeVariables\":{\"c4PersonColor\":\"#123456\",\"c4PersonBorder\":\"#654321\"}}}%%\nc4-beta\nlegend off\nperson a \"Authored\"\ncontainer b \"Styled\" :::bright\nstyle bright fill:#fff0d0, stroke:#654321";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, options, ref title));
        Assert.Equal(0x123456, graph.Boxes[0].Style.Color.Rgb);
        Assert.Equal(0x654321, graph.Boxes[0].Stroke);
        Assert.Equal(0xfff0d0, graph.Boxes[1].Fill);
        Assert.Equal(PixelChart.ReadableContrast(0xfff0d0), graph.Boxes[1].Style.Color.Rgb);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("dark", false)]
    [InlineData("dark", true)]
    [InlineData("default", true)]
    [InlineData("forest", false)]
    [InlineData("neutral", true)]
    public void Relations_TakeThePageTextAndTheirTagAReadableInk(string themeName, bool modern) {
        string source = "%%{init:{\"theme\":\"" + themeName + "\"}}%%\nc4-beta\nlegend off\nperson a \"A\"\nperson b \"B\"\na --> b : \"Uses\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        DiagramTheme theme = options.Theme!;
        int tag = (theme.EdgeLabelBackground ?? theme.Background).Rgb;
        C4BetaThemeColors colors = C4Configuration.C4BetaPaint(document, options);
        Assert.Equal(theme.Text, colors[C4BetaThemeColors.Role.Relation].Rgb);
        int ink = colors[C4BetaThemeColors.Role.EdgeLabel].Rgb;
        Assert.True(ink == theme.Text || ink is 0x000000 or 0xffffff);
        Assert.True(Contrast(ink, tag) >= Math.Min(4.5, Contrast(theme.Text.Rgb, tag)), "The tag's ink must read on the tag.");
        Assert.True(C4BetaLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Contains(builder.Labels, label => label.Value == "Uses" && label.Color == ink);
        string svg = SvgEncoder.EncodeToString(builder.Build(size.X, size.Y), new RasterOptions());
        Assert.Contains("stroke=\"#" + theme.Text.Rgb.ToString("x6", CultureInfo.InvariantCulture) + "\"", svg);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void AuthoredTagBackground_RepicksTheLabelInkUnlessTheInkIsAuthored() {
        static int Ink(string variables) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("%%{init:{\"theme\":\"dark\",\"themeVariables\":{" + variables + "}}}%%\nc4-beta\nperson a \"A\"");
            LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
            return C4Configuration.C4BetaPaint(document, options)[C4BetaThemeColors.Role.EdgeLabel].Rgb;
        }
        Assert.Equal(0x000000, Ink("\"c4EdgeLabelBackground\":\"#ffffff\""));
        Assert.Equal(0x123456, Ink("\"c4EdgeLabelBackground\":\"#ffffff\",\"c4EdgeLabelColor\":\"#123456\""));
    }

    private static double Contrast(int first, int second) {
        static double Luminance(int color) {
            static double Linear(int value) {
                return value / 255.0 <= 0.04045 ? value / 255.0 / 12.92 : Math.Pow(((value / 255.0) + 0.055) / 1.055, 2.4);
            }

            return (0.2126 * Linear((color >> 16) & 255)) + (0.7152 * Linear((color >> 8) & 255)) + (0.0722 * Linear(color & 255));
        }
        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }
}
