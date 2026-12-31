using System.Linq;
using System.Numerics;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Journey;

internal static partial class JourneyLayout {
    /// <summary>Validates source-backed labels before drawing tasks, section bands, score faces and actor dots.</summary>
    private static bool Draw(MermaidDocument document, PixelChart chart) {
        var sections = new List<(string Text, int First, SourceSpan Span)>();
        var tasks = new List<(string Text, double Score, int Section, List<int> Actors, SourceSpan Span)>();
        var actors = new List<string>();
        Dictionary<int, List<PixelTextLine>>? runs = null;
        Dictionary<string, List<PixelTextLine>>? actorRuns = null;
        Dictionary<string, string>? actorLabels = null;
        List<PixelTextLine>? currentSectionRuns = null;
        // Mermaid's label reader, as the cells read it: "`…`" is markdown, other text only with markdownAlwaysOn; quotes and bare backticks are drawn.
        bool markdown = ThemeReader.MarkdownAlwaysOn(document);
        string? currentSection = null;
        string? title = null;
        SourceSpan sectionName = default, previousBandName = default, sectionSource = default, writtenSection = default;
        SourceSpan keyword = default;
        int layoutNodes = 0;
        for (int row = 1; row < document.NodeCount; row++) {
            switch (document.Row(row).Kind) {
                case SyntaxKind.JourneyDiagram:
                    keyword = document.Data<JourneyDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.Title: {
                    SourceSpan span = document.Data<PreambleData>(row).Value;
                    var parsed = MermaidLabelText.ReadWritten(document, span, markdown);
                    title = parsed.Text;
                    if (parsed.Runs is { } titleRuns)
                        (runs ??= [])[int.MinValue] = titleRuns;
                    if (!ValidDiagramLabel(title))
                        return document.FailOnce(span, DiagnosticCode.InvalidLabelText);
                    break;
                }
                case SyntaxKind.JourneySection:
                    if (layoutNodes++ >= chart.Options.MaxNodes)
                        return document.FailOnce(document.Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(chart.Options.MaxNodes, "sections and tasks", host: true));
                    sectionName = document.Data<JourneyTextData>(row).Text;
                    sectionSource = document.Row(row).Span;
                    writtenSection = SourceSpan.FromBounds(Math.Min(document.Data<JourneyTextData>(row).Keyword.End + 1, sectionName.End), sectionName.End);
                    var sectionText = MermaidLabelText.ReadWritten(document, sectionName, markdown);
                    currentSection = sectionText.Text;
                    currentSectionRuns = sectionText.Runs;
                    if (!ValidDiagramLabel(currentSection))
                        return document.FailOnce(sectionName, DiagnosticCode.InvalidLabelText);
                    // `""` is a name: Mermaid 13 draws the quotes as written.
                    if (currentSection.Length == 0)
                        return document.FailOnce(sectionName, DiagnosticCode.InvalidSection);
                    break;
                case SyntaxKind.JourneyTask: {
                    if (layoutNodes++ >= chart.Options.MaxNodes)
                        return document.FailOnce(document.Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(chart.Options.MaxNodes, "sections and tasks", host: true));
                    ref JourneyTaskData data = ref document.Data<JourneyTaskData>(row);
                    var parsed = MermaidLabelText.ReadWritten(document, data.Name, markdown);
                    string text = parsed.Text;
                    if (parsed.Runs is { } taskRuns)
                        (runs ??= [])[tasks.Count] = taskRuns;
                    if (!ValidDiagramLabel(text))
                        return document.FailOnce(data.Name, DiagnosticCode.InvalidLabelText);
                    string people = data.Actors.IsEmpty ? string.Empty : Decode(MermaidText.WithoutComments(document.Text(data.Actors)));
                    if (!ValidDiagramLabel(people))
                        return document.FailOnce(data.Actors, DiagnosticCode.InvalidLabelText);
                    var here = new List<int>();
                    if (!data.Actors.IsEmpty) {
                        for (int child = document.Row(row).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                            if (document.Row(child).Kind != SyntaxKind.JourneyActor)
                                continue;
                            SourceSpan span = document.Row(child).Span;
                            var actorText = MermaidLabelText.ReadWritten(document, span, markdown);
                            string name = actorText.Text;
                            if (name.Length == 0)
                                continue;
                            ReadOnlySpan<char> written = document.Text(span).Trim();
                            string identity = written.SequenceEqual(name) ? name : written.ToString();
                            int actor = RegisterActor(identity, actors, tasks, here);
                            if (!string.Equals(identity, name, StringComparison.Ordinal))
                                (actorLabels ??= new(StringComparer.Ordinal)).TryAdd(identity, name);
                            if (actorText.Runs is { } styledActor)
                                (actorRuns ??= new(StringComparer.Ordinal)).TryAdd(identity, styledActor);
                            // Mermaid draws a person named twice on a task twice.
                            here.Add(actor);
                        }
                    }
                    int section = -1;
                    if (currentSection is not null) {
                        if (sections.Count == 0 || !document.Text(previousBandName).SequenceEqual(document.Text(sectionName))) {
                            sections.Add((currentSection, tasks.Count, sectionSource));
                            if (AstNames.On)
                                AstNames.Tell(sectionSource, document.Text(writtenSection).ToString());
                            if (currentSectionRuns is { } styledSection)
                                (runs ??= [])[~(sections.Count - 1)] = styledSection;
                            previousBandName = sectionName;
                        }
                        section = sections.Count - 1;
                    }
                    tasks.Add((text, data.Value, section, here, document.Row(row).Span));
                    break;
                }
            }
        }
        static int RegisterActor(string name, List<string> actors, List<(string Text, double Score, int Section, List<int> Actors, SourceSpan Span)> tasks, List<int> current) {
            int index = actors.BinarySearch(name, StringComparer.Ordinal);
            if (index >= 0)
                return index;
            index = ~index;
            actors.Insert(index, name);
            foreach ((string Text, double Score, int Section, List<int> Actors, SourceSpan Span) task in tasks)
                Shift(task.Actors, index);
            Shift(current, index);
            return index;

            static void Shift(List<int> mentions, int first) {
                for (int i = 0; i < mentions.Count; i++) {
                    if (mentions[i] >= first)
                        mentions[i]++;
                }
            }
        }
        float fontBasis = (chart.Options.Theme?.Tokens.Font(chart.Font) ?? chart.Font).Size;
        Buffer128<RgbaColor?> actorColoursBuffer = default;
        Span<RgbaColor?> actorColours = actorColoursBuffer[..JourneyConfiguration.JourneyPaletteLimit];
        Buffer128<RgbaColor?> sectionColoursBuffer = default;
        Span<RgbaColor?> sectionColours = sectionColoursBuffer[..JourneyConfiguration.JourneyPaletteLimit];
        JourneyConfiguration.JourneyMetrics metrics = JourneyConfiguration.JourneyGeometry(document, fontBasis, chart.Options, actorColours, sectionColours);
        actorColours = actorColours[..metrics.ActorColours];
        sectionColours = sectionColours[..metrics.SectionColours];
        return DrawMermaid13(chart, title, sections, tasks, actors, metrics, actorColours, sectionColours, runs, actorRuns, actorLabels);
    }

    // The scratch is taken here, apart from the drawing's loops, which then stay quick-jitted on a cold start: a method with a loop
    // and a stackalloc is fully optimised on its first call.
    private static bool DrawMermaid13(PixelChart chart, string? title, List<(string Text, int First, SourceSpan Span)> sections,
        List<(string Text, double Score, int Section, List<int> Actors, SourceSpan Span)> tasks, List<string> actors, JourneyConfiguration.JourneyMetrics metrics,
        ReadOnlySpan<RgbaColor?> actorColours, ReadOnlySpan<RgbaColor?> sectionColours,
        Dictionary<int, List<PixelTextLine>>? runs, Dictionary<string, List<PixelTextLine>>? actorRuns, Dictionary<string, string>? actorLabels) =>
        DrawMermaid13(chart, title, sections, tasks, actors, metrics, actorColours, sectionColours, runs, actorRuns, actorLabels,
            stackalloc float[tasks.Count], stackalloc float[tasks.Count]);

    private static bool DrawMermaid13(PixelChart chart, string? title, List<(string Text, int First, SourceSpan Span)> sections,
        List<(string Text, double Score, int Section, List<int> Actors, SourceSpan Span)> tasks, List<string> actors, JourneyConfiguration.JourneyMetrics metrics,
        ReadOnlySpan<RgbaColor?> actorColours, ReadOnlySpan<RgbaColor?> sectionColours,
        Dictionary<int, List<PixelTextLine>>? runs, Dictionary<string, List<PixelTextLine>>? actorRuns, Dictionary<string, string>? actorLabels,
        Span<float> widths, Span<float> positions) {
        // The theme gives only colours; without one the drawing takes the default theme's palette.
        DiagramTheme theme = chart.Options.Theme ?? DiagramTheme.Mermaid12;
        LabelFont font = theme.Tokens.Font(chart.Font);
        LabelFont taskFont = (metrics.TaskFamily ?? font) with { Size = metrics.TaskFontSize ?? font.Size };
        LabelFont titleFont = (metrics.TitleFamily ?? font) with { Size = metrics.TitleFontSize ?? (font.Size * 2) };
        string? headingText = string.IsNullOrEmpty(title) ? chart.Caption : title;
        chart.Scene.Heading = string.IsNullOrEmpty(headingText) ? null : headingText;
        PixelText? heading = string.IsNullOrEmpty(headingText) ? null : !string.IsNullOrEmpty(title) ? JourneyText(headingText, int.MinValue, titleFont, float.PositiveInfinity, true, runs)
            : PixelText.Title(headingText, chart.Options, titleFont, float.PositiveInfinity, true);
        var legend = new PixelText[actors.Count];
        for (int i = 0; i < actors.Count; i++) {
            legend[i] = actorRuns is not null && actorRuns.TryGetValue(actors[i], out List<PixelTextLine>? actorStyle)
                ? new(actorStyle, font, MathF.Max(1, metrics.MaxLabelWidth ?? 360), false)
                : new(ActorLabel(actors[i], actorLabels).AsMemory(), font, MathF.Max(1, metrics.MaxLabelWidth ?? 360), false);
        }

        float legendTextX = 40 + ((metrics.BoxTextMargin ?? 5) * 2);
        float cardWidth = metrics.Width ?? 150, cardHeight = metrics.Height ?? 50, taskGap = metrics.TaskMargin ?? 50;
        float readableWidth = MathF.Max(cardWidth, font.Size * 4);
        float innerPadding = metrics.Width.HasValue || metrics.TaskFontSize.HasValue || metrics.TaskFamily.HasValue ? 8 : 0;
        var labels = new PixelText[tasks.Count];
        float tallestLabel = 0;
        for (int i = 0; i < tasks.Count; i++) {
            PixelText label = JourneyText(tasks[i].Text, i, taskFont, MathF.Max(1, readableWidth), false, runs);
            labels[i] = label;
            widths[i] = MathF.Max(MathF.Max(readableWidth, label.Size.X + innerPadding), tasks[i].Actors.Count == 0 ? 0 : 21.5f + ((tasks[i].Actors.Count - 1) * 10));
            tallestLabel = MathF.Max(tallestLabel, label.Size.Y);
        }
        var sectionLabels = new PixelText?[sections.Count];
        float sectionHeight = cardHeight;
        for (int s = 0; s < sections.Count; s++) {
            int first = sections[s].First, next = s + 1 < sections.Count ? sections[s + 1].First : tasks.Count;
            if (first == next)
                continue;
            double totalWidth = 0;
            for (int i = first; i < next; i++)
                totalWidth += widths[i];
            float span = ((next - first - 1) * taskGap) + (float)totalWidth;
            PixelText label = JourneyText(sections[s].Text, ~s, taskFont, MathF.Max(1, span - innerPadding), false, runs);
            float extra = MathF.Max(0, label.Size.X + innerPadding - span) / (next - first);
            for (int i = first; i < next; i++)
                widths[i] += extra;
            sectionLabels[s] = label;
            sectionHeight = MathF.Max(sectionHeight, label.Size.Y);
        }
        float left = metrics.LeftMargin ?? 150;
        float legendClearance = MathF.Max(font.Size / 2, (metrics.BoxTextMargin ?? 5) * 2);
        foreach (PixelText label in legend)
            left = MathF.Max(left, legendTextX + label.Size.X + legendClearance);
        float end = left;
        for (int i = 0; i < tasks.Count; i++) {
            positions[i] = end;
            end += widths[i] + taskGap;
        }
        // Mermaid 13 draws a journey with no task as its title and the activity line alone, one task gap long.
        bool lineOnly = tasks.Count == 0;
        if (lineOnly)
            end = left + taskGap;
        float labelPadding = metrics.Height.HasValue ? 8 : 0;
        float taskHeight = MathF.Max(cardHeight, tallestLabel + labelPadding);
        float taskY = MathF.Max(50 + sectionHeight + (metrics.MarginY ?? 10), (cardHeight * 2) + (metrics.MarginY ?? 10));
        float growth = MathF.Max(0, sectionHeight - cardHeight) + MathF.Max(0, taskHeight - cardHeight);
        float axis = lineOnly ? cardHeight * 4 : MathF.Max((cardHeight * 4) + growth, taskY + taskHeight + 40);
        // Mermaid 13 keeps the faces at 300 (layout/faces.ts faceY); they move down only where the top one (r 15) would reach a task.
        float faceTop = MathF.Max(300 + growth, taskY + taskHeight + 20), lineEnd = faceTop + 150;
        float legendBottom = 0, legendRow = 60;
        foreach (PixelText label in legend) {
            legendBottom = legendRow + MathF.Max(7.5f, 2 + label.Size.Y - (font.LineHeight / 2));
            legendRow += LegendStep(label);
        }
        // The bounds are the drawn boxes' (layout/extent.ts drawnRects): without a title the topmost is a section's band, else the
        // first legend dot with its stroke, else the tasks, else the arrowhead.
        float minX = legend.Length > 0 ? 12.5f : left;
        float minY = heading is not null ? 25 - titleFont.Ascent - ((heading.Lines.Count - 1) * titleFont.LineHeight)
            : sections.Count > 0 ? 50 : legend.Length > 0 ? 52.5f : lineOnly ? axis - 8 : taskY;
        if (legend.Length > 0)
            minY = MathF.Min(minY, 62 - (font.LineHeight / 2));
        float maxX = MathF.Max(end, heading is null ? end : left + heading.Size.X);
        float maxY = lineOnly ? axis + 8 : MathF.Max(lineEnd, legendBottom);
        for (int i = 0; i < tasks.Count; i++) {
            maxY = MathF.Max(maxY, faceTop + (30 * (float)(5 - Drawn(tasks[i].Score))) + 16);
            if (tasks[i].Actors.Count > 0)
                maxX = MathF.Max(maxX, positions[i] + 21.5f + ((tasks[i].Actors.Count - 1) * 10));
        }
        // Match reference padding at the default host margin while honoring host margin changes.
        float padX = metrics.MarginX ?? (42 + chart.Margin), padY = metrics.MarginY ?? (2 + chart.Margin);
        float dx = padX - minX, dy = padY - minY;
        float X(float value) {
            return value + dx;
        }

        float Y(float value) {
            return value + dy;
        }

        void Block(PixelText text, float x, float centerY, LabelFont usedFont, int color, LabelDecoration decoration = LabelDecoration.None) {
            if (text.IsStyled) {
                chart.Block(text, X(x), Y(centerY - (text.Size.Y / 2)), GeometryAnchor.Middle, color, decoration, usedFont.LineHeight);
                return;
            }
            float y = centerY - (text.Size.Y / 2) + (usedFont.LineHeight / 2);
            foreach ((string line, float width) in text.Lines) {
                chart.Put(line, usedFont, X(x - (width / 2)), Y(y), width, color, decoration);
                y += usedFont.LineHeight;
            }
        }
        float legendY = 60;
        for (int i = 0; i < legend.Length; i++) {
            var center = new Vector2(X(20), Y(legendY));
            chart.Scene.FillEllipse(center, new(7), ActorColor(chart, i, actorColours, true));
            chart.Scene.StrokeEllipse(center, new(7), 0, PixelScene.LinePixel);
            Block(legend[i], legendTextX + (legend[i].Size.X / 2), legendY + 2 + ((legend[i].Size.Y - font.LineHeight) / 2), font, theme.Text.Rgb);
            legendY += LegendStep(legend[i]);
        }
        for (int s = 0; s < sections.Count; s++) {
            if (sectionLabels[s] is not { } label)
                continue;
            int first = sections[s].First, next = s + 1 < sections.Count ? sections[s + 1].First : tasks.Count;
            float x = positions[first], width = positions[next - 1] + widths[next - 1] - x;
            float height = MathF.Max(cardHeight, label.Size.Y);
            int part = chart.Scene.Part(ScenePartKind.Group, string.Empty, sections[s].Text, sourceSpan: sections[s].Span, ast: AstNames.On ? new("s:", AstNames.Written(sections[s].Span)!) : null);
            chart.Scene.Area(part, new(X(x), Y(50)), new(X(x + width), Y(50 + height)));
            chart.Fill(X(x), Y(50), width, height, theme.Journey.Fill(s) ?? DiagramTheme.ReduxNodeStyle(s % 8).Fill.Rgb, radius: 3);
            chart.Outline(X(x), Y(50), width, height, 0x666666, PixelScene.LinePixel, 3);
            Block(label, x + (width / 2), 50 + (height / 2), taskFont, PaletteColor(chart, s, sectionColours, ModernLabelColor(theme, s)));
        }
        for (int i = 0; i < tasks.Count; i++) {
            (string Text, double Score, int Section, List<int> Actors, SourceSpan Span) task = tasks[i];
            float x = positions[i], center = x + (widths[i] / 2);
            float height = MathF.Max(cardHeight, labels[i].Size.Y + labelPadding);
            float high = faceTop + (30 * (float)(5 - Drawn(task.Score)));
            chart.Scene.StrokeBezier([new(X(center), Y(taskY)), new(X(center), Y(Between.Lerp(taskY, lineEnd, 1 / 3f))), new(X(center), Y(Between.Lerp(taskY, lineEnd, 2 / 3f))), new(X(center), Y(lineEnd))], theme.Text.Rgb, PixelScene.LinePixel, true, (4, 2));
            string info = task.Text + ": " + PixelChart.Number(task.Score, chart.Options.Culture) + (task.Actors.Count == 0 ? string.Empty : " (" + string.Join(", ", task.Actors.Select(actor => ActorLabel(actors[actor], actorLabels))) + ")");
            int part = chart.Scene.Part(ScenePartKind.Node, string.Empty, info, sourceSpan: task.Span, ast: AstNames.On ? new("t:", Number: i + 1) : null);
            chart.Scene.Area(part, new(X(x), Y(taskY)), new(X(x + widths[i]), Y(taskY + height)));
            chart.Scene.Area(part, new(X(center - 15), Y(high - 15)), new(X(center + 15), Y(high + 15)));
            chart.Fill(X(x), Y(taskY), widths[i], height, theme.Journey.Fill(Math.Max(0, task.Section)) ?? DiagramTheme.ReduxNodeStyle(Math.Max(0, task.Section) % 8).Fill.Rgb, radius: 3);
            chart.Outline(X(x), Y(taskY), widths[i], height, 0x666666, PixelScene.LinePixel, 3);
            Block(labels[i], center, taskY + (height / 2), taskFont, PaletteColor(chart, task.Section, sectionColours, ModernLabelColor(theme, Math.Max(0, task.Section))));
            for (int a = 0; a < task.Actors.Count; a++) {
                var dot = new Vector2(X(x + 14 + (a * 10)), Y(taskY));
                chart.Scene.FillEllipse(dot, new(7), ActorColor(chart, task.Actors[a], actorColours, true));
                chart.Scene.StrokeEllipse(dot, new(7), 0, PixelScene.LinePixel);
            }
            Face(chart, new(X(center), Y(high)), Drawn(task.Score));
        }
        chart.Scene.StrokeLine(new(X(left), Y(axis)), new(X(end - 4), Y(axis)), theme.Text, 4 * PixelScene.LinePixel);
        chart.Scene.FillPolygon([new(X(end), Y(axis)), new(X(end - 24), Y(axis - 8)), new(X(end - 24), Y(axis + 8))], theme.Text);
        if (heading is not null)
            Block(heading, left + (heading.Size.X / 2), 25 - (titleFont.Size * 0.33f) - ((heading.Lines.Count - 1) * titleFont.LineHeight / 2), titleFont, (TitleColor(chart, metrics.TitleColor) ?? theme.Text).Rgb, LabelDecoration.Bold);
        return chart.Finish(maxX - minX + (padX * 2), maxY - minY + (padY * 2));

        float LegendStep(PixelText label) {
            return MathF.Max(20, font.Size) + MathF.Max(0, label.Size.Y - font.LineHeight);
        }
    }

    private static PixelText JourneyText(string text, int index, LabelFont font, float width, bool bold, Dictionary<int, List<PixelTextLine>>? labels) =>
        labels is not null && labels.TryGetValue(index, out List<PixelTextLine>? runs) ? new(runs, font, width, bold) : new(text.AsMemory(), font, width, bold);

    private static string ActorLabel(string identity, Dictionary<string, string>? labels) =>
        labels is not null && labels.TryGetValue(identity, out string? text) ? text : identity;

    private static int? TitleColor(PixelChart chart, RgbaColor? color) => color is { } ink
        ? ThemeVariables.Mix(ink.Rgb, (chart.Options.Theme?.Background ?? 0xffffff).Rgb, ink.Alpha / 255.0) : null;

    // Mermaid 13 keeps a section's text in the theme's ink on an authored fillType slot too, as on its own fills. Kept from
    // before: where that ink would not read on the authored fill (under 3:1), the label takes black or white instead.
    private static int ModernLabelColor(DiagramTheme theme, int section) {
        if (theme.Journey.Text is int text)
            return text;
        int ink = theme.IsDark == true ? PixelChart.Contrast(DiagramTheme.ReduxNodeStyle(section % 8).Fill.Rgb) : theme.Text.Rgb;
        if (theme.Journey.Fill(section) is not { } fill)
            return ink;
        double a = PixelChart.Luminance(ink), b = PixelChart.Luminance(fill);
        return (MathF.Max((float)a, (float)b) + 0.05f) / (MathF.Min((float)a, (float)b) + 0.05f) >= 3 ? ink : PixelChart.Contrast(fill);
    }

    private static int PaletteColor(PixelChart chart, int index, ReadOnlySpan<RgbaColor?> colors, int fallback) =>
        index >= 0 && !colors.IsEmpty && colors[index % colors.Length] is { } ink
            ? ThemeVariables.Mix(ink.Rgb, (chart.Options.Theme?.Background ?? 0xffffff).Rgb, ink.Alpha / 255.0) : fallback;

    private static int ActorColor(PixelChart chart, int index, ReadOnlySpan<RgbaColor?> colors, bool modern) {
        ReadOnlySpan<int> defaults = [0x8fbc8f, 0x7cfc00, 0x00ffff, 0x20b2aa, 0xb0e0e6, 0xffffe0];
        return chart.Options.Theme?.Journey.Actor(index) ?? PaletteColor(chart, index, colors, modern ? defaults[index % defaults.Length] : chart.Color(index + 5));
    }

    /// <summary>
    /// A score's face (diagram-journey layout/faces.ts). A mouth is a band between radii 15 / 2.2 and 15 / 2, filled and outlined
    /// 1 px, so one arc through its middle, as wide as both, draws it; a middle score's is a 1 px line.
    /// </summary>
    private static void Face(PixelChart chart, Vector2 center, double score) {
        const float radius = 15, outer = radius / 2, inner = radius / 2.2f;
        const int ink = 0x666666;
        chart.Scene.FillEllipse(center, new(radius), chart.Options.Theme?.Journey.Face ?? 0xfff8dc);
        chart.Scene.StrokeEllipse(center, new(radius), 0x999999, 2 * PixelScene.LinePixel);
        foreach (int side in (ReadOnlySpan<int>)[-1, 1])
            chart.Scene.FillEllipse(center + new Vector2(side * 5, -5), new(2.5f), ink);
        if (score == 3)
            chart.Scene.StrokeLine(center + new Vector2(-5, 7), center + new Vector2(5, 7), ink, PixelScene.LinePixel);
        else
            chart.Scene.StrokeArc(center + new Vector2(0, score > 3 ? 2 : 7), new((outer + inner) / 2), score > 3 ? 0 : MathF.PI, MathF.PI, ink, (outer - inner + 1) * PixelScene.LinePixel);
    }
}
