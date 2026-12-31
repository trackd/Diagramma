using System.Numerics;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Timeline;

internal static partial class TimelineLayout {
    // Runs are a label's bold and italic, as Mermaid 13 draws them; null when it has none.
    private readonly record struct Section(string Text, int First, SourceSpan Span) {
        internal List<PixelTextLine>? Runs { get; init; }
    }
    private readonly record struct Event(string Text, SourceSpan Span) {
        internal List<PixelTextLine>? Runs { get; init; }
        internal PixelText? Wrapped { get; init; }
    }
    private readonly record struct Period(string Text, int Section, List<Event> Events, SourceSpan Span) {
        internal List<PixelTextLine>? Runs { get; init; }
        internal PixelText? Wrapped { get; init; }
        /// <summary>The empty column of a section without periods: laid out, never drawn.</summary>
        internal bool Gap { get; init; }
    }

    /// <summary>How Mermaid 13 paints a timeline box (diagram-timeline render/paint.ts).</summary>
    private enum BoxPaint : byte {
        /// <summary>The cScale palettes, with a cScaleInv rule under the box (<c>timelineScaleColors</c>).</summary>
        Scale,
        /// <summary>The slot's pale tint and its outline (<c>timelineTintedBoxes</c>, where the theme has a border palette).</summary>
        Tinted,
        /// <summary>mainBkg and nodeBorder, outlined in the border palette's slot where the theme has one.</summary>
        Plain,
    }

    /// <summary>Mermaid 13 gives a section without periods one empty column; a gap period holds its place.</summary>
    private static void Gaps(List<Section> sections, List<Period> periods) {
        int added = 0;
        for (int s = 0; s < sections.Count; s++) {
            int first = sections[s].First + added;
            int next = s + 1 < sections.Count ? sections[s + 1].First + added : periods.Count;
            if (added > 0)
                sections[s] = sections[s] with { First = first };
            if (next != first)
                continue;
            periods.Insert(first, new(string.Empty, s, [], sections[s].Span) { Gap = true });
            added++;
        }
    }
    /// <summary>Validates source-owned labels, then draws periods along an arrow with events below and section bars above.</summary>
    private static bool Draw(MermaidDocument document, PixelChart chart) {
        var sections = new List<Section>();
        var periods = new List<Period>();
        string? title = null;
        List<PixelTextLine>? titleRuns = null;
        bool down = false;
        int eventCount = 0;
        // Mermaid's label reader, as the cells read it: "`…`" is markdown, other text only with markdownAlwaysOn; quotes and bare backticks are drawn.
        bool markdown = MermaidLabelText.MarkdownAlwaysOn(document, "timeline", byDefault: false);
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (document.Row(row).Kind) {
                case SyntaxKind.TimelineDiagram:
                    down = document.Text(document.Data<TimelineDiagramData>(row).Direction).Equals("TD", StringComparison.OrdinalIgnoreCase);
                    break;
                case SyntaxKind.Title: {
                    SourceSpan span = document.Data<PreambleData>(row).Value;
                    title = Decode(MermaidText.WithoutComments(document.Text(span)));
                    if (!ValidDiagramLabel(title, maxLength: chart.Options.MaxLabelLength))
                        return document.FailOnce(span, title.Length > chart.Options.MaxLabelLength ? DiagnosticCode.TextTooLong : DiagnosticCode.InvalidLabelText, Cap.Length(chart.Options.MaxLabelLength, "A title", host: true, title.Length));
                    (title, titleRuns) = MermaidLabelText.ReadDrawn(document, span, markdown, title);
                    break;
                }
                case SyntaxKind.TimelineSection: {
                    SourceSpan span = document.Data<TimelineTextData>(row).Text;
                    string text = Decode(MermaidText.WithoutComments(document.Text(span)));
                    if (!ValidDiagramLabel(text, maxLength: chart.Options.MaxLabelLength))
                        return document.FailOnce(span, text.Length > chart.Options.MaxLabelLength ? DiagnosticCode.TextTooLong : DiagnosticCode.InvalidLabelText, Cap.Length(chart.Options.MaxLabelLength, "A label", host: true, text.Length));
                    if (sections.Count + periods.Count + eventCount >= chart.Options.MaxNodes)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(chart.Options.MaxNodes, "sections, periods and events", host: true));
                    var label = MermaidLabelText.ReadDrawn(document, span, markdown, text);
                    sections.Add(new(label.Text, periods.Count, current.Span) { Runs = label.Runs });
                    break;
                }
                case SyntaxKind.TimelinePeriod: {
                    SourceSpan span = document.Data<TimelineTextData>(row).Text;
                    string text = Decode(MermaidText.WithoutComments(document.Text(span)));
                    if (!ValidDiagramLabel(text, maxLength: chart.Options.MaxLabelLength))
                        return document.FailOnce(span, text.Length > chart.Options.MaxLabelLength ? DiagnosticCode.TextTooLong : DiagnosticCode.InvalidLabelText, Cap.Length(chart.Options.MaxLabelLength, "A label", host: true, text.Length));
                    if (sections.Count + periods.Count + eventCount >= chart.Options.MaxNodes)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(chart.Options.MaxNodes, "sections, periods and events", host: true));
                    var label = MermaidLabelText.ReadDrawn(document, span, markdown, text);
                    periods.Add(new(label.Text, sections.Count - 1, [], current.Span) { Runs = label.Runs });
                    if (AstNames.On)
                        AstNames.Tell(current.Span, periods.Count);
                    break;
                }
                case SyntaxKind.TimelineEvent: {
                    // Sections, periods and events count against the node limit, and nothing against an edge limit: the
                    // connectors are not counted (Mermaid 13 limits.spec.ts).
                    if (sections.Count + periods.Count + eventCount >= chart.Options.MaxNodes)
                        return document.FailOnce(EventMark(document, current.Span), DiagnosticCode.TooManyNodes, Cap.Nodes(chart.Options.MaxNodes, "sections, periods and events", host: true));
                    string text = Decode(MermaidText.WithoutComments(document.Text(current.Span)));
                    if (!ValidDiagramLabel(text, maxLength: chart.Options.MaxLabelLength))
                        return document.FailOnce(current.Span, text.Length > chart.Options.MaxLabelLength ? DiagnosticCode.TextTooLong : DiagnosticCode.InvalidLabelText, Cap.Length(chart.Options.MaxLabelLength, "A label", host: true, text.Length));
                    if (text.Length == 0 || periods.Count == 0)
                        return document.FailOnce(current.Span, DiagnosticCode.InvalidEvent);
                    var label = MermaidLabelText.ReadDrawn(document, current.Span, markdown, text);
                    periods[^1].Events.Add(new(label.Text, current.Span) { Runs = label.Runs });
                    eventCount++;
                    break;
                }
            }
        }
        // Mermaid draws a timeline without periods or sections as its heading alone; sections alone each take an empty column.
        if (periods.Count == 0 && sections.Count == 0)
            return chart.Empty(title, titleRuns);
        Gaps(sections, periods);
        // `timeline.disableMulticolor` puts every period of a timeline without sections in colour slot 0 (diagram-timeline
        // layout/env.ts slotOf); `leftMargin` and `padding` are the left column's offset and the room around the drawing.
        bool multicolor = ThemeReader.ConfigFlag(document, ConfigurationNumbers.Key.TimelineDisableMulticolor) != true;
        return DrawModern(chart, title, titleRuns, sections, periods, multicolor, down,
            ThemeReader.ConfigLength(document, ConfigurationNumbers.Key.TimelineLeftMargin) ?? 150,
            ThemeReader.ConfigLength(document, ConfigurationNumbers.Key.TimelinePadding) ?? 50);
    }

    /// <summary>An event from its colon, where Mermaid 13 reports it, or its text when no colon is before it.</summary>
    private static SourceSpan EventMark(MermaidDocument document, SourceSpan text) {
        ReadOnlySpan<char> before = document.SourceText[..text.Start].TrimEnd(" \t");
        int colon = before.Length - 1;
        return colon >= 0 && before[colon] == ':' ? new SourceSpan(colon, text.Start + text.Length - colon) : text;
    }

    /// <summary>Sets each column's left edge from <paramref name="x"/>, <paramref name="gap"/> apart; returns where the next would start.</summary>
    private static float Place(float[] left, float[] width, float x, float gap) {
        for (int i = 0; i < left.Length; i++) {
            left[i] = x;
            x += width[i] + gap;
        }
        return x;
    }

    /// <summary>
    /// Mermaid 13 keeps a section's word whole as well (D558): a section label wider than its columns, less
    /// <paramref name="pad"/> on each side, widens each of them by an even share. Whether any column was widened.
    /// </summary>
    private static bool WidenForSections(List<Section> sections, float[] left, float[] width, float pad, Func<string, List<PixelTextLine>?, float, float> measure) {
        bool widened = false;
        for (int s = 0; s < sections.Count; s++) {
            int first = sections[s].First, next = s + 1 < sections.Count ? sections[s + 1].First : left.Length;
            if (next <= first)
                continue;
            float room = left[next - 1] + width[next - 1] - left[first] - (pad * 2);
            float over = measure(sections[s].Text, sections[s].Runs, MathF.Max(1, room)) - room;
            if (over <= 0.01f)
                continue;
            for (int i = first; i < next; i++)
                width[i] += over / (next - first);
            widened = true;
        }
        return widened;
    }

    /// <summary>A period's place among those written, from 1, for its <c>data-ast</c> name.</summary>
    private static int Number(in Period period) => AstNames.Told(period.Span) as int? ?? 0;

    private static void Put(PixelChart chart, ScenePartKind kind, string text, float x, float top, float width, float height, SourceSpan sourceSpan, AstName? ast) =>
        chart.Scene.Area(chart.Scene.Part(kind, string.Empty, text, sourceSpan: sourceSpan, ast: ast), new(x, top), new(x + width, top + height));

    private static bool DrawModern(PixelChart chart, string? title, List<PixelTextLine>? titleRuns, List<Section> sections, List<Period> periods,
        bool multicolor, bool down, float leftMargin, float padding) {
        float gap = 10, pad = down ? 5 : 20, width = 190, wrap = 150;
        // Mermaid 13's timeline pads `timeline.padding` (50) unless the host set a margin (diagram-timeline layout/finish.ts).
        float margin = chart.Options.HasMargin ? chart.Margin : padding;
        bool fitting = false;
        // The theme gives only colours; without one the drawing takes the default theme's palette.
        DiagramTheme theme = chart.Options.Theme ?? DiagramTheme.Mermaid12;
        // The neo themes draw the classic family's geometry (diagram-timeline theme/table.ts).
        bool slots = theme.ReduxColorSlots || theme.Tokens.Family == ThemeFamily.Redux || (theme.TimelineClassicLabels is null && theme.Tokens.Family != ThemeFamily.Neo);
        LabelFont font = theme.Tokens.Font(chart.Font);
        float lineHeight = font.LineHeight;
        // The timeline theme variables, else the family's (diagram-timeline theme/table.ts): the modern family's boxes are square,
        // tinted and labelled a padding below the top (events half a padding and 3 px); the classic family's round their top 5 px
        // in the cScale palettes, labelled half a padding below it. A box takes the cScale palettes, its slot's tint and outline
        // where the theme has a border palette (the modern family), or the plain mainBkg and nodeBorder (render/paint.ts).
        TimelineThemeVariables variables = theme.Timeline;
        float radius = variables.Radius ?? (slots ? 0 : 5);
        BoxPaint paint = variables.ScaleColors ?? !slots ? BoxPaint.Scale : slots && theme.ReduxColorSlots && (variables.TintedBoxes ?? (theme.Tokens.Family != ThemeFamily.Redux)) ? BoxPaint.Tinted : BoxPaint.Plain;
        float labelOffset = variables.LabelOffsetFor(pad) ?? (slots ? pad : pad / 2);
        float eventOffset = (pad / 2) + (variables.EventLabelShift ?? (slots ? 3 : 0));
        // The axis and connectors: 4 and 2 px under the cScale palettes, the theme's stroke width otherwise (layout/env.ts).
        float plainWidth = theme.Tokens.StrokeWidth;
        float axisWidth = paint == BoxPaint.Scale ? 4 : plainWidth, connectorWidth = paint == BoxPaint.Scale ? 2 : plainWidth;
        IReadOnlyList<RgbaColor> scale = slots && theme.IsDark == true && theme.RadarScale is { } light ? light : theme.Scale;
        Vector2[]? corners = null;
        // As in Mermaid 13, a word wider than its column stays whole and widens the column (D558); fitting to a narrow
        // width breaks it, as nothing else would fit it.
        PixelText Wrap(string value, List<PixelTextLine>? runs, float wrap) {
            return runs is not null
            ? new(runs, font, MathF.Max(1, wrap), slots, lineHeight, breakLongWords: fitting)
            : new(value.AsMemory(), font, MathF.Max(1, wrap), slots, lineHeight, breakLongWords: fitting);
        }

        float VirtualHeight(PixelText text) {
            return text.Size.Y + (chart.Font.Size * 0.55f) + pad;
        }
        // Mermaid 13 gives the lines the last slot's label colour under the cScale palettes (v12 repeats `.lineWrapper line` per slot),
        // the line colour in tinted boxes and nodeBorder in plain ones (render/paint.ts). The modern dark theme's labels are its cScale
        // darkened 75%, made to read on those pale fills; Mermaid 13 draws the lines on the dark canvas in that near-black too, so they
        // vanish. Diagramma keeps them in the line colour there (deliberate-differences.json, dark timeline lines under cScale).
        int ink = paint switch {
            BoxPaint.Scale => slots && theme.IsDark == true && theme.TimelineClassicLabels is null ? theme.Line.Rgb : ScaleLabel(11),
            BoxPaint.Tinted => theme.Line.Rgb,
            _ => theme.NodeStroke.Rgb,
        };
        if (down)
            return Down();
        float[] left = new float[periods.Count];
        float[] widths = new float[periods.Count];
        // The first column starts at v12's masterX, 50 + leftMargin (diagram-timeline layout/lr.ts, metrics.ts).
        float x = 50 + leftMargin, periodHeight = 0, stackHeight = 0;
        for (int i = 0; i < periods.Count; i++) {
            PixelText text = Wrap(periods[i].Text, periods[i].Runs, wrap);
            periods[i] = periods[i] with { Wrapped = text };
            widths[i] = MathF.Max(width, text.Size.X + (pad * 2));
            float stack = 0;
            for (int j = 0; j < periods[i].Events.Count; j++) {
                Event item = periods[i].Events[j];
                PixelText eventText = Wrap(item.Text, item.Runs, wrap);
                periods[i].Events[j] = item with { Wrapped = eventText };
                widths[i] = MathF.Max(widths[i], eventText.Size.X + (pad * 2));
                stack += VirtualHeight(eventText) + gap;
            }
            if (periods[i].Events.Count > 0)
                stackHeight = MathF.Max(stackHeight, stack - gap);
            if (!periods[i].Gap) // A section without a period has no row of them.
                periodHeight = MathF.Max(periodHeight, VirtualHeight(text) + 20);
        }
        x = Place(left, widths, x, gap);
        if (WidenForSections(sections, left, widths, pad, (text, runs, room) => Wrap(text, runs, room).Size.X))
            x = Place(left, widths, left[0], gap);
        float contentWidth = x - gap - left[0];
        float axisEnd = MathF.Max(contentWidth + (3 * leftMargin), x - gap);
        string? heading = string.IsNullOrEmpty(title) ? chart.Caption : title;
        LabelFont titleFont = font with { Size = font.Size * 2 };
        PixelText? titleText = string.IsNullOrEmpty(heading) ? null : titleRuns is not null && !string.IsNullOrEmpty(title)
            ? new PixelText(titleRuns, titleFont, float.PositiveInfinity, true)
            : PixelText.Title(heading, chart.Options, titleFont, float.PositiveInfinity, true);
        float titleX = (contentWidth / 2) - leftMargin;
        float titleTop = 20 - titleFont.Ascent;
        float shiftX = margin - MathF.Min(leftMargin, titleText is null ? leftMargin : titleX);
        float shiftY = margin - (titleText is null ? 50 : MathF.Min(50, titleTop));
        float titleShift = titleText is null ? 0 : MathF.Max(0, titleText.Size.Y - titleFont.Ascent - (32 * 0.245f));
        float top = 50 + shiftY + titleShift;
        float naturalRight = MathF.Max(axisEnd, titleText is null ? axisEnd : titleX + titleText.Size.X) + shiftX + margin;
        fitting = chart.Options.Width is { } available && float.IsFinite(available) && available > 0 && available + (margin * 2) < naturalRight;
        if (fitting) {
            margin = chart.Margin;
            (gap, pad) = (chart.Em(0.4f), chart.Em(0.4f));
            width = MathF.Max(chart.Em(3), (chart.Options.Width!.Value - (margin * 2) - (gap * (periods.Count - 1)) - chart.Em(0.8f)) / periods.Count);
            wrap = MathF.Max(1, width - (pad * 2));
            (x, periodHeight, stackHeight, shiftX) = (margin, 0, 0, 0);
            for (int i = 0; i < periods.Count; i++) {
                PixelText text = periods[i].Wrapped is { } old && old.Size.X <= wrap ? old : Wrap(periods[i].Text, periods[i].Runs, wrap);
                periods[i] = periods[i] with { Wrapped = text };
                widths[i] = MathF.Max(width, text.Size.X + (pad * 2));
                float stack = 0;
                for (int j = 0; j < periods[i].Events.Count; j++) {
                    Event item = periods[i].Events[j];
                    PixelText block = item.Wrapped is { } previous && previous.Size.X <= wrap ? previous : Wrap(item.Text, item.Runs, wrap);
                    periods[i].Events[j] = item with { Wrapped = block };
                    widths[i] = MathF.Max(widths[i], block.Size.X + (pad * 2));
                    stack += MathF.Max(50, VirtualHeight(block)) + gap;
                }
                if (periods[i].Events.Count > 0)
                    stackHeight = MathF.Max(stackHeight, stack - gap);
                left[i] = x;
                x += widths[i] + gap;
                periodHeight = MathF.Max(periodHeight, VirtualHeight(text) + 20);
            }
            axisEnd = x - gap + chart.Em(0.8f);
            top = chart.Begin(title, titleFont, center: (axisEnd + margin) / 2,
                wrapWidth: MathF.Max(1, chart.Options.Width!.Value - (margin * 2)), runs: titleRuns);
        }
        else {
            chart.Begin(title, titleFont, center: titleX + shiftX + ((titleText?.Size.X ?? 0) / 2),
                middle: 20 + shiftY - (titleFont.Size * 0.3f), color: chart.Options.Theme?.Text.Rgb, runs: titleRuns);
        }
        for (int i = 0; i < left.Length; i++)
            left[i] += shiftX;
        float sectionHeight = 0;
        for (int s = 0; s < sections.Count; s++) {
            int first = sections[s].First, next = s + 1 < sections.Count ? sections[s + 1].First : periods.Count;
            if (next <= first)
                continue;
            float span = left[next - 1] + widths[next - 1] - left[first];
            sectionHeight = MathF.Max(sectionHeight, VirtualHeight(Wrap(sections[s].Text, sections[s].Runs, fitting ? span - (pad * 2) : 150)) + 20);
        }
        for (int s = 0; s < sections.Count; s++) {
            int first = sections[s].First, next = s + 1 < sections.Count ? sections[s + 1].First : periods.Count;
            if (next <= first)
                continue;
            float span = left[next - 1] + widths[next - 1] - left[first];
            PixelText text = Wrap(sections[s].Text, sections[s].Runs, span - (pad * 2));
            Put(chart, ScenePartKind.Group, sections[s].Text, left[first], top, span, sectionHeight, sections[s].Span, AstNames.On ? new("sec:", Number: s + 1) : null);
            Box(left[first], top, span, sectionHeight, s, false);
            Text(text, left[first] + (span / 2), LabelTop(top, sectionHeight, text, labelOffset), TextColor(s, false));
        }
        float rankGap = fitting ? chart.Em(0.8f) : 50;
        float periodTop = top + (sections.Count > 0 ? sectionHeight + rankGap : 0), axis = periodTop + periodHeight + rankGap;
        float eventTop = fitting ? axis + rankGap : MathF.Max(periodTop + 200, axis + 50);
        float arrowBottom = fitting ? eventTop + stackHeight + rankGap : periodTop + periodHeight + (eventTop - periodTop) + stackHeight;
        for (int i = 0; i < periods.Count; i++) {
            if (periods[i].Gap)
                continue;
            int index = sections.Count == 0 ? multicolor ? i : 0 : Math.Max(0, periods[i].Section);
            float center = left[i] + (widths[i] / 2), at = eventTop;
            chart.Scene.StrokeBezier([new(center, periodTop + periodHeight), new(center, Between.Lerp(periodTop + periodHeight, arrowBottom, 1 / 3f)), new(center, Between.Lerp(periodTop + periodHeight, arrowBottom, 2 / 3f)), new(center, arrowBottom)], ink, connectorWidth * PixelScene.LinePixel, true, (5, 5));
            // v12's marker, sized for the stroke (layout/env.ts arrowAt): 1 width ahead, 5 back, 2 to each side.
            chart.Scene.FillPolygon([new(center, arrowBottom + connectorWidth), new(center - (2 * connectorWidth), arrowBottom - (5 * connectorWidth)),
                new(center + (2 * connectorWidth), arrowBottom - (5 * connectorWidth))], ink);
            PixelText text = periods[i].Wrapped!;
            Put(chart, ScenePartKind.Node, periods[i].Text, left[i], periodTop, widths[i], periodHeight, periods[i].Span, AstNames.On ? new("per:", Number: Number(periods[i])) : null);
            Box(left[i], periodTop, widths[i], periodHeight, index, false);
            Text(text, center, LabelTop(periodTop, periodHeight, text, labelOffset), TextColor(index, false));
            int shown = 0;
            foreach (Event item in periods[i].Events) {
                PixelText block = item.Wrapped!;
                float height = MathF.Max(50, VirtualHeight(block));
                Put(chart, ScenePartKind.Node, item.Text, left[i], at, widths[i], height, item.Span, AstNames.On ? new("ev:", Number: Number(periods[i]), Sub: ++shown) : null);
                Box(left[i], at, widths[i], height, index, true);
                Text(block, center, LabelTop(at, height, block, eventOffset), TextColor(index, true));
                at += height + gap;
            }
        }
        float tip = axisEnd + shiftX + axisWidth;
        chart.Scene.StrokeLine(new(fitting ? margin : leftMargin + shiftX, axis), new(axisEnd + shiftX, axis), ink, axisWidth * PixelScene.LinePixel);
        chart.Scene.FillPolygon([new(tip, axis), new(tip - (6 * axisWidth), axis - (2 * axisWidth)), new(tip - (6 * axisWidth), axis + (2 * axisWidth))], ink);
        float right = fitting ? axisEnd + margin : naturalRight;
        // Without a period the axis is the last of the drawing (layout/lr.ts, layout/finish.ts).
        return chart.Finish(right, (periodHeight > 0 || fitting ? arrowBottom : axis) + margin);

        // Mermaid 13's `timeline TD` (diagram-timeline layout/td.ts): the periods in a column 20 px left of the axis, their events
        // stacked 50 px right of it, every period as far from the next, and a section over the width of both.
        bool Down() {
            const float periodWrap = 200, eventWrap = 300, axisGap = 20, eventGap = 50, rowGap = 30;
            float periodWidth = periodWrap + (2 * pad), eventWidth = eventWrap + (2 * pad), sectionWidth = periodWidth + axisGap + eventGap + eventWidth;
            float periodHeight = 0, stackHeight = 0, sectionHeight = 0, low = 0, high = sectionWidth;
            for (int i = 0; i < periods.Count; i++) {
                if (periods[i].Gap)
                    continue;
                PixelText text = Wrap(periods[i].Text, periods[i].Runs, periodWrap);
                periods[i] = periods[i] with { Wrapped = text };
                periodHeight = MathF.Max(periodHeight, VirtualHeight(text));
                low = MathF.Min(low, periodWrap - text.Size.X);
                float stack = -gap;
                for (int j = 0; j < periods[i].Events.Count; j++) {
                    Event item = periods[i].Events[j];
                    text = Wrap(item.Text, item.Runs, eventWrap);
                    periods[i].Events[j] = item with { Wrapped = text };
                    high = MathF.Max(high, sectionWidth - eventWrap + text.Size.X);
                    stack += VirtualHeight(text) + gap;
                }
                stackHeight = MathF.Max(stackHeight, stack);
            }
            var headings = new PixelText[sections.Count];
            for (int s = 0; s < headings.Length; s++) {
                headings[s] = Wrap(sections[s].Text, sections[s].Runs, sectionWidth - (2 * pad));
                sectionHeight = MathF.Max(sectionHeight, VirtualHeight(headings[s]));
                high = MathF.Max(high, headings[s].Size.X + (2 * pad));
            }
            string? heading = string.IsNullOrEmpty(title) ? chart.Caption : title;
            LabelFont titleFont = font with { Size = font.Size * 2 };
            PixelText? titleText = string.IsNullOrEmpty(heading) ? null : titleRuns is not null && !string.IsNullOrEmpty(title)
                ? new PixelText(titleRuns, titleFont, float.PositiveInfinity, true)
                : PixelText.Title(heading, chart.Options, titleFont, float.PositiveInfinity, true);
            // The blocks start 50 px and `leftMargin` in, under a title whose first baseline is at 20; the drawing ends a padding round both.
            float blocks = 50 + leftMargin, titleX = ((high - low) / 2) - leftMargin, titleTop = 20 - titleFont.Ascent;
            float x = MathF.Min(blocks + low, titleText is null ? blocks : titleX), right = MathF.Max(blocks + high, titleText is null ? blocks : titleX + titleText.Size.X);
            float shiftX = margin - x, natural = right + shiftX + margin;
            if (chart.Options.Width is { } available && float.IsFinite(available) && available > 0 && available + (margin * 2) < natural)
                return DrawDown(chart, title, titleRuns, sections, periods, multicolor);
            float titleShift = titleText is null ? 0 : MathF.Max(0, titleText.Size.Y - titleFont.Ascent - (32 * 0.245f));
            float content = 50 + titleShift, bodyBase = chart.Font.Size;
            // The axis starts 2 em over the blocks, or under a title that would cross it.
            float axisX = blocks + periodWidth + axisGap, axisTop = content - (2 * bodyBase);
            float shiftY = margin - (titleText is null ? axisTop : MathF.Min(axisTop, titleTop));
            if (titleText is not null && titleX < axisX && titleX + titleText.Size.X > axisX)
                axisTop = MathF.Max(axisTop, titleTop + titleText.Size.Y);
            chart.Begin(title, titleFont, center: titleX + shiftX + ((titleText?.Size.X ?? 0) / 2), middle: 20 + shiftY - (titleFont.Size * 0.3f), color: chart.Options.Theme?.Text.Rgb, runs: titleRuns);
            axisX += shiftX;
            float pitch = MathF.Max(periodHeight, stackHeight) + rowGap, leftEdge = blocks + shiftX, end = content + shiftY;
            // The axis goes under the boxes, so its end is found first.
            Groups(draw: false);
            float tip = end + (bodyBase / 2) + 20;
            chart.Scene.StrokeLine(new(axisX, axisTop + shiftY), new(axisX, tip), ink, axisWidth * PixelScene.LinePixel);
            chart.Scene.FillPolygon([new(axisX, tip + axisWidth), new(axisX - (2 * axisWidth), tip - (5 * axisWidth)), new(axisX + (2 * axisWidth), tip - (5 * axisWidth))], ink);
            Groups(draw: true);
            return chart.Finish(natural, tip + margin);

            void Groups(bool draw) {
                float at = content + shiftY;
                for (int first = 0; first < periods.Count;) {
                    int owner = periods[first].Section, next = first + 1;
                    while (next < periods.Count && periods[next].Section == owner)
                        next++;
                    (float from, float to, float below) = Group(first, next, owner, at, draw: false);
                    if (draw) {
                        if (owner >= 0 && owner < sections.Count) {
                            Put(chart, ScenePartKind.Group, sections[owner].Text, from, at, to - from, sectionHeight, sections[owner].Span, AstNames.On ? new("sec:", Number: owner + 1) : null);
                            Box(from, at, to - from, sectionHeight, owner, false);
                            Text(headings[owner], (from + to) / 2, LabelTop(at, sectionHeight, headings[owner], labelOffset), TextColor(owner, false));
                        }
                        Group(first, next, owner, at, draw: true);
                    }
                    (first, at) = (next, below);
                }
            }

            // A section's periods under it at `y`: the edges the section spans, and where the next one starts.
            (float From, float To, float Next) Group(int first, int next, int owner, float y, bool draw) {
                bool section = owner >= 0 && owner < sections.Count;
                float held = section ? y + sectionHeight : y, rows = section ? held + 20 : y;
                int count = 0;
                float from = leftEdge, to = leftEdge + (section ? MathF.Max(sectionWidth, headings[owner].Size.X + (2 * pad)) : 0);
                for (int i = first; i < next; i++) {
                    if (periods[i].Gap)
                        continue;
                    float top = rows + (count++ * pitch), wide = MathF.Max(periodWidth, periods[i].Wrapped!.Size.X + (2 * pad)), x = axisX - axisGap - wide;
                    (from, held) = (MathF.Min(from, x), MathF.Max(held, top + periodHeight));
                    float stack = top;
                    int slot = sections.Count == 0 ? multicolor ? i : 0 : Math.Max(0, owner);
                    if (draw) {
                        Put(chart, ScenePartKind.Node, periods[i].Text, x, top, wide, periodHeight, periods[i].Span, AstNames.On ? new("per:", Number: Number(periods[i])) : null);
                        Box(x, top, wide, periodHeight, slot, false);
                        Text(periods[i].Wrapped!, x + (wide / 2), LabelTop(top, periodHeight, periods[i].Wrapped!, labelOffset), TextColor(slot, false));
                    }
                    int shown = 0;
                    foreach (Event item in periods[i].Events) {
                        float height = VirtualHeight(item.Wrapped!), width = MathF.Max(eventWidth, item.Wrapped!.Size.X + (2 * pad));
                        float middle = stack + (height / 2), side = axisX + eventGap;
                        (to, held) = (MathF.Max(to, side + width), MathF.Max(held, stack + height));
                        if (draw) {
                            Put(chart, ScenePartKind.Node, item.Text, side, stack, width, height, item.Span, AstNames.On ? new("ev:", Number: Number(periods[i]), Sub: ++shown) : null);
                            Box(side, stack, width, height, slot, true);
                            Text(item.Wrapped!, side + (width / 2), LabelTop(stack, height, item.Wrapped!, eventOffset), TextColor(slot, true));
                            chart.Scene.StrokePolyline([new(axisX, middle), new(side, middle)], new RgbaColor(ink), connectorWidth * PixelScene.LinePixel, true, (5, 5));
                            chart.Scene.FillPolygon([new(side + connectorWidth, middle), new(side - (5 * connectorWidth), middle - (2 * connectorWidth)), new(side - (5 * connectorWidth), middle + (2 * connectorWidth))], ink);
                        }
                        stack += height + gap;
                    }
                }
                float room = rows + (pitch * Math.Max(count, 1)) - (count > 0 ? 2 * rowGap : 0);
                end = MathF.Max(end, held);
                return (from, to, MathF.Max(room, held + rowGap));
            }
        }

        // Mermaid 13 sets a label's first line `offset` and 1 em below its box's top, less half a line (render/render.ts drawNode);
        // fitted to a narrow width, the boxes are Diagramma's own and the label is centred.
        float LabelTop(float boxTop, float boxHeight, PixelText text, float offset) {
            return fitting ? boxTop + ((boxHeight - text.Size.Y) / 2) : boxTop + offset + font.Size - (lineHeight / 2);
        }

        int ScaleFill(int index) {
            return (slots ? scale[index % scale.Count] : chart.Color(index)).Rgb;
        }
        // cScaleLabel: the classic theme's, an author's, else the modern family's: scaleLabelColor in light, the slot's fill
        // darkened 75% in dark (core theme/specs redux-color.ts, redux-dark-color.ts).
        int ScaleLabel(int index) {
            return ThemeVariables.ScaleLabel(theme, index, ScaleFill(index));
        }

        int TextColor(int index, bool eventBox) {
            return paint switch {
                BoxPaint.Tinted => AuthoredLabel(index) ?? theme.SlotInk,
                BoxPaint.Scale => eventBox ? Lighten(ScaleLabel(index)) : ScaleLabel(index),
                _ => (eventBox ? Lighten((AuthoredLabel(index) ?? theme.NodeStroke).Rgb) : AuthoredLabel(index) ?? theme.NodeStroke).Rgb,
            };
        }
        // The colours an author's cScale<n> and cScaleLabel<n> give a slot outside the cScale palettes (render/paint.ts overrides).
        int? AuthoredScale(int index) {
            return theme.TimelineSlots?[24 + (index % 12)];
        }

        int? AuthoredLabel(int index) {
            return theme.TimelineSlots?[36 + (index % 12)];
        }

        void Text(PixelText text, float center, float y, int color) {
            if (text.IsStyled) {
                chart.Block(text, center, y, GeometryAnchor.Middle, color, slots ? LabelDecoration.Bold : LabelDecoration.None, lineHeight);
                return;
            }
            foreach ((string line, float textWidth) in text.Lines) {
                chart.Put(line, font, center - (textWidth / 2), y + (lineHeight / 2), textWidth, color, slots ? LabelDecoration.Bold : LabelDecoration.None,
                    lineHeight: lineHeight);
                y += lineHeight;
            }
        }
        void Box(float x, float y, float w, float h, int index, bool eventBox) {
            // v12 defaultBkg: the top corners rounded by timelineRadius, at most half the box (render/render.ts boxPath).
            float r = MathF.Max(0, MathF.Min(radius, MathF.Min(w, h) / 2));
            switch (paint) {
                case BoxPaint.Tinted: {
                    // Tint and outline: an event is painted as its period, and nothing is brightened (render/paint.ts).
                    SceneStyle palette = theme.SlotStyle(index);
                    int surface = theme.IsDark == true ? ThemeVariables.Mix(palette.Stroke.Rgb, theme.Background.Rgb, 0.16) : palette.Fill.Rgb;
                    // An authored timelineSlotFill<n> or timelineSlotBorder<n> paints the slot's boxes, and a cScale<n> both over them.
                    Outlined(x, y, w, h, r, AuthoredScale(index) ?? theme.TimelineSlots?[index % 12] ?? surface, AuthoredScale(index) ?? theme.TimelineSlots?[12 + (index % 12)] ?? palette.Stroke.Rgb, plainWidth, theme.CastsShadow);
                    break;
                }
                case BoxPaint.Plain: {
                    // mainBkg outlined in the border palette's slot, or nodeBorder where the theme has none; the modern light theme,
                    // which has a fill palette too, fills the slot's colour. An event is 1.2 times brighter (v12 `.eventWrapper`).
                    int border = (AuthoredScale(index) ?? (slots ? theme.SlotStyle(index).Stroke.Rgb : theme.NodeStroke)).Rgb;
                    int fill = (AuthoredScale(index) ?? (slots && theme.IsDark != true && !theme.MonochromeSlots ? border : theme.NodeFill)).Rgb;
                    Outlined(x, y, w, h, r, eventBox ? Lighten(fill) : fill, theme.ReduxColorSlots ? eventBox ? Lighten(border) : border : theme.OutlineInk(eventBox ? Lighten(border) : border), plainWidth, theme.CastsShadow);
                    break;
                }
                case BoxPaint.Scale when theme.Gradient is not null: {
                    // Under a gradient the boxes are the node fill with a 2 px outline and a 2 px rule in the border color (boxStrokes).
                    Outlined(x, y, w, h, r, (eventBox ? Lighten((AuthoredScale(index) ?? theme.NodeFill).Rgb) : AuthoredScale(index) ?? theme.NodeFill).Rgb, PixelScene.GradientOutline, 2, false);
                    chart.Scene.StrokeLine(new(x, y + h), new(x + w, y + h), eventBox ? Lighten(theme.NodeStroke.Rgb) : theme.NodeStroke, 2 * PixelScene.LinePixel);
                    break;
                }
                default: {
                    int fill = eventBox ? Lighten(ScaleFill(index)) : ScaleFill(index);
                    chart.Fill(x, y, w, h, fill, radius: r);
                    if (r > 0)
                        chart.Fill(x, y + r, w, h - r, fill);
                    int rule = (slots ? ThemeVariables.Invert(ScaleFill(index)) : theme.TimelineClassicRules?[index % 12] ?? ThemeVariables.Invert(ScaleFill(index))).Rgb;
                    chart.Scene.StrokeLine(new(x, y + h), new(x + w, y + h), eventBox ? Lighten(rule) : rule, 3 * PixelScene.LinePixel);
                    break;
                }
            }
        }
        // A box with its outline, over the theme's drop shadow where asked.
        void Outlined(float x, float y, float w, float h, float r, int fill, int stroke, float line, bool shadow) {
            if (r <= 0) {
                if (shadow)
                    GraphDrawing.DropShadow(chart.Scene, new(x, y), new(x + w, y + h), 0, theme);
                chart.Fill(x, y, w, h, fill);
                chart.Outline(x, y, w, h, stroke, line * PixelScene.LinePixel);
                return;
            }
            ReadOnlySpan<Vector2> outline = TopRounded(x, y, w, h, r);
            if (shadow)
                GraphDrawing.DropShadow(chart.Scene, outline, theme);
            chart.Scene.FillPolygon(outline, fill);
            chart.Scene.StrokePolygon(outline, stroke, line * PixelScene.LinePixel);
        }
        ReadOnlySpan<Vector2> TopRounded(float x, float y, float w, float h, float r) {
            corners ??= new Vector2[PixelShapes.TopRoundedPoints];
            PixelShapes.TopRounded(corners, new(x, y), new(w, h), r);
            return corners;
        }
        static int Lighten(int rgb) {
            int r = Math.Min(255, ((((rgb >> 16) & 255) * 6) + 2) / 5);
            int g = Math.Min(255, ((((rgb >> 8) & 255) * 6) + 2) / 5);
            int b = Math.Min(255, (((rgb & 255) * 6) + 2) / 5);
            return (r << 16) | (g << 8) | b;
        }
    }

    /// <summary>
    /// A downward timeline fitted to a narrow width: periods in a column along the arrow, their events to the right of it, and
    /// sections as bars above their periods, as wide as their texts.
    /// </summary>
    private static bool DrawDown(PixelChart chart, string? title, List<PixelTextLine>? titleRuns, List<Section> sections, List<Period> periods, bool multicolor) {
        // The title is in textColor, not titleColor (diagram-timeline render/paint.ts).
        float y = chart.Begin(title, color: chart.Options.Theme?.Text.Rgb, runs: titleRuns), gap = chart.Em(0.6f), pad = chart.Em(0.4f), margin = chart.Margin, wrap = chart.Em(9), boxes = chart.Em(7), events = chart.Em(7);
        foreach (Period period in periods) {
            boxes = MathF.Max(boxes, Label(period.Text, period.Runs, wrap, true).Size.X + (pad * 2));
            foreach (Event item in period.Events)
                events = MathF.Max(events, Label(item.Text, item.Runs, wrap * 1.6f).Size.X + (pad * 2));
        }
        float line = margin + boxes + gap, at = line + gap, right = at + events, start = y;
        // The line is drawn first, in the pieces between sections, so a section's bar covers nothing.
        int section = -1;
        for (int i = 0; i < periods.Count; i++) {
            (string name, int owner, List<Event> items, SourceSpan periodSpan) = periods[i];
            if (owner != section) {
                if (i > 0)
                    chart.Axis(line, start, line, y);
                section = owner;
                int bar = chart.Color(section);
                PixelText heading = Label(sections[section].Text, sections[section].Runs, right - margin - (pad * 2), true);
                Put(chart, ScenePartKind.Group, sections[section].Text, margin, y, right - margin, heading.Size.Y + pad, sections[section].Span, AstNames.On ? new("sec:", Number: section + 1) : null);
                chart.Fill(margin, y, right - margin, heading.Size.Y + pad, bar, radius: 4);
                chart.Block(heading, (margin + right) / 2, y + (pad / 2), GeometryAnchor.Middle, PixelChart.Contrast(bar), LabelDecoration.Bold);
                y += heading.Size.Y + pad + gap;
                start = y - gap;
            }
            if (periods[i].Gap)
                continue;
            int color = chart.Color(sections.Count > 0 ? Math.Max(0, owner) : multicolor ? i : 0);
            PixelText text = Label(name, periods[i].Runs, wrap, true);
            float height = text.Size.Y + (pad * 2), stack = y;
            Put(chart, ScenePartKind.Node, name, margin, y, boxes, height, periodSpan, AstNames.On ? new("per:", Number: Number(periods[i])) : null);
            chart.Fill(margin, y, boxes, height, color, radius: 4);
            chart.Block(text, margin + (boxes / 2), y + pad, GeometryAnchor.Middle, PixelChart.Contrast(color), LabelDecoration.Bold);
            chart.Scene.FillEllipse(new(line, y + (height / 2)), new(chart.Em(0.25f)), PixelScene.Foreground);
            int shown = 0;
            foreach (Event item in items) {
                PixelText block = Label(item.Text, item.Runs, wrap * 1.6f);
                float tall = MathF.Max(height, block.Size.Y + (pad * 2));
                chart.Rule(line, stack + (height / 2), at, stack + (height / 2));
                Put(chart, ScenePartKind.Node, item.Text, at, stack, events, tall, item.Span, AstNames.On ? new("ev:", Number: Number(periods[i]), Sub: ++shown) : null);
                chart.Fill(at, stack, events, tall, color, 60, 4);
                chart.Block(block, at + pad, stack + ((tall - block.Size.Y) / 2));
                stack += tall + (gap / 2);
            }
            y = MathF.Max(y + height, stack) + gap;
        }
        chart.Axis(line, start, line, y);
        chart.Scene.FillPolygon([new(line, y + 9), new(line - 4.5f, y), new(line + 4.5f, y)], PixelScene.Foreground);
        return chart.Finish(right + margin, y + 9 + margin);

        // A word wider than the wrap stays whole, as in Mermaid 13, and widens its box.
        PixelText Label(string text, List<PixelTextLine>? runs, float width, bool bold = false) {
            return runs is not null ? new(runs, chart.Font, width, bold) : chart.Wrap(text, width, bold);
        }
    }
}
