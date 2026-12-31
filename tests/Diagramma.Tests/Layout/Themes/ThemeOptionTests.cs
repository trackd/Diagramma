using Diagramma.Mermaid;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Layout.Themes;

/// <summary>A theme draws the same whether a host's options have it or the diagram's own text names it.</summary>
public sealed class ThemeOptionTests {
    public static TheoryData<MermaidTheme> BuiltIn() => [.. Enum.GetValues<MermaidTheme>().Where(static theme => theme != MermaidTheme.Auto)];

    [Theory]
    [MemberData(nameof(BuiltIn))]
    public void Option_DrawsAsTheNameInTheText(MermaidTheme name) {
        DiagramTheme theme = DiagramTheme.FromMermaid(name);
        Assert.Equal(theme, DiagramTheme.FromMermaid(Written(name)));
        foreach (string source in ThemeTests.OneOfEachType()) {
            if (source.StartsWith("---", StringComparison.Ordinal))
                continue;
            string text = Svg($"---\nconfig:\n  theme: {Written(name)}\n---\n{source}", new());
            Assert.Equal(text, Svg(source, new() { DefaultTheme = theme }));
            Assert.Equal(text, Svg(source, new() { Theme = theme }));
        }
    }

    [Fact]
    public void ReadyMadeThemes_AreThoseOfMermaid13() {
        Assert.Equal(DiagramTheme.Default, DiagramTheme.FromMermaid(MermaidTheme.Default));
        Assert.Equal(DiagramTheme.Default, DiagramTheme.FromMermaid(MermaidTheme.Auto));
        Assert.Equal(DiagramTheme.Dark, DiagramTheme.FromMermaid(MermaidTheme.Dark));
        Assert.Equal(DiagramTheme.Classic, DiagramTheme.FromMermaid(MermaidTheme.Classic));
        Assert.Equal(DiagramTheme.ClassicDark, DiagramTheme.FromMermaid(MermaidTheme.ClassicDark));
        Assert.Equal(DiagramTheme.Forest, DiagramTheme.FromMermaid(MermaidTheme.Forest));
        Assert.Equal(DiagramTheme.Neutral, DiagramTheme.FromMermaid(MermaidTheme.Neutral));
        Assert.Equal(DiagramTheme.Base, DiagramTheme.FromMermaid(MermaidTheme.Base));
        Assert.Null(DiagramTheme.FromMermaid("neon"));
    }

    [Fact]
    public void BuiltInThemes_CannotBeSpoiledForOthers() {
        // PowerShell sets init properties as reflection does.
        var line = typeof(DiagramTheme).GetProperty(nameof(DiagramTheme.Line))!;
        const string Source = "flowchart LR\nA --> B";
        string plain = Svg(Source, new());
        foreach (Func<DiagramTheme> read in (Func<DiagramTheme>[])[() => DiagramTheme.Default, () => DiagramTheme.Dark, () => DiagramTheme.Terminal, () => DiagramTheme.Classic,
            () => DiagramTheme.ClassicDark, () => DiagramTheme.Forest, () => DiagramTheme.Neutral, () => DiagramTheme.Base, () => DiagramTheme.FromMermaid(MermaidTheme.Neo),
            () => DiagramTheme.FromMermaid(MermaidTheme.NeoDark), () => MermaidDiagram.Arrange(Source).Theme!]) {
            DiagramTheme theme = read(), untouched = theme with { };
            line.SetValue(theme, (RgbaColor)0xabcdef);
            Assert.NotEqual(theme, read());
            Assert.Equal(untouched, read());
        }
        Assert.Equal(plain, Svg(Source, new()));
    }

    [Fact]
    public void Theme_WinsOverTheText_AndDefaultThemeDoesNot() {
        const string Source = "flowchart LR\nA --> B", Named = "---\nconfig:\n  theme: forest\n---\n" + Source;
        string dark = Svg(Source, new() { Theme = DiagramTheme.Dark }), forest = Svg(Source, new() { Theme = DiagramTheme.Forest });
        Assert.Equal(dark, Svg(Named, new() { Theme = DiagramTheme.Dark }));
        Assert.Equal(forest, Svg(Named, new() { DefaultTheme = DiagramTheme.Dark }));
        Assert.Equal(dark, Svg(Source, new() { DefaultTheme = DiagramTheme.Dark }));
        Assert.Equal(dark, Svg(Named, new() { Theme = DiagramTheme.Dark, DefaultTheme = DiagramTheme.Neutral }));
        Assert.Equal(Svg(Source, new() { Theme = DiagramTheme.Default }), Svg(Source, new()));
    }

    [Fact]
    public void Terminal_HasNoPage_UntilItIsChanged() {
        const string Source = "flowchart LR\nA --> B";
        Assert.Null(MermaidDiagram.Arrange(Source, new() { Theme = DiagramTheme.Terminal }).Theme);
        Assert.NotEqual(DiagramTheme.Dark, DiagramTheme.Terminal);
        Assert.Equal(Svg(Source, new() { Theme = DiagramTheme.Dark with { Line = 0xff0000 } }), Svg(Source, new() { Theme = DiagramTheme.Terminal with { Line = 0xff0000 } }));
    }

    [Fact]
    public void Gradient_IsAnOptionToo() {
        const string Source = "flowchart LR\nA --> B";
        Assert.DoesNotContain("linearGradient", Svg(Source, new() { DefaultTheme = DiagramTheme.FromMermaid(MermaidTheme.Neo, new Dictionary<string, string> { ["useGradient"] = "false" }) }), StringComparison.Ordinal);
        Assert.Contains("#00ff00", Svg(Source, new() { DefaultTheme = DiagramTheme.FromMermaid(MermaidTheme.Neo, new Dictionary<string, string> { ["gradientStart"] = "#00ff00" }) }), StringComparison.Ordinal);
        Assert.Contains("linearGradient", Svg(Source, new() { DefaultTheme = DiagramTheme.FromMermaid(MermaidTheme.Redux, new Dictionary<string, string> { ["useGradient"] = "true" }) }), StringComparison.Ordinal);
        // The text's own word is the last one.
        Assert.DoesNotContain("linearGradient", Svg("---\nconfig:\n  theme: redux\n---\n" + Source, new() { DefaultTheme = DiagramTheme.FromMermaid(MermaidTheme.Neo) }), StringComparison.Ordinal);
    }

    [Fact]
    public void Background_IsThePageAlone() {
        const string Source = "---\nconfig:\n  theme: forest\n---\nflowchart LR\nA --> B";
        PixelScene plain = MermaidDiagram.Arrange(Source), scene = MermaidDiagram.Arrange(Source, new() { Background = new(0x123456) });
        Assert.Equal(plain.Theme! with { Background = 0x123456 }, scene.Theme);
        Assert.Contains("#123456", new ImageRenderer().RenderSvg(scene), StringComparison.Ordinal);
        Assert.Equal(DiagramTheme.Forest.Background, plain.Theme.Background);
        Assert.Null(MermaidDiagram.Arrange("flowchart LR\nA --> B", new() { DefaultTheme = DiagramTheme.Terminal, Background = new(0x123456) }).Theme);
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange(Source, new() { Background = new(0x1000000) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange(Source, new() { Background = new(0x123456, 128) }));
    }

    [Theory]
    [InlineData("flowchart LR\nA --> B")]
    [InlineData("---\nconfig:\n  theme: forest\n---\nflowchart LR\nA --> B")]
    [InlineData("pie\n\"a\" : 1\n\"b\" : 2")]
    [InlineData("xychart\nbar [1, 2]")]
    public void TransparentBackground_LeavesThePageOutOfEveryPicture(string source) {
        PixelScene plain = MermaidDiagram.Arrange(source), scene = MermaidDiagram.Arrange(source, new() { Background = RgbaColor.Transparent });
        Assert.Equal(plain.Theme, scene.Theme);
        var renderer = new ImageRenderer();
        const string Page = "<rect width=\"100%\" height=\"100%\"";
        string svg = renderer.RenderSvg(plain), bare = renderer.RenderSvg(scene);
        int at = svg.IndexOf(Page, StringComparison.Ordinal);
        Assert.True(at > 0);
        Assert.Equal(svg.Remove(at, svg.IndexOf('\n', at) + 1 - at), bare);
        Assert.Equal(255, PngReader.Read(renderer.RenderPng(plain)).Pixels[3]);
        Assert.Equal(0, PngReader.Read(renderer.RenderPng(scene)).Pixels[3]);
    }

    [Fact]
    public void VariableNames_AreThoseThatChangeAThemeOrADrawing() {
        IReadOnlyList<string> names = DiagramTheme.VariableNames;
        Assert.Equal(names.Distinct().Order(StringComparer.Ordinal), names);
        Assert.All(["primaryColor", "lineColor", "fontSize", "pie#", "git#", "useGradient", "actorBkg", "c4PersonBgColor"], name => Assert.Contains(name, names));
        Assert.DoesNotContain("primarycolor", names);
        Assert.All(names, static name => Assert.False(char.IsAsciiDigit(name[^1]) || name.Contains(' ')));
    }

    private static string Written(MermaidTheme name) => SourceSettings.NameOf(name);

    private static string Svg(string source, PixelLayoutOptions options) => new ImageRenderer().RenderSvg(MermaidDiagram.Arrange(source, options));
}
