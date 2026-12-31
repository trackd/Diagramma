using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Mermaid.Diagrams.Packet;

internal static partial class PacketLayout {
    /// <summary>Mermaid 13's packet: its bit numbers, labels and title at the theme's sizes, and each field in its slot's paints where the theme colors slots.</summary>
    private static bool Draw(PixelChart chart, List<(int Start, int End, string Label)> fields, List<SourceSpan> spans, string? title, PacketConfiguration.PacketSettings settings,
        in PacketPaint look) {
        int bitsPerRow = settings.BitsPerRow ?? 32;
        bool showBits = settings.ShowBits ?? true, descending = settings.Descending ?? false;
        // Without a theme the inks are the host's; Mermaid's light entry draws them black (diagram-packet theme/table.ts).
        DiagramTheme? theme = chart.Options.Theme;
        int ink = theme is null ? PixelScene.Foreground : 0;
        // Mermaid 13 draws a packet in px, at its theme's font sizes, whatever the host font (diagram-packet layout/metrics.ts, theme/table.ts).
        float margin = 0, bit = settings.BitWidth ?? 32;
        LabelFont numbers = chart.Font with { Size = look.ByteFontSize }, labels = chart.Font with { Size = look.LabelFontSize };
        LabelFont heading = chart.Font with { Size = look.TitleFontSize };
        bit = FitBitWidth(chart, fields, settings, bit);
        float outline = look.StrokeWidth * 0.8f;
        float numberInset = numbers.Size / 4;
        float body = settings.RowHeight is { } rowHeight ? MathF.Max(labels.LineHeight, rowHeight) : 32;
        float gap = (settings.PaddingY ?? 5) + (showBits ? 10 : 0);
        // Bit numbers larger than the band above the first row push the rows down, as Mermaid grows its bounds.
        float lift = showBits ? MathF.Max(0, 5.2f + (numbers.Size * 0.8f) - gap) : 0;
        int rows = (fields[^1].End / bitsPerRow) + 1;
        var legend = new List<string>();
        var placed = new List<BitNumber>(showBits ? fields.Count * 2 : 0);
        // Mermaid 13 grows a row to its tallest label (diagram-packet layout/layout.ts, D740): a label of several written lines
        // that fits its field's width makes its row taller, and the rows below move down by as much. A label that does not
        // fit across is shown by its reference, as before.
        float[] rowBody = new float[rows];
        Array.Fill(rowBody, body);
        for (int i = 0; i < fields.Count; i++) {
            (int start, int end, string label) = fields[i];
            int written = label.AsSpan().Count('\n') + 1;
            for (int row = start / bitsPerRow; row <= end / bitsPerRow; row++) {
                int first = Math.Max(start, row * bitsPerRow), last = Math.Min(end, (row * bitsPerRow) + bitsPerRow - 1);
                float width = MathF.Max(1, ((last - first + 1) * bit) - (settings.PaddingX ?? 5));
                if (written > 1 && Fitted(label, width, out _) is { } text)
                    rowBody[row] = MathF.Max(rowBody[row], text.Size.Y);
            }
        }
        float[] rowTop = new float[rows];
        float nextTop = margin + lift + gap;
        for (int row = 0; row < rows; row++) {
            rowTop[row] = nextTop;
            nextTop += rowBody[row] + gap;
        }
        for (int i = 0; i < fields.Count; i++) {
            (int start, int end, string label) = fields[i];
            bool referenced = false;
            int part = chart.Scene.Part(ScenePartKind.Node, string.Empty, BitRange(string.Empty, start, end, ": ", label), sourceSpan: spans[i], ast: AstNames.On ? new("field:", Number: start, Sub: end, Join: '-') : null);
            for (int row = start / bitsPerRow; row <= end / bitsPerRow; row++) {
                int first = Math.Max(start, row * bitsPerRow), last = Math.Min(end, (row * bitsPerRow) + bitsPerRow - 1);
                int column = descending ? bitsPerRow - (first % bitsPerRow) - (last - first + 1) : first % bitsPerRow;
                float x = 1 + (column * bit), y = rowTop[row], height = rowBody[row];
                float width = MathF.Max(1, ((last - first + 1) * bit) - (settings.PaddingX ?? 5));
                chart.Scene.Area(part, new Vector2(x, y), new Vector2(x + width, y + height));
                (int fill, int stroke) = Paints(theme, look, i);
                chart.Fill(x, y, width, height, fill);
                if (outline > 0)
                    chart.Outline(x, y, width, height, stroke, outline);
                string firstText = (descending ? last : first).ToString(CultureInfo.InvariantCulture);
                string trailing = (descending ? first : last).ToString(CultureInfo.InvariantCulture);
                if (showBits)
                    AddNumbers(placed, row, first, last, descending, x, width, 0, width, y - 5.2f, numbers.Measure(firstText), numbers.Measure(trailing));
                PixelText? text = Fitted(label, width, out LabelFont paint);
                if (text is null) { // its words may still stand under each other
                    paint = labels;
                    text = chart.Wrap(label, labels, MathF.Max(1, width - 2));
                    if (text.Size.X > width - 2 + 0.5f)
                        text = null;
                }
                if (text is null || text.Size.Y > height + 0.01f) {
                    paint = labels;
                    text = new PixelText(Reference(i).AsMemory(), labels, float.PositiveInfinity, false);
                    referenced = true;
                }
                if (text.Size.X > width) {
                    paint = labels with { Size = MathF.Max(1, labels.Size * width / text.Size.X) };
                    text = new PixelText(Reference(i).AsMemory(), paint, float.PositiveInfinity, false);
                }
                if (text.IsStyled) {
                    chart.Block(text, x + (width / 2), y + ((height - text.Size.Y) / 2), GeometryAnchor.Middle, (theme?.PacketLabel ?? ink).Rgb);
                    continue;
                }
                float lineY = y + ((height - text.Size.Y) / 2) + (paint.LineHeight / 2);
                foreach ((string line, _) in text.Lines) {
                    Put(line, paint, x + (width / 2), lineY, GeometryAnchor.Middle, (theme?.PacketLabel ?? ink).Rgb);
                    lineY += paint.LineHeight;
                }
            }
            if (referenced)
                legend.Add(chart.IsStyled(label) ? chart.Join(BitRange(Reference(i) + ": ", start, end, " ", string.Empty), label, string.Empty) : BitRange(Reference(i) + ": ", start, end, " ", label));
        }
        Span<BitNumber> kept = CollectionsMarshal.AsSpan(placed);
        DropCrowded(kept);
        foreach (ref readonly BitNumber number in kept) {
            if (!number.Dropped) {
                Put(number.Value.ToString(CultureInfo.InvariantCulture), numbers, number.X, number.Y, number.Anchor,
                    ((number.End ? theme?.PacketEndByte : theme?.PacketStartByte) ?? ink).Rgb);
            }
        }

        float bottom = nextTop - gap, right = bitsPerRow * bit;
        foreach (string text in legend) {
            PixelText block = chart.Wrap(text, MathF.Max(right, chart.Em(10)));
            chart.Block(block, margin, bottom + gap);
            right = MathF.Max(right, block.Size.X);
            bottom += block.Size.Y + gap;
        }
        float titleSpace = chart.Begin(title, heading, bold: false, color: (theme?.PacketTitle ?? ink).Rgb);
        if (titleSpace > chart.Margin) {
            // The first line stands in the middle of the footer and more lines run down, to the canvas's edge or past it (13.0.0 layout).
            float titleHeight = titleSpace - (2 * chart.Margin), footer = MathF.Max(body + gap, heading.LineHeight + (2 * chart.Margin)), middle = footer / 2;
            footer = MathF.Max(footer, middle + titleHeight - (heading.LineHeight / 2) - margin);
            chart.Begin(title, heading, bold: false, middle: bottom + middle, color: (theme?.PacketTitle ?? ink).Rgb);
            bottom += footer;
        }
        // Without a title the canvas still ends a row gap under the last row (13.0.0 layout: paddingY after each row).
        else {
            bottom += gap;
        }

        return chart.Finish(right + 2, bottom + margin);

        // Mermaid 13 shrinks a label to its field, down to the size of the bit numbers (diagram-packet layout/layout.ts `fitted`);
        // null for one still too wide, which it cuts with an ellipsis and which stands in the legend here.
        PixelText? Fitted(string label, float width, out LabelFont font) {
            font = labels;
            PixelText text = chart.Wrap(label, font, float.PositiveInfinity);
            if (text.Size.X > width && font.Size > numbers.Size) {
                font = font with { Size = MathF.Max(numbers.Size, font.Size * width / text.Size.X) };
                text = chart.Wrap(label, font, float.PositiveInfinity);
            }
            return text.Size.X <= width + 0.01f ? text : null;
        }

        void Put(string text, LabelFont font, float x, float y, GeometryAnchor anchor, int color) {
            float width = font.Measure(text);
            // A reader's own font may draw an emoji wider than it is measured here: such a label is held at its middle.
            if (anchor == GeometryAnchor.Middle && !Ascii.IsValid(text)) {
                chart.Put(text, font, x, y, width, color, anchor: anchor);
                return;
            }
            chart.Put(text, font, anchor == GeometryAnchor.Middle ? x - (width / 2) : anchor == GeometryAnchor.End ? x - width : x, y, width, color);
        }
    }

    /// <summary>A bit number above a piece, placed as Mermaid 13 places it, before its row's crowding sweep.</summary>
    private record struct BitNumber(int Order, int Row, int Value, float X, float Y, float Left, float Width, GeometryAnchor Anchor, bool End, bool Dropped = false);

    /// <summary>Mermaid 13's least room between two bit numbers of a row (<c>bitNumberSpace</c>).</summary>
    private const float BitNumberSpace = 2;

    /// <summary>
    /// Adds a piece's bit numbers: a one-bit piece's centred, else its leading number <paramref name="inset"/> inside the left edge and
    /// its trailing number inside the right. Their crowding boxes sit on the edges of a piece <paramref name="sweepWidth"/> wide, as
    /// Mermaid 13 places them.
    /// </summary>
    private static void AddNumbers(List<BitNumber> numbers, int row, int first, int last, bool descending, float x, float width, float inset,
        float sweepWidth, float y, float leadingWidth, float trailingWidth) {
        (int leading, int trailing) = descending ? (last, first) : (first, last);
        if (first == last) {
            numbers.Add(new(numbers.Count, row, leading, x + (width / 2), y, x + ((sweepWidth - leadingWidth) / 2), leadingWidth, GeometryAnchor.Middle, End: false));
            return;
        }
        numbers.Add(new(numbers.Count, row, leading, x + inset, y, x, leadingWidth, GeometryAnchor.Start, End: false));
        numbers.Add(new(numbers.Count, row, trailing, x + width - inset, y, x + sweepWidth - trailingWidth, trailingWidth, GeometryAnchor.End, End: true));
    }

    /// <summary>
    /// Mermaid 13's sweep of a row's bit numbers, left to right: of two that come within <see cref="BitNumberSpace"/>, an end number
    /// is dropped, the left one first; of two start numbers, a one-bit piece's before a wider piece's, else the right one. The numbers
    /// come back in the order they were added.
    /// </summary>
    private static void DropCrowded(Span<BitNumber> numbers) {
        numbers.Sort(static (a, b) => a.Row != b.Row ? a.Row.CompareTo(b.Row) : a.Left.CompareTo(b.Left));
        for (int i = 0; i < numbers.Length; i++) {
            ref BitNumber a = ref numbers[i];
            float reach = a.Left + a.Width + BitNumberSpace;
            for (int j = i + 1; j < numbers.Length && numbers[j].Row == a.Row && numbers[j].Left < reach && !a.Dropped; j++) {
                ref BitNumber b = ref numbers[j];
                if (b.Dropped)
                    continue;
                if (a.End)
                    a.Dropped = true;
                else if (b.End)
                    b.Dropped = true;
                else if (a.Anchor == GeometryAnchor.Middle && b.Anchor != GeometryAnchor.Middle)
                    a.Dropped = true;
                else
                    b.Dropped = true;
            }
        }
        numbers.Sort(static (a, b) => a.Order.CompareTo(b.Order));
    }

    /// <summary>
    /// Field <paramref name="field"/>'s fill and stroke: its palette slot's where slots are colored (an authored slot paint, else the
    /// one authored fill or stroke, else the tinted family's slot), otherwise the one fill and stroke.
    /// </summary>
    private static (int Fill, int Stroke) Paints(DiagramTheme? theme, in PacketPaint paint, int field) {
        int single = (theme?.PacketBlockFill ?? 0xefefef).Rgb, outline = (theme?.PacketBlockStroke ?? (theme is null ? PixelScene.Foreground : 0)).Rgb;
        if (!paint.SlotColored)
            return (single, outline);
        int slot = field % PacketPaint.Slots;
        if (!paint.Tinted)
            return (paint.SlotFill(slot) ?? single, paint.SlotStroke(slot) ?? outline);
        SceneStyle style = theme!.SlotStyle(field);
        int surface = theme.IsDark == true ? ThemeVariables.Mix(style.Stroke.Rgb, theme.Background.Rgb, 0.16) : style.Fill.Rgb;
        return ((paint.SlotFill(slot) ?? theme.PacketBlockFill ?? surface).Rgb, (paint.SlotStroke(slot) ?? theme.PacketBlockStroke ?? style.Stroke.Rgb).Rgb);
    }

    private static float FitBitWidth(PixelChart chart, List<(int Start, int End, string Label)> fields,
        PacketConfiguration.PacketSettings settings, float natural) {
        int bits = settings.BitsPerRow ?? 32;
        float margin = 2;
        if (settings.BitWidth.HasValue || chart.Options.Width is not { } available ||
            !float.IsFinite(available) || available <= 0 || (bits * natural) + margin <= available) {
            return natural;
        }

        LabelFont numbers = chart.Font with { Size = 10 };
        LabelFont labels = chart.Font with { Size = 12 };
        float inset = numbers.Size / 4, padding = settings.PaddingX ?? 5;
        float labelPadding = 2, minimum = 0;
        Buffer16<char> digitsBuffer = default;
        Span<char> digits = digitsBuffer[..4], referenceText = digitsBuffer[4..];
        for (int i = 0; i < fields.Count; i++) {
            (int start, int end, _) = fields[i];
            float reference = labels.Measure(referenceText[..WriteReference(i, referenceText)]) + labelPadding;
            for (int row = start / bits; row <= end / bits; row++) {
                int first = Math.Max(start, row * bits), last = Math.Min(end, ((row + 1) * bits) - 1);
                float needed = reference;
                if (settings.ShowBits != false) {
                    first.TryFormat(digits, out int length, provider: CultureInfo.InvariantCulture);
                    float numberWidth = numbers.Measure(digits[..length]);
                    if (first != last) {
                        last.TryFormat(digits, out length, provider: CultureInfo.InvariantCulture);
                        numberWidth += numbers.Measure(digits[..length]) + inset;
                    }
                    // A centered single number shares the existing inter-cell gap; edge pairs need both insets.
                    needed = MathF.Max(needed, numberWidth + (first == last ? MathF.Max(0, inset - padding) : 2 * inset));
                }
                minimum = MathF.Max(minimum, (needed + padding + 0.25f) / (last - first + 1));
            }
        }
        // A host hint never shrinks the font, changes bit rows or overrides explicit cell widths.
        return MathF.Min(natural, MathF.Max(minimum, (available - margin) / bits));
    }
}
