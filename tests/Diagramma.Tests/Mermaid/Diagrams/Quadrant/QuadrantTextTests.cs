using Diagramma.Layout;
using System.Xml.Linq;
using Diagramma.Imaging;
using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Quadrant;

/// <summary>The quadrant chart as text: Mermaid 13's drawing (diagram-quadrant's ascii.ts), pinned in both charsets.</summary>
public sealed class QuadrantTextTests {
    private const string Campaigns = "quadrantChart\ntitle Reach and engagement of campaigns\nx-axis Low Reach --> High Reach\ny-axis Low Engagement --> High Engagement\nquadrant-1 We should expand\nquadrant-2 Need to promote\nquadrant-3 Re-evaluate\nquadrant-4 May be improved\nCampaign A: [0.3, 0.6]\nCampaign B: [0.45, 0.23]\nCampaign C: [0.57, 0.69]\nCampaign D: [0.78, 0.34]\nCampaign E: [0.40, 0.34]\nCampaign F: [0.35, 0.78]\n";
    private const string Edges = "quadrantChart\nx-axis A --> B\nx-axis C -->\ny-axis D -->\nA: [0, 1]\nB: [1, 0]\nC: [0.000, 0.999]\nName: [0.5, 0.6]\na_b-c: [0.4, 0.5]\nquadrant-1 \"a: b<br>c\"\nquadrant-2 A quadrant name that is wider than its box\n";

    [Fact]
    public void Text_NamesTheQuadrantsAndNumbersThePoints_Unicode() {
        Assert.Equal("""
            Reach and engagement of campaigns
            High Engagement
            ┌────────────────┬────────────────┐
            │Need to promote │We should expand│
            │                │                │
            │           6    │                │
            │         1      │  3             │
            │                │                │
            ├────────────────┼────────────────┤
            │Re-evaluate     │May be improved │
            │                │                │
            │            5   │        4       │
            │              2 │                │
            │                │                │
            └────────────────┴────────────────┘
            Low Engagement
            Low Reach                High Reach

            1  Campaign A (0.3, 0.6)
            2  Campaign B (0.45, 0.23)
            3  Campaign C (0.57, 0.69)
            4  Campaign D (0.78, 0.34)
            5  Campaign E (0.40, 0.34)
            6  Campaign F (0.35, 0.78)
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Campaigns).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_NamesTheQuadrantsAndNumbersThePoints_Ascii() {
        Assert.Equal("""
            Reach and engagement of campaigns
            High Engagement
            +----------------+----------------+
            |Need to promote |We should expand|
            |                |                |
            |           6    |                |
            |         1      |  3             |
            |                |                |
            +----------------+----------------+
            |Re-evaluate     |May be improved |
            |                |                |
            |            5   |        4       |
            |              2 |                |
            |                |                |
            +----------------+----------------+
            Low Engagement
            Low Reach                High Reach

            1  Campaign A (0.3, 0.6)
            2  Campaign B (0.45, 0.23)
            3  Campaign C (0.57, 0.69)
            4  Campaign D (0.78, 0.34)
            5  Campaign E (0.40, 0.34)
            6  Campaign F (0.35, 0.78)
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Campaigns).ToText(CellCharset.Ascii));
    }

    /// <summary>Unnamed quadrants are Q1–Q4, a name wider than its box goes below, points of one cell share a number, a point on a boundary sits on the rule, and an arrow with nothing after it is drawn on the start label.</summary>
    [Fact]
    public void Text_WritesFallbackNamesSharedCellsAndArrows_Unicode() {
        Assert.Equal("""
            ┌─────────────────┬─────────────────┐
            │Q2               │a: b c           │
            │1                │                 │
            │                 │                 │
            │                 3                 │
            │                 │                 │
            ├─────────────4───┼─────────────────┤
            │Q3               │Q4               │
            │                 │                 │
            │                 │                 │
            │                 │                 │
            │                 │                2│
            └─────────────────┴─────────────────┘
            D ⟶
            C ⟶                                 B
            Q2  A quadrant name that is wider than its box

            1  A (0, 1) / C (0.000, 0.999)
            2  B (1, 0)
            3  Name (0.5, 0.6)
            4  a_b-c (0.4, 0.5)
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Edges, new TextLayoutOptions { Width = 38 }).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_WritesFallbackNamesSharedCellsAndArrows_Ascii() {
        Assert.Equal("""
            +-----------------+-----------------+
            |Q2               |a: b c           |
            |1                |                 |
            |                 |                 |
            |                 3                 |
            |                 |                 |
            +-------------4---+-----------------+
            |Q3               |Q4               |
            |                 |                 |
            |                 |                 |
            |                 |                 |
            |                 |                2|
            +-----------------+-----------------+
            D -->
            C -->                               B
            Q2  A quadrant name that is wider than its box

            1  A (0, 1) / C (0.000, 0.999)
            2  B (1, 0)
            3  Name (0.5, 0.6)
            4  a_b-c (0.4, 0.5)
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Edges, new TextLayoutOptions { Width = 38 }).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_KeepsEachPointsColourOnItsNumber() {
        TextScene scene = MermaidDiagram.ArrangeText(Campaigns);
        string[] rows = scene.ToText().Split('\n');
        int plain = scene.CellStyle(0, 0, TextStyle.Plain).Foreground.Rgb;
        for (int point = 0; point < 6; point++) {
            char key = (char)('1' + point);
            int expected = Palette.ChartColors[point];
            Assert.NotEqual(plain, expected);
            // In the key, and in the frame (rows 3 to 13).
            Assert.Equal(key, rows[18 + point][0]);
            Assert.Equal(expected, scene.CellStyle(0, 18 + point, TextStyle.Plain).Foreground.Rgb);
            Assert.Equal(plain, scene.CellStyle(3, 18 + point, TextStyle.Plain).Foreground.Rgb);
            int found = 0;
            for (int y = 3; y < 14; y++) {
                if (rows[y].IndexOf(key) is >= 0 and int x) {
                    Assert.Equal(expected, scene.CellStyle(x, y, TextStyle.Plain).Foreground.Rgb);
                    found++;
                }
            }
            Assert.Equal(1, found);
        }
    }

    /// <summary>
    /// Styled and classed points draw as Mermaid 13's text draws them (ascii.ts): the number and key take the point's color, and
    /// the radius and stroke, which text cannot draw, warn once.
    /// </summary>
    [Fact]
    public void Text_StyledAndClassedPoints_AreDrawn() {
        const string source = "quadrantChart\ntitle T\nclassDef big color: #ff0000, radius: 10\nA:::big: [0.3, 0.6]\nB: [0.7, 0.2] radius: 5, color: #00ff00\nC: [0.1, 0.1]\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Assert.Equal("""
            T
            ┌──────────────┬──────────────┐
            │Q2            │Q1            │
            │              │              │
            │              │              │
            │        1     │              │
            │              │              │
            ├──────────────┼──────────────┤
            │Q3            │Q4            │
            │              │              │
            │              │              │
            │   3          │     2        │
            │              │              │
            └──────────────┴──────────────┘

            1  A (0.3, 0.6)
            2  B (0.7, 0.2)
            3  C (0.1, 0.1)
            """.ReplaceLineEndings("\n"), scene.ToText(CellCharset.Unicode));
        Assert.Equal(0xff0000, scene.CellStyle(0, 15, TextStyle.Plain).Foreground.Rgb);
        Assert.Equal(0x00ff00, scene.CellStyle(0, 16, TextStyle.Plain).Foreground.Rgb);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AsciiDropped);
        Assert.Equal("Text output has no support for some visual styling; dropped.", warning.Message);
    }

    [Fact]
    public void Text_FrameIsStrokedThroughItsCornersAndCrossings() {
        // The rasters draw the frame from strokes: each rule and each post is one stroke, end to end.
        TextScene scene = MermaidDiagram.ArrangeText("quadrantChart\nP: [0.2, 0.2]\n");
        SceneStroke[] strokes = scene.Strokes.ToArray();
        foreach (int y in (ReadOnlySpan<int>)[0, 6, 12])
            Assert.Contains(strokes, stroke => stroke.X1 == 0 && stroke.Y1 == y && stroke.X2 == 30 && stroke.Y2 == y);
        foreach (int x in (ReadOnlySpan<int>)[0, 15, 30])
            Assert.Contains(strokes, stroke => stroke.X1 == x && stroke.Y1 == 0 && stroke.X2 == x && stroke.Y2 == 12);
    }

    [Fact]
    public void Text_UsesTheFrontMatterTitleAndTheWidthLimit() {
        string text = MermaidDiagram.ArrangeText("---\ntitle: From the front matter\n---\nquadrantChart\nP: [0.2, 0.2]\n").ToText(CellCharset.Unicode);
        Assert.StartsWith("From the front matter\n┌", text, StringComparison.Ordinal);
        // A point name wider than the 240 columns a drawing may take is refused, not drawn wider.
        Assert.False(MermaidDiagram.TryArrangeText("quadrantChart\n" + new string('x', 300) + ": [0.2, 0.2]\n", out _));
    }

    [Fact]
    public void Text_CoordinatesFollowTheHostCultureOnly() {
        const string source = "quadrantChart\nP: [0.25, 0.750]\n";
        string invariant = MermaidDiagram.ArrangeText(source).ToText(CellCharset.Unicode);
        Assert.Contains("1  P (0.25, 0.750)", invariant, StringComparison.Ordinal);
        CultureInfo before = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal(invariant, MermaidDiagram.ArrangeText(source).ToText(CellCharset.Unicode));
        }
        finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>
    /// Many points at one place draw, as in Mermaid 13: their key goes on under its line past the cell path's 240 columns, where
    /// Mermaid writes one long line, and the drawing was refused with DrawingTooLarge.
    /// </summary>
    [Theory]
    [InlineData(60)]
    [InlineData(1_000)]
    public void ManyPointsAtOnePlace_AreDrawn(int count) {
        string source = "quadrantChart\n" + string.Join('\n', Enumerable.Range(0, count).Select(i => "  P" + i.ToString(CultureInfo.InvariantCulture) + ": [0.5, 0.5]"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document));
        Assert.False(document.HasErrors);
        Assert.True(scene.Width <= 240);
        string text = scene.ToText(CellCharset.Unicode);
        Assert.All(Enumerable.Range(0, count), i => Assert.Contains("P" + i.ToString(CultureInfo.InvariantCulture) + " (0.5, 0.5)", text, StringComparison.Ordinal));
    }

    /// <summary>A word wider than its quadrant breaks, as in 13.0.0, and so does not run over the next quadrant's label.</summary>
    [Fact]
    public void WordWiderThanItsQuadrant_Breaks() {
        XElement svg = XDocument.Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange("quadrantChart\nquadrant-1 API gateway\nquadrant-2 Averyveryverylongwordwithoutanyplacetobreakitanywhere\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        Assert.Equal("0 0 500 500", (string?)svg.Attribute("viewBox"));
        Assert.Equal(["Averyveryverylongwordwithout", "anyplacetobreakitanywhere"],
            svg.Descendants().Where(static element => element.Name.LocalName == "text" && element.Value != "API gateway").Select(static element => element.Value));
    }
}
