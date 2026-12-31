using static Diagramma.Rendering.Palette;

namespace Diagramma.Mermaid.Diagrams.Gantt;

/// <summary>
/// The gantt chart as text, as Mermaid 13 writes it (diagram-gantt's ascii.ts): the axis with its tick dates over a rule, then a
/// row per task under its section name: the label with its status tags in brackets, the bar on the time scale and the
/// scheduled start and end beside it. Excluded days and today each get a row below.
/// </summary>
internal static partial class GanttLayout {
    /// <summary>The widest time scale, in cells.</summary>
    private const int ScaleCells = 64;
    /// <summary>The scale needs this many cells beside the labels; with fewer, each bar goes under its label.</summary>
    private const int BesideCells = 14;

    /// <summary>The bracketed tags of each tag set, written once.</summary>
    private static readonly string?[] s_status = new string?[32];

    /// <summary>Mermaid's <c>status</c>: <c> [done, active, critical, milestone, vertical]</c>, the tags a task has, in that order.</summary>
    private static string Status(GanttTags tags) {
        int index = (int)tags & 31;
        if (index == 0)
            return string.Empty;
        if (s_status[index] is { } known)
            return known;
        var builder = new StringBuilder(" [");
        ReadOnlySpan<string> names = ["done", "active", "critical", "milestone", "vertical"];
        for (int bit = 0; bit < names.Length; bit++) {
            if ((index & (1 << bit)) == 0)
                continue;
            if (builder.Length > 2)
                builder.Append(", ");
            builder.Append(names[bit]);
        }
        return s_status[index] = builder.Append(']').ToString();
    }

    /// <summary>
    /// A bar's or a milestone's colour by its status, as the chart's pixels choose it (active, then done, then critical): the
    /// text is Mermaid's, the colour is what a terminal and the cell rasters add.
    /// </summary>
    private static TextColor StatusColor(GanttTags tags) => TextColor.Of(
        (tags & GanttTags.Active) != 0 ? ChartColors[1] : (tags & GanttTags.Done) != 0 ? ChartColors[4] : (tags & GanttTags.Critical) != 0 ? ChartColors[2] : ChartColors[0]);

    /// <summary>Mermaid's <c>scheduledTime</c>: the date, and the time of day only as far as it was used.</summary>
    private static string Scheduled(DateTime time, CultureInfo? culture) =>
        GanttFormats.Axis(time, time.Millisecond != 0 ? "%Y-%m-%d %H:%M:%S.%L" : time.Second != 0 ? "%Y-%m-%d %H:%M:%S"
            : time.Minute != 0 || time.Hour != 0 ? "%Y-%m-%d %H:%M" : "%Y-%m-%d", culture);

    private static bool Draw(MermaidDocument document, List<Task> tasks, string? title, string axisFormat, AxisSettings axis, int width, DateTime minimum, DateTime maximum, DateTime now, CultureInfo? culture, out TextScene? scene) {
        TextDrops.Accessibility(document);
        bool today = axis.Today && now >= minimum && now <= maximum;
        long span = (maximum - minimum).Ticks;
        bool excludes = axis.Excluded.Count > 0 && span > 0;
        // Each task's tags and dates as written, and the label column they need.
        string[] status = new string[tasks.Count], dates = new string[tasks.Count];
        int labelWidth = today ? 5 : 0;
        for (int i = 0; i < tasks.Count; i++) {
            Task task = tasks[i];
            status[i] = Status(task.Tags);
            string begin = Scheduled(task.ScheduledStart, culture);
            dates[i] = task.ScheduledEnd == task.ScheduledStart ? begin : string.Concat(begin, " .. ", Scheduled(task.ScheduledEnd, culture));
            labelWidth = Math.Max(labelWidth, Widest(task.Label) + status[i].Length);
        }
        if (excludes)
            labelWidth = Math.Max(labelWidth, 8);
        // Mermaid's ticks, or the two ends of the schedule when it has none.
        var times = new List<DateTime>();
        if (maximum < minimum) {
            // Every end before the earliest start: Mermaid's automatic ticks of the span, in reverse (a tick interval asks for
            // more ticks than any limit then).
            TimeTicks.Auto(times, maximum, minimum, TimeTicks.AutoCount);
            times.Reverse();
        }
        else {
            TimeTicks.Add(times, minimum, maximum, axis.Every, (TimeTicks.Unit)axis.Unit, axis.WeekStart);
        }

        int tickWidth = 1;
        string[] ticks = new string[times.Count];
        for (int i = 0; i < ticks.Length; i++) {
            ticks[i] = GanttFormats.Axis(times[i], axisFormat, culture);
            tickWidth = Math.Max(tickWidth, TerminalCells.Measure(ticks[i]));
        }
        if (times.Count == 0) {
            times.Add(minimum);
            if (maximum != minimum)
                times.Add(maximum);
            ticks = new string[times.Count];
            for (int i = 0; i < ticks.Length; i++)
                ticks[i] = GanttFormats.Axis(times[i], "%Y-%m-%d", culture);
        }
        bool stacked = width - labelWidth < BesideCells;
        int left = stacked ? 0 : labelWidth + 2;
        int scale = Math.Max(2, Math.Min(ScaleCells, width - left - tickWidth + 1));
        string ascii = Sketch(true).Write();
        if (!Sketch(false).Arrange(document, ascii, out scene))
            return false;
        var schedule = new ScheduleTask[tasks.Count];
        for (int i = 0; i < schedule.Length; i++)
            schedule[i] = new(tasks[i].Id, tasks[i].Label, tasks[i].Section, tasks[i].Start, tasks[i].End, tasks[i].Status);
        scene = scene!.WithSchedule(schedule);
        return true;

        // Mermaid's scale.column: the cell of a time, the ends of the schedule at the ends of the scale.
        int Column(DateTime time) {
            return left + Cell(span == 0 ? 0.5 : Math.Clamp((time - minimum).Ticks / (double)span, 0, 1));
        }

        // JavaScript's Math.round over the scale's cells.
        int Cell(double fraction) {
            return (int)Math.Floor((fraction * (scale - 1)) + 0.5);
        }

        CellSketch Sketch(bool plain) {
            var sketch = new CellSketch(plain);
            int y = string.IsNullOrWhiteSpace(title) ? 0 : Rows(sketch, 0, 0, title);
            for (int x = 0; x < scale; x++)
                sketch.Put(left + x, y + 1, plain ? '-' : '─');
            int next = left;
            for (int i = 0; i < ticks.Length; i++) {
                int x = Column(times[i]);
                if (x < next)
                    continue;
                sketch.Text(x, y, ticks[i]);
                sketch.Put(x, y + 1, plain ? '+' : '┴');
                next = x + TerminalCells.Measure(ticks[i]) + 1;
            }
            y += 2;
            int section = 0;
            for (int i = 0; i < tasks.Count; i++) {
                Task task = tasks[i];
                if (task.SectionOrdinal != section) {
                    section = task.SectionOrdinal;
                    y = Rows(sketch, 0, y, task.Section);
                }
                int last = Math.Max(y, Rows(sketch, 0, y, task.Label) - 1);
                if (status[i].Length > 0)
                    sketch.Text(TerminalCells.Measure(task.Label.AsSpan(task.Label.LastIndexOf('\n') + 1)), last, status[i]);
                int row = stacked ? last + 1 : y;
                int start = Column(task.Start), cells = 1;
                if (task.Vertical) {
                    sketch.Put(start, row, plain ? '|' : '│');
                }
                else if (task.Milestone) {
                    sketch.Mark(start, row, plain ? '*' : '◆', StatusColor(task.Tags));
                }
                else {
                    cells = Math.Max(1, Column(task.RenderEnd) - start);
                    TextColor color = StatusColor(task.Tags);
                    for (int x = 0; x < cells; x++)
                        sketch.Mark(start + x, row, plain ? '#' : '█', color);
                }
                int after = start + cells + 1;
                y = Math.Max(last, row) + 1;
                if (after + TerminalCells.Measure(dates[i]) <= width)
                    sketch.Text(after, row, dates[i]);
                else
                    sketch.Text(0, y++, dates[i]);
            }
            if (excludes) {
                sketch.Text(0, y, "Excluded");
                if (stacked)
                    y++;
                foreach ((DateTime from, DateTime to) in axis.Excluded) {
                    int a = Cell((from - minimum).Ticks / (double)span), b = Cell((to - minimum).Ticks / (double)span);
                    for (int x = 0; x < Math.Max(1, b - a); x++)
                        sketch.Mark(left + a + x, y, '.', default);
                }
                y++;
            }
            if (today) {
                sketch.Text(0, y, "Today");
                sketch.Put(Column(now), stacked ? y + 1 : y, plain ? '|' : '│');
            }
            return sketch;
        }
    }

    /// <summary>
    /// A chart with no tasks, as Mermaid 13 writes it: with no schedule there is no axis, so the title alone, or the empty
    /// string when there is none either.
    /// </summary>
    private static bool Empty(MermaidDocument document, string? title, out TextScene? scene) {
        TextDrops.Accessibility(document);
        if (!string.IsNullOrWhiteSpace(title)) {
            var ascii = new CellSketch(true);
            Rows(ascii, 0, 0, title);
            var unicode = new CellSketch(false);
            Rows(unicode, 0, 0, title);
            return unicode.Arrange(document, ascii.Write(), out scene);
        }
        var canvas = new CellCanvas(0, 0);
        canvas.TryBuild(out string text);
        scene = canvas.Scene(document.SourceMemory, text, outlineGlyphs: false).WithAscii(text);
        return true;
    }

    /// <summary>Writes a label's lines from a cell down; the row after the last.</summary>
    private static int Rows(CellSketch sketch, int x, int y, string? label) {
        if (string.IsNullOrEmpty(label))
            return y;
        sketch.Text(x, y, label);
        return y + 1 + label.AsSpan().Count('\n');
    }

    /// <summary>The cells of a label's widest line.</summary>
    private static int Widest(string label) {
        int widest = 0;
        foreach (Range line in label.AsSpan().Split('\n'))
            widest = Math.Max(widest, TerminalCells.Measure(label.AsSpan(line)));
        return widest;
    }
}
