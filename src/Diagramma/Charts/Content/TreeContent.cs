using System.Numerics;

namespace Diagramma.Charts.Content;

/// <summary>How a hierarchy is drawn.</summary>
internal enum TreeStyle : byte {
    /// <summary>Rectangles in rectangles, by size.</summary>
    Treemap,
    /// <summary>Each level on the one below it, by width: a flame graph.</summary>
    Flame,
    /// <summary>The same from the top down.</summary>
    Icicle,
}

/// <summary>A part of a hierarchy.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Parent">The index of the part it is in, which comes before it, or -1.</param>
/// <param name="Value">Its own size, without its parts'. Not negative.</param>
/// <param name="Color">0xRRGGBB, or null for one by what it is in or called.</param>
internal sealed record TreeItem(string Name, int Parent, double Value, int? Color = null) {
    internal SceneStyle Style { get; init; } = Color is { } rgb ? new() { Fill = TextColor.Of(rgb) } : default;
    /// <summary>The name's styled lines, when its source styles it or breaks it.</summary>
    internal IReadOnlyList<PixelTextLine>? Runs { get; init; }
    /// <summary>The name as written, when it reads otherwise: Mermaid keys a section's colour by it (layout.ts sectionOf colorKey).</summary>
    internal string? Key { get; init; }
}

/// <summary>
/// A hierarchy of sizes, as a treemap or a flame graph. A hit's index is that of the item, and its value the item's total. In
/// a flame graph, items of one name in one place are drawn as one; a hit is the first of them.
/// </summary>
internal sealed class TreeContent : ChartContent {
    /// <summary>
    /// Mermaid 13's two leaf label profiles (diagram-treemap layout/metrics.ts), in px of a 16 px font: the least and the
    /// starting label size, the padding, the smallest box labelled, the gap to the value and the value's least and most size.
    /// </summary>
    private readonly record struct LeafProfile(float Least, float Start, float Padding, float MinBox, float Gap, float LeastValue, float MostValue) {
        /// <summary>Up to 20 leaves.</summary>
        internal static readonly LeafProfile Simple = new(Least: 8, Start: 38, Padding: 4, MinBox: 10, Gap: 2, LeastValue: 6, MostValue: 28);
        /// <summary>Past 20 leaves.</summary>
        internal static readonly LeafProfile Complex = new(Least: 4, Start: 16, Padding: 2, MinBox: 8, Gap: 1, LeastValue: 4, MostValue: 14);
        /// <summary>More leaves than this take <see cref="Complex"/> (layout/metrics.ts).</summary>
        internal const int ComplexLeaves = 20;
    }

    /// <summary>The parts, parents first.</summary>
    public IList<TreeItem> Items { get; } = [];
    /// <summary>How they are drawn.</summary>
    public TreeStyle Style { get; set; }
    /// <summary>The item a flame graph is of, instead of all of them.</summary>
    public int? Focus { get; set; }
    /// <summary>Frames of a flame graph whose name has this in it stand out.</summary>
    public string? Search { get; set; }

    /// <summary>What a Mermaid treemap's configuration and theme say; null for a host's.</summary>
    internal TreemapLook? Look { get; init; }
    private bool HasLook => Look is not null;
    /// <summary>How much of its color fills what holds other items.</summary>
    private const byte ParentAlpha = 26;

    private double[] Totals() {
        double[] totals = new double[Items.Count];
        for (int i = 0; i < Items.Count; i++) {
            TreeItem item = Items[i];
            if (item is null || item.Parent < -1 || item.Parent >= i)
                throw new InvalidOperationException("An item's parent must come before it.");
            if (!(item.Value >= 0) || double.IsInfinity(item.Value))
                throw new InvalidOperationException("A part's size must be a number that is not negative.");
            totals[i] = item.Value;
        }
        for (int i = Items.Count - 1; i >= 0; i--) {
            if (Items[i].Parent >= 0)
                totals[Items[i].Parent] += totals[i];
            if (double.IsInfinity(totals[i]))
                throw new InvalidOperationException("A hierarchy's total is too large.");
        }
        return totals;
    }

    internal override void Draw(ContentCanvas canvas) {
        double[] totals = Totals();
        canvas.Name = (_, i) => Items[i].Name;
        if (Focus is { } focus && (uint)focus >= (uint)Items.Count)
            throw new InvalidOperationException("There is no such item to focus on.");
        if (Style == TreeStyle.Treemap) {
            try {
                Treemap(canvas, totals);
            }
            catch (InsufficientExecutionStackException) when (!HasLook) {
                throw new InvalidOperationException("A hierarchy nests too deeply to be drawn as a treemap.");
            }
        }
        else {
            Flame(canvas, totals);
        }
    }

    // ----- treemap

    private void Treemap(ContentCanvas canvas, double[] totals) {
        PixelChart chart = canvas.Chart;
        int[] first = new int[Items.Count];
        int[] last = new int[Items.Count];
        int[] next = new int[Items.Count];
        Array.Fill(first, -1);
        Array.Fill(next, -1);
        int root = -1, lastRoot = -1;
        double maximum = 0;
        for (int i = 0; i < Items.Count; i++) {
            int parent = Items[i].Parent;
            if (parent < 0) {
                maximum = Math.Max(maximum, totals[i]);
                if (root < 0)
                    root = i;
                else
                    next[lastRoot] = i;
                lastRoot = i;
            }
            else {
                if (first[parent] < 0)
                    first[parent] = i;
                else
                    next[last[parent]] = i;
                last[parent] = i;
            }
        }
        if (HasLook)
            root = TreemapTiling.Sort(root, first, next, totals);
        var inherited = new SceneStyle[Items.Count];
        int[] section = new int[Items.Count];
        for (int i = 0, count = 0; i < Items.Count; i++) {
            int parent = Items[i].Parent;
            inherited[i] = !HasLook && parent >= 0 ? inherited[parent].Merge(Items[i].Style) : Items[i].Style;
            // Leaves take their section's color, so a section reads as one.
            section[i] = first[i] >= 0 || parent < 0 ? count++ : section[parent];
        }
        TreemapPaint paint = (Look?.Paint).GetValueOrDefault();
        bool painted = Look?.Paint is not null;
        if (painted)
            PaletteSlots(root, first, next, totals, section);
        float wantedWidth = Look?.NodeWidth is > 0 ? Look.NodeWidth.Value * 10 : HasLook ? chart.Em(62.5f) : chart.Em(70);
        bool fitting = HasLook && !canvas.HasWidth && Look?.NodeWidth is not > 0 &&
            chart.Options.Width is { } available && float.IsFinite(available) && available > 0 &&
            available < wantedWidth + (chart.Margin * 2);
        if (fitting)
            wantedWidth = MathF.Max(chart.Em(10), chart.Options.Width!.Value - (chart.Margin * 2));
        // Mermaid's view takes in half the outline of the outer cells, by the theme's widths (diagram-treemap layout/layout.ts computeBounds).
        float edge = 0;
        for (int i = root; painted && i >= 0; i = next[i])
            edge = MathF.Max(edge, (first[i] >= 0 ? paint.SectionStrokeWidth : paint.LeafStrokeWidth) / 2);
        float margin = chart.Margin + edge;
        if (fitting)
            wantedWidth -= edge * 2;
        LabelFont titleFont = painted ? chart.Font with { Size = paint.TitleFontSize } : chart.Font;
        float top = painted
            ? canvas.Begin(chart.Em(4), titleFont, bold: false, color: paint.TitleColor, wrapWidth: fitting ? wantedWidth : float.PositiveInfinity)
            : canvas.Begin(chart.Em(4), wrapWidth: fitting ? wantedWidth : float.PositiveInfinity),
            header = HasLook ? chart.Em(25f / 16) : chart.Line, pad = Look?.Padding ?? chart.Em(0.4f);
        if (HasLook && maximum <= 0) {
            // Without an area there is nothing to draw: its title alone, on a small blank canvas.
            canvas.Finish(chart.Margin * 2, top + chart.Margin);
            return;
        }
        // A title's first line is centred in the upper half of its 30 px band, which the hidden root's 25 px header and 10 px padding follow.
        if (top <= chart.Margin)
            top += edge;
        else if (painted && !canvas.HasHeight)
            top += chart.Em(50f / 16) - (titleFont.LineHeight / 2) - chart.Margin;
        bool showValues = Look?.ShowValues ?? true;
        // Past 20 leaves Mermaid fits leaf labels by its complex profile (packages/diagram-treemap/src/layout/layout.ts:174).
        bool complex = false;
        if (HasLook) {
            int leaves = 0;
            for (int i = 0; i < Items.Count; i++)
                leaves += first[i] < 0 ? 1 : 0;
            complex = leaves > LeafProfile.ComplexLeaves;
        }
        // Mermaid's canvas is nodeWidth × nodeHeight tenfold (1000 × 400); its hidden root keeps the section padding on three
        // sides and the header band plus the padding on top, which the drawing's bounds then crop.
        float roomWidth = (Look?.NodeWidth is > 0 ? Look.NodeWidth.Value * 10 : chart.Em(62.5f)) - chart.Em(1.25f),
            roomHeight = (Look?.NodeHeight is > 0 ? Look.NodeHeight.Value * 10 : chart.Em(25)) - chart.Em(2.8125f);
        // Mermaid scales its drawing down to a narrower page; a fitted one is tiled at Mermaid's width, so it is arranged
        // alike, then narrowed to the page, its labels kept at their size. Narrowed by more than half, its thin cells would
        // lose their labels, so a page that narrow is tiled at its own width.
        float tilingWidth = roomWidth;
        if (fitting)
            roomWidth = wantedWidth;
        if (roomWidth < tilingWidth / 2)
            tilingWidth = roomWidth;
        Vector2 room = HasLook
            ? canvas.Room(top, roomWidth, roomHeight)
            : canvas.Room(top, chart.Em(50), chart.Em(30));
        // Mermaid's d3 treemap: `paddingInner` leaves half the padding around every cell, and a section keeps its padding
        // on three sides and its header band plus the padding on top (packages/diagram-treemap/src/layout/tiles.ts:170-206).
        double inner = (Look?.Padding ?? chart.Em(0.625f)) / 2, sectionPad = chart.Em(0.625f);
        double tiling = fitting && tilingWidth > 0 ? tilingWidth : room.X, narrowing = room.X / tiling;
        TreemapTiling.Cell[]? cells = maximum > 0 && HasLook ? new TreemapTiling.Cell[Items.Count] : null;
        // Each name that is drawn takes one off again.
        for (int i = 0; i < Items.Count && !HasLook; i++)
            canvas.OmittedNames += Items[i].Name.Length > 0 ? 1 : 0;
        if (cells is not null)
            Squarify(root, margin - inner, top - inner, margin + tiling + inner, top + room.Y + inner);
        else if (maximum > 0)
            Partition(root, -1, margin, top, room.X, room.Y);
        canvas.Finish(room.X + (margin * 2), top + room.Y + margin);

        void Written(int index, bool value) {
            canvas.OmittedNames -= Items[index].Name.Length > 0 ? 1 : 0;
            canvas.OmittedValues += value || !showValues ? 0 : 1;
        }

        // `cell` is the hit area: Mermaid's whole cell, gaps and all, unrounded, so hit areas tile and keep the values' ratios.
        void Place(int index, double x0, double y0, double x1, double y1, TreemapTiling.Cell? cell = null) {
            // d3 rounds every edge once the tiling is done (`round(true)`), from the unrounded edges.
            float x = Snap(Across(x0), margin), y = Snap(y0, top),
                w = HasLook ? Snap(Across(x1), margin) - x : (float)(x1 - x0), h = HasLook ? Snap(y1, top) - y : (float)(y1 - y0);
            SceneStyle style = inherited[index];
            // A painted treemap's slot is its section's; -1 is a leaf directly on the page, which takes no slot.
            int slot = painted ? section[index] : -1;
            bool onPage = painted && slot < 0;
            int fill = !style.Fill.IsDefault ? style.Fill.Paint : !painted ? chart.Color(section[index]) : onPage ? chart.Options.Theme!.Background.Rgb
                : first[index] >= 0 ? paint.SectionFill[slot] : paint.LeafFill[slot];
            if (w < 1 || h < 1)
                return;
            // A host's tree: a parent is a faint tint, so that what is in it stands out, and a leaf the tint of a mark.
            MarkStyle mark = HasLook ? default : chart.Mark(fill, !style.Fill.IsDefault, chart.Options.Theme is { } page ? ThemeVariables.Mix(fill, page.Background.Rgb, ParentAlpha / 255.0) : null);
            string total = showValues ? Look?.ValueFormat?.Format(totals[index], chart.Options.Culture) ?? PixelChart.Number(totals[index], chart.Options.Culture) : string.Empty;
            LabelDecoration decoration = style.Decoration ?? LabelDecoration.None;
            string label = Items[index].Name;
            if (cell is { } hit)
                canvas.Add((float)Across(hit.X0), (float)hit.Y0, (float)(Across(hit.X1) - Across(hit.X0)), (float)(hit.Y1 - hit.Y0), index, totals[index]);
            else
                canvas.Add(x, y, w, h, index, totals[index]);
            if (first[index] >= 0) {
                bool named = h > header * 2 && w > chart.Em(3);
                float headingHeight = header;
                byte alpha = painted ? style.FillOpacity ?? paint.SectionFillAlpha : HasLook ? style.FillOpacity ?? 153 : ParentAlpha;
                // What is left of the style: its opacity over the fill's own is the fill's alpha above, and an authored stroke-opacity is in place of the theme's.
                (int Commands, int Labels) sectionStart = chart.Scene.Recorded;
                SceneStyle look = style with { FillOpacity = null };
                chart.Fill(x, y, w, h, fill, alpha);
                // An authored stroke keeps the theme's opacity too (diagram-treemap render.ts).
                if (painted) {
                    chart.Scene.StrokeRectangle(new(x, y), new(x + w, y + h), 0, new RgbaColor(style.Stroke.IsDefault ? paint.SectionStroke[slot] : style.Stroke.Paint, style.More?.StrokeOpacity is null ? paint.SectionStrokeAlpha : (byte)255),
                        style.LineWidth(paint.SectionStrokeWidth), style.StrokeDash);
                }
                else {
                    chart.Outline(x, y, w, h, style.Stroke.IsDefault ? HasLook ? fill : mark.Ink : style.Stroke.Paint, style.LineWidth(HasLook ? 1 : mark.Outline), pattern: style.StrokeDash);
                }

                chart.Scene.Fade(sectionStart, look);
                if (named) {
                    int color = !style.Color.IsDefault ? style.Color.Paint : painted ? paint.SectionLabel[slot] : HasLook ? chart.Options.Theme?.Text.Rgb ?? PixelScene.Foreground : chart.TextOn(new(fill, ParentAlpha));
                    LabelFont nameFont = HasLook ? chart.Font with { Size = chart.Em(0.75f) } : chart.Font;
                    LabelFont valueFont = HasLook ? chart.Font with { Size = chart.Em(0.625f) } : chart.Font;
                    LabelDecoration nameLook = style.Decorate(LabelDecoration.Bold), valueLook = style.Decorate(LabelDecoration.Italic);
                    if (HasLook) {
                        // The author's size, as far as the header has room for it.
                        nameFont = style.Font(nameFont, chart.Font.Size / 16);
                        if (nameFont.Size > header && style.FontSize != 0)
                            nameFont = nameFont with { Size = header };
                        valueFont = style.Font(valueFont, chart.Font.Size / 16);
                        if (valueFont.Size > header && style.FontSize != 0)
                            valueFont = valueFont with { Size = header };
                    }
                    // Mermaid's header is one line high: a label of several lines or styled runs keeps its first line, and a name wider
                    // than the header, less the room it leaves its total, is cut, with `...` after it in both (layout.ts sectionLabel,
                    // sectionOf; text.ts truncateWithWidth, truncateBlock). A page narrower than the drawing wraps the name instead.
                    float px = chart.Em(1f / 16), nameInset = HasLook ? 6 * px : pad, valueInset = HasLook ? 10 * px : pad;
                    float nameRoom = HasLook ? MathF.Max(15 * px, w - ((total.Length > 0 && !fitting ? 56 : 12) * px)) : w - (pad * 2);
                    bool bold = (nameLook & LabelDecoration.Bold) != 0;
                    PixelText? heading = HasLook && (Items[index].Runs is not null || label.Contains('\n', StringComparison.Ordinal))
                        ? HeaderLine(Items[index].Runs, label, nameFont, nameRoom) : null;
                    float name = heading?.Size.X ?? (HasLook ? nameFont.Measure(label, bold) : chart.Width(label, true)), value = valueFont.Measure(total);
                    bool one = heading is not null || !label.Contains('\n', StringComparison.Ordinal);
                    if (heading is not null) {
                        if (name + nameInset <= w)
                            chart.Block(heading, x + nameInset, y + (header / 2) - (heading.Size.Y / 2), GeometryAnchor.Start, color, nameLook);
                    }
                    else if (one && name <= nameRoom && name + nameInset <= w) {
                        if (HasLook)
                            chart.Put(label, nameFont, x + nameInset, y + (header / 2), name, color, nameLook);
                        else
                            chart.Text(label, x + pad, y + (header / 2), color: color, bold: true);
                    }
                    else if (fitting) {
                        PixelText caption = chart.WrapBounded(label, nameFont, MathF.Max(1, w - (pad * 2)), true);
                        if (caption.Size.Y + pad < h) {
                            headingHeight = MathF.Max(header, caption.Size.Y + pad);
                            chart.Block(caption, x + pad, y + (pad / 2), color: color, decoration: nameLook,
                                lineHeight: nameFont.LineHeight);
                        }
                    }
                    else if (HasLook && Shorten(label, nameFont, bold, nameRoom) is { } shown && nameFont.Measure(shown, bold) is var cut && cut + nameInset <= w) {
                        chart.Put(shown, nameFont, x + nameInset, y + (header / 2), cut, color, nameLook);
                    }

                    if (!HasLook) {
                        bool beside = showValues && one && name + value + (pad * 4) <= w;
                        if (!one || name > nameRoom)
                            chart.Block(chart.Fit(label, chart.Font, nameRoom, 1, true), x + pad, y, color: color, decoration: LabelDecoration.Bold);
                        Written(index, beside);
                    }
                    if (showValues && (HasLook && !fitting ? value + valueInset <= w : one && name + value + (pad * 4) <= w)) {
                        if (HasLook)
                            chart.Put(total, valueFont, x + w - valueInset - value, y + (header / 2), value, color, valueLook);
                        else
                            chart.Text(total, x + w - pad, y + (header / 2), GeometryAnchor.End, color);
                    }
                }
                if (HasLook) {
                    double side = sectionPad - inner, cx0 = x0 + side, cy0 = y0 + headingHeight + sectionPad - inner, cx1 = x1 - side, cy1 = y1 - side;
                    if (cx1 < cx0)
                        cx0 = cx1 = (cx0 + cx1) / 2;
                    if (cy1 < cy0)
                        cy0 = cy1 = (cy0 + cy1) / 2;
                    Squarify(first[index], cx0, cy0, cx1, cy1);
                    return;
                }
                float inset = MathF.Min(pad, MathF.Min(w, h) / 8), head = named ? headingHeight : inset;
                float insideWidth = MathF.Max(0, w - (inset * 2)), insideHeight = MathF.Max(0, h - head - inset);
                // What is the parent's own stays empty, after what is in it.
                float share = (float)(1 - (Items[index].Value / totals[index]));
                if (insideWidth >= insideHeight)
                    insideWidth *= share;
                else
                    insideHeight *= share;
                Partition(first[index], -1, x + inset, y + head, insideWidth, insideHeight);
                return;
            }
            // Mermaid's cells are already inset by half the padding.
            float space = HasLook ? 0 : MathF.Min(Look?.Padding ?? 1, MathF.Min(w, h) / 8);
            byte leafAlpha = painted ? style.FillOpacity ?? paint.LeafFillAlpha : HasLook ? style.FillOpacity ?? 77 : (byte)255;
            (int Commands, int Labels) leafStart = chart.Scene.Recorded;
            if (!HasLook && style.Stroke.IsDefault)
                chart.Mark(new(x + space, y + space), new(x + w - space, y + h - space), mark);
            else if (!onPage || !style.Fill.IsDefault)
                chart.Fill(x + space, y + space, w - (space * 2), h - (space * 2), fill, leafAlpha);
            if (HasLook || !style.Stroke.IsDefault) {
                int stroke = !style.Stroke.IsDefault ? style.Stroke.Paint : !painted ? chart.Color(section[index]) : onPage ? paint.PageLeafStroke : paint.LeafStroke[slot];
                chart.Outline(x + space, y + space, w - (space * 2), h - (space * 2), stroke, style.LineWidth(painted ? paint.LeafStrokeWidth : HasLook ? 3 : 1),
                    pattern: style.StrokeDash);
            }
            chart.Scene.Fade(leafStart, style with { FillOpacity = null });
            // Mermaid 13 leaves the words of a faded cell as they are.
            int ink = !style.Color.IsDefault ? style.Color.Paint : painted ? onPage ? paint.PageLeafLabel : paint.LeafLabel[slot]
                : HasLook ? chart.Options.Theme?.Text.Rgb ?? PixelScene.Foreground : chart.TextOn(style.Stroke.IsDefault ? mark.Fill : new(fill));
            // A treemap narrowed to its page keeps its labels at their size, so there a label of the simple profile shrinks to
            // its narrowed leaf, and one with no room is wrapped into it.
            if (HasLook && (Items[index].Runs is not null || label.Contains('\n', StringComparison.Ordinal))) {
                BlockLeaf(Items[index].Runs, label, total, x, y, w, h, space, ink, decoration, style.FontSize);
                return;
            }
            if (HasLook && !label.Contains('\n', StringComparison.Ordinal) && (complex || !fitting)) {
                Leaf(label, total, x, y, w, h, space, ink, decoration, style.More, style.FontSize);
                return;
            }
            if (HasLook && !label.Contains('\n', StringComparison.Ordinal)) {
                LabelFont face = style.More?.Apply(chart.Font) ?? chart.Font;
                float measured = face.Measure(label);
                // Mermaid fits a leaf's label and its value (0.6 of it, 2 px below) inside 4 px of padding, shrinking the label
                // down to 8 px (`minLabelSize`) before it gives up on it (packages/diagram-treemap/src/layout/layout.ts:430-440).
                // The number is 8 px too where that fits, and smaller rather than left out where it does not.
                float least = chart.Em(0.5f), gap = chart.Em(0.125f), room = h - least;
                float byHeight = MathF.Max(least, MathF.Min((room - gap) / 1.6f, room - gap - least));
                float size = MathF.Min(chart.Em(2.375f), MathF.Min(chart.Font.Size * (w - (space * 2) - (pad * 2)) / MathF.Max(1, measured), byHeight));
                if (size >= least && size <= room) {
                    LabelFont font = style.More?.Apply(chart.Font with { Size = size }) ?? chart.Font with { Size = size }, numberFont = font with { Size = MathF.Max(least, size * 0.6f) };
                    float labelWidth = font.Measure(label), totalWidth = numberFont.Measure(total);
                    // A number narrower than its leaf keeps its 8 px, if with less room beside it than the name has.
                    float beside = numberFont.Size <= least ? MathF.Min(pad, chart.Em(0.0625f)) : pad;
                    if (size + gap + numberFont.Size > room || totalWidth + (beside * 2) > w) {
                        numberFont = font with { Size = size * 0.6f };
                        totalWidth = numberFont.Measure(total);
                        beside = pad;
                        // Smaller than that nobody reads it: it goes after the name where the two fit on one line of a low leaf.
                        LabelFont small = font with { Size = least };
                        float nameWidth = small.Measure(label), numberWidth = small.Measure(total), apart = least / 2, line = nameWidth + apart + numberWidth;
                        if (showValues && numberFont.Size < least && total.Length > 0 && line + (space * 2) <= w) {
                            float left = x + ((w - line) / 2);
                            chart.Put(label, small, left, y + (h / 2), nameWidth, ink, decoration);
                            chart.Put(total, small, left + nameWidth + apart, y + (h / 2), numberWidth, ink);
                            return;
                        }
                    }
                    float below = gap + numberFont.Size;
                    bool both = showValues && totalWidth + (beside * 2) <= w && size + below <= h - (2 * gap);
                    // The label is in the middle of its leaf, and higher only where its value would cross the border.
                    float middle = both ? MathF.Min(h / 2, h - gap - below - (size / 2)) : h / 2;
                    chart.Put(label, font, x + ((w - labelWidth) / 2), y + middle, labelWidth, ink, decoration);
                    if (both)
                        chart.Put(total, numberFont, x + ((w - totalWidth) / 2), y + middle + (size / 2) + gap + (numberFont.Size / 2), totalWidth, ink);
                    return;
                }
            }
            PixelText text = fitting ? chart.WrapBounded(label, chart.Font, MathF.Max(1, w - (pad * 2)), (decoration & LabelDecoration.Bold) != 0)
                : chart.Wrap(label, w - (pad * 2), (decoration & LabelDecoration.Bold) != 0);
            if (!HasLook && (text.Size.X + (pad * 2) > w || text.Size.Y > h - 2) && w - (pad * 2) >= chart.Em(3) && h - 2 >= chart.Line)
                text = chart.Fit(label, chart.Font, w - (pad * 2), (int)((h - 2) / chart.Line), (decoration & LabelDecoration.Bold) != 0);
            if (text.Size.X + (pad * 2) > w || text.Size.Y > h - 2)
                return;
            bool stacked = showValues && text.Size.Y + chart.Line <= h - 2 && chart.Width(total) + (pad * 2) <= w;
            float start = y + ((h - text.Size.Y - (stacked ? chart.Line : 0)) / 2);
            chart.Block(text, x + (w / 2), start, GeometryAnchor.Middle, ink, decoration);
            if (!HasLook)
                Written(index, stacked);
            if (stacked)
                chart.Text(total, x + (w / 2), start + text.Size.Y + (chart.Line / 2), GeometryAnchor.Middle, ink);
        }

        // A leaf's one-line label by Mermaid's profile for its treemap (layout/metrics.ts): `simple` (label from 38 px down to
        // 8 px, 4 px padding, boxes under 10 px unlabelled, 2 px gap, value 0.6 of the label between 6 and 28 px), or past 20
        // leaves `complex` (16 to 4 px, 2 px padding, 8 px boxes, 1 px gap, value between 4 and 14 px). The label shrinks to
        // the height left for its value, then to the width; one still too wide is left out, or in the complex profile cut with
        // `...`. The value is left out where it does not fit (layout.ts `fitSingleLineLeaf`, `placeSingleLine`,
        // `withLeafValue`; text.ts `truncateWithWidth`). Sizes are in px of a 16 px font.
        void Leaf(string label, string total, float x, float y, float w, float h, float space, int ink, LabelDecoration decoration, StyleExtras? more, float authored) {
            float px = chart.Em(1f / 16);
            LeafProfile profile = complex ? LeafProfile.Complex : LeafProfile.Simple;
            float least = profile.Least * px, gap = profile.Gap * px, padding = profile.Padding * px, minBox = profile.MinBox * px;
            float leastValue = profile.LeastValue * px, mostValue = profile.MostValue * px, start = profile.Start * px;
            float availableWidth = w - (space * 2) - (padding * 2), availableHeight = h - (space * 2) - (padding * 2);
            // An author's size, in whole pixels, is where the fitting starts; a label higher than its box is fitted down anyway.
            if (authored != 0) {
                start = MathF.Min(MathF.Floor(authored < 0 ? profile.Start * -authored : authored) * px, MathF.Max(availableHeight, least));
                least = MathF.Min(least, start);
            }
            if (availableWidth < minBox || availableHeight < minBox || (complex && availableHeight < least))
                return;
            float ValueSize(float size) {
                return MathF.Max(leastValue, MathF.Min(mostValue, MathF.Round(size / px * 0.6f) * px));
            }

            LabelFont Face(float size) {
                return more?.Apply(chart.Font with { Size = size }) ?? chart.Font with { Size = size };
            }

            float size = MathF.Max(least, MathF.Min(start, MathF.Floor((availableHeight - gap - leastValue) / px) * px));
            while (size > least && size + gap + ValueSize(size) > availableHeight)
                size -= px;
            LabelFont font = Face(size);
            float width = font.Measure(label);
            while (width > availableWidth && size > least) {
                size -= px;
                font = Face(size);
                width = font.Measure(label);
            }
            string shown = label;
            if (!complex && (width > availableWidth || availableHeight < size))
                return;
            if (width > availableWidth) {
                if (Shorten(label, font, false, availableWidth) is not { } cut)
                    return;
                shown = cut;
                width = font.Measure(shown);
            }
            chart.Put(shown, font, x + ((w - width) / 2), y + (h / 2), width, ink, decoration);
            float top = (h / 2) + (size / 2) + gap, valueSize = Readable(total, ValueSize(size), h - top, availableWidth, more);
            if (!showValues || total.Length == 0 || top + valueSize > h - (4 * px))
                return;
            LabelFont numberFont = Face(valueSize);
            float totalWidth = numberFont.Measure(total);
            if (totalWidth <= availableWidth)
                chart.Put(total, numberFont, x + ((w - totalWidth) / 2), y + top + (valueSize / 2), totalWidth, ink);
        }

        // A value of at least 8 px where the page narrows the map and the tile has the room below it: 13.0.0, whose map keeps its width, goes down to 6.
        float Readable(string total, float size, float below, float across, StyleExtras? more) {
            float px = chart.Em(1f / 16), least = LeafProfile.Simple.Least * px;
            if (!fitting || complex || size >= least || least + (4 * px) > below)
                return size;
            LabelFont font = chart.Font with { Size = least };
            return (more?.Apply(font) ?? font).Measure(total) <= across ? least : size;
        }

        // The longest start of a text that fits with `...` after it, the dots alone where no character does, or null (text.ts truncateWithWidth).
        static string? Shorten(string text, LabelFont font, bool bold, float space) {
            float dots = font.Measure("...", bold);
            int least = 0, most = text.Length - 1;
            while (least < most) {
                int middle = (least + most + 1) / 2;
                if (font.Measure(text.AsSpan(0, middle), bold) + dots <= space)
                    least = middle;
                else
                    most = middle - 1;
            }
            if (least > 0 && char.IsHighSurrogate(text[least - 1]))
                least--;
            return least > 0 ? string.Concat(text.AsSpan(0, least), "...") : dots <= space ? "..." : null;
        }

        // A section header's first line, `...` after it when more lines follow or it is wider than the room, in the header's font.
        PixelText HeaderLine(IReadOnlyList<PixelTextLine>? runs, string label, LabelFont font, float space) {
            List<PixelTextRun> line;
            bool more;
            if (runs is not null) {
                line = [.. runs[0].Runs];
                more = runs.Count > 1;
            }
            else {
                int end = label.IndexOf('\n', StringComparison.Ordinal);
                line = [new PixelTextRun(end < 0 ? label : label[..end])];
                more = end >= 0;
            }
            if (more)
                line.Add(new PixelTextRun("..."));
            var whole = new PixelText([new PixelTextLine(line)], font, float.PositiveInfinity, true);
            if (whole.Size.X <= space)
                return whole;
            if (more)
                line.RemoveAt(line.Count - 1);
            int least = 0, most = 0;
            foreach (PixelTextRun run in line)
                most += run.Text.Length;
            for (most--; least < most;) {
                int middle = (least + most + 1) / 2;
                if (Cut(middle).Size.X <= space)
                    least = middle;
                else
                    most = middle - 1;
            }
            return Cut(least);

            PixelText Cut(int length) {
                var kept = new List<PixelTextRun>(line.Count + 1);
                PixelTextRun last = default;
                foreach (PixelTextRun run in line) {
                    if (length <= 0)
                        break;
                    int count = Math.Min(length, run.Text.Length);
                    length -= count;
                    if (count > 0 && count < run.Text.Length && char.IsHighSurrogate(run.Text[count - 1]))
                        count--;
                    kept.Add(last = count == run.Text.Length ? run : run with { Text = run.Text[..count] });
                }
                // The dots take the look of what they stand for.
                kept.Add(new PixelTextRun("...", last.Decoration, last.Monospace));
                return new PixelText([new PixelTextLine(kept)], font, float.PositiveInfinity, true);
            }
        }

        // A leaf's label of several lines or styled runs, fitted as one block: from the profile's start size down to the width,
        // then to the height with the value under it, else without it; hidden when it fits at no size of the profile
        // (layout.ts fitBlockLeaf, placeBlockLabel, withLeafValue). The block scales with its size, so it is measured at the
        // start size and once more at the size chosen.
        void BlockLeaf(IReadOnlyList<PixelTextLine>? runs, string label, string total, float x, float y, float w, float h, float space, int ink, LabelDecoration decoration, float authored) {
            float px = chart.Em(1f / 16);
            LeafProfile profile = complex ? LeafProfile.Complex : LeafProfile.Simple;
            float least = profile.Least * px, gap = profile.Gap * px, padding = profile.Padding * px, minBox = profile.MinBox * px;
            float leastValue = profile.LeastValue * px, mostValue = profile.MostValue * px, start = profile.Start * px;
            float availableWidth = w - (space * 2) - (padding * 2), availableHeight = h - (space * 2) - (padding * 2);
            // An author's size, in whole pixels, is where the fitting starts; a label higher than its box is fitted down anyway.
            if (authored != 0) {
                start = MathF.Min(MathF.Floor(authored < 0 ? profile.Start * -authored : authored) * px, MathF.Max(availableHeight, least));
                least = MathF.Min(least, start);
            }
            if (availableWidth < minBox || availableHeight < minBox)
                return;
            PixelText Block(float size) {
                return runs is not null ? new PixelText(runs, chart.Font with { Size = size }, float.PositiveInfinity, false)
                : new PixelText(label.AsMemory(), chart.Font with { Size = size }, float.PositiveInfinity, false);
            }

            float ValueSize(float size) {
                return MathF.Max(leastValue, MathF.Min(mostValue, MathF.Round(size / px * 0.6f) * px));
            }

            PixelText measured = Block(start);
            Vector2 unit = measured.Size / start;
            float widest = unit.X > 0 ? MathF.Min(start, MathF.Floor(availableWidth / unit.X / px) * px) : start;
            float valueBudget = MathF.Min(availableHeight, h - (8 * px));
            float size = widest;
            bool withValue = showValues && total.Length > 0;
            if (withValue) {
                while (size >= least && (unit.Y * size) + (2 * (gap + ValueSize(size))) > valueBudget)
                    size -= px;
                if (size < least)
                    withValue = false;
            }
            if (!withValue) {
                size = widest;
                while (size >= least && (unit.Y * size) + gap + ValueSize(size) > availableHeight)
                    size -= px;
            }
            if (size < least)
                return;
            PixelText text = size == start ? measured : Block(size);
            if (text.Size.X > availableWidth || text.Size.Y > availableHeight)
                return;
            chart.Block(text, x + (w / 2), y + ((h - text.Size.Y) / 2), GeometryAnchor.Middle, ink, decoration, lineHeight: text.Font.LineHeight);
            float top = (h / 2) + (text.Size.Y / 2) + gap, valueSize = Readable(total, ValueSize(size), h - top, availableWidth, null);
            if (!showValues || total.Length == 0 || top + valueSize > h - (4 * px) || valueSize < leastValue)
                return;
            LabelFont numberFont = chart.Font with { Size = valueSize };
            float totalWidth = numberFont.Measure(total);
            if (totalWidth <= availableWidth)
                chart.Put(total, numberFont, x + ((w - totalWidth) / 2), y + top + (valueSize / 2), totalWidth, ink);
        }

        // Splits a run of siblings where the halves are most alike, along the longer side.
        void Partition(int from, int limit, float x, float y, float w, float h) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (from < 0 || from == limit)
                return;
            int second = next[from];
            if (second < 0 || second == limit) {
                Place(from, x, y, (double)x + w, (double)y + h);
                return;
            }
            double total = 0;
            for (int item = from; item >= 0 && item != limit; item = next[item])
                total += totals[item] / maximum;
            double sum = 0, part = 0, best = double.PositiveInfinity;
            int split = second;
            for (int item = from; next[item] >= 0 && next[item] != limit; item = next[item]) {
                sum += totals[item] / maximum;
                if (Math.Abs((total / 2) - sum) < best)
                    (best, part, split) = (Math.Abs((total / 2) - sum), sum, next[item]);
            }
            float fraction = total > 0 ? (float)(part / total) : 0.5f;
            if (w >= h) {
                Partition(from, split, x, y, w * fraction, h);
                Partition(split, limit, x + (w * fraction), y, w * (1 - fraction), h);
            }
            else {
                Partition(from, split, x, y, w, h * fraction);
                Partition(split, limit, x, y + (h * fraction), w, h * (1 - fraction));
            }
        }

        double Across(double value) {
            return HasLook ? margin + ((value - margin) * narrowing) : value;
        }

        float Snap(double value, float origin) {
            return HasLook ? (float)(Math.Floor(value - origin + 0.5) + origin) : (float)value;
        }

        // Mermaid's cells come without d3's `paddingInner`, half the padding off every side.
        void Squarify(int from, double x0, double y0, double x1, double y1) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            TreemapTiling.Squarify(from, next, totals, new(x0, y0, x1, y1), cells!);
            for (int item = from; item >= 0; item = next[item]) {
                (double left, double upper, double right, double lower) = cells![item].Inset(inner);
                Place(item, left, upper, right, lower, cells[item]);
            }
        }
    }

    /// <summary>
    /// Mermaid's palette slots: sections take them by name in d3's breadth-first order, each run of siblings largest first, so
    /// sections of one name share a color. A leaf takes its section's slot; one directly on the page takes none (-1).
    /// </summary>
    private void PaletteSlots(int root, int[] first, int[] next, double[] totals, int[] slots) {
        int count = Items.Count, keys = 0;
        int[] queue = ArrayPool<int>.Shared.Rent(count);
        try {
            int tail = Enqueue(root, 0), head = 0;
            while (head < tail) {
                int item = queue[head++];
                if (first[item] < 0) {
                    slots[item] = Items[item].Parent < 0 ? -1 : slots[Items[item].Parent];
                    continue;
                }
                int slot = -1;
                for (int earlier = 0; earlier < head - 1 && slot < 0; earlier++) {
                    int other = queue[earlier];
                    if (first[other] >= 0 && string.Equals(Items[other].Key ?? Items[other].Name, Items[item].Key ?? Items[item].Name, StringComparison.Ordinal))
                        slot = slots[other];
                }
                slots[item] = slot >= 0 ? slot : keys++ % TreemapPaint.Slots;
                tail = Enqueue(first[item], tail);
            }
        }
        finally {
            ArrayPool<int>.Shared.Return(queue);
        }

        // Appends a run of siblings, largest first; equal ones keep their order.
        int Enqueue(int sibling, int tail) {
            int start = tail;
            for (; sibling >= 0; sibling = next[sibling]) {
                int at = tail++;
                for (; at > start && totals[queue[at - 1]] < totals[sibling]; at--)
                    queue[at] = queue[at - 1];
                queue[at] = sibling;
            }
            return tail;
        }
    }

    // ----- flame graph

    // From fullscreen: shades by name, so a frame keeps its color from one profile to the next.
    private static ReadOnlySpan<int> Warm => [0xe4572e, 0xf17f29, 0xf5a742, 0xd9822b, 0xe8693f, 0xf2c14e];

    private void Flame(ContentCanvas canvas, double[] totals) {
        PixelChart chart = canvas.Chart;
        // Items of one name in one place are one frame.
        int[] frameOf = new int[Items.Count];
        var frames = new List<(int Item, int Parent, int Depth, List<int> Children)>();
        var weights = new List<double>();
        var places = new Dictionary<(int, string), int>();
        for (int i = 0; i < Items.Count; i++) {
            int parent = Items[i].Parent < 0 ? -1 : frameOf[Items[i].Parent];
            if (!places.TryGetValue((parent, Items[i].Name), out int frame)) {
                frame = frames.Count;
                places.Add((parent, Items[i].Name), frame);
                frames.Add((i, parent, parent < 0 ? 0 : frames[parent].Depth + 1, []));
                weights.Add(0);
                if (parent >= 0)
                    frames[parent].Children.Add(frame);
            }
            frameOf[i] = frame;
            weights[frame] += totals[i];
        }
        int focus = Focus is { } item ? frameOf[item] : -1, first = focus < 0 ? 0 : frames[focus].Depth;
        // Names in order, so a frame stays in its place as its weight changes.
        foreach ((_, _, _, List<int> children) in frames)
            children.Sort((a, b) => string.CompareOrdinal(Items[frames[a].Item].Name, Items[frames[b].Item].Name));
        List<int> roots = [];
        if (focus >= 0) {
            roots.Add(focus);
        }
        else {
            for (int i = 0; i < frames.Count; i++) {
                if (frames[i].Parent < 0)
                    roots.Add(i);
            }
        }
        if (focus < 0)
            roots.Sort((a, b) => string.CompareOrdinal(Items[frames[a].Item].Name, Items[frames[b].Item].Name));
        double total = 0;
        foreach (int root in roots)
            total += weights[root];
        int depth = 1;
        for (int i = 0; i < frames.Count; i++)
            depth = Math.Max(depth, frames[i].Depth - first + 1);
        // The frames that are to be seen, and how many of them have their name.
        bool[] seen = new bool[frames.Count];
        for (int i = 0; i < frames.Count; i++) {
            seen[i] = focus < 0 || i == focus || (frames[i].Parent >= 0 && seen[frames[i].Parent]);
            canvas.OmittedNames += seen[i] && Items[frames[i].Item].Name.Length > 0 ? 1 : 0;
        }
        float top = canvas.Begin(chart.Line * 2), row = chart.Line;
        Vector2 room = canvas.Room(top, chart.Em(50), depth * row);
        // Thin rows before missing ones.
        row = MathF.Max(3, MathF.Min(row, room.Y / depth));
        int rows = Math.Max(1, (int)(room.Y / row));
        var waiting = new Stack<(int Frame, double Left)>();
        double at = 0;
        foreach (int root in roots) {
            waiting.Push((root, at));
            at += weights[root];
        }
        while (total > 0 && waiting.TryPop(out (int Frame, double Left) next)) {
            (int own, _, int level, List<int> children) = frames[next.Frame];
            level -= first;
            float x = chart.Margin + (float)(next.Left / total * room.X), width = (float)(weights[next.Frame] / total * room.X);
            if (level >= rows || width < 0.3f)
                continue;
            float y = Style == TreeStyle.Icicle ? top + (level * row) : top + room.Y - ((level + 1) * row);
            string name = Items[own].Name;
            bool found = !string.IsNullOrEmpty(Search) && name.Contains(Search, StringComparison.OrdinalIgnoreCase);
            int color = found ? 0xb279e2 : Items[own].Color ?? Warm[(int)(Stable(name) % (uint)Warm.Length)];
            float space = width > 3 ? 0.5f : 0;
            // While something is searched for, what is not it steps back: no outline.
            MarkStyle mark = chart.Mark(color, !found && Items[own].Color.HasValue);
            mark = found ? mark with { Fill = new(mark.Ink) } : string.IsNullOrEmpty(Search) ? mark : mark with { Outline = 0 };
            chart.Mark(new(x + space, y + 0.5f), new(x + width - space, y + row - 0.5f), mark);
            canvas.Add(x, y, width, row, own, weights[next.Frame]);
            if (row >= chart.Font.Size && width > chart.Em(1.2f)) {
                string text = canvas.Fit(name.ReplaceLineEndings(" "), width - chart.Em(0.5f));
                // Two letters and an ellipsis are no name.
                if (text.Length > 3 || text.Length == name.Length) {
                    chart.Text(text, x + chart.Em(0.25f), y + (row / 2), color: chart.TextOn(mark.Fill));
                    canvas.OmittedNames--;
                }
            }
            // What is its own is at the right, under nothing.
            double left = next.Left;
            foreach (int child in children) {
                waiting.Push((child, left));
                left += weights[child];
            }
        }
        canvas.Finish(room.X + (chart.Margin * 2), top + room.Y + chart.Margin);
    }

    private static uint Stable(string name) {
        uint hash = 2166136261;
        foreach (char value in name)
            hash = unchecked((hash ^ value) * 16777619);
        return hash;
    }
}
