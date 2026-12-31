using Diagramma.Mermaid;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Themes;

/// <summary>
/// The text colours of the named themes, and of base with an author's variables, as Mermaid 13.0.0 draws them in Edge (core
/// theme/specs, the diagrams' theme/table.ts), and where its colour does not read on its ground the one drawn instead
/// (tools/mermaid-comparison/deliberate-differences.json).
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class ThemeTextColorTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Treemap = "treemap-beta\n\"A\"\n  \"a\": 3\n  \"b\": 4\n\"B\"\n  \"c\": 5\n";
    private const string State = "stateDiagram-v2\n [*] --> A\n A --> B: x\n state C {\n  D --> E\n }\n B --> C\n note right of A: n\n";
    private const string Timeline = "timeline\n section S\n 2001: a\n 2002: b\n";
    private const string TreeView = "treeView-beta\n \"p\"\n  \"q\"\n";
    private const string Json = "json\n{\"a\":1,\"b\":true,\"c\":null,\"e\":{\"f\":[1,2]}}\n";
    private const string Mindmap = "mindmap\n root((R))\n  A\n   B\n  [C]\n";
    private const string DarkMode = "darkMode: true, background: '#1e1e2e', primaryColor: '#313244', primaryTextColor: '#cdd6f4', lineColor: '#a6adc8'";

    [Theory]
    // treemap: scaleLabelColor on the leaves, cScaleLabel<n> on the sections.
    [InlineData(Treemap, "classic", "", "A #333333, B #000000, a #000000, c #000000")]
    [InlineData(Treemap, "classic-dark", "", "A #d3d3d3, a #d3d3d3")]
    [InlineData(Treemap, "classic-dark", "darkMode: true", "A #cccccc, a #d3d3d3")]
    [InlineData(Treemap, "redux-dark", "", "A #e0dfdf, a #e0dfdf")]
    [InlineData(Treemap, "neo-dark", "", "A #e0dfdf, a #e0dfdf")]
    [InlineData(Treemap, "redux-dark-color", "", "A #230029, B #000000")]
    [InlineData(Treemap, "neutral", "", "A #000000, B #333333")]
    [InlineData(Treemap, "base", "lineColor: '#aa3377', textColor: '#224488'", "A #333333, B #333333, a #333333")]
    // state: primaryTextColor in the classic family, for a composite's title too.
    [InlineData(State, "classic", "", "A #131300, C #131300")]
    [InlineData(State, "classic-dark", "", "A #e0dfdf, C #e0dfdf, n #cccccc")]
    [InlineData(State, "forest", "", "A #321b67, C #321b67")]
    [InlineData(State, "neutral", "", "A #111111, C #111111")]
    [InlineData(State, "base", "mainBkg: '#ddeeff', titleColor: '#aa5500'", "A #333333, C #333333")]
    [InlineData(State, "base", "primaryColor: '#2a6f97'", "A #f4f4f4")]
    [InlineData(State, "dark", "textColor: '#224488'", "x #ffffff")]
    // timeline: cScaleLabel where it reads on the slot.
    [InlineData(Timeline, "neo-dark", "", "2001 #e0dfdf, a #ffffff")]
    [InlineData(Timeline, "redux-dark-color", "", "2001 #ffffff, a #ffffff")]
    [InlineData(TreeView, "redux-color", "", "p #000000, q #000000")]
    [InlineData(TreeView, "redux-dark-color", "", "p #cccccc, q #cccccc")]
    [InlineData("treeView-beta\n \"p/\"\n  \"q\"\n", "dark", "", "p #b9bcff, q #e8e9f7")]
    // 13.0.0 leaves base's black label on a dark page (1.3 to 1).
    [InlineData(TreeView, "base", DarkMode, "p #cdd6f4, q #cdd6f4")]
    [InlineData(Json, "base", DarkMode, "a #a5b4fc, 1 #fdba74, true #5eead4, null #a8a5be")]
    // 13.0.0 writes f in #333333 on an author's #223344 (1 to 1).
    [InlineData(Json, "base", "mainBkg: '#ddeeff', clusterBkg: '#223344'", "a #4b48c9, f #ffffff")]
    [InlineData(Mindmap, "base", DarkMode, "R #000000")]
    public void Mermaid13_Text_TakesTheThemesColour(string body, string theme, string variables, string expected) {
        XElement svg = Draw(body, theme, variables);
        string[] drawn = [.. svg.Descendants(Svg + "text").Select(static text =>
            $"{text.Value} {(string?)text.Attribute("fill") ?? (string?)text.Descendants(Svg + "tspan").First().Attribute("fill")}")];
        Assert.All(expected.Split(", "), pair => Assert.Contains(pair, drawn));
    }

    // `inline(clusterBkg, #ffffde)`: the theme's own cluster fill, never the author's; borders lighten under darkMode.
    [Theory]
    [InlineData("base", "clusterBkg: '#223344', mainBkg: '#ddeeff'", "fill", "#ffffde")]
    [InlineData("forest", "clusterBkg: '#223344'", "fill", "#cdffb2")]
    [InlineData("classic-dark", "mainBkg: '#101010'", "fill", "#393939")]
    [InlineData("base", DarkMode, "stroke", "#5b695a")]
    public void Mermaid13_RailroadTerminal_KeepsTheThemesFill(string theme, string variables, string attribute, string color) {
        XElement svg = Draw("railroad-beta\na = terminal(\"x\") ;\n", theme, variables);
        Assert.Contains(svg.Descendants(Svg + "rect"), box => (string?)box.Attribute(attribute) == color);
    }

    private static XElement Draw(string body, string theme, string variables) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange($"---\nconfig:\n  theme: {theme}\n  themeVariables: {{{variables}}}\n---\n{body}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions())).Root!;
}
