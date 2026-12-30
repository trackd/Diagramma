using System.Linq;
using System.Numerics;
using Diagramma.Layout.Pixels;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using static Diagramma.Rendering.Scenes.SceneComposer;
using Node = Diagramma.Layout.Cells.GraphLayout.Node;

namespace Diagramma.Mermaid.Diagrams.Gantt;

/// <summary>
/// Gantt scene path: parse into a <see cref="MermaidDocument"/>, resolve each task's start (previous task, date or
/// <c>after</c>) and end (date, calendar duration, or <c>until</c>), push the end a day past each excluded day as Mermaid 13
/// does, then draw one bar per task with section headings and an axis line, plus a <see cref="ScheduleTask"/> per task.
/// Settings Mermaid supports but the renderer does not are in the tree and reported as
/// <see cref="DiagnosticCode.NotRendered"/> diagnostics. Renderer limits are 3xx diagnostics.
/// </summary>
/// <remarks>
/// Mermaid 13's schedule (<c>diagram-gantt/src/schedule/schedule.ts</c>) keeps two ends per task. <c>end</c> is pushed one
/// day for each excluded day from the day after the start through the end (the start day is never moved or counted), and
/// it is what <c>after</c>, the next one-field task, the axis range and the excluded-day shading read. <c>renderEnd</c> is
/// the end before the last run of excluded days pushed it, and it is where the bar is drawn to. An end written as
/// <c>YYYY-MM-DD</c> (whatever the <c>dateFormat</c>) is never pushed.
/// </remarks>
internal static partial class GanttLayout {
    /// <summary>The text with each <c>&lt;/br&gt;</c>, in any case, with blanks and a slash before its end, as <c>&lt;br&gt;</c>.</summary>
    internal static string OpenBreaks(ReadOnlySpan<char> text) {
        var result = new System.Text.StringBuilder(text.Length);
        while (text.IndexOf("</br", StringComparison.OrdinalIgnoreCase) is >= 0 and var at) {
            ReadOnlySpan<char> rest = text[(at + 4)..].TrimStart();
            if (rest is ['/', ..])
                rest = rest[1..];
            if (rest is ['>', ..]) {
                result.Append(text[..at]).Append("<br>");
                text = rest[1..];
            }
            else {
                result.Append(text[..(at + 4)]);
                text = text[(at + 4)..];
            }
        }
        return result.Append(text).ToString();
    }

    internal const int MaxTasks = 64;
    /// <summary>Mermaid 13 fails a task whose end excluded days push further than this.</summary>
    private const int MaxPushedDays = 10000;
    /// <summary>Days walked for excluded days across a whole schedule, as Mermaid 13's default <c>maxLayoutWork</c>.</summary>
    private const long MaxWalkedDays = 1_500_000;
    /// <summary>Mermaid 13 draws no excluded days on a chart this many months long or longer.</summary>
    private const int ExcludeSpanMonths = 72;
    // Until needs another task's start, not necessarily its end. Explicit work items avoid recursive stack growth.
    private enum SchedulePhase : byte { Start, End }
    private readonly record struct ScheduleFrame(int Task, SchedulePhase Phase, SourceSpan Via, bool Prepared = false);

    private sealed class Task(int row, string id, string label, string section, GanttTags tags) {
        internal readonly int Row = row;
        internal readonly string Id = id;
        internal readonly string Label = label;
        internal readonly string Section = section;
        /// <summary>The label's styled lines, when its source styles it.</summary>
        internal List<PixelTextLine>? LabelRuns;
        /// <summary>The section name's styled lines, when its source styles it.</summary>
        internal List<PixelTextLine>? SectionRuns;
        /// <summary>Which section statement it is under: Mermaid keeps two sections apart even when their names read alike.</summary>
        internal int SectionOrdinal;
        internal readonly bool Milestone = (tags & GanttTags.Milestone) != 0;
        internal readonly bool Vertical = (tags & GanttTags.Vertical) != 0;
        internal readonly ScheduleTaskStatus Status = (ScheduleTaskStatus)tags;
        internal readonly GanttTags Tags = tags;
        internal DateTime Start;
        /// <summary>Mermaid's <c>endTime</c>: pushed past excluded days. What <c>after</c> and the axis read.</summary>
        internal DateTime End;
        /// <summary>Mermaid's <c>renderEndTime</c> (or <c>endTime</c> when it has none): where the bar is drawn to.</summary>
        internal DateTime RenderEnd;
        /// <summary>The start and end as scheduled, where a milestone's <see cref="Start"/> and <see cref="End"/> are its middle.</summary>
        internal DateTime ScheduledStart, ScheduledEnd;
        internal byte StartState, State;
    }

    internal static bool Arrange(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => Read(document, width, culture, now, null, out scene, caption);

    /// <summary>Draws a parsed diagram in pixels, from the same rows and with the same limits.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(options, caption);
        bool drawn = Read(document, 80, options.Culture, options.Now, chart, out _);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int width, CultureInfo? culture, DateTime? clock, PixelChart? chart, out TextScene? scene, string? caption = null) {
        scene = null;
        if (chart is null && document.HasErrors)
            return false;
        var tasks = new List<Task>();
        // Mermaid reads the parts of a date its format leaves out from now: the host's time (Now in the options), else
        // the local clock.
        DateTime now = clock ?? DateTime.Now;
        var excludedDays = new HashSet<DayOfWeek>();
        var excludedDates = new HashSet<DateTime>();
        string axisFormat = "%Y-%m-%d";
        GanttConfiguration.GanttSettings configuration = chart is not null ? GanttConfiguration.GanttOptions(document, chart.Options.Theme?.Tokens.FontSize ?? 16) : default;
        var axis = new AxisSettings {
            TodayColor = chart?.Options.Theme?.GanttToday ?? 0xff0000,
            Compact = configuration.Compact == true,
            Top = configuration.TopAxis == true,
            Metrics = configuration.Metrics ?? Charts.Content.GanttMetrics.Default,
            UseWidth = configuration.UseWidth,
        };
        bool weekends = false, axisWritten = false, dayOfMonth = false;
        string? title = null;
        string section = string.Empty;
        List<PixelTextLine>? sectionRuns = null, titleRuns = null;
        int sectionOrdinal = 0;
        // A drawn section name is read as Mermaid 13's gantt layout reads it (layout/env.ts readLabel): "`…`" is markdown, as
        // every name is under markdownAlwaysOn, tags draw and \n breaks; bare backticks are drawn as written.
        bool markdown = chart is not null && ThemeReader.MarkdownAlwaysOn(document);
        SourceSpan keyword = default;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.GanttDiagram:
                    keyword = document.Data<GanttDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.Title:
                case SyntaxKind.GanttSection: {
                    // Sections and tasks count together against the node budget, as Mermaid 13 counts them (diagram-gantt
                    // parser/limits.ts checkNodes): the first past it is refused.
                    if (chart is not null && current.Kind == SyntaxKind.GanttSection && sectionOrdinal + tasks.Count >= chart.Options.MaxNodes)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(chart.Options.MaxNodes, "sections and tasks", host: true));
                    SourceSpan text = current.Kind == SyntaxKind.Title ? document.Data<PreambleData>(row).Value : document.Data<GanttTextData>(row).Text;
                    if (chart is null)
                        LabelWarnings.CheckWritten(document, text);
                    string value = chart is null ? LabelMarkup.Decode(document, null, MermaidText.WithoutComments(document.Text(text))) : string.Empty;
                    List<PixelTextLine>? runs = null;
                    if (chart is not null && current.Kind == SyntaxKind.GanttSection) {
                        // v12 broke a section name on `</br>` too, and Mermaid 13 keeps that break (layout/env.ts RE_V12_CLOSE_BREAK).
                        ReadOnlySpan<char> written = MermaidText.WithoutComments(document.Text(text));
                        if (written.Contains("</br", StringComparison.OrdinalIgnoreCase))
                            written = OpenBreaks(written);
                        (value, runs) = MermaidLabelText.ReadText(document, text, written, markdown);
                    }
                    else if (chart is not null)
                        (value, runs) = MermaidLabelText.ReadWritten(document, text, markdown);
                    if (!ValidDiagramLabel(value))
                        return document.FailOnce(text, DiagnosticCode.InvalidLabelText);
                    if (current.Kind == SyntaxKind.Title)
                        (title, titleRuns) = (value, runs);
                    else
                        (section, sectionRuns, sectionOrdinal) = (value, runs, sectionOrdinal + 1);
                    break;
                }
                case SyntaxKind.Click when chart is not null:
                    break; // kept as links on the drawn tasks
                case SyntaxKind.Click:
                    // Text has no links: Mermaid 13's text drops them and says so (diagram-gantt ascii.ts todayStyle).
                    TextDrops.Warn(document, current.Span, "links and callbacks");
                    break;
                case SyntaxKind.GanttSetting: {
                    ref GanttSettingData data = ref document.Data<GanttSettingData>(row);
                    switch (data.Kind) {
                        case GanttSettingKind.AxisFormat:
                            axisFormat = document.Text(data.Value).ToString();
                            axisWritten |= axisFormat.Length > 0;
                            break;
                        case GanttSettingKind.DateFormat:
                            dayOfMonth = document.Text(data.Value) is "D";
                            break;
                        case GanttSettingKind.Excludes:
                            axis.ExclusionsSpan = current.Span;
                            break;
                        case GanttSettingKind.TodayMarker when document.Text(data.Value) is "off":
                            axis.Today = false;
                            break;
                        case var _ when chart is not null:
                            if (!Setting(document, ref data, axis, now))
                                document.Report(DiagnosticSeverity.Info, current.Span, DiagnosticCode.NotRendered);
                            break;
                        // Mermaid 13 writes no text for a compact chart.
                        case GanttSettingKind.DisplayMode:
                            return document.FailOnce(current.Span, DiagnosticCode.NotRendered);
                        default:
                            // The text reads the settings that change what it writes (the schedule, its ticks and excluded
                            // days) as the pixels do; the top axis and the today line's style are not drawn as
                            // text, and a style is dropped with Mermaid 13's warning.
                            Setting(document, ref data, axis, now);
                            if (data.Kind == GanttSettingKind.TodayMarker && !data.Value.IsEmpty)
                                TextDrops.Warn(document, current.Span, "support for some visual styling");
                            break;
                    }

                    break;
                }
                case SyntaxKind.GanttExclusion: {
                    ref GanttExclusionData data = ref document.Data<GanttExclusionData>(row);
                    switch (data.Kind) {
                        case GanttExclusionKind.Weekends:
                            weekends = true;
                            break;
                        case GanttExclusionKind.Day:
                            excludedDays.Add(data.Day);
                            break;
                        default:
                            excludedDates.Add(GanttFormats.Resolve(data.Date, data.Missing, now));
                            break;
                    }

                    break;
                }
                case SyntaxKind.GanttTask: {
                    if ((chart is not null ? tasks.Count + sectionOrdinal >= chart.Options.MaxNodes : tasks.Count >= MaxTasks))
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(chart?.Options.MaxNodes ?? MaxTasks, chart is null ? "tasks" : "sections and tasks", chart is not null));
                    ref GanttTaskData data = ref document.Data<GanttTaskData>(row);
                    // Mermaid's schedule throws for a start it cannot read and for a task with more than three fields.
                    if (data.StartKind == GanttStartKind.Invalid)
                        return document.FailOnce(current.Span, DiagnosticCode.InvalidDate);
                    string label;
                    List<PixelTextLine>? labelRuns = null;
                    if (chart is not null)
                        (label, labelRuns) = MermaidLabelText.ReadWritten(document, data.Label, markdown);
                    else {
                        LabelWarnings.CheckWritten(document, data.Label);
                        label = LabelMarkup.Decode(document, null, MermaidText.WithoutComments(document.Text(data.Label)));
                    }
                    if (!ValidDiagramLabel(label))
                        return document.FailOnce(data.Label, DiagnosticCode.InvalidLabelText);
                    string id = data.Id.IsEmpty ? "$task" + tasks.Count : document.Text(data.Id).ToString();
                    tasks.Add(new(row, id, label, section, data.Tags) { LabelRuns = labelRuns, SectionRuns = sectionRuns, SectionOrdinal = sectionOrdinal });
                    break;
                }
            }
        }

        if (tasks.Count == 0 && chart is not null)
            return chart.Empty(title);
        if (tasks.Count == 0)
            return Empty(document, string.IsNullOrWhiteSpace(title) ? caption : title, out scene);
        if (weekends) {
            excludedDays.Add(axis.FridayWeekend ? DayOfWeek.Friday : DayOfWeek.Saturday);
            excludedDays.Add(axis.FridayWeekend ? DayOfWeek.Saturday : DayOfWeek.Sunday);
        }

        bool hasExcludes = excludedDays.Count > 0 || excludedDates.Count > 0;
        long walked = 0;
        ScheduleFrame[] frames = ArrayPool<ScheduleFrame>.Shared.Rent(document.NodeCount + tasks.Count * 2);
        SourceSpan? cycleAt = null;
        DiagnosticCode? failure = null;
        DateTime? fallbackDate = null;
        try {
            for (int i = 0; i < tasks.Count; i++) {
                if (!Resolve(i))
                    return document.FailOnce(cycleAt ?? document.Row(tasks[i].Row).Span,
                        cycleAt.HasValue ? DiagnosticCode.GanttDependencyCycle : failure ?? DiagnosticCode.GanttScheduleUnresolved);
            }
        }
        finally {
            ArrayPool<ScheduleFrame>.Shared.Return(frames);
        }
        // Mermaid's axis runs from the earliest start to the latest pushed end, of every task (vert markers included).
        DateTime minimum = tasks.Min(static task => task.Start), maximum = tasks.Max(static task => task.End);
        // Dependencies use authored schedule intervals; only the displayed milestone is centered.
        foreach (Task task in tasks) {
            (task.ScheduledStart, task.ScheduledEnd) = (task.Start, task.End);
            if (!task.Milestone)
                continue;
            task.Start = task.Start.AddTicks((task.End - task.Start).Ticks / 2);
            task.End = task.RenderEnd = task.Start;
        }

        if (hasExcludes && minimum <= maximum)
            FindExcludedIntervals();
        // The statement, then `%d` for `dateFormat D`, then `gantt.axisFormat` (layout/parts.ts `axisFormatOf`).
        if (!axisWritten && (dayOfMonth ? "%d" : Parsing.Configuration.ThemeReader.GanttAxisFormat(document)) is { } configured)
            axisFormat = configured;
        if (chart is not null) {
            // `gantt.tickInterval` and `gantt.weekday` stand in for statements there are none of (layout/parts.ts `ticksFor`).
            if (!axis.IntervalWritten && configuration.TickInterval is (int every, Charts.Content.ScheduleUnit unit))
                (axis.Every, axis.Unit) = (every, unit);
            if (!axis.WeekdayWritten && configuration.Weekday is DayOfWeek weekday)
                axis.WeekStart = weekday;
            return Draw(document, chart, tasks, title, titleRuns, axisFormat, axis, minimum, maximum, now);
        }
        // The chart's own title, else the front matter's.
        return Draw(document, tasks, string.IsNullOrWhiteSpace(title) ? caption : title, axisFormat, axis, width, minimum, maximum, now, culture, out scene)
            || document.FailOnce(keyword, DiagnosticCode.LayoutFailed);

        // Mermaid 13's drawExcludeDays: from the earliest start, a day at a time through the latest end, each run of excluded
        // days shaded from its first midnight to its last day's end. A run is closed, and drawn, only by a day after it that
        // is not excluded, so a run still open at the end is not drawn.
        void FindExcludedIntervals() {
            if (minimum.Year <= 9993 && minimum.AddMonths(ExcludeSpanMonths) <= maximum) {
                document.Report(DiagnosticSeverity.Info, axis.ExclusionsSpan, DiagnosticCode.NotRendered);
                return;
            }
            DateTime? first = null, last = null;
            for (DateTime day = minimum; day <= maximum; day = day.AddDays(1)) {
                if (Excluded(day)) {
                    first ??= day.Date;
                    last = day.Date;
                }
                else if (first is { } from) {
                    axis.Excluded.Add((from, last!.Value.AddDays(1).AddMilliseconds(-1)));
                    first = null;
                }
                if (day > DateTime.MaxValue.AddDays(-1))
                    break;
            }
        }

        // Mermaid 13's pushEnd: each excluded day from the day after the start through the end pushes the end out a day.
        // The bar ends where the end was before the last run of excluded days pushed it.
        bool PushEnd(Task task) {
            DateTime day = task.Start, end = task.End;
            DateTime limit = (DateTime.MaxValue - end).TotalDays > MaxPushedDays + 1 ? end.AddDays(MaxPushedDays) : DateTime.MaxValue;
            DateTime? render = null;
            bool excluded = false;
            while (true) {
                if (day > DateTime.MaxValue.AddDays(-1))
                    break;
                day = day.AddDays(1);
                if (day > end)
                    break;
                if (++walked > MaxWalkedDays) {
                    failure = DiagnosticCode.GanttScheduleUnresolved;
                    return false;
                }
                if (!excluded)
                    render = end;
                excluded = Excluded(day);
                if (excluded) {
                    if (end >= limit || end > DateTime.MaxValue.AddDays(-1)) {
                        failure = DiagnosticCode.InvalidValue;
                        return false;
                    }
                    end = end.AddDays(1);
                }
            }
            task.End = end;
            task.RenderEnd = render ?? end;
            return true;
        }

        bool Resolve(int index) {
            int count = 0;
            Push(index, SchedulePhase.End, document.Row(tasks[index].Row).Span);
            while (count > 0) {
                ScheduleFrame frame = frames[count - 1];
                Task task = tasks[frame.Task];
                byte state = frame.Phase == SchedulePhase.Start ? task.StartState : task.State;
                if (state == 2) {
                    count--;
                    continue;
                }
                ref GanttTaskData data = ref document.Data<GanttTaskData>(task.Row);
                if (!frame.Prepared) {
                    if (state == 1) {
                        cycleAt = frame.Via;
                        return false;
                    }
                    if (frame.Phase == SchedulePhase.Start)
                        task.StartState = 1;
                    else
                        task.State = 1;
                    frames[count - 1] = frame with { Prepared = true };
                    if (frame.Phase == SchedulePhase.End)
                        Push(frame.Task, SchedulePhase.Start, document.Row(task.Row).Span);
                    else if (data.StartKind == GanttStartKind.Previous && frame.Task > 0)
                        Push(frame.Task - 1, SchedulePhase.End, document.Row(task.Row).Span);
                    bool references = frame.Phase == SchedulePhase.Start ? data.StartKind == GanttStartKind.After : data.EndKind == GanttEndKind.Until;
                    if (references) {
                        foreach (GanttReference reference in new SyntaxNode(document, task.Row).Children<GanttReference>()) {
                            if (reference.IsUntil != (frame.Phase == SchedulePhase.End))
                                continue;
                            int parent = Find(reference.Id);
                            if (parent >= 0)
                                Push(parent, frame.Phase == SchedulePhase.Start ? SchedulePhase.End : SchedulePhase.Start, reference.Node.Span);
                        }
                    }
                    continue;
                }
                if (frame.Phase == SchedulePhase.Start) {
                    if (!Start(frame.Task, task, data))
                        return false;
                    task.StartState = 2;
                }
                else {
                    if (!End(task, data))
                        return false;
                    task.State = 2;
                }
                count--;
            }
            return true;

            void Push(int target, SchedulePhase phase, SourceSpan via) {
                if ((phase == SchedulePhase.Start ? tasks[target].StartState : tasks[target].State) != 2)
                    frames[count++] = new(target, phase, via);
            }
        }

        bool Start(int index, Task task, in GanttTaskData data) {
            switch (data.StartKind) {
                case GanttStartKind.Previous:
                    if (index == 0)
                        return false;
                    task.Start = tasks[index - 1].End;
                    break;
                case GanttStartKind.After:
                    if (!ReferenceDate(task, until: false, out task.Start))
                        return false;
                    break;
                default:
                    task.Start = GanttFormats.Resolve(data.StartDate, data.StartMissing, now);
                    break;
            }
            // Mermaid 13 never moves a start, even one on an excluded day.
            return true;
        }

        bool End(Task task, in GanttTaskData data) {
            switch (data.EndKind) {
                case GanttEndKind.Until:
                    if (!ReferenceDate(task, until: true, out task.End))
                        return false;
                    break;
                case GanttEndKind.Date:
                    DateTime written = GanttFormats.Resolve(data.EndDate, data.EndMissing, now);
                    task.End = axis.Inclusive && written.Date < DateTime.MaxValue.Date ? written.AddDays(1) : written;
                    break;
                case GanttEndKind.Duration when data.Months > 0:
                    if (task.Start.Year + (data.Months / 12) + 1 > DateTime.MaxValue.Year)
                        return false;
                    task.End = task.Start.AddMonths(data.Months);
                    break;
                default:
                    // Calendar time: days and weeks are whole days, the rest exact (an unreadable end lasts nothing).
                    if (DateTime.MaxValue.Ticks - task.Start.Ticks < data.Duration)
                        return false;
                    task.End = task.Start.AddTicks(data.Duration);
                    break;
            }
            task.RenderEnd = task.End;
            // An end written as YYYY-MM-DD is never pushed, whatever the dateFormat, and even when it was read as no duration.
            if (hasExcludes && !(data.EndKind != GanttEndKind.Until && ManualEnd(document.Text(data.End))) && !PushEnd(task))
                return false;
            // Mermaid draws a task that ends before it starts (`until` an earlier task), or lasts nothing, with no width in
            // pixels and one cell in text.
            return true;
        }

        // Mermaid 13 reads the end as a strict `YYYY-MM-DD` date to decide whether excluded days push it.
        static bool ManualEnd(ReadOnlySpan<char> end) =>
            DateTime.TryParseExact(end.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

        bool ReferenceDate(Task task, bool until, out DateTime date) {
            date = default;
            bool any = false;
            foreach (GanttReference reference in new SyntaxNode(document, task.Row).Children<GanttReference>()) {
                if (reference.IsUntil != until)
                    continue;
                int parent = Find(reference.Id);
                if (parent < 0) {
                    Missing(reference.Node.Span);
                    continue;
                }
                DateTime candidate = until ? tasks[parent].Start : tasks[parent].End;
                if (!any || (until ? candidate < date : candidate > date))
                    date = candidate;
                any = true;
            }
            // Mermaid's unknown ids fall back to midnight of now, in pixels and text alike.
            if (!any)
                date = fallbackDate ??= now.Date;
            return true;
        }

        void Missing(SourceSpan span) {
            foreach (Diagnostic diagnostic in document.Diagnostics)
                if (diagnostic.Code == DiagnosticCode.GanttUnknownReference && diagnostic.Span == span)
                    return;
            document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.GanttUnknownReference);
        }

        // An explicit id, or the generated $taskN of a task without one.
        int Find(ReadOnlySpan<char> id) {
            int row = document.FindId(id);
            if (row >= 0)
                return document.Data<GanttTaskData>(row).Ordinal;
            if (id.StartsWith("$task") && int.TryParse(id[5..], NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index < tasks.Count
                && tasks[index].Id.AsSpan().SequenceEqual(id)) {
                return index;
            }

            return -1;
        }

        bool Excluded(DateTime date) => !axis.Included.Contains(date.Date) && (excludedDays.Contains(date.DayOfWeek) || excludedDates.Contains(date.Date));
    }

    /// <summary>The settings only pixel layout draws by.</summary>
    private sealed class AxisSettings {
        internal readonly HashSet<DateTime> Included = [];
        internal readonly List<(DateTime Start, DateTime End)> Excluded = [];
        internal SourceSpan ExclusionsSpan;
        internal bool Inclusive, Top, FridayWeekend, Compact;
        /// <summary>The bar, padding, font and section metrics of <c>gantt.*</c>.</summary>
        internal Charts.Content.GanttMetrics Metrics = Charts.Content.GanttMetrics.Default;
        /// <summary><c>gantt.useWidth</c>: the width when the host sets none.</summary>
        internal float? UseWidth;
        internal bool Today = true;
        internal int TodayColor = 0xff0000;
        internal float TodayOpacity = 1, TodayStrokeOpacity = 1;
        internal float TodayWidth = 2;
        /// <summary>The first day of a week of ticks: Sunday unless <c>weekday</c> says otherwise, as Mermaid's <c>gantt.weekday</c>.</summary>
        internal DayOfWeek WeekStart = DayOfWeek.Sunday;
        /// <summary><c>tickInterval</c>: how many of the unit; 0 for ticks that fit.</summary>
        internal int Every;
        internal Charts.Content.ScheduleUnit Unit = Charts.Content.ScheduleUnit.Day;
        /// <summary>Whether a statement set them, which <c>gantt.tickInterval</c> and <c>gantt.weekday</c> then do not.</summary>
        internal bool IntervalWritten, WeekdayWritten;
    }

    /// <summary>False when the setting's value is not one Mermaid knows, or there is nothing to draw for it.</summary>
    private static bool Setting(MermaidDocument document, ref GanttSettingData data, AxisSettings axis, DateTime now) {
        ReadOnlySpan<char> value = document.Text(data.Value);
        switch (data.Kind) {
            case GanttSettingKind.TodayMarker:
                axis.Today = true;
                return TodayStyle(value, axis);
            case GanttSettingKind.InclusiveEndDates:
                axis.Inclusive = true;
                return true;
            case GanttSettingKind.TopAxis:
                axis.Top = true;
                return true;
            case GanttSettingKind.DisplayMode:
                axis.Compact = value is "compact";
                return axis.Compact;
            case GanttSettingKind.Weekend:
                axis.FridayWeekend = value is "friday";
                return value is "friday" or "saturday";
            case GanttSettingKind.Weekday:
                ReadOnlySpan<string> days = ["sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday"];
                for (int day = 0; day < days.Length; day++) {
                    if (value.Equals(days[day], StringComparison.OrdinalIgnoreCase)) {
                        (axis.WeekStart, axis.WeekdayWritten) = ((DayOfWeek)day, true);
                        return true;
                    }
                }

                return false;
            case GanttSettingKind.Includes: {
                bool all = true;
                string format = "yyyy-MM-dd";
                GanttDateEncoding encoding = GanttDateEncoding.Calendar;
                // Dates are written as the chart's other dates are, or as year, month and day.
                for (int row = 1; row < document.NodeCount; row++) {
                    if (document.Row(row).Kind == SyntaxKind.GanttSetting && document.Data<GanttSettingData>(row) is { Kind: GanttSettingKind.DateFormat, Format: { } written } setting) {
                        format = written;
                        encoding = setting.DateEncoding;
                    }
                }

                foreach (Range range in value.SplitAny(',', ' ', '\t')) {
                    ReadOnlySpan<char> item = value[range].Trim();
                    if (item.IsEmpty)
                        continue;
                    GanttDateParts missing = GanttDateParts.None;
                    if (DateTime.TryParseExact(item, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date)
                        || GanttFormats.TryDate(item, format, encoding, out date, out missing)) {
                        axis.Included.Add(GanttFormats.Resolve(date, missing, now).Date);
                    }
                    else {
                        all = false;
                    }
                }

                return all;
            }
            case GanttSettingKind.TickInterval:
                // The statement wins over `gantt.tickInterval`, also when it is not one Mermaid reads (layout/parts.ts `ticksFor`).
                axis.IntervalWritten = true;
                return GanttFormats.TryTickInterval(value, out axis.Every, out axis.Unit);
            default:
                return false;
        }
    }

    private static bool TodayStyle(ReadOnlySpan<char> value, AxisSettings axis) {
        bool supported = true;
        while (!value.IsEmpty) {
            int depth = 0, end = 0;
            for (; end < value.Length; end++) {
                if (value[end] == '(')
                    depth++;
                else if (value[end] == ')')
                    depth--;
                else if (value[end] == ',' && depth == 0)
                    break;
            }
            ReadOnlySpan<char> item = value[..end].Trim();
            int colon = item.IndexOf(':');
            if (depth != 0 || colon < 1) {
                supported = false;
            }
            else {
                ReadOnlySpan<char> key = item[..colon].Trim(), setting = item[(colon + 1)..].Trim();
                if (key is "stroke" && StyleDirectives.StyleRegistry.Color(setting, out TextColor color)) {
                    axis.TodayColor = color.Paint;
                }
                else if (key is "stroke-width") {
                    if (setting.EndsWith("px"))
                        setting = setting[..^2].TrimEnd();
                    if (float.TryParse(setting, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float width) && width is >= 0 and <= 64)
                        axis.TodayWidth = width;
                    else
                        supported = false;
                }
                else if (key is "opacity" or "stroke-opacity") {
                    if (float.TryParse(setting, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float opacity) && opacity is >= 0 and <= 1) {
                        if (key is "opacity")
                            axis.TodayOpacity = opacity;
                        else
                            axis.TodayStrokeOpacity = opacity;
                    }
                    else
                        supported = false;
                }
                else {
                    supported = false;
                }
            }
            if (end < value.Length) {
                value = value[(end + 1)..].TrimStart();
                if (value.IsEmpty)
                    supported = false;
            }
            else {
                value = [];
            }
        }
        return supported;
    }
}
