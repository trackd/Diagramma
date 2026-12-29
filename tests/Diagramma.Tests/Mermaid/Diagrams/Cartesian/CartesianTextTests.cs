using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

/// <summary>The XY chart as text: Mermaid 13's drawing (diagram-xychart's ascii.ts), pinned in both charsets.</summary>
public sealed class CartesianTextTests {
    private const string Sales = "xychart-beta\ntitle \"Sales\"\nx-axis [jan, feb, mar]\ny-axis \"Revenue\" 0 --> 100\nbar [30, 60, 90]\nline \"Target\" [40, 60, 80]\n";
    private const string Crossing = "xychart-beta horizontal\nx-axis \"Step\" 1 --> 3\ny-axis \"Load\" -1 --> 1\nline \"a\" [-1 \"low\", 0.5, 1 \"high\"]\nline \"a\" [1, 0.5, -1]\nbar [0.5, -0.5, 1]\n";

    [Fact]
    public void Text_WritesTicksMarksLegendAndOverlapNotes_Unicode() {
        Assert.Equal("""
            Sales
            Revenue
            100 │
            90  │                                                           █
            80  │                                                    ·······×
            70  │                                      ··············       █
            60  │                       ·······×·······                     █
            50  │        ···············       █                            █
            40  │●·······                      █                            █
            30  │█                             █                            █
            20  │█                             █                            █
            10  │█                             █                            █
            0   │█                             █                            █
                └────────────────────────────────────────────────────────────
                 jan                           feb                          mar

            █ bar 1
            ● Target
            × [31,5]  bar 1 (feb, 60) / Target (feb, 60)
            × [60,3]  bar 1 (mar, 90) / Target (mar, 80)
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Sales).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_WritesTicksMarksLegendAndOverlapNotes_Ascii() {
        Assert.Equal("""
            Sales
            Revenue
            100 |
            90  |                                                           #
            80  |                                                    .......X
            70  |                                      ..............       #
            60  |                       .......X.......                     #
            50  |        ...............       #                            #
            40  |o.......                      #                            #
            30  |#                             #                            #
            20  |#                             #                            #
            10  |#                             #                            #
            0   |#                             #                            #
                +------------------------------------------------------------
                 jan                           feb                          mar

            # bar 1
            o Target
            X [31,5]  bar 1 (feb, 60) / Target (feb, 60)
            X [60,3]  bar 1 (mar, 90) / Target (mar, 80)
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Sales).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_Horizontal_NumbersRepeatedNamesAndListsPointLabels() {
        string[] rows = MermaidDiagram.ArrangeText(Crossing).ToText(CellCharset.Unicode).Split('\n');
        Assert.Equal("Step", rows[0]);
        Assert.Equal("3   │◆····                         ████████████████████████████××", rows[1]);
        Assert.Equal("     -1    -0.8  -0.6  -0.4  -0.2  0    0.2   0.4   0.6   0.8   1", rows[13]);
        Assert.Equal("     Load", rows[14]);
        Assert.Equal(["● a [1]", "  1: low", "  3: high", "◆ a [2]", "█ bar 1"], rows[16..21]);
        Assert.Equal("× [45,6]  a [1] (2, 0.5) / a [2] (2, 0.5)", rows[25]);
        Assert.Equal("X [60,1]  a [1] (3, 1) / bar 1 (3, 1)", MermaidDiagram.ArrangeText(Crossing).ToText(CellCharset.Ascii).Split('\n')[^1]);
    }

    [Fact]
    public void Text_KeepsEachSeriesColourOnItsMarks() {
        TextScene scene = MermaidDiagram.ArrangeText(Sales)!;
        string[] rows = scene.ToText().Split('\n');
        int plain = scene.CellStyle(0, 0, TextStyle.Plain).Foreground.Rgb, bar = Palette.ChartColors[0], line = Palette.ChartColors[1];
        Assert.NotEqual(bar, line);
        Assert.NotEqual(plain, bar);
        Assert.NotEqual(plain, line);
        // Every mark of the plot and of the legend is in its series' colour; the cell where both meet, the axes and the text are nobody's.
        int bars = 0, points = 0, strokes = 0, shared = 0;
        for (int y = 0; y < rows.Length; y++) {
            for (int x = 0; x < rows[y].Length; x++) {
                int foreground = scene.CellStyle(x, y, TextStyle.Plain).Foreground.Rgb;
                switch (rows[y][x]) {
                    case '█':
                        Assert.Equal(bar, foreground);
                        bars++;
                        break;
                    case '●':
                        Assert.Equal(line, foreground);
                        points++;
                        break;
                    case '·':
                        Assert.Equal(line, foreground);
                        strokes++;
                        break;
                    case '×':
                        Assert.Equal(plain, foreground);
                        shared++;
                        break;
                    default:
                        Assert.Equal(plain, foreground);
                        break;
                }
            }
        }
        // 19 bar cells and the legend's; the line's first point and the legend's; two shared cells in the plot and their two notes.
        Assert.Equal((20, 2, 57, 4), (bars, points, strokes, shared));
        // The colours are the scene's: the styled ANSI text writes them, and the plain text is unchanged by them.
        Assert.Contains(scene.Labels.ToArray(), static label => label.Text.StartsWith('●') && label.Style.Color.Rgb == Palette.ChartColors[1]);
        Assert.Contains(scene.Labels.ToArray(), static label => label.Text == "█" && label.Style.Color.Rgb == Palette.ChartColors[0]);
    }
}
