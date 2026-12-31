using System.Linq;
using Diagramma.Charts;

namespace Diagramma.Mermaid.Diagrams.Gantt;

internal static partial class GanttLayout {
    /// <summary>A gantt chart is a <see cref="ScheduleContent"/> once its dates are worked out.</summary>
    private static bool Draw(MermaidDocument document, PixelChart chart, List<Task> tasks, string? title, List<PixelTextLine>? titleRuns, string axisFormat, AxisSettings axis, DateTime minimum, DateTime maximum, DateTime now) {
        var content = new ScheduleContent {
            Look = new() {
                Narrow = axis.UseWidth is null && chart.Options.Width < 1200,
                Label = time => GanttFormats.Axis(time, axisFormat, chart.Options.Culture),
                CurrentTime = axis.Today ? now : null,
                CurrentTimeInk = new RgbaColor(axis.TodayColor, (byte)MathF.Round(axis.TodayOpacity * axis.TodayStrokeOpacity * 255)),
                CurrentTimeWidth = axis.TodayWidth,
                Metrics = axis.Metrics,
            },
            TopAxis = axis.Top,
            Compact = axis.Compact,
            Every = axis.Every,
            WeekStart = axis.WeekStart,
            Excluded = axis.Excluded,
            Unit = axis.Unit,
        };
        // The axis runs over the schedule's ends; a bar is drawn to its render end, never before its start.
        if (minimum <= maximum)
            (content.Minimum, content.Maximum) = (minimum, maximum);
        bool clicks = FlowchartInteractions.Any(document);
        for (int index = 0; index < tasks.Count; index++) {
            Task task = tasks[index];
            DateTime end = task.RenderEnd < task.Start ? task.Start : task.RenderEnd;
            content.Items.Add(new ScheduleItem(task.Label, task.Start, end) {
                NameRuns = task.LabelRuns,
                Section = task.Section,
                SectionRuns = task.SectionRuns,
                SectionOrdinal = task.SectionOrdinal,
                Status = task.Status | (task.Milestone ? ScheduleTaskStatus.Milestone : ScheduleTaskStatus.None),
                Clickable = clicks && Clicked(document, tasks, index),
            });
        }
        // Mermaid 13 draws at the host's width, else 1200, unless gantt.useWidth sets it (diagram-gantt layout/env.ts:131-134).
        int width = axis.UseWidth is float useWidth ? (int)Math.Clamp(MathF.Ceiling(useWidth), 1, 16384)
            : chart.Options.Width is float available ? (int)Math.Clamp(MathF.Ceiling(available), 1, 16384) : 1200;
        var view = ChartView.Draw(new ChartModel { Title = title, TitleRuns = titleRuns, Content = content }, chart, width);
        int firstPart = -1;
        int unnamed = 0;
        foreach (Task task in tasks) {
            int part = chart.Scene.Part(ScenePartKind.Node, task.Id, task.Label, sourceSpan: document.Row(task.Row).Span,
                ast: AstNames.On && document.Data<GanttTaskData>(task.Row).Id.IsEmpty ? new("t:task", Number: ++unnamed) : null);
            if (firstPart < 0)
                firstPart = part;
        }
        foreach (ChartShape shape in view.ContentShapes) {
            int part = firstPart + shape.Index;
            if (shape.Outline is { } outline)
                chart.Scene.Area(part, outline);
            else
                chart.Scene.Area(part, shape.Min, shape.Max);
        }
        Interactions(document, chart.Scene, tasks, firstPart);
        return true;
    }

    /// <summary>
    /// Mermaid 13's rule: a <c>click</c> marks, for each id, the latest task with it written before the statement; a
    /// marked task links to the last URL given for its id. Callbacks are kept, never run. Ids are compared as spans;
    /// only the retained values become strings.
    /// </summary>
    private static void Interactions(MermaidDocument document, PixelSceneBuilder scene, List<Task> tasks, int firstPart) {
        if (!FlowchartInteractions.Any(document))
            return;
        for (int index = 0; index < tasks.Count; index++) {
            ReadOnlySpan<char> id = tasks[index].Id;
            bool marked = false;
            int link = -1, calls = 0;
            foreach (Click click in document.Descendants<Click>()) {
                int latest = Latest(document, tasks, click, id);
                if (latest < 0)
                    continue;
                if (click.Action == ClickAction.Link)
                    link = click.Node.Index;
                if (latest != index)
                    continue;
                marked = true;
                if (click.Action == ClickAction.Callback)
                    calls++;
            }
            if (!marked || (link < 0 && calls == 0))
                continue;
            SceneLink? url = link < 0 ? null : new(new Click(new SyntaxNode(document, link)).Value.ToString(), null);
            IReadOnlyList<SceneCallback> callbacks = Array.Empty<SceneCallback>();
            if (calls > 0) {
                var list = new SceneCallback[calls];
                int next = 0;
                foreach (Click click in document.Descendants<Click>()) {
                    if (click.Action == ClickAction.Callback && Latest(document, tasks, click, id) == index)
                        list[next++] = new(click.Value.ToString(), click.HasArguments ? click.Arguments.ToString() : null) { SourceSpan = click.Node.Span };
                }

                callbacks = Array.AsReadOnly(list);
            }
            scene.Interactions(firstPart + index, url, callbacks, null, null);
        }
    }

    /// <summary>Whether a <c>click</c> marks the task at <paramref name="index"/>: it is the latest with an id the click names.</summary>
    private static bool Clicked(MermaidDocument document, List<Task> tasks, int index) {
        foreach (Click click in document.Descendants<Click>()) {
            if (Latest(document, tasks, click, tasks[index].Id) == index)
                return true;
        }

        return false;
    }

    /// <summary>The latest task named <paramref name="id"/> written before <paramref name="click"/>, when the click names it; else -1.</summary>
    private static int Latest(MermaidDocument document, List<Task> tasks, Click click, ReadOnlySpan<char> id) {
        bool named = false;
        foreach (SourceSpan target in click.Targets)
            named |= document.Text(target).SequenceEqual(id);
        if (!named)
            return -1;
        int latest = -1;
        for (int index = 0; index < tasks.Count && document.Row(tasks[index].Row).Span.Start < click.Node.Span.Start; index++) {
            if (id.SequenceEqual(tasks[index].Id))
                latest = index;
        }

        return latest;
    }
}
