using System.Numerics;

namespace Diagramma.Charts.Content;

/// <summary>A task of a schedule. Its times are as a clock shows them, without a zone.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Start">When it starts.</param>
/// <param name="End">When it ends: at its start for a milestone, and never before.</param>
internal sealed record ScheduleItem(string Name, DateTime Start, DateTime End) {
    /// <summary>The group it is in. Neighbors of one group share a band.</summary>
    public string Section { get; init; } = string.Empty;
    /// <summary>The section name's styled lines, when its source styles it.</summary>
    internal IReadOnlyList<PixelTextLine>? SectionRuns { get; init; }
    /// <summary>The name's styled lines, when its source styles it.</summary>
    internal IReadOnlyList<PixelTextLine>? NameRuns { get; init; }
    /// <summary>Which section statement it is under, when its source has them; neighbors share a band only under one.</summary>
    internal int SectionOrdinal { get; init; }
    /// <summary>How it goes, which decides its color, and whether it is drawn as a milestone.</summary>
    public ScheduleTaskStatus Status { get; init; }
    /// <summary>How much of it is done, from 0 to 1, or null when that is not known.</summary>
    public double? Progress { get; init; }
    /// <summary>0xRRGGBB, or null for one by its status.</summary>
    public int? Color { get; init; }
    /// <summary>Whether a <c>click</c> names it: Mermaid 13 draws its label bold in #003163 (diagram-gantt render/paint.ts labelColour).</summary>
    internal bool Clickable { get; init; }
}

/// <summary>What <see cref="ScheduleContent.Every"/> counts.</summary>
internal enum ScheduleUnit : byte {
    /// <summary>Milliseconds.</summary>
    Millisecond,
    /// <summary>Seconds.</summary>
    Second,
    /// <summary>Minutes.</summary>
    Minute,
    /// <summary>Hours.</summary>
    Hour,
    /// <summary>Days.</summary>
    Day,
    /// <summary>Weeks, from <see cref="ScheduleContent.WeekStart"/>.</summary>
    Week,
    /// <summary>Months, from January.</summary>
    Month,
}

/// <summary>Tasks along time: a gantt chart. A hit's value is how many days its task takes.</summary>
internal sealed class ScheduleContent : ChartContent {
    // Steps between axis ticks, in hours.
    // Mermaid 13's gantt.* defaults (diagram-gantt layout/metrics.ts GANTT_METRICS).
    /// <summary>The points of a milestone's rounded outline: four corners of <see cref="MilestoneArc"/> steps each.</summary>
    private const int MilestoneArc = 4, MilestonePoints = 4 * (MilestoneArc + 1);

    /// <summary>
    /// A milestone's outline: a square of half side <paramref name="half"/> with corners of radius <paramref name="corner"/>, turned
    /// 45° about <paramref name="center"/> (Mermaid 13's bar <c>rect</c> with <c>rx</c>/<c>ry</c> under <c>rotate(45) scale(0.8)</c>).
    /// </summary>
    private static ReadOnlySpan<Vector2> RoundedMilestone(Vector2 center, float half, float corner, Span<Vector2> points) {
        corner = Math.Clamp(corner, 0, half);
        float inset = half - corner, turn = MathF.Sqrt(0.5f);
        int n = 0;
        for (int k = 0; k < 4; k++) {
            // The corners in turn about the square: (+,+), (-,+), (-,-), (+,-), each arc a quarter turn on from the last.
            float sx = k is 0 or 3 ? 1 : -1, sy = k < 2 ? 1 : -1;
            for (int step = 0; step <= MilestoneArc; step++) {
                float angle = (k + (step / (float)MilestoneArc)) * MathF.PI / 2;
                float x = (sx * inset) + (corner * Angle.Cos(angle)), y = (sy * inset) + (corner * Angle.Sin(angle));
                points[n++] = center + new Vector2((x - y) * turn, (x + y) * turn);
            }
        }
        return points[..n];
    }

    /// <summary>How much of its color fills a group's band.</summary>
    private const byte BandAlpha = 51;
    private const float GanttBandOffset = 2, GanttSectionX = 10, GanttMilestoneScale = 0.8f, GanttBarStroke = 2, GanttBarRadius = 3, GanttBandRightTrim = 0.5f, GanttLabelRightRoom = 1.5f, GanttTickPadding = 3, GanttLabelGap = 5, GanttSectionGap = 2, GanttNarrowEdge = 2;
    private const int GanttStyledSlots = 4, GanttClickableText = 0x003163, GanttClickableTextOnDark = 0xb0dcff;
    private const float GanttVerticalFontSize = 15;
    /// <summary>The smallest letters a narrow chart writes.</summary>
    private const float SmallestName = 8;

    /// <summary>
    /// Moves a marker's label down to the first free place among those before it, and adds it to them. In order of their tops one
    /// look at each is enough: a label moved below one is below every one before it too. Returns how many it looked at.
    /// </summary>
    internal static int PlaceMarkerLabel(List<(Vector2 Min, Vector2 Max)> placed, ref Vector2 min, Vector2 size, float gap) {
        int looks = 0;
        Vector2 max = min + size;
        foreach ((Vector2 Min, Vector2 Max) occupied in placed) {
            looks++;
            if (!(min.X < occupied.Max.X + gap && max.X > occupied.Min.X - gap))
                continue;
            if (!(max.Y > occupied.Min.Y - gap))
                break;
            if (min.Y < occupied.Max.Y + gap) {
                min.Y = occupied.Max.Y + gap;
                max = min + size;
            }
        }
        int place = placed.Count;
        while (place > 0 && placed[place - 1].Min.Y > min.Y)
            place--;
        placed.Insert(place, (min, max));
        return looks;
    }

    /// <summary>How many lines a section's tasks need when those that do not overlap share one.</summary>
    private static int LanesOf(ReadOnlySpan<ScheduleItem> tasks) {
        var free = new List<DateTime>();
        foreach (ScheduleItem task in tasks) {
            int lane = 0;
            while (lane < free.Count && free[lane] > task.Start)
                lane++;
            if (lane == free.Count)
                free.Add(task.End);
            else
                free[lane] = task.End;
        }
        return Math.Max(1, free.Count);
    }

    private enum NameSide : byte { None, Inside, After, Before }
    /// <summary>Where a task's name stands by its bar, its letters' size, its width, and its lines unless it is one plain line.</summary>
    private readonly record struct NamePlace(NameSide Side, float Size, float Width, PixelText? Block) {
        /// <summary>The width there is in that place.</summary>
        internal float Room { get; init; }
    }
    private static readonly double[] s_steps = [1 / 60.0, 1 / 12.0, 0.25, 0.5, 1, 2, 6, 12, 24, 48, 7 * 24, 14 * 24, 30 * 24, 91 * 24, 182 * 24, 365 * 24, 730 * 24, 1825 * 24, 3650 * 24, 36500 * 24];

    /// <summary>The tasks, from the top down.</summary>
    public IList<ScheduleItem> Items { get; } = [];
    /// <summary>A .NET format for the dates on the axis, or null for one by how far apart they are.</summary>
    public string? DateFormat { get; set; }
    /// <summary>Repeats the dates above the tasks.</summary>
    public bool TopAxis { get; set; }
    /// <summary>Lets tasks of one section that do not overlap share a line.</summary>
    public bool Compact { get; set; }
    /// <summary>The first task shown, for scrolling.</summary>
    public int First { get; set; }
    /// <summary>The time at the left, or null for the first task's.</summary>
    public DateTime? Minimum { get; set; }
    /// <summary>The time at the right, or null for the last task's.</summary>
    public DateTime? Maximum { get; set; }
    /// <summary>How many <see cref="Unit"/>s apart the dates are, or 0 for as many as fit.</summary>
    public int Every { get; set; }
    /// <summary>What <see cref="Every"/> counts.</summary>
    public ScheduleUnit Unit { get; set; } = ScheduleUnit.Day;
    /// <summary>The first day of a week.</summary>
    public DayOfWeek WeekStart { get; set; } = DayOfWeek.Monday;
    /// <summary>What a Mermaid gantt's configuration says; null for a host's.</summary>
    internal GanttLook? Look { get; init; }
    private bool HasLook => Look is not null;
    private bool Narrow => Look is { Narrow: true };
    private GanttMetrics Metrics => Look?.Metrics ?? GanttMetrics.Default;
    internal IReadOnlyList<(DateTime Start, DateTime End)>? Excluded { get; set; }
    /// <summary>Mermaid 13 draws a tick, its grid line and its label, at 0.8 opacity (diagram-gantt render/metrics.ts <c>tickOpacity</c>).</summary>
    private const byte TickAlpha = 204;

    internal override void Draw(ContentCanvas canvas) {
        PixelChart chart = canvas.Chart;
        for (int itemIndex = 0; itemIndex < Items.Count; itemIndex++) {
            ScheduleItem item = Items[itemIndex];
            if (item.End < item.Start)
                throw new InvalidOperationException("A task cannot end before it starts.");
            if (item.Progress is { } done && !(done is >= 0 and <= 1))
                throw new InvalidOperationException("A task's progress is from 0 to 1.");
        }
        if (First < 0 || Every < 0 || Unit > ScheduleUnit.Month)
            throw new InvalidOperationException("A schedule's first task and tick interval cannot be negative.");
        canvas.Name = (_, i) => Items[i].Name;
        var tasks = new ScheduleItem[Math.Max(0, Items.Count - First)];
        for (int i = 0; i < tasks.Length; i++)
            tasks[i] = Items[First + i];
        DateTime? earliest = null, latest = null;
        for (int i = 0; i < Items.Count; i++) {
            if (earliest is null || Items[i].Start < earliest)
                earliest = Items[i].Start;
            if (latest is null || Items[i].End > latest)
                latest = Items[i].End;
        }
        // An empty schedule starts on the host's day; without one a gantt takes the local clock's (PixelLayoutOptions.Now), a chart UTC's.
        DateTime today = chart.Options.Now ?? DateTime.Now;
        if (!HasLook && today.Kind == DateTimeKind.Local)
            today = today.ToUniversalTime();
        DateTime minimum = Minimum ?? earliest ?? today.Date;
        DateTime maximum = Maximum ?? latest ?? minimum.AddDays(1);
        if (minimum > maximum)
            throw new InvalidOperationException("A schedule's minimum must be before its maximum.");
        double ticks = maximum == minimum ? TimeSpan.TicksPerSecond : (maximum - minimum).Ticks;
        LabelFont? titleFont = HasLook ? chart.Font with { Size = chart.Font.Size * (18f / 16) } : null;
        float gap = chart.Em(0.5f), margin = chart.Margin, row = HasLook ? Metrics.BarHeight + Metrics.BarGap : chart.Line + chart.Em(0.5f), top = canvas.Begin(chart.Line * 4, titleFont, !HasLook, color: chart.Options.Theme?.Title.Rgb, wrapWidth: Narrow ? MathF.Max(1, canvas.Width - (margin * 2)) : float.PositiveInfinity);
        LabelFont taskFont = HasLook ? chart.Font with { Size = chart.Font.Size * (Metrics.FontSize / 16) } : chart.Font;
        LabelFont sectionFont = HasLook ? chart.Font with { Size = chart.Font.Size * (Metrics.SectionFontSize / 16) } : chart.Font;
        LabelFont dateFont = HasLook ? chart.Font with { Size = chart.Font.Size * (10f / 16) } : chart.Font;
        if (HasLook) {
            // Mermaid 13 sets the title's last baseline on titleTopMargin, whatever the rows below (diagram-gantt layout/parts.ts
            // titleOf); a title of several lines grows upward and the bounds with it. Its middle sits about 0.35 em above it.
            float above = titleFont is null ? 0 : chart.SetTitleBottom(Metrics.TitleTopMargin - (titleFont.Value.Size * 0.35f));
            chart.LowerTitle(above);
            top = Metrics.TopPadding - GanttBandOffset + above;
        }
        bool crowded = false;
        // In a narrow chart a section's name keeps to the column before the plot, in smaller letters when a word of one is wider.
        float sectionRoom = Narrow && Metrics.LeftPadding - GanttSectionX - GanttSectionGap is >= 30 and var column ? column : chart.Em(9), sections = 0;
        bool breakSections = false;
        if (Narrow) {
            while (SectionWidth() > sectionRoom && !breakSections) {
                breakSections = sectionFont.Size <= SmallestName;
                sectionFont = sectionFont with { Size = MathF.Max(MathF.Min(SmallestName, sectionFont.Size), sectionFont.Size - 1) };
            }
        }
        bool firstMilestone = false, lastMilestone = false;
        // A crowded schedule has lower rows with smaller letters, before it leaves out tasks.
        float scale = 1;
        if (!HasLook && canvas.HasHeight) {
            float needs = 0, has = canvas.Height - canvas.Foot - top - margin - chart.Line - (gap * 2) - (TopAxis ? chart.Line + gap : 0);
            for (int i = 0; i < tasks.Length;) {
                int next = SectionEnd(i);
                needs += Compact ? LanesOf(tasks.AsSpan(i..next)) : next - i;
                i = next;
            }
            float least = MathF.Min(1, MathF.Max(0.6f, SmallestName / chart.Font.Size));
            scale = needs * row > has ? Math.Clamp(has / (needs * row), least, 1) : 1;
            if (scale < 1) {
                row *= scale;
                taskFont = chart.Font with { Size = chart.Font.Size * scale };
            }
        }
        crowded = scale < 1;
        if (crowded && canvas.HasWidth)
            sectionRoom = MathF.Min(sectionRoom, (canvas.Width - (margin * 2)) / 4);
        foreach (ScheduleItem task in tasks) {
            if (task.Section.Length > 0)
                sections = MathF.Max(sections, SectionText(task.Section, task.SectionRuns).Size.X);
            if (Milestone(task)) {
                firstMilestone |= task.Start == minimum;
                lastMilestone |= task.Start == maximum;
            }
        }
        Vector2 room = canvas.Room(top, 0, float.PositiveInfinity);
        // Mermaid 13 draws every section name at sectionX 10, however wide (diagram-gantt layout/parts.ts sectionsOf); the
        // plain chart leaves out names wider than half its room.
        if (!HasLook && canvas.HasWidth && sections + (gap * 2) > room.X / 2)
            sections = 0;
        bool dated = !canvas.HasHeight || room.Y > chart.Line * 3;
        // In Mermaid 13 the top axis writes its dates in the room over the rows (diagram-gantt layout/parts.ts axesOf).
        bool raised = TopAxis && dated && !HasLook;
        if (raised)
            top += chart.Line + gap;
        float left = margin + (sections > 0 ? sections + (gap * 2) : 0), bottom = top;
        float width = canvas.HasWidth ? MathF.Max(1, room.X - (left - margin)) : chart.Em(48);
        if (HasLook && canvas.HasWidth && room.X + (margin * 2) > Metrics.LeftPadding + Metrics.RightPadding) {
            left = Metrics.LeftPadding;
            width = room.X + (margin * 2) - Metrics.LeftPadding - Metrics.RightPadding;
        }
        float right = left + width;
        if (canvas.HasWidth && (firstMilestone || lastMilestone)) {
            float radius = HasLook ? Metrics.BarHeight * GanttMilestoneScale / 2 * MathF.Sqrt(2) : (chart.Line / 2) - 1;
            if (firstMilestone)
                left = MathF.Max(left, (Narrow && sections > 0 ? GanttSectionX + sections + GanttSectionGap : margin) + radius);
            if (lastMilestone)
                right = MathF.Min(right, canvas.Width - margin - radius);
            width = MathF.Max(1, right - left);
        }
        // Mermaid 13 puts a label right of its bar unless it would pass the chart's width less half the left padding, which
        // is 37.5 past the axis's end (diagram-gantt layout/bars.ts labelOf, metrics labelRightRoom).
        float labelEdge = HasLook && canvas.HasWidth && room.X + (margin * 2) > Metrics.LeftPadding + Metrics.RightPadding
            ? room.X + (margin * 2) - ((GanttLabelRightRoom - 1) * Metrics.LeftPadding) : float.NaN;
        float floor = canvas.HasHeight ? MathF.Max(top + 1, room.Y + canvasTop() - (dated ? (gap / 2) + chart.Line : 0)) : float.PositiveInfinity;

        // Where every row goes: a section is at least as tall as its name. In Mermaid 13 the name is centred on the rows and does
        // not raise them (layout/parts.ts sectionsOf); here it reaches half a row past them at most, and never into the name before.
        float[] tops = new float[tasks.Length];
        // Each task's section style slot: its section's index modulo numberSectionStyles (diagram-gantt layout/rows.ts).
        int[] slots = new int[tasks.Length];
        List<(float Top, float Height, int Color)>? bands = HasLook ? [] : null;
        int band = 0;
        float nameEnd = float.NegativeInfinity;
        // Where the names stand in a narrow chart, and how high that makes each row.
        NamePlace[]? places = Narrow ? new NamePlace[tasks.Length] : null;
        float[]? rows = Narrow ? new float[tasks.Length] : null;
        for (int i = 0; i < tasks.Length;) {
            int next = SectionEnd(i);
            PixelText name = SectionText(tasks[i].Section, tasks[i].SectionRuns);
            if (places is not null) {
                for (int at = i; at < next; at++) {
                    if (!Vertical(tasks[at])) {
                        (float a, float b) = Bar(tasks[at]);
                        places[at] = PlaceOf(tasks[at], a, b);
                    }
                }
            }

            int[] lanes = Lanes(i, next);
            int laneCount = Math.Max(1, Folds.Max(lanes) + 1);
            float height = places is null ? laneCount * row : RowsOf(i, lanes, laneCount);
            if (crowded) {
                name = FitSection(tasks[i], height);
            }
            else if (!HasLook) {
                height = MathF.Max(height, sections > 0 || !canvas.HasWidth ? name.Size.Y + gap : 0);
            }
            else if (tasks[i].Section.Length > 0) {
                height = MathF.Max(height, name.Size.Y + (Narrow ? 0 : MathF.Max(-row, 2 * (nameEnd - bottom))));
                nameEnd = bottom + ((height + name.Size.Y) / 2) + GanttBandOffset;
            }
            float shown = MathF.Min(height, floor - bottom);
            if (crowded && shown < height && shown > 0)
                name = FitSection(tasks[i], shown);
            if (HasLook && shown > 0)
                bands!.Add((bottom, shown, ((band % Metrics.NumberSectionStyles) switch { 0 => chart.Options.Theme?.GanttSection, 2 => chart.Options.Theme?.GanttSection2, < GanttStyledSlots => chart.Options.Theme?.GanttAlternateSection, _ => chart.Options.Theme?.Text })?.Rgb ?? chart.Color(band)));
            if (sections > 0 && shown > 0) {
                if (!HasLook) {
                    int shade = ((chart.Options.Theme is { } page ? band % 2 == 0 ? page.GanttSection : page.GanttAlternateSection : null) ?? chart.Color(band)).Rgb;
                    chart.Fill(margin, bottom, right - margin, shown, shade, MarkStyle.ReadableAlpha(shade, chart.Options.Theme, BandAlpha));
                }
                // Mermaid 13 styles section slots 0 to 3; a name in a higher slot takes the text color (render/paint.ts).
                int sectionColor = ((band % Metrics.NumberSectionStyles < GanttStyledSlots ? chart.Options.Theme?.Title : chart.Options.Theme?.Text) ?? PixelScene.Foreground).Rgb;
                if (name.Size.Y <= shown + (HasLook && !canvas.HasHeight ? row : 0)) {
                    if (HasLook && name.IsStyled) {
                        chart.Block(name, GanttSectionX, bottom + ((shown - name.Size.Y) / 2), color: sectionColor, leftAligned: true);
                    }
                    else if (HasLook) {
                        float y = bottom + ((shown - name.Size.Y) / 2) + (sectionFont.Size / 2);
                        foreach ((string text, float lineWidth) in name.Lines) {
                            chart.Put(text, sectionFont, GanttSectionX, y, lineWidth, sectionColor);
                            y += sectionFont.Size;
                        }
                    }
                    else {
                        chart.Block(name, margin + gap, bottom + ((shown - name.Size.Y) / 2), decoration: LabelDecoration.Bold);
                    }
                }
            }
            for (int at = i; at < next; at++) {
                tops[at] = bottom + (rows is null ? lanes[at - i] * row : tops[at]);
                slots[at] = band % Metrics.NumberSectionStyles;
            }
            bottom += height;
            i = next;
            band++;
        }
        // What does not fit is left out; First scrolls to it.
        if (canvas.HasHeight)
            bottom = floor;

        // Mermaid 13's frame (diagram-gantt layout/metrics.ts, parts.ts): the rows start topPadding less bandOffset down; the
        // grid, and the excluded days under it, start gridLineStartPadding down and end on the bottom axis, topPadding above
        // the chart's foot; the today line runs from titleTopMargin to titleTopMargin above the foot.
        float plotTop = top + GanttBandOffset;
        float gridTop = HasLook ? plotTop - Metrics.TopPadding + Metrics.GridLineStartPadding : top, gridBottom = HasLook ? bottom + GanttBandOffset : bottom;
        // Mermaid 13 draws the excluded days first, under the grid and the bands (diagram-gantt render/render.ts).
        DrawExclusions();

        // The tasks by the tops of their rows, for the grid to stop at the names beside their bars.
        int[]? byTop = null;
        if (Narrow) {
            byTop = new int[tasks.Length];
            for (int i = 0; i < tasks.Length; i++) {
                byTop[i] = i;
                if (tops[i] + rows![i] > floor + 0.5f || tasks[i].End < minimum)
                    places![i] = default;
            }
            Array.Sort((float[])tops.Clone(), byTop);
        }

        // Ticks at round times, as many as their labels allow.
        string sample = Text(minimum, 24);
        double hours = TimeSpan.FromTicks((long)ticks).TotalHours, fits = Math.Max(1, Math.Floor(width / (dateFont.Measure(sample) + chart.Em(1.5f))));
        double step = s_steps[^1];
        foreach (double candidate in s_steps) {
            if (hours / candidate <= fits) {
                step = candidate;
                break;
            }
        }
        long size = Math.Max(1, (long)(step * TimeSpan.TicksPerHour));
        // Weeks start on Monday, as 0001-01-01 was one.
        long first = (minimum.Ticks + size - 1) / size * size;
        if (first > maximum.Ticks)
            first = minimum.Ticks;
        string previous = string.Empty;
        float end = right, after = float.NegativeInfinity;
        foreach (DateTime time in Ticks()) {
            float x = At(time);
            string text = Text(time, Every > 0 ? Unit switch { ScheduleUnit.Month => 24 * 28, ScheduleUnit.Week or ScheduleUnit.Day => 24, ScheduleUnit.Hour or ScheduleUnit.Minute => 1, _ => 0.001 } : step);
            if (HasLook)
                GridLine(x, MathF.Max(0, Narrow && TopAxis && dated ? plotTop - GanttTickPadding : gridTop), new RgbaColor((chart.Options.Theme?.GanttGrid ?? 0xd3d3d3).Rgb, TickAlpha));
            else
                chart.Scene.StrokeLine(new(x, top), new(x, bottom), PixelChart.Grid, 0.8f);
            // Mermaid 13 labels every tick, the same date again on ticks hours apart (diagram-gantt layout/ticks.ts tickLabel).
            if (dated && (HasLook || text != previous)) {
                float half = dateFont.Measure(text) / 2, middle = MathF.Max(x, margin + half);
                // In Mermaid 13's frame the last label may reach into the right padding, as Mermaid's does.
                if (canvas.HasWidth)
                    middle = MathF.Max(margin + half, MathF.Min(middle, (!HasLook ? canvas.Width - margin : float.IsNaN(labelEdge) ? right + margin : room.X + (margin * 2)) - half));
                // Ticks of a set interval may be closer than their labels: a label that would overlap the one before is left
                // out, which in Mermaid 13 is only where Mermaid's labels overlap too.
                if (middle - half > after && !(canvas.HasWidth && half * 2 > room.X)) {
                    TextAt(text, dateFont, middle, bottom + (gap / 2) + (chart.Line / 2), GeometryAnchor.Middle, alpha: HasLook ? TickAlpha : null);
                    if (TopAxis)
                        TextAt(text, dateFont, middle, HasLook ? plotTop - GanttTickPadding - (dateFont.Size * 0.35f) : top - (gap / 2) - (chart.Line / 2), GeometryAnchor.Middle, alpha: HasLook ? TickAlpha : null);
                    end = MathF.Max(end, middle + half);
                    after = middle + half + (Narrow ? GanttNarrowEdge : HasLook ? 0 : gap / 2);
                }
            }
            previous = text;
        }
        if (HasLook) {
            foreach ((float bandTop, float height, int color) in bands!)
                chart.Fill(0, bandTop, MathF.Min(right + (GanttBandRightTrim * Metrics.RightPadding), room.X + (margin * 2)), height, color, 51);
        }
        else {
            chart.Axis(left, bottom, right, bottom);
            if (TopAxis && dated)
                chart.Axis(left, top, right, top);
        }

        Buffer32<Vector2> roundedBuffer = default;
        Span<Vector2> rounded = roundedBuffer[..MilestonePoints];
        int omitted = 0;
        for (int i = 0; i < tasks.Length; i++) {
            ScheduleItem task = tasks[i];
            if (Vertical(task))
                continue;
            // Mermaid 13's axis runs to the last end, so a task that ends before it starts may start past it: it stands on its edge.
            if (task.End < minimum || (task.Start > maximum && !HasLook))
                continue;
            if (tops[i] + RowOf(i) > floor + 0.5f) {
                omitted++;
                continue;
            }
            float a = At(task.Start > maximum ? maximum : task.Start), b = At(task.End > maximum && task.Start > maximum ? maximum : task.End), middle = tops[i] + (RowOf(i) / 2), half = HasLook ? Metrics.BarHeight / 2 : (chart.Line * scale / 2) - 1;
            bool milestone = Milestone(task);
            // Mermaid 13 styles slots 0 to 3; a bar in a higher slot takes the text color and no outline (render/paint.ts barColours).
            bool styled = !HasLook || slots[i] < GanttStyledSlots;
            int color = (styled ? ColorOf(task) : task.Color ?? chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb;
            int border = BorderOf(task) ?? color;
            MarkStyle mark = default;
            if (!HasLook) {
                // The state's own fill and border, as a gantt has them; a color of the host's is a mark's.
                mark = chart.Mark(color, task.Color.HasValue);
                if (task.Color is null && chart.Options.Theme is { } page)
                    mark = mark with { Fill = new(color), Ink = MarkStyle.Visible(border, ThemeVariables.Mix((page.GanttSection ?? page.Background).Rgb, page.Background.Rgb, BandAlpha / 255.0), keepHue: true) };
            }
            if (milestone) {
                float radius = HasLook ? Metrics.BarHeight * GanttMilestoneScale / 2 * MathF.Sqrt(2) : half;
                // Mermaid 13 centres a milestone's square on the middle of its span (diagram-gantt/src/layout/bars.ts:61-62).
                if (HasLook)
                    a = b = (a + b) / 2;
                Vector2[] diamond = [new(a, middle - radius), new(a + radius, middle), new(a, middle + radius), new(a - radius, middle)];
                // Mermaid 13's square keeps the bar's 3 px corners (`rx`/`ry`, layout/bars.ts:209), turned and scaled with it.
                ReadOnlySpan<Vector2> outline = HasLook ? RoundedMilestone(new Vector2(a, middle), Metrics.BarHeight * GanttMilestoneScale / 2, GanttBarRadius * GanttMilestoneScale, rounded) : diamond;
                chart.Scene.FillPolygon(outline, HasLook ? new RgbaColor(color) : mark.Fill);
                if (!HasLook)
                    chart.Scene.StrokePolygon(outline, mark.Ink, mark.Outline);
                // The bar's 2 px stroke, scaled with the square by `scale(0.8)` (render/render.ts:240-249, layout/metrics.ts:109,140).
                if (HasLook && styled)
                    chart.Scene.StrokePolygon(outline, border, GanttBarStroke * GanttMilestoneScale);
                if (HasLook)
                    canvas.Add(diamond, First + i, (task.End - task.Start).TotalDays);
                a -= radius;
                b += radius;
                end = MathF.Max(end, b);
            }
            else {
                if (canvas.HasWidth)
                    (a, b) = (Math.Clamp(a, left, right), Math.Clamp(b, left, right));
                b = MathF.Max(b, a + 2);
                // Bars on one line of a compact chart may touch.
                float drawn = MathF.Max(1, b - a - (Compact ? 1 : 0));
                if (HasLook)
                    chart.Fill(a, middle - half, drawn, half * 2, color, radius: 3);
                else
                    chart.Mark(new(a, middle - half), new(a + drawn, middle + half), mark, 3);
                if (HasLook && styled)
                    chart.Outline(a, middle - half, drawn, half * 2, border, 2, 3);
                // What is done is a darker strip along the bar's foot.
                if (task.Progress is > 0 and var done)
                    chart.Fill(a, middle + (half * 0.5f), drawn * (float)done, half * 0.5f, 0x000000, 90, 2);
            }
            if (!milestone || !HasLook)
                canvas.Add(a, middle - half, b - a, half * 2, First + i, (task.End - task.Start).TotalDays);
            // In the bar; else right of it; else left; else right, making the drawing wider.
            float text = HasLook ? 0 : taskFont.Measure(task.Name);
            bool doneOrActive = (task.Status & (ScheduleTaskStatus.Done | ScheduleTaskStatus.Active)) != 0;
            int insideColor = HasLook && chart.Options.Theme is { } theme
                ? !styled ? theme.Text.Rgb
                : doneOrActive ? theme.GanttTaskTextDark?.Rgb ?? (HasLook ? PixelChart.ReadableOn(theme.Text.Rgb, color) : PixelChart.Contrast(color))
                    : (task.Status & ScheduleTaskStatus.Critical) != 0 ? (theme.GanttCriticalText ?? theme.Text).Rgb : (theme.GanttTaskText ?? theme.Text).Rgb
                : chart.TextOn(mark.Fill);
            // Outside an unstyled slot's bar a label takes taskTextDarkColor (render/paint.ts labelColour).
            int outsideColor = HasLook && !styled ? chart.Options.Theme is { } plain ? (plain.GanttTaskTextDark ?? plain.Text).Rgb : PixelScene.Foreground
                : HasLook && (task.Status & ScheduleTaskStatus.Active) != 0 && (task.Status & ScheduleTaskStatus.Done) == 0
                ? insideColor : HasLook ? chart.Options.Theme?.GanttTaskTextOutside?.Rgb ?? PixelScene.Foreground : PixelScene.Foreground;
            LabelDecoration outsideDecoration = HasLook && milestone ? LabelDecoration.Italic : LabelDecoration.None, insideDecoration = LabelDecoration.None;
            // A clickable label is bold and #003163 in every theme, after a styled done task's outside label (render/paint.ts
            // labelColour, layout/bars.ts labelOf), and measured bold. That blue is lost on a dark page: a dark theme takes a light
            // one, and in a bar too light for it the bar's own text colour (deliberate-differences.json).
            if (HasLook && task.Clickable) {
                bool dark = chart.Options.Theme?.IsDark == true;
                int link = dark ? GanttClickableTextOnDark : GanttClickableText;
                (insideDecoration, outsideDecoration) = (LabelDecoration.Bold, outsideDecoration | LabelDecoration.Bold);
                if (!dark || PixelChart.ContrastRatio(link, color) >= 4.5)
                    insideColor = link;
                if (!styled || dark || (task.Status & ScheduleTaskStatus.Done) == 0)
                    outsideColor = link;
            }
            if (HasLook) {
                PlaceName(task, i, a, b, middle, milestone, insideColor, insideDecoration, outsideColor, outsideDecoration);
                continue;
            }
            if (!milestone && text + (gap * 2) <= b - a) {
                TextAt(task.Name, taskFont, (a + b) / 2, middle, GeometryAnchor.Middle, insideColor, insideDecoration);
            }
            else if (Before(a, b, text)) {
                TextAt(task.Name, taskFont, a - gap, middle, GeometryAnchor.End, outsideColor, outsideDecoration);
            }
            else if (!canvas.HasWidth || b + text <= labelEdge) {
                TextAt(task.Name, taskFont, b + gap, middle, color: outsideColor, decoration: outsideDecoration);
                end = MathF.Max(end, b + gap + text);
            }
            else {
                // As much as there is room for, on the side that has the most.
                float beyond = right + margin - b - gap, ahead = a - gap - left, inside = milestone ? 0 : b - a - gap;
                PixelText part = chart.Fit(task.Name, taskFont, MathF.Max(1, MathF.Max(beyond, MathF.Max(ahead, inside))), 1);
                string shown = part.Lines[0].Text;
                if (inside >= beyond && inside >= ahead)
                    TextAt(shown, taskFont, a + (gap / 2), middle, color: insideColor, decoration: insideDecoration);
                else if (beyond >= ahead)
                    TextAt(shown, taskFont, b + gap, middle, color: outsideColor, decoration: outsideDecoration);
                else
                    TextAt(shown, taskFont, a - gap, middle, GeometryAnchor.End, outsideColor, outsideDecoration);
            }
        }
        canvas.OmittedNames = omitted;
        if (Look is { CurrentTime: { } now } look && now >= minimum && now <= maximum && bottom > top) {
            float x = At(now);
            if (HasLook)
                chart.Scene.StrokeLine(new(x, plotTop - Metrics.TopPadding + Metrics.TitleTopMargin), new(x, gridBottom + Metrics.TopPadding - Metrics.TitleTopMargin), look.CurrentTimeInk, look.CurrentTimeWidth);
            else
                chart.Scene.StrokeLine(new(x, top), new(x, bottom), look.CurrentTimeInk, look.CurrentTimeWidth);
        }
        float footer = HasLook && !canvas.HasHeight ? Metrics.TopPadding + GanttBandOffset : (dated ? (gap / 2) + chart.Line : 0) + margin;
        // A small `topPadding` leaves the dates under the plot no room of its own; the canvas keeps them, as Mermaid 13's does.
        if (HasLook && dated)
            footer = MathF.Max(footer, GanttBandOffset + (chart.Line * 1.25f));
        List<(Vector2 Min, Vector2 Max)>? markerLabels = null;
        float reach = HasLook ? end : end + margin;
        for (int i = 0; i < tasks.Length; i++) {
            ScheduleItem task = tasks[i];
            if (!Vertical(task) || task.Start < minimum || task.Start > maximum)
                continue;
            float x = At(task.Start);
            // Mermaid 13 strokes a marker, and writes its label, in vertLineColor at vertFontSize 15 (render/paint.ts, layout/metrics.ts).
            int color = (task.Color ?? (HasLook ? chart.Options.Theme?.GanttVertical : null) ?? BorderOf(task) ?? ColorOf(task)).Rgb;
            // Mermaid 13 runs a marker from the grid's top to 2 × barHeight past the rows (layout/bars.ts, vertOverhang).
            float markerTop = HasLook ? gridTop : top, markerBottom = HasLook ? gridTop + (bottom - top) + (2 * Metrics.BarHeight) : bottom;
            // In a narrow chart it leaves the row of dates free, which stand closer there.
            float dates = bottom + (gap / 2) + ((chart.Line + dateFont.LineHeight) / 2);
            if (Narrow && dated && markerBottom > dates) {
                chart.Scene.StrokeLine(new(x, markerTop), new(x, gridBottom), color, 2);
                chart.Scene.StrokeLine(new(x, dates), new(x, markerBottom), color, 2);
            }
            else {
                chart.Scene.StrokeLine(new(x, markerTop), new(x, markerBottom), color, HasLook ? 2 : 1.5f);
            }

            canvas.Add(x - 1, markerTop, 2, markerBottom - markerTop, First + i, (task.End - task.Start).TotalDays);
            LabelFont markerFont = HasLook ? chart.Font with { Size = chart.Font.Size * (GanttVerticalFontSize / 16) } : taskFont;
            float markerRoom = MathF.Max(1, right - left);
            PixelText label = NameBlock(task, markerFont, markerRoom) ?? new PixelText(task.Name.AsMemory(), markerFont, markerRoom, false);
            // Its label is centred on the marker, past the axis if need be, and the drawing widens to hold it (layout/bars.ts).
            float labelLeft = HasLook ? MathF.Max(0, x - (label.Size.X / 2)) : Math.Clamp(x - (label.Size.X / 2), left, MathF.Max(left, right - label.Size.X));
            Vector2 labelMin = new(labelLeft, bottom + (dated ? chart.Line + gap : gap));
            _ = PlaceMarkerLabel(markerLabels ??= [], ref labelMin, label.Size, gap);
            Vector2 labelMax = labelMin + label.Size;
            chart.Block(label, labelMin.X, labelMin.Y, color: HasLook ? color : PixelScene.Foreground, lineHeight: label.Font.LineHeight);
            canvas.Add(labelMin.X, labelMin.Y, label.Size.X, label.Size.Y, First + i, (task.End - task.Start).TotalDays);
            footer = MathF.Max(footer, labelMax.Y + margin - bottom);
            reach = MathF.Max(reach, labelMax.X);
        }
        canvas.Finish(reach, bottom + footer, HasLook);

        // Mermaid 13's label rule (diagram-gantt layout/bars.ts labelOf): inside a bar it is no wider than, else labelGap right of
        // it, else, where that would pass the chart's width, left of it. A milestone's bar is its square. Lines are centred on
        // the bar together, so a third one reaches into the rows beside it.
        void PlaceName(ScheduleItem task, int index, float a, float b, float middle, bool milestone, int insideColor, LabelDecoration insideDecoration, int outsideColor, LabelDecoration outsideDecoration) {
            if (milestone)
                (a, b) = ((a + b - Metrics.BarHeight) / 2, (a + b + Metrics.BarHeight) / 2);
            NamePlace place = places is null ? Mermaid13Place(task, a, b) : places[index];
            bool inside = place.Side == NameSide.Inside, before = place.Side == NameSide.Before;
            (float x, GeometryAnchor anchor, int color, LabelDecoration decoration) = inside
                ? ((a + b) / 2, GeometryAnchor.Middle, insideColor, milestone ? insideDecoration | LabelDecoration.Italic : insideDecoration)
                : (before ? a - GanttLabelGap : b + GanttLabelGap, before ? GeometryAnchor.End : GeometryAnchor.Start, outsideColor, outsideDecoration);
            LabelFont font = place.Size == taskFont.Size ? taskFont : taskFont with { Size = place.Size };
            if (place.Block is not { } block) {
                TextAt(task.Name, font, x, middle, anchor, color, decoration);
            }
            else {
                // Beside the bar, on either side of it, its lines start at one place, as in Mermaid 13.
                if (anchor == GeometryAnchor.End)
                    (x, anchor) = (x - block.Size.X, GeometryAnchor.Start);
                chart.Block(block, x, middle - (block.Size.Y / 2), anchor, color == PixelScene.Foreground ? chart.Options.Theme?.Text.Rgb ?? color : color, decoration, font.LineHeight, leftAligned: !inside);
            }
            if (place.Side == NameSide.After)
                end = MathF.Max(end, b + GanttLabelGap + place.Width);
        }

        NamePlace Mermaid13Place(ScheduleItem task, float a, float b) {
            PixelText? block = NameBlock(task, taskFont, float.PositiveInfinity);
            float text = block?.Size.X ?? taskFont.Measure(task.Name, task.Clickable);
            return new(text <= b - a ? NameSide.Inside : Before(a, b, text) ? NameSide.Before : NameSide.After, taskFont.Size, text, block);
        }

        // Where a name can be read in a narrow chart: in its bar, right of it or left of it, as Mermaid 13 asks but never past the
        // canvas or over the section's name; else in lines no higher than a row where there is most room; else the same in smaller
        // letters. One no row holds at the smallest size makes its row higher.
        NamePlace PlaceOf(ScheduleItem task, float a, float b) {
            float leftEdge = task.Section.Length > 0 && sections > 0 ? GanttSectionX + sections + GanttSectionGap : GanttNarrowEdge;
            Buffer16<(float Room, NameSide Side)> roomBuffer = default;
            Span<(float Room, NameSide Side)> rooms = roomBuffer[..3];
            rooms[0] = (b - a - (2 * GanttBarStroke), NameSide.Inside);
            rooms[1] = (canvas.Width - GanttNarrowEdge - b - GanttLabelGap, NameSide.After);
            rooms[2] = (a - GanttLabelGap - leftEdge, NameSide.Before);
            float widest = MathF.Max(rooms[0].Room, MathF.Max(rooms[1].Room, rooms[2].Room));
            for (LabelFont font = taskFont; ; font = font with { Size = MathF.Max(SmallestName, font.Size - 1) }) {
                PixelText? block = NameBlock(task, font, float.PositiveInfinity);
                float text = block?.Size.X ?? font.Measure(task.Name, task.Clickable);
                bool one = block is null || Ink(block) <= row;
                if (one && text <= rooms[0].Room && (block is null || Ink(block) <= Metrics.BarHeight - GanttBarStroke))
                    return new(NameSide.Inside, font.Size, text, block);
                if (one && text <= rooms[1].Room && (text > rooms[2].Room || float.IsNaN(labelEdge) || b + text <= labelEdge))
                    return new(NameSide.After, font.Size, text, block);
                if (one && text <= rooms[2].Room)
                    return new(NameSide.Before, font.Size, text, block);
                // Not wrapped at all when all the lines of a row are too short for it.
                if (block is not null || text <= (widest + font.Size) * MathF.Floor((row + font.LineHeight - font.Size) / font.LineHeight)) {
                    NamePlace best = default;
                    foreach ((float room, NameSide side) in rooms) {
                        if (room <= best.Room || room < font.Size)
                            continue;
                        PixelText wrapped = NameBlock(task, font, room)!;
                        if (wrapped.Size.X <= room && Ink(wrapped) <= (side == NameSide.Inside ? Metrics.BarHeight - GanttBarStroke : row))
                            best = new(side, font.Size, wrapped.Size.X, wrapped) { Room = room };
                    }
                    if (best.Block is not null)
                        return best;
                }
                if (font.Size <= SmallestName) {
                    (float room, NameSide side) = rooms[1].Room >= rooms[2].Room ? rooms[1] : rooms[2];
                    PixelText lines = NameBlock(task, font, MathF.Max(font.Size, room), true)!;
                    return new(side, font.Size, lines.Size.X, lines);
                }
            }
        }

        // A task's name of several lines, with styles or to wrap; null for one plain line.
        static PixelText? NameBlock(ScheduleItem task, in LabelFont font, float wrap, bool breakWords = false) {
            return task.NameRuns is { } runs ? new PixelText(runs, font, wrap, task.Clickable, font.LineHeight, breakWords)
            : float.IsFinite(wrap) || task.Name.Contains('\n') ? new PixelText(task.Name.AsMemory(), font, wrap, task.Clickable, font.LineHeight, breakWords) : null;
        }

        float RowOf(int index) {
            return rows is null ? row : rows[index];
        }

        // The rows of a narrow chart's section, each as high as its names need: their tops from the section's go to `tops`.
        float RowsOf(int from, int[] lanes, int count) {
            float height = 0;
            for (int lane = 0; lane < count; lane++) {
                float high = row;
                for (int at = 0; at < lanes.Length; at++) {
                    if (lanes[at] == lane && places![from + at].Block is { } block)
                        high = MathF.Max(high, Ink(block));
                }

                for (int at = 0; at < lanes.Length; at++) {
                    if (lanes[at] == lane)
                        (tops[from + at], rows![from + at]) = (height, high);
                }

                height += high;
            }
            return height;
        }

        static float Ink(PixelText block) {
            return block.Size.Y - (block.Font.LineHeight - block.Font.Size);
        }

        // A task's bar, or the square of a milestone, as it is drawn.
        (float A, float B) Bar(ScheduleItem task) {
            float a = At(task.Start > maximum ? maximum : task.Start), b = At(task.End > maximum && task.Start > maximum ? maximum : task.End);
            if (Milestone(task))
                return ((a + b - Metrics.BarHeight) / 2, (a + b + Metrics.BarHeight) / 2);
            a = Math.Clamp(a, left, right);
            return (a, MathF.Max(Math.Clamp(b, left, right), a + 2));
        }

        // A tick's line, in a narrow chart not through a name beside its bar.
        void GridLine(float x, float from, RgbaColor ink) {
            foreach (int i in byTop ?? []) {
                NamePlace place = places![i];
                if (place.Side is not (NameSide.After or NameSide.Before))
                    continue;
                (float a, float b) = Bar(tasks[i]);
                float start = place.Side == NameSide.After ? b + GanttLabelGap : a - GanttLabelGap - place.Width;
                if (x < start - 1 || x > start + place.Width + 1)
                    continue;
                float middle = tops[i] + (RowOf(i) / 2), half = (place.Block?.Size.Y ?? (place.Size * 1.15f)) / 2;
                if (middle - half > from)
                    chart.Scene.StrokeLine(new(x, from), new(x, middle - half), ink, 1);
                from = MathF.Max(from, middle + half);
            }
            if (gridBottom > from || byTop is null)
                chart.Scene.StrokeLine(new(x, from), new(x, gridBottom), ink, 1);
        }

        float SectionWidth() {
            float widest = 0;
            for (int i = 0; i < tasks.Length; i++) {
                if (tasks[i].Section.Length > 0 && (i == 0 || tasks[i].SectionOrdinal != tasks[i - 1].SectionOrdinal || tasks[i].Section != tasks[i - 1].Section))
                    widest = MathF.Max(widest, SectionText(tasks[i].Section, tasks[i].SectionRuns).Size.X);
            }

            return widest;
        }

        float canvasTop() {
            return raised ? top - chart.Line - gap : top;
        }

        void DrawExclusions() {
            if (Excluded is not { } excluded || bottom <= top)
                return;
            int? color = chart.Options.Theme?.GanttExcluded?.Rgb;
            for (int at = 0; at < excluded.Count; at++) {
                (DateTime start, DateTime finish) = excluded[at];
                DateTime from = start < minimum ? minimum : start, to = finish > maximum ? maximum : finish;
                if (from < to)
                    chart.Fill(At(from), gridTop, At(to) - At(from), gridBottom - gridTop, color ?? PixelScene.Foreground, color is null ? (byte)48 : (byte)255);
            }
        }

        int SectionEnd(int from) {
            int next = from + 1;
            while (next < tasks.Length && tasks[next].Section == tasks[from].Section && tasks[next].SectionOrdinal == tasks[from].SectionOrdinal)
                next++;
            return next;
        }

        // A section's name in rows so high: on fewer lines, cut off.
        PixelText FitSection(ScheduleItem task, float height) {
            return chart.Fit(task.Section, chart.Font, sectionRoom, Math.Max(1, (int)(height / chart.Line)), true);
        }

        PixelText SectionText(string section, IReadOnlyList<PixelTextLine>? runs) {
            return runs is not null
            ? new PixelText(runs, sectionFont, sectionRoom, !HasLook, HasLook ? sectionFont.Size : null, breakSections)
            : HasLook ? new PixelText(section.AsMemory(), sectionFont, sectionRoom, false, sectionFont.Size, breakSections) : crowded ? chart.Fit(section, chart.Font, sectionRoom, int.MaxValue, true) : chart.Wrap(section, sectionRoom, true);
        }

        void TextAt(string text, LabelFont font, float x, float y, GeometryAnchor anchor = GeometryAnchor.Start, int color = PixelScene.Foreground, LabelDecoration decoration = LabelDecoration.None, byte? alpha = null) {
            if (!HasLook && font == chart.Font) {
                chart.Text(text, x, y, anchor, color);
                return;
            }
            float width = font.Measure(text, decoration);
            chart.Put(text, font, anchor == GeometryAnchor.Middle ? x - (width / 2) : anchor == GeometryAnchor.End ? x - width : x, y, width,
                color == PixelScene.Foreground ? chart.Options.Theme?.Text.Rgb ?? color : color, decoration, alpha: alpha);
        }

        string Text(DateTime time, double hoursApart) {
            return Look is not null ? Look.Label(time)
            : time.ToString(DateFormat ?? (hoursApart >= 24 * 365 ? "yyyy" : hoursApart >= 24 * 28 ? "MMM yyyy" : hoursApart >= 24 ? "d" : hoursApart >= 1 / 60.0 ? "t" : "T"), DisplayCulture.OrInvariant(chart.Options.Culture));
        }

        // Each task's line in its section: its own, or in a compact chart the first one that is free when it starts, which
        // Mermaid 13 asks in the order of their starts (layout/rows.ts maxIntersections).
        int[] Lanes(int from, int to) {
            int[] lanes = new int[to - from];
            var free = new List<float>();
            int ordinary = 0;
            (DateTime Start, int Index)[]? order = null;
            if (Compact && HasLook) {
                order = new (DateTime, int)[to - from];
                for (int i = from; i < to; i++)
                    order[i - from] = (tasks[i].Start, i);
                Array.Sort(order);
            }
            for (int at = from; at < to; at++) {
                int i = order is null ? at : order[at - from].Index;
                ScheduleItem task = tasks[i];
                if (Vertical(task)) {
                    lanes[i - from] = -1;
                    continue;
                }
                if (!Compact) {
                    lanes[i - from] = ordinary++;
                    continue;
                }
                // The label may be beside the bar, on either side.
                float a = At(task.Start), b = MathF.Max(At(task.End), a + 2), text;
                bool inside, before;
                if (places is not null) {
                    text = places[i].Width;
                    (inside, before) = (places[i].Side == NameSide.Inside, places[i].Side == NameSide.Before);
                }
                else if (HasLook) {
                    text = NameBlock(task, taskFont, float.PositiveInfinity)?.Size.X ?? taskFont.Measure(task.Name, task.Clickable);
                    inside = text <= (Milestone(task) ? Metrics.BarHeight : b - a);
                    before = !inside && Before(a, b, text);
                }
                else {
                    text = taskFont.Measure(task.Name);
                    inside = !Milestone(task) && text + (gap * 2) <= b - a;
                    before = !inside && Before(a, b, text);
                }
                float half = Milestone(task) ? HasLook ? Metrics.BarHeight * GanttMilestoneScale / 2 * MathF.Sqrt(2) : chart.Line / 2 : 0, start = before ? a - half - gap - text : a - half, stop = inside || before ? b + half : b + half + gap + text;
                int lane = free.FindIndex(until => until <= start + 0.01f);
                if (lane < 0) {
                    lane = free.Count;
                    free.Add(0);
                }
                free[lane] = inside ? stop : stop + gap;
                lanes[i - from] = lane;
            }
            return lanes;
        }

        IEnumerable<DateTime> Ticks() {
            if (HasLook) {
                var d3 = new List<DateTime>();
                TimeTicks.Add(d3, minimum, maximum, Every, (TimeTicks.Unit)Unit, WeekStart);
                return d3;
            }
            if (Every > 0 && Interval(minimum, maximum) is { } interval)
                return interval;
            var list = new List<DateTime>();
            for (long tick = first; tick <= maximum.Ticks && tick <= DateTime.MaxValue.Ticks; tick += size)
                list.Add(new DateTime(tick));
            return list;
        }

        // A label that is not in its bar goes left of it when it would pass the edge on the right and there is room on the left.
        bool Before(float a, float b, float text) {
            return HasLook && !float.IsNaN(labelEdge) ? b + text > labelEdge && a - GanttLabelGap - text >= 0
                : (float.IsNaN(labelEdge) ? b + gap + text > right : b + text > labelEdge) && a - gap - text >= left;
        }

        static bool Vertical(ScheduleItem task) {
            return (task.Status & ScheduleTaskStatus.Vertical) != 0;
        }

        static bool Milestone(ScheduleItem task) {
            return !Vertical(task) && ((task.Status & ScheduleTaskStatus.Milestone) != 0 || task.Start == task.End);
        }

        // Mermaid 13's bar states (gantt paint.ts stateOf): active before done, either over crit, which then gives only the border
        // (`activeCrit`, `doneCrit`).
        int ColorOf(ScheduleItem task) {
            return (task.Color ?? (chart.Options.Theme is { } theme
            ? (task.Status & ScheduleTaskStatus.Active) != 0 ? theme.TaskActive : (task.Status & ScheduleTaskStatus.Done) != 0 ? theme.TaskDone : (task.Status & ScheduleTaskStatus.Critical) != 0 ? theme.TaskCritical : theme.Task
            : (task.Status & ScheduleTaskStatus.Active) != 0 ? 0xf58518 : (task.Status & ScheduleTaskStatus.Done) != 0 ? 0x54a24b : (task.Status & ScheduleTaskStatus.Critical) != 0 ? 0xe45756 : 0x4c78a8)).Rgb;
        }

        int? BorderOf(ScheduleItem task) {
            return chart.Options.Theme is not { } theme ? null
            : (task.Status & ScheduleTaskStatus.Critical) != 0 ? theme.GanttCriticalBorder?.Rgb
            : (task.Status & ScheduleTaskStatus.Active) != 0 ? theme.GanttActiveBorder?.Rgb
            : (task.Status & ScheduleTaskStatus.Done) != 0 ? theme.GanttDoneBorder?.Rgb : theme.GanttTaskBorder?.Rgb;
        }

        // Where all begins and ends at one instant, Mermaid 13's scale has it in the middle.
        float At(DateTime time) {
            return HasLook && maximum == minimum ? left + (width / 2) : left + (float)((time - minimum).Ticks / ticks * width);
        }
    }

    /// <summary>Ticks every so many units, or null when there would be more than anyone could read.</summary>
    private List<DateTime>? Interval(DateTime minimum, DateTime maximum) {
        const int Most = 1000;
        var list = new List<DateTime>();
        if (Unit == ScheduleUnit.Month) {
            // Counted from January, as d3 counts them.
            for (int month = (minimum.Year * 12) + minimum.Month - 1; month < 12 * 9999 && list.Count <= Most; month++) {
                var date = new DateTime(month / 12, (month % 12) + 1, 1);
                if (date > maximum)
                    break;
                if (month % Every == 0 && date >= minimum)
                    list.Add(date);
            }
            return list.Count > Most ? null : list;
        }
        long unit = Unit switch {
            ScheduleUnit.Millisecond => TimeSpan.TicksPerMillisecond,
            ScheduleUnit.Second => TimeSpan.TicksPerSecond,
            ScheduleUnit.Minute => TimeSpan.TicksPerMinute,
            ScheduleUnit.Hour => TimeSpan.TicksPerHour,
            ScheduleUnit.Week => TimeSpan.TicksPerDay * 7,
            _ => TimeSpan.TicksPerDay,
        };
        // 0001-01-01 was a Monday.
        long origin = Unit == ScheduleUnit.Week ? ((int)WeekStart + 6) % 7 * TimeSpan.TicksPerDay : 0;
        if (Every > DateTime.MaxValue.Ticks / unit || (maximum.Ticks - minimum.Ticks) / (unit * Every) > Most)
            return null;
        long every = unit * Every;
        for (long tick = Math.Max(0, origin + ((minimum.Ticks - origin + every - 1) / every * every)); tick <= maximum.Ticks; tick += every)
            list.Add(new DateTime(tick));
        return list;
    }
}

/// <summary>
/// Mermaid 13's gantt metrics in px, each from its <c>gantt.*</c> key (diagram-gantt layout/metrics.ts defaults, read by
/// layout/env.ts:115-180): a bar's height and the gap under it, the padding above the rows and either side of the plot, where
/// the grid starts, the title's and today line's margin, the task and section font sizes, and how many section styles cycle.
/// </summary>
internal readonly record struct GanttMetrics(float BarHeight, float BarGap, float TopPadding, float LeftPadding, float RightPadding,
    float GridLineStartPadding, float TitleTopMargin, float FontSize, float SectionFontSize, int NumberSectionStyles) {
    internal static readonly GanttMetrics Default = new(BarHeight: 20, BarGap: 4, TopPadding: 50, LeftPadding: 75, RightPadding: 75,
        GridLineStartPadding: 35, TitleTopMargin: 25, FontSize: 11, SectionFontSize: 11, NumberSectionStyles: 4);
}
