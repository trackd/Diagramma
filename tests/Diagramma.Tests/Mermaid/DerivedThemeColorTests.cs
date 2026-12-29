using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid;

/// <summary>What Mermaid 13.0.0 derives per theme and what follows from an author's own style: the colours it draws, read off its drawings.</summary>
public class DerivedThemeColorTests {
    [Theory]
    [InlineData("gantt", "forest", "#ff0000", "#ff8888", "#cde498", "#abb594")]
    [InlineData("gantt", "neutral", "#ff0000", "#ff8888", "#eeeeee", "#d4d4d4")]
    [InlineData("gantt", "classic", "#ff0000", "#ff8888", "#ececff", "#c7c7f1")]
    [InlineData("gantt", "redux", "#28253d", "#bfbfbf", "#ff0000", "#ff8888")]
    [InlineData("gantt", "neo-dark", "#ff0000", "#ff8888", "#1f2020", "#dfe0e0")]
    [InlineData("sequence", "forest", "#a6cf47", "#cde498", "#326932")]
    [InlineData("sequence", "neutral", "#d4d4d4", "#eeeeee", "#333333")]
    [InlineData("sequence", "neo-dark", "#cccccc", "#2a2020", "#e0dfdf")]
    [InlineData("usecase", "forest", "#cde498", "#a6cf47", "#321b67", "#13540c")]
    [InlineData("usecase", "neutral", "#666666", "#eeeeee", "#d4d4d4", "#111111", "#999999")]
    [InlineData("usecase", "classic", "#333333", "#ececff", "#9370db", "#131300")]
    [InlineData("pie", "neutral", "#f4f4f4", "#555555", "#333333")]
    [InlineData("pie", "neo-dark", "#1f2020", "#474949", "#cccccc")]
    [InlineData("quadrant", "forest", "#cde498", "#abb594", "#321b67")]
    [InlineData("quadrant", "neo-dark", "#1f2020", "#cccccc", "#e0dfdf")]
    public void Mermaid13_ThemesDeriveTheirColors(string type, string theme, params string[] colors) {
        string body = type switch {
            "gantt" => "gantt\ndateFormat YYYY-MM-DD\nsection A\nOne :crit, a, 2024-01-01, 3d\nTwo :b, after a, 3d",
            "sequence" => "sequenceDiagram\nA->>B: hi\nalt yes\nB-->>A: no\nend",
            "usecase" => "usecase\nactor User\nUser --> Login",
            "pie" => "pie title Pets\n\"Dogs\" : 3\n\"Cats\" : 2",
            _ => "quadrantChart\nA: [0.3, 0.6]",
        };
        string svg = Svg($"%%{{init: {{\"theme\":\"{theme}\"}}}}%%\n{body}");
        foreach (string color in colors)
            Assert.Contains(color, svg, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The colours a theme works out follow the base colours an author sets, as 13.0.0 draws them: <paramref name="drawn"/> comes with the author's
    /// <c>#336699</c>, and <paramref name="replaced"/>, a colour of the theme, goes.
    /// </summary>
    [Theory]
    [InlineData("gantt", "redux", "mainBkg", "#132639", "#bfbfbf")]
    [InlineData("gantt", "neo-dark", "mainBkg", "#578fc7", "#584343")]
    [InlineData("gantt", "redux-dark", "primaryColor", "#71a1d0", "#595c5c")]
    [InlineData("timeline", "redux", "mainBkg", "#336699", null)]
    [InlineData("timeline", "default", "textColor", "#336699", null)]
    [InlineData("timeline", "neo", "primaryTextColor", "#336699", "#333333")]
    [InlineData("pie", "redux-dark", "primaryColor", "#336699", "#1f2020")]
    [InlineData("pie", "neo-dark", "tertiaryColor", "#336699", "#201f1f")]
    [InlineData("pie", "default", "textColor", "#336699", "#1f2240")]
    [InlineData("pie", "redux-dark-color", "textColor", "#28253d", null)]
    [InlineData("sequence", "redux", "secondaryColor", "#2d5986", "#b3b3b3")]
    [InlineData("sequence", "default", "lineColor", "#cc9966", "#e0ddbf")]
    [InlineData("railroad", "redux", "secondaryColor", "#2b5782", "#adadad")]
    [InlineData("railroad", "neo-dark", "tertiaryColor", "#336699", "#201f1f")]
    [InlineData("kanban", "redux-dark", "primaryColor", "#060613", null)]
    [InlineData("radar", "redux-dark", "primaryColor", "#132639", null)]
    [InlineData("treemap", "default", "primaryTextColor", "#336699", null)]
    [InlineData("venn", "redux-dark", "primaryColor", "#8cb3d9", null)]
    [InlineData("gitgraph", "default", "textColor", "#336699", null)]
    [InlineData("json", "redux", "primaryTextColor", "#336699", null)]
    [InlineData("c4", "classic", "textColor", "#336699", "#333333")]
    [InlineData("quadrant", "neo", "primaryTextColor", "#24578a", "#242424")]
    [InlineData("journey", "redux", "textColor", "#336699", "#28253d")]
    public void Mermaid13_DerivedColorsFollowTheAuthor(string type, string theme, string variable, string drawn, string? replaced) {
        string body = type switch {
            "gantt" => "gantt\ndateFormat YYYY-MM-DD\nsection A\nOne :done, a, 2024-01-01, 3d\nsection B\nTwo :active, b, after a, 3d",
            "timeline" => "timeline\nsection S\n2024 : one : two\nsection T\n2025 : three",
            "pie" => "pie title Pets\n\"Dogs\" : 3\n\"Cats\" : 2\n\"Birds\" : 2",
            "sequence" => "sequenceDiagram\nautonumber\nA->>+B: hi\nB-->>-A: no",
            "railroad" => "railroad-ebnf-beta\na = \"x\", b, ? any ?, [ c ] ;",
            "kanban" => "kanban\ntodo\n  a[One]\ndone\n  b[Two]",
            "radar" => "radar-beta\naxis a, b, c\ncurve x{1, 2, 3}",
            "treemap" => "treemap-beta\n\"Food\"\n  \"Fruit\": 12\n  \"Bread\": 8",
            "venn" => "venn-beta\nset A\nset B\nunion A,B",
            "gitgraph" => "gitGraph\ncommit id: \"one\"\nbranch dev\ncommit id: \"two\"",
            "json" => "json\n{\"name\": \"one\"}",
            "c4" => "C4Context\ntitle Bank\nPerson(a, \"A\")",
            "quadrant" => "quadrantChart\nquadrant-1 One\nquadrant-2 Two\nquadrant-3 Three\nquadrant-4 Four\nA: [0.3, 0.6]",
            _ => "journey\ntitle Day\nsection Work\nTea: 5: Me",
        };
        string plain = Svg($"---\nconfig:\n  theme: {theme}\n---\n{body}"), own = Svg($"---\nconfig:\n  theme: {theme}\n  themeVariables:\n    {variable}: \"#336699\"\n---\n{body}");
        Assert.Contains(drawn, own, StringComparison.OrdinalIgnoreCase);
        if (replaced is null)
            return;
        Assert.Contains(replaced, plain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(replaced, own, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The classic theme writes its slices, its guide line and the arrows of an event model itself, whatever the author's base colours are.</summary>
    [Theory]
    [InlineData("primaryColor", "pie\n\"Dogs\" : 3\n\"Cats\" : 2")]
    [InlineData("lineColor", "eventmodeling\ntf 01 ui Cart\ntf 02 cmd AddItem")]
    public void Mermaid13_ClassicKeepsWhatItWrites(string variable, string body) =>
        Assert.DoesNotContain("#336699", Svg($"---\nconfig:\n  theme: classic\n  themeVariables:\n    {variable}: \"#336699\"\n---\n{body}"), StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void UsecaseDefaultClass_StylesItsLinks() {
        string svg = Svg("usecase\nactor User\nUser --> Login\nclassDef default stroke:#00aa00,stroke-width:5px");
        Assert.Matches("<path[^>]*stroke=\"#00aa00\"[^>]*stroke-width=\"5\"|<path[^>]*stroke-width=\"5\"[^>]*stroke=\"#00aa00\"", svg);
    }

    [Theory]
    [InlineData("usecase:\n    actorFontFamily", "usecase\nactor User\nUser --> Login")]
    [InlineData("c4:\n    messageFontFamily", "C4Context\nPerson(a, \"A\")\nSystem(b, \"B\")\nRel(a, b, \"Uses\")")]
    public void RoleFontFamily_IsNamedInTheDrawing(string key, string body) =>
        Assert.Contains("font-family=\"Georgia, ", Svg($"---\nconfig:\n  {key}: Georgia\n---\n{body}"), StringComparison.Ordinal);

    private static string Svg(string source) =>
        SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, UseSourceTheme = true }), new RasterOptions());
}
