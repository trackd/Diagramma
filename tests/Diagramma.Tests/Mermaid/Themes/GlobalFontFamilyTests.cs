using System.Text.RegularExpressions;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Themes;

/// <summary>
/// A document's <c>fontFamily</c>, at the configuration's root or in <c>themeVariables</c>, in every type. Mermaid 13 writes
/// it as the root's <c>--_ff</c>, which every label inherits (core/src/svg/style.ts; probed in 13.0.0 for all 35 types), and
/// measures it with the first family in the list that has a table, else the default one (core/src/text/table.ts).
/// </summary>
public sealed partial class GlobalFontFamilyTests {
    public static TheoryData<string, string> Bodies => new() {
        { "flowchart", "flowchart LR\n  A[Request a record] --> B(Processing service)" },
        { "class", "classDiagram\n  class Order {\n    +String id\n    +total() int\n  }\n  Order --> Customer" },
        { "state", "stateDiagram-v2\n  [*] --> Waiting\n  Waiting --> Done: finish" },
        { "er", "erDiagram\n  CUSTOMER ||--o{ ORDER : places" },
        { "requirement", "requirementDiagram\n  requirement test_req {\n    id: 1\n    text: the test text.\n  }" },
        { "mindmap", "mindmap\n  root((Center))\n    Child one\n    Child two" },
        { "c4", "C4Context\n  Person(user, \"Customer\")\n  System(app, \"Shop\")\n  Rel(user, app, \"Uses\")" },
        { "block", "block-beta\n  columns 2\n  a[\"First block\"] b[\"Second block\"]" },
        { "architecture", "architecture-beta\n  service api(server)[Web API]\n  service db(database)[Records]\n  api:R --> L:db" },
        { "kanban", "kanban\n  todo[To do]\n    task1[Write the report]" },
        { "gantt", "gantt\n  dateFormat YYYY-MM-DD\n  section Work\n  Write the report :a1, 2026-01-01, 3d" },
        { "timeline", "timeline\n  title History\n  2024 : First release\n  2025 : Second release" },
        { "journey", "journey\n  title A day\n  section Morning\n    Make tea: 5: Me" },
        { "git", "gitGraph\n  commit\n  branch feature\n  commit\n  checkout main\n  merge feature" },
        { "pie", "pie title Pets\n  \"Dogs\" : 386\n  \"Cats\" : 85" },
        { "xychart", "xychart-beta\n  title Sales\n  x-axis [jan, feb, mar]\n  y-axis Revenue 0 --> 100\n  bar [20, 50, 80]" },
        { "quadrant", "quadrantChart\n  title Reach\n  x-axis Low --> High\n  y-axis Low --> High\n  Campaign A: [0.3, 0.6]" },
        { "radar", "radar-beta\n  axis A, B, C\n  curve one{1, 2, 3}" },
        { "treemap", "treemap-beta\n\"Section 1\"\n    \"Leaf 1.1\": 12\n    \"Leaf 1.2\": 8" },
        { "sankey", "sankey-beta\nA,B,10\nA,C,5" },
        { "packet", "packet-beta\n  0-15: \"Source Port\"\n  16-31: \"Destination Port\"" },
        { "sequence", "sequenceDiagram\n  Alice->>Bob: Hello Bob" },
        { "zenuml", "zenuml\n  Client->OrderService.create()" },
        { "railroad", "railroad-beta\nlist = sequence(terminal(\"[\"), optional(nonterminal(\"item\")), terminal(\"]\"));" },
        { "usecase", "usecase-beta\nactor Customer(\"Customer\")\nPlaceOrder(\"Place order\")\nCustomer --> PlaceOrder" },
        { "treeview", "treeView-beta\n  root\n    child" },
        { "json", "json\n{\"name\":\"Diagramma\",\"items\":[1,2]}" },
        { "ishikawa", "ishikawa-beta\n  Late delivery\n    People\n      Too few drivers" },
    };

    private static string Svg(string source, DiagramTheme? theme = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme ?? DiagramTheme.Default }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered && document.Text(d.Span).ToString() is "\"Georgia\"" or "\"Georgia, Courier New\"");
        return SvgEncoder.EncodeToString(scene, new RasterOptions());
    }

    [GeneratedRegex("font-family=\"([^\"]*)\"")]
    private static partial Regex Families();

    private static string[] FamiliesOf(string svg) => [.. Families().Matches(svg).Select(m => m.Groups[1].Value).Distinct()];

    [Theory]
    [MemberData(nameof(Bodies))]
    public void UnknownFamily_IsNamedAheadOfTheDefaultStack_AndMeasuredWithIt(string type, string body) {
        // Georgia has no table: Mermaid 13 measures it with the default one, so only the names in the SVG change.
        foreach (string config in new[] { "{\"fontFamily\":\"FAMILY\"}", "{\"themeVariables\":{\"fontFamily\":\"FAMILY\"}}" }) {
            // The same directive naming the default face, so the theme reads the same.
            string baseline = Svg("%%{init: " + config.Replace("FAMILY", "Arimo", StringComparison.Ordinal) + "}%%\n" + body);
            string svg = Svg("%%{init: " + config.Replace("FAMILY", "Georgia", StringComparison.Ordinal) + "}%%\n" + body);
            Assert.True(FamiliesOf(svg).Length > 0, type);
            Assert.All(FamiliesOf(svg), family => Assert.StartsWith("Georgia, ", family, StringComparison.Ordinal));
            Assert.Equal(baseline, svg.Replace("font-family=\"Georgia, ", "font-family=\"", StringComparison.Ordinal));
        }
    }

    [Theory]
    [MemberData(nameof(Bodies))]
    public void ListedFamily_IsMeasuredWithTheFirstTableInIt(string type, string body) {
        // `Georgia, Courier New` measures with Courier New's monospace table, as Mermaid 13 does.
        string svg = Svg("%%{init: {\"fontFamily\":\"Georgia, Courier New\"}}%%\n" + body);
        Assert.All(FamiliesOf(svg), family => Assert.Equal("Georgia, Courier New, " + LabelFont.MonospaceFamily.Replace("\"", "&quot;", StringComparison.Ordinal), family));
        Assert.NotEqual(Svg("%%{init: {\"fontFamily\":\"Arimo\"}}%%\n" + body), svg.Replace("Georgia, Courier New, ", string.Empty, StringComparison.Ordinal));
        _ = type;
    }

    [Fact]
    public void AuthoredFamily_TakesThePlaceOfTheReduxThemesRecursive() {
        // 13.0.0 writes `--_ff: Georgia` under redux too, and measures with the default table, not Recursive's.
        string body = "flowchart LR\n  A[Request a record] --> B(Processing service)";
        string redux = Svg("%%{init: {\"theme\":\"redux\"}}%%\n" + body);
        Assert.Contains("Recursive", redux, StringComparison.Ordinal);
        string georgia = Svg("%%{init: {\"theme\":\"redux\",\"fontFamily\":\"Georgia\"}}%%\n" + body);
        Assert.All(FamiliesOf(georgia), family => Assert.StartsWith("Georgia, Arimo, ", family, StringComparison.Ordinal));
        string arial = Svg("%%{init: {\"theme\":\"redux\",\"fontFamily\":\"Arial\"}}%%\n" + body);
        Assert.All(FamiliesOf(arial), family => Assert.Equal(LabelFont.SansFamily.Replace("\"", "&quot;", StringComparison.Ordinal), family));
    }

    [Fact]
    public void NullFamily_PreservesAnEarlierOne() {
        string body = "flowchart LR\n  A[Request] --> B(Service)";
        string svg = Svg("---\nconfig:\n  fontFamily: Georgia\n---\n%%{init: {\"fontFamily\":null,\"themeVariables\":{\"fontFamily\":null}}}%%\n" + body);
        Assert.All(FamiliesOf(svg), family => Assert.StartsWith("Georgia, ", family, StringComparison.Ordinal));
    }

    [Fact]
    public void UnreadableFamily_WarnsAndKeepsTheDefault() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"fontFamily\":\"var(--missing)\"}}%%\nflowchart LR\n  A --> B");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.ThemeVariableDropped, warning.Code);
        Assert.Equal("\"var(--missing)\"", document.Text(warning.Span).ToString());
        Assert.All(FamiliesOf(SvgEncoder.EncodeToString(scene, new RasterOptions())),
            family => Assert.Equal(LabelFont.SansFamily.Replace("\"", "&quot;", StringComparison.Ordinal), family));
    }

    [Fact]
    public void EventModelingData_StaysMonospace() {
        // 13.0.0 keeps `font-family="monospace"` on an event model's data blocks whatever the document's family.
        string svg = Svg("%%{init: {\"fontFamily\":\"Georgia\"}}%%\neventmodeling\ntimeframe 01 event ItemAdded [[ItemAdded]]\n\ndata ItemAdded {\n  id: 1\n}");
        string[] families = FamiliesOf(svg);
        Assert.Contains(families, family => family.StartsWith("Georgia, ", StringComparison.Ordinal));
        Assert.Contains(LabelFont.MonospaceFamily.Replace("\"", "&quot;", StringComparison.Ordinal), families);
    }
}
