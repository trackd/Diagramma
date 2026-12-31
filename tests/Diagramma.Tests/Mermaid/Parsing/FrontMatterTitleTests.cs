using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Parsing;

/// <summary>The front matter <c>title</c>, which the types that draw it read as a label (core text/label-source.ts).</summary>
public sealed class FrontMatterTitleTests {
    private const string Title = "Title _x_\\nnext <i>tag</i> H<sub>2</sub>O";

    /// <summary>One small diagram of each type whose title is a label in Mermaid 13.</summary>
    public static TheoryData<string> Labelled => [
        "flowchart LR\nA --> B", "swimlane-beta LR\nsubgraph s\nA --> B\nend", "classDiagram\nclass A", "sequenceDiagram\nA->>B: x", "zenuml\nA.b()",
        "gantt\ndateFormat YYYY-MM-DD\na: 2024-01-01, 3d", "timeline\n2020: a", "journey\nsection s\na: 3: b", "pie\n\"a\": 2",
        "xychart\nx-axis [a, b]\nbar [1, 2]", "quadrantChart\na: [0.2, 0.3]", "radar-beta\naxis a, b, c\ncurve x{1, 2, 3}",
        "treemap-beta\n\"a\": 2", "packet\n0-7: \"a\"", "C4Context\nPerson(a, \"b\")", "venn-beta\nset A\nset B",
        "wardley-beta\ncomponent a [0.4, 0.5]", "cynefin-beta\nclear\n\"a\"", "requirementDiagram\nelement a {\ntype: b\n}",
    ];

    [Theory]
    [MemberData(nameof(Labelled))]
    public void Tags_AreDrawn(string source) {
        string svg = Svg(source);
        Assert.Contains("font-style=\"italic\"", svg, StringComparison.Ordinal);
        Assert.Contains("Title _x_", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("&lt;i&gt;", svg, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Labelled))]
    public void Markdown_IsReadWhereItIsAlwaysOn(string source) {
        string svg = Svg(source, "config:\n  markdownAlwaysOn: true\n");
        // A requirement diagram measures its title without the setting.
        Assert.Equal(source.StartsWith("requirement", StringComparison.Ordinal), svg.Contains("_x_", StringComparison.Ordinal));
    }

    /// <summary>
    /// A second line or a subscript leaves the page as high as one line does, as in Mermaid 13, and a drawing with a title is as much
    /// higher than one without; from the third line on the band grows, so that no line runs over the boxes.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\nA --> B", 50)]
    [InlineData("swimlane-beta LR\nsubgraph s\nA --> B\nend", 50)]
    [InlineData("classDiagram\nclass A", 46)]
    [InlineData("stateDiagram-v2\na --> b", 50)]
    [InlineData("erDiagram\nA ||--o{ B : c", 46)]
    [InlineData("requirementDiagram\nelement a {\ntype: b\n}", 46)]
    [InlineData("gitGraph\ncommit", null)]
    [InlineData("C4Context\nPerson(a, \"b\")", 60)]
    public void Page_IsAsHighAsInMermaid13(string source, int? band) {
        int one = Height("Tt");
        Assert.Equal(one, Height("Tt\\nUu"));
        Assert.Equal(one, Height("Tt H<sub>2</sub>O"));
        Assert.True(Height("Tt\\nUu\\nVv\\nWw") > one);
        if (band is { } expected)
            Assert.InRange(one - MermaidDiagram.Arrange(source).GetSize().Height, expected - 1, expected + 1);

        int Height(string title) => MermaidDiagram.Arrange(Source(source, title)).GetSize().Height;
    }

    /// <summary>State and ER diagrams set <c>markdownAlwaysOn</c> themselves, and the author can turn it off.</summary>
    [Theory]
    [InlineData("stateDiagram-v2\na --> b", "state")]
    [InlineData("erDiagram\nA ||--o{ B : c", "er")]
    public void StateAndEntityTitles_AreMarkdown(string source, string section) {
        Assert.DoesNotContain("_x_", Svg(source), StringComparison.Ordinal);
        Assert.Contains("_x_", Svg(source, $"config:\n  {section}:\n    markdownAlwaysOn: false\n"), StringComparison.Ordinal);
    }

    /// <summary>Mermaid 13 draws these titles as text without styles; ours keep the words.</summary>
    [Theory]
    [InlineData("usecase\nactor A")]
    [InlineData("gitGraph\ncommit")]
    [InlineData("json\n{\"a\": 1}")]
    [InlineData("yaml\na: 1")]
    public void PlainTitles_StayPlain(string source) {
        string svg = Svg(source, "config:\n  markdownAlwaysOn: true\n");
        Assert.Contains("Title _x_", svg, StringComparison.Ordinal);
        Assert.Contains("next tag H2O", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void AccessibleTitleAndText_FollowTheLabel() {
        const string on = "config:\n  markdownAlwaysOn: true\n";
        Assert.Contains("<title>Title x\nnext tag H2O</title>", Svg("flowchart LR\nA --> B", on).ReplaceLineEndings("\n"), StringComparison.Ordinal);
        string text = MermaidDiagram.ArrangeText(Source("flowchart LR\nA --> B", Title, on)).ToText();
        Assert.Contains("Title x", text, StringComparison.Ordinal);
        Assert.Contains("next tag H2O", text, StringComparison.Ordinal);
    }

    /// <summary>The body's own title is drawn instead, without the front matter's styles.</summary>
    [Fact]
    public void BodyTitle_IsNotStyledByTheFrontMatters() =>
        Assert.DoesNotContain("italic", Svg("pie title own\n\"a\": 2"), StringComparison.Ordinal);

    [Fact]
    public void EmbeddedDiagram_DrawsItsTitleAsALabel() {
        const string source = "flowchart LR\n  mermaid x {\n    ---\n    title: a <i>tag</i>\n    ---\n    flowchart\n      a --> b\n  }\n";
        Assert.Contains("font-style=\"italic\"", SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source), new RasterOptions()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostileTitle_IsEscapedAndLimited(bool strict) {
        var options = new PixelLayoutOptions { Security = strict ? SecurityProfile.Strict : SecurityProfile.Standard };
        PixelScene scene = MermaidDiagram.Arrange(Source("flowchart LR\nA --> B", "<script>alert(1)</script> <a href='javascript:alert(1)'>go</a> <i onload='x'>y</i>"), options);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("href=\"javascript:", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onload=\"", svg, StringComparison.OrdinalIgnoreCase);

        string nested = string.Concat(Enumerable.Repeat("<i><b><sub>", 1_000)) + "x" + string.Concat(Enumerable.Repeat("</sub></b></i>", 1_000));
        Assert.NotNull(MermaidDiagram.Arrange(Source("flowchart LR\nA --> B", nested), options));
        MermaidDocument tooLong = new MermaidParserContext().ParseReused(Source("flowchart LR\nA --> B", "<i>" + new string('x', 20_000) + "</i>"));
        Assert.Null(OrNull.Arrange(tooLong, options));
        Assert.Contains(tooLong.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
    }

    private static string Source(string source, string title, string config = "") => $"---\ntitle: \"{title}\"\n{config}---\n{source}";

    private static string Svg(string source, string config = "") {
        MermaidDocument document = new MermaidParserContext().ParseReused(Source(source, Title, config));
        PixelScene? scene = OrNull.Arrange(document);
        Assert.True(scene is not null, string.Join(", ", document.Diagnostics.ToArray()));
        return SvgEncoder.EncodeToString(scene, new RasterOptions());
    }
}
