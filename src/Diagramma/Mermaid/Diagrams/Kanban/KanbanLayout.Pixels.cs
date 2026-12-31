namespace Diagramma.Mermaid.Diagrams.Kanban;

internal static partial class KanbanLayout {
    /// <summary>
    /// A priority bar's colour: v12's four constants in every theme, and for <c>Low</c> the theme's <c>kanbanLowPriorityColor</c> where it
    /// sets one (the indigo family's softer #60a5fa, which reads on the dark page too, or the author's).
    /// </summary>
    private static int? PriorityColor(string? priority, int? low) => priority switch {
        "Very High" => 0xff0000,
        "High" => 0xffa500,
        "Low" => low ?? 0x0000ff,
        "Very Low" => 0xadd8e6,
        _ => null
    };

    private static void Border(PixelChart chart, SceneStyle style, float left, float top, float width, float height, int fallback, float radius, float defaultWidth = 1) =>
        chart.Scene.StrokeRectangle(new(left, top), new(left + width, top + height), radius,
            style.Stroke.IsDefault ? fallback : style.Stroke.Paint, style.LineWidth(defaultWidth), style.StrokeDash);

    /// <summary>
    /// An item's icon in its slot, a square one title line high (diagram-kanban layout/layout.ts `iconSize`): the host's glyph, or,
    /// for a reference no glyph is drawn for, v12's unknown-icon square, #087ebf with a white `?`, in every theme
    /// (render/assets.ts `drawIcon`, shared svg/unknown-icon.ts).
    /// </summary>
    private static void PaintIcon(PixelChart chart, GraphLayout.Node node, LabelFont font, float left, float top, float size, int color) {
        if (node.IconGlyph is { } glyph) {
            PixelIcons.Draw(chart.Scene, glyph, node.IconFace, font with { Size = size / 1.5f }, new(left + (size / 2), top + (size / 2)), color);
            return;
        }
        if (!node.IconFallback)
            return;
        PixelIcons.Unknown(chart, new(left, top), size);
    }

    /// <summary>
    /// Columns side by side, as Mermaid 13 draws them in every theme: a card's metadata is under its text, and its priority is
    /// a stripe at its left edge. The theme picks only the paint; without one, the default theme's.
    /// </summary>
    private static bool Draw(MermaidDocument document, PixelChart chart, List<Column> columns, Dictionary<GraphLayout.Node, CardDetails> details, float? sectionWidth, string? ticketUrl) {
        // A refused address stays with the ticket as data, and is not drawn as a link.
        bool underlined = !string.IsNullOrEmpty(ticketUrl) && new SceneLink(ticketUrl).TryGetSafeUrl(relativeOnly: false, out _);
        DiagramTheme theme = chart.Options.Theme ?? DiagramTheme.Mermaid12;
        Buffer16<int> tintBuffer = default, outlineBuffer = default;
        Span<int> tints = tintBuffer[..TreemapPaint.Slots], outlines = outlineBuffer[..TreemapPaint.Slots];
        bool tinted = KanbanConfiguration.KanbanTints(document, chart.Options, tints, outlines);
        if (!tinted) {
            // Every other family fills a column with `kanbanColumn<n>` (v12's cScale lightened by 10) and strokes it in its fill.
            for (int slot = 0; slot < tints.Length; slot++) {
                outlines[slot] = tints[slot] = theme.KanbanColumns is { } colors ? colors[slot % colors.Count].Rgb
                    : ThemeVariables.Adjust(theme.Scale[slot % theme.Scale.Count].Rgb, 0, 0, 10);
            }
        }
        Buffer16<int> labelsBuffer = default;
        Span<int> labels = labelsBuffer[..TreemapPaint.Slots];
        KanbanConfiguration.KanbanOutline outline = KanbanConfiguration.KanbanColumns(document, chart.Options, theme, tinted, tints, outlines, labels);
        LabelFont font = theme.Tokens.Font(chart.Font);
        float line = font.LineHeight;
        // The view box holds half of a column's outline round the board (diagram-kanban layout/extent.ts `drawnRects`).
        float half = outline.StrokeWidth / 2, top = chart.Begin(null) + half, margin = chart.Margin + half, width = sectionWidth ?? chart.Em(12.5f), gap = chart.Em(0.3125f);
        float inset = chart.Em(0.46875f), textPad = chart.Em(0.625f), header = chart.Em(1.5625f), bottom = top;
        width = MathF.Max(width, (inset * 2) + (textPad * 2) + 1);
        PixelText Wrap(string text, List<PixelTextLine>? runs, float available, SceneStyle style = default) {
            bool bold = ((style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
            // A word wider than its box stays whole and the columns widen for it, where Mermaid 13 splits it between characters.
            return runs is null ? new(text.AsMemory(), font, available, bold) : new(runs, font, available, bold, line);
        }
        float Lines(PixelText text) {
            return text.IsStyled ? text.Size.Y : text.Lines.Count * line;
        }
        // Mermaid 13 sets an item's icon beside its title, `iconGap` apart, where the room holds the square and one character of
        // title, else above it (layout/layout.ts `measureHeader`, metrics.ts `iconGap` 6).
        float iconSize = line, iconGap = chart.Em(0.375f);
        bool HasIcon(GraphLayout.Node node) {
            return node.IconGlyph is not null || node.IconFallback;
        }

        bool Beside(GraphLayout.Node node, float room) {
            return HasIcon(node) && room >= iconSize + iconGap + font.Measure("x");
        }

        float TitleRoom(GraphLayout.Node node, float room) {
            return Beside(node, room) ? room - iconSize - iconGap : room;
        }

        float HeaderHeight(GraphLayout.Node node, float room, PixelText title) {
            return !HasIcon(node) ? Lines(title)
                    : Beside(node, room) ? MathF.Max(Lines(title), iconSize) : MathF.Min(iconSize, room) + iconGap + Lines(title);
        }

        void Block(PixelText text, float x, float y, GeometryAnchor anchor = GeometryAnchor.Start, SceneStyle style = default) {
            if (text.IsStyled) {
                chart.Block(text, x, y, anchor, (style.Color.IsDefault ? theme.Text : style.Color.Paint).Rgb, style.Decoration ?? LabelDecoration.None, leftAligned: anchor != GeometryAnchor.Middle);
                return;
            }
            foreach ((string value, float advance) in text.Lines) {
                float left = anchor == GeometryAnchor.Middle ? x - (advance / 2) : anchor == GeometryAnchor.End ? x - advance : x;
                chart.Put(value, font, left, y + (line / 2), advance, (style.Color.IsDefault ? theme.Text : style.Color.Paint).Rgb, style.Decoration ?? LabelDecoration.None);
                y += line;
            }
        }
        // A card's ticket and person side by side add half their height to it and lift its title a quarter, as v12 draws them; the
        // two under each other, where one row does not hold them, add all of it (layout/layout.ts `cardOf`, metrics.ts `MetaRow`).
        CardRow Row(GraphLayout.Node card) {
            CardDetails info = details[card];
            float available = width - (inset * 2) - (textPad * 2);
            PixelText title = Wrap(info.Title, info.TitleRuns, TitleRoom(card, available), card.Style);
            PixelText? ticket = info.Ticket is null ? null : Wrap(info.Ticket, info.TicketRuns, available, card.Style);
            PixelText? person = info.Assigned is null ? null : Wrap(info.Assigned, info.AssignedRuns, available, card.Style);
            float first = ticket is null ? 0 : Lines(ticket), second = person is null ? 0 : Lines(person);
            bool stacked = ticket is not null && person is not null && ticket.Size.X + person.Size.X >= available;
            float meta = stacked ? first + second : MathF.Max(first, second), head = HeaderHeight(card, available, title);
            return new(title, ticket, person, head, stacked ? 0 : meta / 4, stacked ? first : 0, (textPad * 2) + head + (stacked ? meta : meta / 2));
        }
        // A title wraps in line with the cards' text, 10 px inside the column (metrics.ts `titleInset`).
        foreach (Column column in columns) {
            width = MathF.Max(width, Wrap(column.Header.Label, column.Runs, width - (textPad * 2), column.Header.Style).Size.X + (textPad * 2));
            if (HasIcon(column.Header))
                width = MathF.Max(width, iconSize + (textPad * 2));
            foreach (GraphLayout.Node card in column.Cards) {
                CardDetails info = details[card];
                float padding = (inset * 2) + (textPad * 2), available = width - padding;
                if (HasIcon(card))
                    width = MathF.Max(width, iconSize + padding);
                width = MathF.Max(width, Wrap(info.Title, info.TitleRuns, available, card.Style).Size.X + padding);
                if (info.Ticket is not null)
                    width = MathF.Max(width, Wrap(info.Ticket, info.TicketRuns, available, card.Style).Size.X + padding);
                if (info.Assigned is not null)
                    width = MathF.Max(width, Wrap(info.Assigned, info.AssignedRuns, available, card.Style).Size.X + padding);
            }
        }
        // The row the columns' titles share keeps the room it has under one line for each (`titleRoom`).
        float titleRow = header, titleRoom = MathF.Max(0, header - line);
        foreach (Column column in columns)
            header = MathF.Max(header, HeaderHeight(column.Header, width - (textPad * 2), Wrap(column.Header.Label, column.Runs, TitleRoom(column.Header, width - (textPad * 2)), column.Header.Style)) + titleRoom);
        for (int i = 0; i < columns.Count; i++) {
            float x = margin + (i * (width + gap)), y = top + header, columnBottom = y;
            foreach (GraphLayout.Node card in columns[i].Cards)
                columnBottom += Row(card).Height + gap;
            // 5 px under the last card's gap, and 50 px at least under a title of one line (metrics.ts `stackEnd`, `stackMin`).
            columnBottom = MathF.Max(columnBottom + gap, y + titleRow);
            bottom = MathF.Max(bottom, columnBottom);
            int index = (i + 2) % 12;
            int color = tints[index];
            chart.Scene.Area(chart.Scene.Part(ScenePartKind.Group, columns[i].Header.Id, columns[i].Header.Label, sourceSpan: columns[i].Header.SourceSpan, ast: AstOf(columns[i].Header)), new(x, top), new(x + width, columnBottom));
            SceneStyle columnStyle = columns[i].Header.Style;
            chart.Fill(x, top, width, columnBottom - top, columnStyle.Fill.IsDefault ? color : columnStyle.Fill.Paint, radius: 5);
            if (!columnStyle.Stroke.IsDefault || columnStyle.StrokeWidth.HasValue || columnStyle.StrokeDash.HasValue) {
                Border(chart, columnStyle, x, top, width, columnBottom - top, theme.NodeStroke.Rgb, 5);
            }
            else if (outline.StrokeWidth > 0) {
                // `kanbanColumnOutlined`: the column's `kanbanColumnStroke<n>`, `kanbanColumnStrokeWidth` (1.5 px in the indigo
                // family) wide, else its fill (render/paint.ts `strokes`).
                chart.Scene.StrokeRectangle(new(x, top), new(x + width, columnBottom), 5,
                    outline.Outlined ? outlines[index] : columnStyle.Fill.IsDefault ? color : columnStyle.Fill.Paint, outline.StrokeWidth * PixelScene.LinePixel, null);
            }
            // The title and icon take `kanbanColumnLabel<n>`, the ink that reads on the column's fill.
            int ink = columnStyle.Color.IsDefault ? labels[index] : columnStyle.Color.Paint;
            // A column centres its icon and title together.
            GraphLayout.Node head = columns[i].Header;
            float headRoom = width - (textPad * 2);
            PixelText headTitle = Wrap(head.Label, columns[i].Runs, TitleRoom(head, headRoom), columnStyle);
            if (!HasIcon(head)) {
                Block(headTitle, x + (width / 2), top, GeometryAnchor.Middle, columnStyle with { Color = TextColor.Of(ink) });
            }
            else if (Beside(head, headRoom)) {
                float start = x + (width / 2) - ((iconSize + iconGap + headTitle.Size.X) / 2);
                PaintIcon(chart, head, font, start, top, iconSize, ink);
                Block(headTitle, start + iconSize + iconGap, top, style: columnStyle with { Color = TextColor.Of(ink) });
            }
            else {
                float side = MathF.Min(iconSize, headRoom);
                PaintIcon(chart, head, font, x + (width / 2) - (side / 2), top, side, ink);
                Block(headTitle, x + (width / 2), top + side + iconGap, GeometryAnchor.Middle, columnStyle with { Color = TextColor.Of(ink) });
            }
            foreach (GraphLayout.Node card in columns[i].Cards) {
                CardDetails info = details[card];
                CardRow laid = Row(card);
                float available = width - (inset * 2) - (textPad * 2), height = laid.Height, left = x + inset, inner = width - (inset * 2);
                int part = chart.Scene.Part(ScenePartKind.Node, card.Id, card.Label, sourceSpan: card.SourceSpan, ast: AstOf(card));
                chart.Scene.Area(part, new(left, y), new(left + inner, y + height));
                chart.Fill(left, y, inner, height, (card.Style.Fill.IsDefault ? theme.Background : card.Style.Fill.Paint).Rgb, radius: 5);
                // Mermaid 13 outlines a card 1 px wide (diagram-kanban layout/metrics.ts:94); scene widths are drawn a quarter wider.
                Border(chart, card.Style, left, y, inner, height, theme.NodeStroke.Rgb, 5);
                // The tinting theme draws `Low` in its softer `kanbanLowPriorityColor`, which reads on the dark page too.
                if (PriorityColor(info.Priority, outline.LowPriority) is int stripe)
                    chart.Fill(left, y + 2, 4, height - 4, stripe);
                // A card sets its icon at the left, its title beside or under it.
                int cardInk = (card.Style.Color.IsDefault ? theme.Text : card.Style.Color.Paint).Rgb;
                float titleX = left + textPad, titleY = y + textPad - laid.Lift, metaY = titleY + laid.Header;
                if (Beside(card, available)) {
                    PaintIcon(chart, card, font, titleX, titleY, iconSize, cardInk);
                    titleX += iconSize + iconGap;
                }
                else if (HasIcon(card)) {
                    float side = MathF.Min(iconSize, available);
                    PaintIcon(chart, card, font, titleX, titleY, side, cardInk);
                    titleY += side + iconGap;
                }
                Block(laid.Title, titleX, titleY, style: card.Style);
                if (laid.Ticket is { } ticket) {
                    bool linked = !string.IsNullOrEmpty(ticketUrl);
                    Block(ticket, left + textPad, metaY, style: underlined ? card.Style with { Decoration = (card.Style.Decoration ?? LabelDecoration.None) | LabelDecoration.Underline } : card.Style);
                    if (linked)
                        TicketLink(chart, part, info, ticketUrl!, new(left + textPad, metaY), new(ticket.Size.X, Lines(ticket)));
                }
                if (laid.Person is { } person)
                    Block(person, left + inner - textPad, metaY + laid.PersonTop, GeometryAnchor.End, card.Style);
                y += height + gap;
            }
        }
        return chart.Finish(margin + (columns.Count * (width + gap)) - gap + margin, bottom + margin);
    }

    /// <summary>A card's labels at its width, the height of its icon and title, and how far its ticket and person move and grow it.</summary>
    private readonly record struct CardRow(PixelText Title, PixelText? Ticket, PixelText? Person, float Header, float Lift, float PersonTop, float Height);

    /// <summary>One without an id is named by its text, as in Mermaid 13.</summary>
    private static AstName? AstOf(GraphLayout.Node node) => AstNames.On && node.Id.StartsWith('$') ? new("n:", node.Label) : null;

    private static void TicketLink(PixelChart chart, int card, CardDetails info, string template, System.Numerics.Vector2 min, System.Numerics.Vector2 size) {
        const string placeholder = "#TICKET#";
        int at = template.IndexOf(placeholder, StringComparison.Ordinal);
        string url = at < 0 ? template : string.Concat(template.AsSpan(0, at), info.TicketId, template.AsSpan(at + placeholder.Length));
        int part = chart.Scene.Part(ScenePartKind.Node, string.Empty, info.Ticket!, from: card, sourceSpan: info.TicketSpan, ast: AstName.None);
        chart.Scene.Area(part, min, min + size);
        chart.Scene.Interactions(part, new SceneLink(url, "_blank") { SourceSpan = info.TicketSpan }, Array.Empty<SceneCallback>(), null, null);
    }
}
