using Diagramma.Layout;
using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

/// <summary>The gantt chart as text: Mermaid 13's drawing (diagram-gantt's ascii.ts), pinned in both charsets.</summary>
public sealed class GanttTextTests {
    private const string Tagged = "gantt\ntitle Plan\ndateFormat YYYY-MM-DD\nsection Build\na :active, a1, 2024-01-01, 3d\nb :done, crit, after a1, 2d\nsection Ship\nc :milestone, m1, 2024-01-10, 0d\nv :vert, v1, 2024-01-05, 0d\nd :crit,milestone,done, 2024-01-02, 1d\n";
    private const string Excluding = "gantt\ndateFormat YYYY-MM-DD HH:mm\nexcludes weekends\nA long task name that leaves no room :a, 2024-01-05 09:30, 3d\nNext :after a, 12h\n";

    [Fact]
    public void Text_WritesTickDatesStatusTagsAndScheduledDates_Unicode() {
        Assert.Equal("""
            Plan
                                           2024-01-01   2024-01-04   2024-01-07   2024-01-10
                                           ┴────────────┴────────────┴────────────┴
            Build
            a [active]                     █████████████ 2024-01-01 .. 2024-01-04
            b [done, critical]                          █████████ 2024-01-04 .. 2024-01-06
            Ship
            c [milestone]                                                         ◆
            2024-01-10
            v [vertical]                                    │ 2024-01-05
            d [done, critical, milestone]         ◆ 2024-01-02 .. 2024-01-03
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Tagged).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_WritesTickDatesStatusTagsAndScheduledDates_Ascii() {
        Assert.Equal("""
            Plan
                                           2024-01-01   2024-01-04   2024-01-07   2024-01-10
                                           +------------+------------+------------+
            Build
            a [active]                     ############# 2024-01-01 .. 2024-01-04
            b [done, critical]                          ######### 2024-01-04 .. 2024-01-06
            Ship
            c [milestone]                                                         *
            2024-01-10
            v [vertical]                                    | 2024-01-05
            d [done, critical, milestone]         * 2024-01-02 .. 2024-01-03
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Tagged).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_WritesTimesOfDayAndExcludedDays_Unicode() {
        Assert.Equal("""
                                                   2024-01-05 2024-01-07  2024-01-09
                                                  ─┴──────────┴───────────┴────────
            A long task name that leaves no room  █████████████████████████████
            2024-01-05 09:30 .. 2024-01-10 09:30
            Next                                                               ███
            2024-01-10 09:30 .. 2024-01-10 21:30
            Excluded                                  ...........
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Excluding).ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Text_WritesTimesOfDayAndExcludedDays_Ascii() {
        Assert.Equal("""
                                                   2024-01-05 2024-01-07  2024-01-09
                                                  -+----------+-----------+--------
            A long task name that leaves no room  #############################
            2024-01-05 09:30 .. 2024-01-10 09:30
            Next                                                               ###
            2024-01-10 09:30 .. 2024-01-10 21:30
            Excluded                                  ...........
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(Excluding).ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_PutsEachBarUnderItsLabel_WhenTheScaleHasNoRoomBesideIt() {
        // Fewer than 14 cells beside the labels: Mermaid stacks the scale under them, from the first column.
        string text = MermaidDiagram.ArrangeText("gantt\ndateFormat YYYY-MM-DD\nA long task name :a, 2024-01-01, 2d\n", new TextLayoutOptions { Width = 24 }).ToText(CellCharset.Unicode);
        string[] rows = text.Split('\n');
        Assert.Equal("A long task name", rows[2]);
        Assert.StartsWith("█", rows[3], StringComparison.Ordinal);
        Assert.Equal("2024-01-01 .. 2024-01-03", rows[4]);
    }

    /// <summary>
    /// Tasks the text refused draw as Mermaid 13's text draws them: a tag after a field is an end that is no duration, so the bar
    /// lasts nothing and takes one cell; an end before its start (<c>until</c> an earlier task) takes one cell from the start; an
    /// unknown <c>after</c> or <c>until</c> id is midnight of now, with a <see cref="DiagnosticCode.GanttUnknownReference"/> warning.
    /// </summary>
    [Fact]
    public void Text_DrawsTasksThatLastNothingEndEarlyOrNameUnknownIds() {
        var now = new DateTime(2026, 1, 7);
        Assert.Equal("""
                   2024-01-01      2024-07-01     2025-01-01      2025-07-01     2026-01-01
                   ┴───────────────┴──────────────┴───────────────┴──────────────┴─
            a      █ 2024-01-01
            b      ███████████████████████████████████████████████████████████████ 2024-01-01 .. 2026-01-07
            Today                                                                 │
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText("gantt\ndateFormat YYYY-MM-DD\na :2024-01-01, crit\nb :until x\n", new TextLayoutOptions { Width = 160, Now = now }).ToText(CellCharset.Unicode));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\na :a1, 2024-01-03, 1d\nb :until a1\nc :after nobody, 1d\n");
        Assert.Equal("""
                       2024-04-01     2024-10-01      2025-04-01      2025-10-01
               ────────┴──────────────┴───────────────┴───────────────┴────────
            a  █ 2024-01-03 .. 2024-01-04
            b  █ 2024-01-04 .. 2024-01-03
            c                                                                 █ 2026-01-07 .. 2026-01-08
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160, Now = now })!.ToText(CellCharset.Unicode));
        Assert.Equal(DiagnosticCode.GanttUnknownReference, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    /// <summary>Every end before the earliest start reverses the time scale: Mermaid 13 writes the span's automatic ticks in reverse.</summary>
    [Fact]
    public void Text_AReversedScheduleTicksItsSpanInReverse() {
        Assert.Equal("""
                  2026-11-20      2026-11-19      2026-11-19     2026-11-19      2026-11-19
                  ┴───────────────┴───────────────┴──────────────┴───────────────┴
            Task  ███████████████████████████████████████████████████████████████ 2026-11-20 .. 2026-11-19
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText("gantt\ndateFormat YYYY-MM-DD\nTask :a, 2026-11-20, 2026-11-19\n", new TextLayoutOptions { Width = 160 }).ToText(CellCharset.Unicode));
    }

    /// <summary>A chart with no tasks has no axis: Mermaid 13 writes its title alone, or the empty string.</summary>
    [Theory]
    [InlineData("gantt\n", "")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nexcludes weekends\nweekday monday\n", "")]
    [InlineData("gantt\ntitle Plan\nsection S\n", "Plan")]
    [InlineData("---\ntitle: Front\n---\ngantt\n", "Front")]
    public void Text_AChartWithNoTasksIsItsTitleAlone(string source, string expected) {
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 });
        Assert.Equal(expected, scene.ToText(CellCharset.Unicode));
        Assert.Equal(expected, scene.ToText(CellCharset.Ascii));
    }

    [Fact]
    public void Text_KeepsTheScheduleAndTheWidthLimit() {
        TextScene scene = MermaidDiagram.ArrangeText(Tagged);
        Assert.Equal(5, scene.Schedule.Length);
        Assert.Equal(new DateTime(2024, 1, 4), scene.Schedule.Span[1].Start);
        Assert.True(scene.Width <= 80);
        // A scheduled date wider than the 240 columns a drawing may take is refused, not drawn wider.
        Assert.False(MermaidDiagram.TryArrangeText("gantt\ndateFormat YYYY-MM-DD\n" + new string('x', 300) + " :a, 2024-01-01, 2d\n", out _));
    }

    [Fact]
    public void Text_DatesFollowTheHostCultureOnly() {
        const string source = "gantt\ndateFormat YYYY-MM-DD HH:mm\naxisFormat %b %d\nA :a, 2024-03-05 09:30, 36h\n";
        string invariant = MermaidDiagram.ArrangeText(source).ToText(CellCharset.Unicode);
        Assert.Contains("Mar 05", invariant, StringComparison.Ordinal);
        Assert.Contains("2024-03-05 09:30 .. 2024-03-06 21:30", invariant, StringComparison.Ordinal);
        CultureInfo before = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal(invariant, MermaidDiagram.ArrangeText(source).ToText(CellCharset.Unicode));
        }
        finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Text_BarsAndMilestonesAreMarksInTheirStatusColour() {
        TextScene scene = MermaidDiagram.ArrangeText("gantt\ndateFormat YYYY-MM-DD\nplain :p, 2024-01-01, 2d\nact :active, 2024-01-03, 2d\nfin :done, 2024-01-05, 2d\nhot :crit, 2024-01-07, 2d\nboth :done, crit, 2024-01-09, 2d\nend :crit, milestone, 2024-01-11, 0d\n");
        string[] rows = scene.ToText().Split('\n');
        int text = scene.CellStyle(0, 2, TextStyle.Plain).Foreground.Rgb;
        // Plain, active, done, critical; done wins over critical as in the chart's pixels; a milestone takes its tags' colour.
        ReadOnlySpan<int> expected = [Palette.ChartColors[0], Palette.ChartColors[1], Palette.ChartColors[4], Palette.ChartColors[2], Palette.ChartColors[4], Palette.ChartColors[2]];
        int task = 0;
        for (int y = 2; y < rows.Length; y++) {
            int marks = 0;
            for (int x = 0; x < rows[y].Length; x++) {
                if (rows[y][x] is '█' or '◆') {
                    Assert.Equal(expected[task], scene.CellStyle(x, y, TextStyle.Plain).Foreground.Rgb);
                    marks++;
                }
                else if (char.IsAsciiLetterOrDigit(rows[y][x])) {
                    Assert.Equal(text, scene.CellStyle(x, y, TextStyle.Plain).Foreground.Rgb);
                }
            }
            // A row with no mark is a task's dates, written below it for want of room.
            if (marks > 0)
                Assert.NotEqual(text, expected[task++]);
        }
        Assert.Equal(expected.Length, task);
        Assert.Contains('◆', scene.ToText());
    }
}
