using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Git;

/// <summary>The git graph as text: Mermaid 13's drawing (diagram-gitgraph's ascii.ts and ascii/rails.ts), pinned in both charsets.</summary>
public sealed class GitTextTests {
    private const string Markers = "gitGraph\n  commit id: \"root\" tag: \"v1\"\n  branch feature\n  commit id: \"work\" type: HIGHLIGHT\n  checkout main\n  cherry-pick id: \"work\" tag: \"picked\"\n  commit id: \"undo\" type: REVERSE\n  merge feature id: \"release\" tag: \"v2\"\n";
    private const string Down = "---\ntitle: History\n---\ngitGraph TB:\n  commit\n  branch develop order: 2\n  branch \"hot\\nfix\"\n  commit tag: \"\"\n  checkout main\n  commit\n  merge \"hot\\nfix\" type: REVERSE\n";
    private const string Up = "gitGraph BT:\n  title Upwards\n  commit id: \"a\"\n  branch dev\n  commit id: \"b\"\n  checkout main\n  commit id: \"c\"\n  merge dev\n";
    private const string Branches = "gitGraph\n  branch dev\n";
    private const string Lane = "gitGraph TB:\n  accTitle: History\n";
    private const string Repeated = "gitGraph\ncommit id: \"same\"\ncommit id: \"same\"\n";
    private const string TwoLines = "gitGraph\n  commit\n  branch \"two\\nlines\"\n  commit\n  branch c\n  commit\n";
    private const string Picks = "gitGraph\ncommit id: \"root\"\nbranch develop\ncommit id: \"work\"\ncheckout main\nmerge develop id: \"merged\"\nbranch release\ncherry-pick id: \"work\"\ncheckout develop\ncherry-pick id: \"merged\" parent: \"root\"";

    [Fact]
    public void Text_NumbersTheCommitsAndKeysTheirIds_Unicode() {
        Assert.Equal("""
                      1  2  3  4  5

            main      ●┐   ┌★──○─┬◎
                       │   │     │
            feature    │┌◆┐│     │
                       ││ ││     │
                       ├┘ ││     │
                       └──╪┤     │
                          ├┘     │
                          └──────┘

            1  root [v1]
            2  work
            3  2-daa66d1 [picked]  pick work onto root
            4  undo
            5  release [v2]  merge undo + work
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Markers).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_NumbersTheCommitsAndKeysTheirIds_Ascii() {
        Assert.Equal("""
                      1  2  3  4  5

            main      o+   +P--O-+M
                       |   |     |
            feature    |+*+|     |
                       || ||     |
                       ++ ||     |
                       +--#+     |
                          ++     |
                          +------+

            1  root [v1]
            2  work
            3  2-daa66d1 [picked]  pick work onto root
            4  undo
            5  release [v2]  merge undo + work
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Markers).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_RunningDownKeysTheLanesUnderTheFrontMatterTitle_Unicode() {
        Assert.Equal("""
                             History
               1 2 3



            1  ●
               └─────┬┐
                 ┌───┘│
            2    ●    │
                 └────╪┐
               ┌──────┘│
            3  ●       │
               │       │
               ├───────┘
            4  ○

            Lane 1  main
            Lane 2  hot
            fix
            Lane 3  develop
            1  0-9e3779b
            2  1-3c6ef36 []
            3  2-daa66d1
            4  3-78dde6c  merge 2-daa66d1 + 1-3c6ef36
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Down).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_RunningDownKeysTheLanesUnderTheFrontMatterTitle_Ascii() {
        Assert.Equal("""
                             History
               1 2 3



            1  o
               +-----++
                 +---+|
            2    o    |
                 +----#+
               +------+|
            3  o       |
               |       |
               +-------+
            4  O

            Lane 1  main
            Lane 2  hot
            fix
            Lane 3  develop
            1  0-9e3779b
            2  1-3c6ef36 []
            3  2-daa66d1
            4  3-78dde6c  merge 2-daa66d1 + 1-3c6ef36
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Down).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_RunningUpPutsTheFirstCommitLast_Unicode() {
        Assert.Equal("""
                     Upwards
               1 2



            4  ◎
               ├─────┐
               │     │
            3  ●     │
               └────┐│
                 ┌──╪┘
            2    ●  │
                 └─┐│
               ┌───┴┘
            1  ●

            Lane 1  main
            Lane 2  dev
            1  a
            2  b
            3  c
            4  3-78dde6c  merge c + b
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Up).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_RunningUpPutsTheFirstCommitLast_Ascii() {
        Assert.Equal("""
                     Upwards
               1 2



            4  M
               +-----+
               |     |
            3  o     |
               +----+|
                 +--#+
            2    o  |
                 +-+|
               +---++
            1  o

            Lane 1  main
            Lane 2  dev
            1  a
            2  b
            3  c
            4  3-78dde6c  merge c + b
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Up).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_WithNoCommitNamesTheBranches_Unicode() {
        Assert.Equal("""
            main

            dev
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Branches).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_WithNoCommitNamesTheBranches_Ascii() {
        Assert.Equal("""
            main

            dev
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Branches).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_WithNoCommitRunningDownNumbersTheLane_Unicode() {
        Assert.Equal("""
               1

            Lane 1  main
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Lane).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_WithNoCommitRunningDownNumbersTheLane_Ascii() {
        Assert.Equal("""
               1

            Lane 1  main
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Lane).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_DrawsTheLatestCommitOfARepeatedId_Unicode() {
        Assert.Equal("""
                   1

            main   ●

            1  same
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Repeated).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_DrawsTheLatestCommitOfARepeatedId_Ascii() {
        Assert.Equal("""
                   1

            main   o

            1  same
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Repeated).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_GivesANameOfTwoLinesTwoRows_Unicode() {
        Assert.Equal("""
                    1  2  3

            main    ●┐
                     │
            two      │┌●┐
            lines    ││ │
                     ││ │
            c        ││ │┌●
                     ││ ││
                     └┘ ││
                        └┘

            1  0-9e3779b
            2  1-3c6ef36
            3  2-daa66d1
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(TwoLines).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_GivesANameOfTwoLinesTwoRows_Ascii() {
        Assert.Equal("""
                    1  2  3

            main    o+
                     |
            two      |+o+
            lines    || |
                     || |
            c        || |+o
                     || ||
                     ++ ||
                        ++

            1  0-9e3779b
            2  1-3c6ef36
            3  2-daa66d1
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(TwoLines).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_NamesWhatACherryPickTook_Unicode() {
        Assert.Equal("""
                      1  2  3  4  5

            main      ●┐   ┌◎┐
                       │   │ │
            develop    │┌●┐│ │   ┌★
                       ││ ││ │   │
            release    ││ ││ │┌★ │
                       ││ ││ ││  │
                       ├┘ ││ ├┤  │
                       └──╪┤ ││  │
                          ├┘ ││  │
                          ├──╪┘  │
                          └──╪───┤
                             └───┘

            1  root
            2  work
            3  merged  merge root + work
            4  3-78dde6c [cherry-pick:work]  pick work onto merged
            5  4-1715607 [cherry-pick:merged|parent:root]  pick merged onto work
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Picks).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_NamesWhatACherryPickTook_Ascii() {
        Assert.Equal("""
                      1  2  3  4  5

            main      o+   +M+
                       |   | |
            develop    |+o+| |   +P
                       || || |   |
            release    || || |+P |
                       || || ||  |
                       ++ || ++  |
                       +--#+ ||  |
                          ++ ||  |
                          +--#+  |
                          +--#---+
                             +---+

            1  root
            2  work
            3  merged  merge root + work
            4  3-78dde6c [cherry-pick:work]  pick work onto merged
            5  4-1715607 [cherry-pick:merged|parent:root]  pick merged onto work
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Picks).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_KeepsEachBranchsColourOnItsNameAndItsCommits() {
        TextScene scene = MermaidDiagram.ArrangeText(Markers);
        string[] rows = scene.ToText().Split('\n');
        int plain = scene.CellStyle(0, 0, TextStyle.Plain).Foreground.Rgb, main = Palette.ChartColors[0], feature = Palette.ChartColors[1];
        Assert.NotEqual(plain, main);
        Assert.NotEqual(main, feature);
        // The names, and each commit's mark: ● ★ ○ ◎ on main, ◆ on feature. The numbers, the rails and the key stay plain.
        Assert.Equal(main, scene.CellStyle(0, 2, TextStyle.Plain).Foreground.Rgb);
        Assert.Equal(feature, scene.CellStyle(0, 4, TextStyle.Plain).Foreground.Rgb);
        foreach (char mark in "●★○◎")
            Assert.Equal(main, scene.CellStyle(rows[2].IndexOf(mark), 2, TextStyle.Plain).Foreground.Rgb);
        Assert.Equal(feature, scene.CellStyle(rows[4].IndexOf('◆'), 4, TextStyle.Plain).Foreground.Rgb);
        Assert.Equal(plain, scene.CellStyle(rows[0].IndexOf('3'), 0, TextStyle.Plain).Foreground.Rgb);
        Assert.Equal(plain, scene.CellStyle(rows[2].IndexOf('┐'), 2, TextStyle.Plain).Foreground.Rgb);
        Assert.Equal(plain, scene.CellStyle(0, 11, TextStyle.Plain).Foreground.Rgb);
    }

    [Fact]
    public void Text_OrdersTheLanesAsMermaidDoes() {
        // A branch without `order:` has order 0: before every ordered one, in the order they were made.
        string text = MermaidDiagram.ArrangeText("gitGraph\ncommit\nbranch test1 order: 1\nbranch test2\nbranch test3\n").ToText(CellCharset.Unicode);
        Assert.Equal(["main", "test2", "test3", "test1"], text.Split('\n')[2..9].Where(row => row.Length > 0).Select(row => row.Split(' ')[0]));
    }

    [Fact]
    public void Text_DrawsAMergeAsItsWrittenType() {
        string text = MermaidDiagram.ArrangeText("gitGraph\ncommit\nbranch dev\ncommit\ncheckout main\ncommit\nmerge dev type: HIGHLIGHT\n").ToText(CellCharset.Unicode);
        Assert.Contains('◆', text);
        Assert.DoesNotContain('◎', text);
    }

    [Fact]
    public void Text_WiderThanAskedWarnsAndStopsAtTheLimit() {
        string commits = string.Concat(Enumerable.Repeat("commit\n", 30));
        Assert.True(MermaidDiagram.TryArrangeText("gitGraph\n" + commits, out TextScene? wide, new TextLayoutOptions { Width = 40 }));
        Assert.Equal(7 + (29 * 3) + 2, wide!.Width);
        // 80 commits are 247 columns: past the 240 the cell path draws.
        Assert.False(MermaidDiagram.TryArrangeText("gitGraph\n" + string.Concat(Enumerable.Repeat("commit\n", 80)), out _, new TextLayoutOptions { Width = 240 }));
    }

    [Fact]
    public void Text_RasterDrawsEachMarkInItsBranchsColour() {
        TextScene scene = MermaidDiagram.ArrangeText(Markers);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        foreach (int color in (int[])[Palette.ChartColors[0], Palette.ChartColors[1]]) {
            bool found = false;
            for (int at = 0; at < pixels.Length && !found; at += 4)
                found = pixels[at] == (byte)(color >> 16) && pixels[at + 1] == (byte)(color >> 8) && pixels[at + 2] == (byte)color;
            Assert.True(found);
        }
    }

    /// <summary>
    /// The rails reach the marks in the cell rasters: a commit's mark is a label, so the rail glyph beside it was stroked from its
    /// own centre and stopped half a cell short of the mark. Every arm that points at a mark is now stroked into the mark's cell.
    /// </summary>
    [Fact]
    public void Text_RailsRunIntoTheirMarksInTheStrokes() {
        TextScene scene = MermaidDiagram.ArrangeText("gitGraph\n  commit\n  branch dev\n  commit\n  checkout main\n  commit\n  merge dev\n");
        string[] rows = scene.ToText().Split('\n');
        SceneStroke[] strokes = scene.Strokes.ToArray();
        int joined = 0;
        foreach (SceneLabel label in scene.Labels.Span) {
            if (label.Text is not ("●" or "◎"))
                continue;
            (int x, int y) = (label.X, label.Y);
            foreach ((int dx, int dy, string glyphs) in (ReadOnlySpan<(int, int, string)>)[(-1, 0, "─┌└├┬┴┼"), (1, 0, "─┐┘┤┬┴┼"), (0, -1, "│┌┐├┤┬┼"), (0, 1, "│└┘├┤┴┼")]) {
                int nx = x + dx, ny = y + dy;
                if (ny < 0 || ny >= rows.Length || nx < 0 || nx >= rows[ny].Length || !glyphs.Contains(rows[ny][nx], StringComparison.Ordinal))
                    continue;
                Assert.Contains(strokes, stroke => (stroke.X1, stroke.Y1, stroke.X2, stroke.Y2) == (Math.Min(x, nx), Math.Min(y, ny), Math.Max(x, nx), Math.Max(y, ny)));
                joined++;
            }
        }
        Assert.Equal(6, joined);
    }
}
