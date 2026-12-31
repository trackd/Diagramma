using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>What tools/mermaid-comparison/generated-config.mjs found: settings that broke a drawing or drew another theme's colours.</summary>
public class GeneratedConfigTests {
    private static (string Svg, string Codes) Draw(string config, string body) {
        MermaidDocument document = SceneParser.Parse($"---\nconfig:\n{config}\n---\n{body}");
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        return (FlatSvg.EncodeToString(scene, new RasterOptions()), string.Join(' ', document.Diagnostics.ToArray().Select(item => item.Code)));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-50")]
    [InlineData("1")]
    public void UsecaseRankSpacing_AtItsBorder_Draws(string spacing) =>
        Assert.Contains("Sign", Draw($"  usecase:\n    rankSpacing: {spacing}", "usecase\nactor User\nusecase(Sign in to the very long named system)\nUser --> usecase\n").Svg);

    [Theory]
    [InlineData("mainBkg", "notacolour")]
    [InlineData("nodeBorder", "ff0000")]
    [InlineData("lineColor", "\"#ggg\"")]
    [InlineData("primaryColor", "123")]
    public void SharedColor_ThatIsNone_LeavesTheThemeAlone(string name, string value) {
        const string body = "flowchart LR\nA[One] --> B[Two]\n";
        (string svg, string codes) = Draw($"  themeVariables:\n    {name}: {value}", body);
        Assert.Equal(nameof(DiagnosticCode.ThemeVariableDropped), codes);
        Assert.Equal(Draw("  theme: default", body).Svg, svg);
    }

    [Theory]
    [InlineData("  c4:\n    person_bg_color: \"#ff996680\"")]
    [InlineData("  c4:\n    person_bg_color: rgba(255, 153, 102, 0.5)")]
    public void C4Color_ThatIsTranslucent_IsDrawn(string config) {
        (string svg, string codes) = Draw(config, "C4Context\nPerson(p, \"Person\")\n");
        Assert.Empty(codes);
        Assert.Contains("ff9966", svg, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("5", "main")]
    [InlineData("true", "main")]
    [InlineData("trunk", "trunk")]
    public void MainBranchName_ThatIsNoText_StaysMain(string written, string name) =>
        Assert.Contains($">{name}<", Draw($"  gitGraph:\n    mainBranchName: {written}", $"gitGraph\ncommit\nbranch dev\ncheckout {name}\ncommit\n").Svg);

    private const string Flow = "flowchart LR\nsubgraph G [Group]\n  A[One] -->|yes| B[Two]\nend\n";

    // Front matter first, then the directive: the last value written counts, also where it is one that cannot be used.
    [Theory]
    [InlineData("  themeVariables:\n    nodeBorder: gold", "{\"themeVariables\":{\"nodeBorder\":\"rgb(200 220 255 / 50%)\"}}", Flow)]
    [InlineData("  theme: forest", "{\"theme\":\"\"}", Flow)]
    [InlineData("  theme: forest", "{\"theme\":5}", Flow)]
    [InlineData("  flowchart:\n    theme: forest", "{\"flowchart\":{\"theme\":5}}", Flow)]
    [InlineData("  flowchart:\n    subGraphTitleMargin: { top: 10, bottom: 20 }", "{\"flowchart\":{\"subGraphTitleMargin\":7}}", Flow)]
    [InlineData("  agentflow:\n    theme: dark", "{\"agentflow\":{\"theme\":5}}", "agentflow-beta LR\nA[Plan] --> B[Search]\n")]
    [InlineData("  railroad:\n    arcRadius: 20", "{\"railroad\":{\"arcRadius\":[5]}}", "railroad-beta\na = optional(terminal(\"x\"));\n")]
    [InlineData("  gitGraph:\n    mainBranchName: trunk", "{\"gitGraph\":{\"mainBranchName\":5}}", "gitGraph\ncommit\nbranch dev\ncheckout main\ncommit\n")]
    public void LaterValue_ThatCannotBeUsed_LeavesNoEarlierOne(string front, string directive, string body) =>
        Assert.Equal(Draw("  theme: null", body).Svg, Draw(front, $"%%{{init: {directive}}}%%\n{body}").Svg);

    [Theory]
    [InlineData("er", "entityPadding", "erDiagram\nA ||--o{ B : has\n")]
    [InlineData("railroad", "verticalSeparation", "railroad-beta\na = terminal(\"x\");\n")]
    [InlineData("architecture", "iconSize", "architecture-beta\nservice a(server)[A]\n")]
    [InlineData("mindmap", "maxNodeWidth", "mindmap\nroot\n  a\n")]
    public void ListInPlaceOfANumber_IsNamedInEveryForm(string section, string key, string body) {
        Assert.Equal(nameof(DiagnosticCode.NotRendered), Draw($"  {section}: {{ {key}: [5] }}", body).Codes);
        Assert.Equal(nameof(DiagnosticCode.NotRendered), Draw("  theme: default", $"%%{{init: {{\"{section}\":{{\"{key}\":[5]}}}}}}%%\n{body}").Codes);
        Assert.Equal(nameof(DiagnosticCode.NotRendered), Draw($"  {section}:\n    {key}: [5]", body).Codes);
    }

    [Theory]
    [InlineData("radarLegendBoxSize", "24px", "24", "radar-beta\naxis a, b, c\ncurve x{1, 2, 3}\n")]
    [InlineData("radarGraticuleOpacity", "50%", "0.5", "radar-beta\naxis a, b, c\ncurve x{1, 2, 3}\n")]
    [InlineData("pieOpacity", "50%", "0.5", "pie\n\"One\" : 1\n\"Two\" : 2\n")]
    [InlineData("treemapSectionStrokeOpacity", "50%", "0.5", "treemap-beta\n\"Food\"\n  \"Fruit\": 2\n")]
    public void ThemeNumber_WithItsUnit_IsTheNumber(string name, string written, string number, string body) {
        (string svg, string codes) = Draw($"  themeVariables:\n    {name}: \"{written}\"", body);
        Assert.Empty(codes);
        Assert.Equal(Draw($"  themeVariables:\n    {name}: {number}", body).Svg, svg);
        Assert.NotEqual(Draw("  theme: default", body).Svg, svg);
    }

    [Fact]
    public void ReduxJson_KeepsItsFont_BesideAThemeVariable() {
        const string body = "json\n{ \"name\": \"Shop\" }\n";
        Assert.Contains("Recursive", Draw("  theme: redux-color", body).Svg);
        Assert.Contains("Recursive", Draw("  theme: redux-color\n  themeVariables:\n    jsonBorder11: gold", body).Svg);
    }

    [Theory]
    [InlineData("  themeVariables:\n    mainBkg: \"#336699\"", "One")]
    [InlineData("  themeVariables:\n    background: \"#336699\"", "yes")]
    [InlineData("  themeVariables:\n    clusterBkg: \"#336699\"", "Group")]
    [InlineData("  theme: redux\n  themeVariables:\n    clusterBkg: \"#336699\"", "Group")]
    public void TextOnAnAuthorsDarkFill_IsLight(string config, string word) {
        string svg = Draw(config, Flow).Svg;
        string element = svg[..svg.IndexOf($">{word}<", StringComparison.Ordinal)];
        Assert.Contains("fill=\"#ffffff\"", element[element.LastIndexOf("<text", StringComparison.Ordinal)..]);
    }

    [Fact]
    public void PrimaryBorderColor_IsTheNodesBorder() {
        Assert.Contains("stroke=\"#ff9966\"", Draw("  themeVariables:\n    primaryBorderColor: \"#f96\"", Flow).Svg);
        Assert.DoesNotContain("stroke=\"#ff9966\"", Draw("  themeVariables:\n    primaryBorderColor: \"#f96\"\n    nodeBorder: \"#336699\"", Flow).Svg);
    }

    /// <summary>A variable an author sets beside a named theme draws where the theme's own rules read it (each type's theme/table.ts), and nowhere the theme writes a colour of its own.</summary>
    [Theory]
    [InlineData("dark", "primaryColor", "gantt", "fill=\"#336699\"", true)]
    [InlineData("neo", "primaryColor", "gantt", "fill=\"#336699\"", true)]
    [InlineData("redux-dark", "primaryBorderColor", "gantt", "stroke=\"#336699\"", true)]
    [InlineData("dark", "primaryBorderColor", "gantt", "stroke=\"#336699\"", true)]
    [InlineData("base", "guideLineColor", "gantt", "stroke=\"#336699\"", true)]
    [InlineData("neutral", "guideLineColor", "gantt", "stroke=\"#336699\"", true)]
    [InlineData("neo", "rowOdd", "er", "fill=\"#336699\"", true)]
    [InlineData("neo", "erRowOddTextColor", "er", "fill=\"#336699\"", false)]
    [InlineData("redux-color", "rowOdd", "er", "fill=\"#336699\"", false)]
    [InlineData("dark", "actorBkg", "usecase", "fill=\"#336699\"", true)]
    [InlineData("redux-color", "actorBkg", "usecase", "fill=\"#336699\"", false)]
    [InlineData("forest", "nodeBorder", "sequence", "stroke=\"#336699\"", false)]
    [InlineData("neutral", "nodeBorder", "sequence", "stroke=\"#336699\"", false)]
    public void ColourVariable_BesideANamedTheme_FollowsTheThemesRules(string theme, string name, string type, string paint, bool drawn) {
        string svg = Draw($"  theme: {theme}\n  themeVariables:\n    {name}: \"#336699\"", type switch {
            "gantt" => "gantt\ndateFormat YYYY-MM-DD\nDesign :a, 2024-01-01, 5d\nCode :active, b, after a, 10d\n",
            "er" => "erDiagram\nORDER {\n  int id\n  string name\n}\n",
            "usecase" => "usecase\nactor User\nusecase(Sign in)\nUser --> usecase\n",
            _ => "sequenceDiagram\nA->>B: Hello\n",
        }).Svg;
        Assert.Equal(drawn, svg.Contains(paint, StringComparison.Ordinal));
    }

    /// <summary>The classic theme and neo write their titles in a colour of their own, whatever the text has.</summary>
    [Theory]
    [InlineData("classic", "#333333")]
    [InlineData("neo", "#000000")]
    public void TextColor_LeavesATitleOfTheThemesOwnColour(string theme, string title) {
        string svg = Draw($"  theme: {theme}\n  themeVariables:\n    textColor: \"#336699\"", Flow).Svg, element = svg[..svg.IndexOf(">Group<", StringComparison.Ordinal)];
        Assert.Contains($"fill=\"{title}\"", element[element.LastIndexOf("<text", StringComparison.Ordinal)..]);
    }

    /// <summary><c>c4ElementAltTextColor</c> is for text on an author's fill: elsewhere it changes nothing.</summary>
    [Fact]
    public void AltTextColor_LeavesTextOnTheThemesFill() {
        const string body = "C4Context\nPerson_Ext(p, \"Reader\")\n";
        Assert.Equal(Draw("  theme: base", body).Svg, Draw("  theme: base\n  themeVariables:\n    c4ElementAltTextColor: \"#336699\"", body).Svg);
    }
}
