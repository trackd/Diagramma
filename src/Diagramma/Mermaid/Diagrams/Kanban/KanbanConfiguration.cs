using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.Kanban;

/// <summary>Kanban section tints.</summary>
internal static class KanbanConfiguration {
    /// <summary>
    /// Mermaid 13's "tint and outline" kanban columns (packages/diagram-kanban/src/theme/table.ts:47-66): under the default
    /// and dark themes slot <c>n</c>'s column is filled with the slot's pale tint and outlined 1.5 px in its strong color. An
    /// author's <c>cScale&lt;n&gt;</c> paints both, <c>kanbanColumn&lt;n&gt;</c> the fill and the stroke, and
    /// <c>kanbanColumnStroke&lt;n&gt;</c> the stroke. <see langword="false"/> where the theme strokes a column in its fill.
    /// </summary>
    internal static bool KanbanTints(MermaidDocument document, in LayoutSettings options, Span<int> fills, Span<int> strokes) {
        if (options.Theme is not { Tokens.Family: ThemeFamily.Indigo } theme)
            return false;
        bool dark = theme.IsDark == true;
        int background = theme.Background;
        for (int i = 0; i < Charts.Drawing.TreemapPaint.Slots; i++) {
            int outline = Charts.Drawing.TreemapPaint.Outlines[i];
            // `slotTint`: the light theme's own pale fill; the dark theme has none, so the outline at 16 % over the page.
            fills[i] = dark ? ThemeVariables.Mix(outline, background, 0.16) : Charts.Drawing.TreemapPaint.Tints[i];
            strokes[i] = outline;
        }
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return true;
        Found found = Read(document);
        if (found.Theme is not (null or "default" or "dark"))
            return false;
        Buffer16<int> scaleBuffer = default;
        Span<int> scale = scaleBuffer[..Charts.Drawing.TreemapPaint.Slots];
        scale.Fill(-1);
        foreach ((string key, string value) in options.ResolvedThemeVariables ?? found.Variables) {
            int? color = null;
            if (VariableSlot(key, "cScale", out int slot) && VariableColor(value, background, ref color))
                scale[slot] = color!.Value;
        }
        for (int i = 0; i < Charts.Drawing.TreemapPaint.Slots; i++) {
            if (scale[i] >= 0)
                fills[i] = strokes[i] = scale[i];
        }
        return true;
    }

    /// <summary>A board's column outline and <c>Low</c> priority bar (theme/table.ts tokens and rules).</summary>
    internal readonly record struct KanbanOutline(bool Outlined, float StrokeWidth, int? LowPriority);

    /// <summary>
    /// The author's kanban theme variables over the theme's columns (packages/diagram-kanban/src/theme/table.ts, render/paint.ts),
    /// in every family: <c>kanbanColumn&lt;n&gt;</c> a column's fill (and its outline, which is the fill unless
    /// <c>kanbanColumnStroke&lt;n&gt;</c> is set), <c>kanbanColumnLabel&lt;n&gt;</c> the ink of its title and icon, else
    /// <c>textColor</c> where it reaches 4.5:1 on the fill and black or white otherwise; <c>kanbanColumnOutlined</c> and
    /// <c>kanbanColumnStrokeWidth</c> whether and how wide columns are outlined, and <c>kanbanLowPriorityColor</c> the <c>Low</c> bar.
    /// </summary>
    internal static KanbanOutline KanbanColumns(MermaidDocument document, in LayoutSettings options, DiagramTheme theme, bool tinted,
        Span<int> fills, Span<int> strokes, Span<int> labels) {
        bool outlined = tinted;
        float width = tinted ? 1.5f : 1;
        int? low = tinted ? 0x60a5fa : null;
        if (options.ReadsSourceTheme && HasConfiguration(document)) {
            Found found = Read(document);
            Buffer16<int> columnBuffer = default, strokeBuffer = default;
            Span<int> column = columnBuffer[..Charts.Drawing.TreemapPaint.Slots], stroke = strokeBuffer[..Charts.Drawing.TreemapPaint.Slots];
            column.Fill(-1);
            stroke.Fill(-1);
            labels.Fill(-1);
            foreach ((string key, string value) in options.ResolvedThemeVariables ?? found.Variables) {
                int? color = null;
                float? size = null;
                if (VariableSlot(key, "kanbanColumnStroke", out int slot)) {
                    if (VariableColor(value, theme.Background, ref color))
                        stroke[slot] = color!.Value;
                }
                else if (VariableSlot(key, "kanbanColumnLabel", out slot)) {
                    if (VariableColor(value, theme.Background, ref color))
                        labels[slot] = color!.Value;
                }
                else if (VariableSlot(key, "kanbanColumn", out slot)) {
                    if (VariableColor(value, theme.Background, ref color))
                        column[slot] = color!.Value;
                }
                else if (key == "kanbanColumnOutlined" && value is "true" or "false")
                    outlined = value == "true";
                else if (key == "kanbanColumnStrokeWidth" && VariableSize(value, ref size))
                    width = size!.Value;
                else if (key == "kanbanLowPriorityColor" && VariableColor(value, theme.Background, ref color))
                    low = color;
            }
            for (int i = 0; i < Charts.Drawing.TreemapPaint.Slots; i++) {
                if (column[i] >= 0)
                    fills[i] = strokes[i] = column[i];
                if (stroke[i] >= 0)
                    strokes[i] = stroke[i];
            }
        }
        else
            labels.Fill(-1);
        for (int i = 0; i < Charts.Drawing.TreemapPaint.Slots; i++) {
            if (labels[i] < 0)
                labels[i] = ReadableOn(fills[i], theme.Text);
        }
        return new(outlined, width, low);
    }

    /// <summary><c>contrast(fill, textColor, contrast(fill, #000000, #ffffff))</c>: the page's text where it reaches AA on the fill or reads at least as well as black or white.</summary>
    private static int ReadableOn(int fill, int text) {
        double black = Contrast(0x000000, fill), white = Contrast(0xffffff, fill), ink = Contrast(text, fill);
        return ink >= 4.5 || ink >= Math.Max(black, white) ? text : black >= 4.5 || black >= white ? 0x000000 : 0xffffff;

        static double Contrast(int first, int second) {
            double a = PixelChart.Luminance(first), b = PixelChart.Luminance(second);
            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }
    }

    internal static string? KanbanTicketUrl(MermaidDocument document) {
        Found found = Read(document);
        if (found.KanbanTicketUrl is not { } setting)
            return null;
        if (setting.IsString) {
            var link = new SceneLink(setting.Value) { SourceSpan = setting.Span };
            if (setting.Value.Length > 0 && !link.TryGetSafeUrl(relativeOnly: false, out _))
                Flowchart.AgentflowInteractions.ReportRefused(document, link);
            return setting.Value;
        }
        SequenceWarning(document, setting.Span);
        return null;
    }
    /// <summary>Mermaid 13's narrowest Kanban column (<c>MIN_SECTION_WIDTH</c>).</summary>
    private const float KanbanMinimumSectionWidth = 36;
    internal static (float? Padding, float? SectionWidth) KanbanGeometry(MermaidDocument document) {
        Found found = Read(document);
        return (Length("padding"), Length("sectionWidth"));

        float? Length(string key) {
            if (!found.KanbanSizes.TryGetValue(key, out var setting))
                return null;
            if (float.TryParse(setting.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && float.IsFinite(value) && value is >= 0 and <= 10000) {
                if (key == "sectionWidth") {
                    if (value == 0)
                        return 200;
                    // Mermaid 13 raises a narrower column to MIN_SECTION_WIDTH and warns.
                    if (value < KanbanMinimumSectionWidth) {
                        SequenceWarning(document, setting.Span);
                        return KanbanMinimumSectionWidth;
                    }
                }
                return value;
            }
            SequenceWarning(document, setting.Span);
            return null;
        }
    }
}
