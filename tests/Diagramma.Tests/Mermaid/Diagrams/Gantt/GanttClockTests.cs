using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

/// <summary>
/// The time a drawing reads as now (a Gantt chart's today marker, and the year, month and day a <c>dateFormat</c> leaves out)
/// is the host's on the text path as on the pixel path: TextLayoutOptions.Now and PixelLayoutOptions.Now.
/// </summary>
public sealed class GanttClockTests {
    private const string Marker = "gantt\nTask: 2026-01-01, 10d\n";
    /// <summary>Mermaid's docs (gantt.md#6): a <c>dateFormat</c> with no year, month or day.</summary>
    private const string Yearless = "gantt\n    dateFormat HH:mm\n    axisFormat %H:%M\n    Initial vert : vert, v1, 17:30, 2m\n    Task A : 3m\n    Task B : 8m\n    Final vert : vert, v2, 17:58, 4m\n";
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static string Text(string source, DateTime now) => MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160, Now = now }).ToText(CellCharset.Unicode);

    [Fact]
    public void TodayMarker_TextPathTakesTheHostsTime() {
        DateTime inside = new(2026, 1, 6), outside = new(2026, 2, 1);
        string drawn = Text(Marker, inside);
        string row = Assert.Single(drawn.Split('\n'), static line => line.StartsWith("Today", StringComparison.Ordinal));
        Assert.Contains('│', row);
        Assert.DoesNotContain("Today", Text(Marker, outside), StringComparison.Ordinal);
        Assert.DoesNotContain("Today", Text(Marker + "todayMarker off\n", inside), StringComparison.Ordinal);
        // Every text call takes it.
        Assert.True(MermaidDiagram.TryArrangeText(Marker, out TextScene? parsed, new TextLayoutOptions { Width = 160, Now = inside }));
        Assert.Equal(drawn, parsed.ToText(CellCharset.Unicode));
        Assert.Equal(drawn, MermaidDiagram.ArrangeText(new MermaidParserContext().ParseReused(Marker), new TextLayoutOptions { Width = 160, Now = inside }).ToText(CellCharset.Unicode));
        GanttBuilder builder = MermaidDiagram.Gantt().Task("Task", new DateTime(2026, 1, 1), TimeSpan.FromDays(10));
        Assert.Contains("Today", builder.ToText(160, CellCharset.Unicode, layout: new TextLayoutOptions { Now = inside }), StringComparison.Ordinal);
        Assert.DoesNotContain("Today", builder.ToText(160, CellCharset.Unicode, layout: new TextLayoutOptions { Now = outside }), StringComparison.Ordinal);
        // The marker moves with the time: the middle of the schedule is halfway between its ends.
        int start = Bar(Text(Marker, new DateTime(2026, 1, 1))), middle = Bar(Text(Marker, new DateTime(2026, 1, 6))), end = Bar(Text(Marker, new DateTime(2026, 1, 11)));
        Assert.True(start < middle && middle < end);
        Assert.InRange(middle, ((start + end) / 2) - 1, ((start + end) / 2) + 1);

        static int Bar(string text) {
            return text.Split('\n').Single(static line => line.StartsWith("Today", StringComparison.Ordinal)).IndexOf('│', StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TodayMarker_PixelPathTakesTheHostsTime() {
        Assert.NotNull(Line(Marker, new DateTime(2026, 1, 6)));
        Assert.Null(Line(Marker, new DateTime(2026, 2, 1)));

        static XElement? Line(string source, DateTime now) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Now = now }));
            XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
            return root.Descendants(Svg + "line").SingleOrDefault(static line => (string?)line.Attribute("stroke") == "#ff0000");
        }
    }

    [Fact]
    public void YearlessDateFormat_TextPathTakesTheDayFromTheHostsTime() {
        string january = Text(Yearless, new DateTime(2026, 1, 7));
        Assert.Contains("2026-01-07 17:30 .. 2026-01-07 17:32", january, StringComparison.Ordinal);
        Assert.Contains("2026-01-07 17:58 .. 2026-01-07 18:02", january, StringComparison.Ordinal);
        string march = Text(Yearless, new DateTime(2025, 3, 4, 9, 0, 0));
        Assert.Contains("2025-03-04 17:30 .. 2025-03-04 17:32", march, StringComparison.Ordinal);
        Assert.DoesNotContain("2026", march, StringComparison.Ordinal);
    }

    [Fact]
    public void YearlessDateFormat_PixelPathTakesTheDayFromTheHostsTime() {
        const string source = "gantt\n    dateFormat HH:mm\n    axisFormat %Y-%m-%d %H:%M\n    Task A : 17:30, 30m\n";
        Assert.Contains("2026-01-07 17:30", Svg(new DateTime(2026, 1, 7)), StringComparison.Ordinal);
        string march = Svg(new DateTime(2025, 3, 4));
        Assert.Contains("2025-03-04 17:30", march, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-", march, StringComparison.Ordinal);

        static string Svg(DateTime now) {
            return SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Now = now }), new RasterOptions());
        }
    }

    /// <summary>
    /// The text-meaning case gantt.md#6 drawn while its schedule is under way: the today row reads "Today" in order, as Mermaid 13
    /// draws it at that time (text-meaning.mjs reports a count's surplus as its letters sorted, so this row read "Tadoy" there).
    /// </summary>
    [Fact]
    public void YearlessDateFormat_UnderWay_DrawsTheTodayRowAsMermaid() {
        string expected = string.Join('\n',
            "                         17:30     17:35     17:40     17:45    17:50     17:55     18:00",
            "                         ┴─────────┴─────────┴─────────┴────────┴─────────┴─────────┴────",
            "Initial vert [vertical]  │ 2026-01-07 17:30 .. 2026-01-07 17:32",
            "Task A                       ██████ 2026-01-07 17:32 .. 2026-01-07 17:35",
            "Task B                             ████████████████ 2026-01-07 17:35 .. 2026-01-07 17:43",
            "Final vert [vertical]                                                           │ 2026-01-07 17:58 .. 2026-01-07 18:02",
            "Today                                                  │");
        Assert.Equal(expected, Text(Yearless, new DateTime(2026, 1, 7, 17, 45, 0)).TrimEnd('\n'));
        Assert.DoesNotContain("Today", Text(Yearless, new DateTime(2026, 1, 7)), StringComparison.Ordinal);
    }
}
