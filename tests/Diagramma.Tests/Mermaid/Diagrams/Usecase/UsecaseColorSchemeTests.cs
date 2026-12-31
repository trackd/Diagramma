using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Usecase;

public sealed class UsecaseColorSchemeTests {
    private const string Body = "usecase-beta\nA(\"First\")\nB(\"Second\")\nA --> B";

    // The classic themes have no item palette, so Mermaid 13.0.0 draws "rotate" as "role" there.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RotatingScheme_DistinguishesSameRoleNodesWhereTheThemeHasAPalette(bool modern, bool dark) {
        string prefix = dark ? "\"theme\":\"dark\"," : "";
        using var context = new MermaidParserContext();
        PixelScene role = Arrange(context.ParseReused("%%{init:{" + prefix + "\"usecase\":{\"colorScheme\":\"role\"}}}%%\n" + Body), modern);
        PixelScene rotate = Arrange(context.ParseReused("%%{init:{" + prefix + "\"usecase\":{\"colorScheme\":\"rotate\"}}}%%\n" + Body), modern);
        static string[] Strokes(PixelScene scene) {
            return Xml(scene).Descendants().Where(element => element.Name.LocalName == "ellipse"
            && element.Attribute("stroke") is not null).Select(element => element.Attribute("stroke")!.Value).ToArray();
        }

        Assert.Single(Strokes(role).Distinct());
        Assert.Equal(modern ? 2 : 1, Strokes(rotate).Distinct().Count());
        Assert.Equal(role.GetSize(), rotate.GetSize());
        Assert.Equal(role.Parts.Select(part => (part.Kind, part.Id, part.Text)), rotate.Parts.Select(part => (part.Kind, part.Id, part.Text)));
        if (dark) {
            Assert.Contains(Xml(rotate).Descendants(), element => element.Name.LocalName == "ellipse" && (string?)element.Attribute("fill") == (modern ? "#23254a" : "#1f2020"));
            Assert.DoesNotContain(Xml(rotate).Descendants(), element => element.Name.LocalName == "text" && (string?)element.Attribute("fill") == "#000000");
        }
    }

    [Fact]
    public void AuthoredStyles_OverrideTheRotatingDefaults() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"usecase\":{\"colorScheme\":\"rotate\"}}}%%\n" + Body + "\nstyle A fill:#123456,stroke:#654321,color:#ffffff");
        XDocument svg = Xml(Arrange(document, true));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "ellipse" && (string?)element.Attribute("fill") == "#123456");
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "ellipse" && (string?)element.Attribute("stroke") == "#654321");
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "First" && (string?)element.Attribute("fill") == "#ffffff");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void InvalidScheme_WarnsOnceAtItsValueAndFallsBackToRoles() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"usecase\":{\"colorScheme\":\"mystery\"}}}%%\n" + Body);
        for (int retry = 0; retry < 2; retry++) {
            Arrange(document, true);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Contains("mystery", document.Text(warning.Span).ToString(), StringComparison.Ordinal);
        }
    }

    private const string Roles = "usecase\nactor User\nsystemBoundary S(Shop)\n  Login\n  Pay\nend\nUser --> Login\nLogin ..> : include Pay\nPay ..> : extend Login";

    /// <summary>
    /// The ten role variables draw their role (diagram-usecase theme/table.ts): Mermaid 13.0.0 in Edge draws #110000 to
    /// #880000 as actor, use case and boundary fills and borders and as the include and extend lines, their markers and the
    /// border of their label tags, and #990000 and #aa0000 as those tags' fill and ink.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RoleVariables_DrawTheirRoles(bool modern) {
        const string variables = "\"usecaseActorBkg\":\"#110000\",\"usecaseActorBorder\":\"#220000\",\"usecaseBkg\":\"#330000\",\"usecaseBorder\":\"#440000\","
            + "\"usecaseBoundaryBkg\":\"#550000\",\"usecaseBoundaryBorder\":\"#660000\",\"usecaseIncludeLine\":\"#770000\",\"usecaseExtendLine\":\"#880000\","
            + "\"usecaseEdgeLabelBackground\":\"#990000\",\"usecaseEdgeLabelColor\":\"#aa0000\"";
        using var context = new MermaidParserContext();
        XDocument svg = Xml(Arrange(context.ParseReused("%%{init:{\"themeVariables\":{" + variables + "}}}%%\n" + Roles), modern));
        string[] Paint(string attribute) {
            return [.. svg.Descendants().Select(element => (string?)element.Attribute(attribute)).OfType<string>().Distinct()];
        }

        Assert.Subset(Paint("fill").ToHashSet(), new HashSet<string> { "#110000", "#330000", "#550000", "#990000" });
        // The include and extend tags are inked in usecaseEdgeLabelColor.
        Assert.All(svg.Descendants().Where(element => element.Name.LocalName == "text" && element.Value.StartsWith('«')),
            element => Assert.Equal("#aa0000", (string?)element.Attribute("fill")));
        Assert.Subset(Paint("stroke").ToHashSet(), new HashSet<string> { "#220000", "#440000", "#660000", "#770000", "#880000" });
        Assert.Equal(2, svg.Descendants().Count(element => element.Name.LocalName == "ellipse" && (string?)element.Attribute("fill") == "#330000"));
    }

    [Fact]
    public void AuthoredStyles_BeatTheRoleVariables() {
        using var context = new MermaidParserContext();
        XDocument svg = Xml(Arrange(context.ParseReused("%%{init:{\"themeVariables\":{\"usecaseBkg\":\"#330000\"}}}%%\n" + Roles + "\nstyle Login fill:#123456"), true));
        Assert.Single(svg.Descendants(), element => element.Name.LocalName == "ellipse" && (string?)element.Attribute("fill") == "#330000");
        Assert.Single(svg.Descendants(), element => element.Name.LocalName == "ellipse" && (string?)element.Attribute("fill") == "#123456");
    }

    /// <summary>
    /// A use case's oval is its label block, at least minNodeWidth and wrapped at wrappingWidth (both 120), with a 20 px
    /// inset each side (diagram-usecase layout/metrics.ts, prepare.ts): Mermaid 13.0.0 in Edge draws these in classic at
    /// 326×198, 506×198 with minNodeWidth 300, and 326×198 with a bold label.
    /// </summary>
    [Theory]
    [InlineData("", 326, 198)]
    [InlineData("minNodeWidth: 300", 506, 198)]
    [InlineData("usecaseFontWeight: bold", 326, 198)]
    [InlineData("rankSpacing: 200", 476, 198)]
    [InlineData("diagramPadding: 80", 446, 318)]
    [InlineData("actorFontSize: 30", 334, 198)]
    public void Ovals_AreTheirLabelBlockWithATwentyPixelInset(string setting, int width, int height) {
        const string body = "usecase\nactor User\nUser --> Login\nUser --> \"Pay a long bill now\"";
        string source = setting.Length == 0 ? body : "---\nconfig:\n  usecase:\n    " + setting + "\n---\n" + body;
        using var context = new MermaidParserContext();
        Assert.Equal((width, height), Arrange(context.ParseReused(source), false).GetSize());
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static XDocument Xml(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));

    /// <summary>
    /// The boxes 13.0.0 draws: every kind of actor has a figure of 56 by 72 with 10 px round it and 8 over its name, which wraps at
    /// 120; a stereotype is 2 px over the name of an actor or a business use case; an oval has no least height.
    /// </summary>
    [Theory]
    [InlineData("actor X@{ type: hollow }", 76, 116.1f)]
    [InlineData("actor X@{ type: awesome }", 76, 116.1f)]
    [InlineData("actor X@{ icon: \"fa:user\" }", 76, 116.1f)]
    [InlineData("actor X@{ business: true }", 76, 116.1f)]
    [InlineData("actor X(\"Missing icon fallback\")", 97, 132.2f)]
    [InlineData("actor X(\"Sales agent\")@{ business: true } <<Employee>>", 97.8f, 134.2f)]
    [InlineData("X(\"Prepare quote\")@{ business: true } <<Core>>", 160, 69.6f)]
    [InlineData("X(\"Prepare quote\") <<Core>>", 160, 67.6f)]
    [InlineData("X(\"\")", 160, 40)]
    [InlineData("X[\u0001]", 152, 37.8f)]
    public void Boxes_HaveMermaid13sSizes(string node, float width, float height) {
        Vector2 size = PartSize("usecase-beta\n" + node, "X");
        Assert.Equal(width, size.X, 0.1f);
        Assert.Equal(height, size.Y, 0.1f);
    }

    /// <summary>The actors come first, then the use cases, whichever was written first; a boundary comes last (diagram-usecase layout/prepare.ts).</summary>
    [Fact]
    public void Actors_ComeBeforeUseCases() {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context.ParseReused("usecase-beta\nsystemBoundary Shop\nBuy\nend\nactor Late\nPay\nactor Later"), true);
        Assert.Equal(["Late", "Later", "Buy", "Pay", "Shop"], scene.Parts.Select(static part => part.Id));
    }

    private static Vector2 PartSize(string source, string id) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Id != id)
                continue;
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            return max - min;
        }
        throw new InvalidOperationException(id);
    }
}
