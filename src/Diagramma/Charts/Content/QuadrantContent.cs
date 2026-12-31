using System.Numerics;

namespace Diagramma.Charts.Content;

/// <summary>A point of a quadrant chart, from 0 to 1 both ways.</summary>
internal sealed record QuadrantItem(string Name, double X, double Y) {
    /// <summary>0xRRGGBB, or null for the next of the palette's.</summary>
    public int? Color { get; init; }
    /// <summary>The border's color, or null for the point's.</summary>
    public int? Stroke { get; init; }
    /// <summary>The radius in pixels, or null for one by the font.</summary>
    public float? Radius { get; init; }
    /// <summary>The border's width in pixels, or null for one when it has a color.</summary>
    public float? StrokeWidth { get; init; }
}

/// <summary>Named points in a square of four named quarters.</summary>
internal sealed class QuadrantContent : ChartContent {
    // Mermaid 13: an axis or quadrant label wraps at 0.9 of its span (diagram-quadrant layout/layout.ts WRAP_RATIO, D809).
    private const float WrapRatio = 0.9f;
    /// <summary>What a Mermaid quadrant chart's configuration says; null for a host's.</summary>
    internal QuadrantLook? Look { get; init; }
    internal ChartSourceParts? Parts { get; init; }
    private bool HasLook => Look is not null;
    /// <summary>The points.</summary>
    public IList<QuadrantItem> Items { get; } = [];
    /// <summary>The quarters' names: top right, top left, bottom left, bottom right.</summary>
    public IList<string> Quarters { get; } = ["", "", "", ""];
    /// <summary>The names of the X axis's low and high half. Without a high one, the low one is for all of it.</summary>
    public (string Low, string High) XAxis { get; set; } = ("", "");
    /// <summary>The names of the Y axis's low and high half.</summary>
    public (string Low, string High) YAxis { get; set; } = ("", "");

    internal override void Draw(ContentCanvas canvas) {
        PixelChart chart = canvas.Chart;
        if (Quarters.Count != 4)
            throw new InvalidOperationException("A quadrant chart has four quarters.");
        for (int itemIndex = 0; itemIndex < Items.Count; itemIndex++) {
            QuadrantItem item = Items[itemIndex];
            if (!(item.X is >= 0 and <= 1 && item.Y is >= 0 and <= 1))
                throw new InvalidOperationException("A quadrant chart's points are from 0 to 1 both ways.");
        }
        canvas.Name = (_, i) => Items[i].Name;
        if (HasLook && !canvas.HasWidth && !canvas.HasHeight) {
            DrawMermaid(canvas);
            return;
        }
        QuadrantMetrics? metrics = Look?.Metrics;
        float gap = chart.Em(0.5f);
        LabelFont? titleFont = metrics?.TitleFontSize is float titleSize ? chart.Font with { Size = titleSize }
            : HasLook ? chart.Font with { Size = chart.Em(1.25f) } : null;
        float top = canvas.Begin(chart.Em(8), titleFont, bold: !HasLook,
            color: (HasLook ? chart.Options.Theme?.QuadrantTitle : null)?.Rgb, padding: metrics?.TitlePadding);
        LabelFont xFont = chart.Font with { Size = metrics?.XAxisFontSize ?? chart.Font.Size };
        LabelFont yFont = chart.Font with { Size = metrics?.YAxisFontSize ?? chart.Font.Size };
        LabelFont quadrantFont = chart.Font with { Size = metrics?.QuadrantFontSize ?? chart.Font.Size };
        LabelFont pointFont = chart.Font with { Size = metrics?.PointFontSize ?? chart.Em(HasLook ? 0.75f : 1) };
        float xPadding = metrics?.XAxisPadding ?? (gap / 2), yPadding = metrics?.YAxisPadding ?? gap;
        float maxRadius = 0;
        for (int i = 0; i < Items.Count; i++) {
            QuadrantItem item = Items[i];
            float reach = (item.Radius ?? metrics?.PointRadius ?? chart.Em(HasLook ? 0.3125f : 0.32f)) + ((item.StrokeWidth ?? (item.Stroke is null ? 0 : 1)) / 2);
            maxRadius = i == 0 ? reach : Folds.Max(maxRadius, reach);
        }
        float borderReach = (metrics?.ExternalBorderWidth ?? (HasLook ? 2 : 1.25f)) / 2;
        float plotPadding = (metrics?.Padding ?? 0) + MathF.Max(0, MathF.Max(maxRadius, borderReach) - chart.Margin);
        bool yRight = metrics?.YAxisPosition == QuadrantAxisPosition.Right;
        bool xTop = Items.Count == 0 && (metrics?.XAxisPosition == QuadrantAxisPosition.Top || (HasLook && metrics?.XAxisPosition != QuadrantAxisPosition.Bottom));
        PixelText low = Wrap(YAxis.Low, yFont, chart.Em(8)), high = Wrap(YAxis.High, yFont, chart.Em(8));
        float beside = HasLook
            ? MathF.Max(YAxis.Low.Length == 0 ? 0 : low.Size.Y, YAxis.High.Length == 0 ? 0 : high.Size.Y)
            : MathF.Max(low.Size.X, high.Size.X);
        if (beside > 0)
            beside += metrics?.YAxisPadding.HasValue == true ? yPadding * 2 : gap;
        float half = chart.Em(HasLook ? 14.5f : 16);
        float halfHeight = chart.Em(HasLook ? 13.25f : 16);
        if (metrics is { } configured && !canvas.HasWidth && !canvas.HasHeight) {
            float minimumWidth = chart.Em(4), minimumHeight = chart.Em(4);
            for (int quarter = 0; quarter < Quarters.Count; quarter++) {
                string name = Quarters[quarter];
                PixelText text = Wrap(name, quadrantFont, chart.Em(8), !HasLook);
                minimumWidth = MathF.Max(minimumWidth, text.Size.X + (gap * 2));
                minimumHeight = MathF.Max(minimumHeight, text.Size.Y + (gap * 2));
            }
            for (int itemIndex = 0; itemIndex < Items.Count; itemIndex++) {
                QuadrantItem item = Items[itemIndex];
                PixelText text = Wrap(item.Name, pointFont, chart.Em(8));
                minimumWidth = MathF.Max(minimumWidth, text.Size.X + (gap * 2));
                minimumHeight = MathF.Max(minimumHeight, text.Size.Y + (maxRadius * 2) + (configured.PointTextPadding ?? 1) + (gap * 2));
            }
            minimumWidth = MathF.Max(minimumWidth, MathF.Max(Wrap(XAxis.Low, xFont, chart.Em(8)).Size.X, Wrap(XAxis.High, xFont, chart.Em(8)).Size.X) + gap);
            if (HasLook)
                minimumHeight = MathF.Max(minimumHeight, MathF.Max(high.Size.X, low.Size.X / (YAxis.High.Length == 0 ? 2 : 1)));
            half = MathF.Max(minimumWidth, configured.Width.HasValue ? (configured.Width.Value - (chart.Margin * 2) - beside - (plotPadding * 2)) / 2 : half);
            float axisHeight = MathF.Max(Wrap(XAxis.Low, xFont, half - gap).Size.Y, Wrap(XAxis.High, xFont, half - gap).Size.Y) + (XAxis.Low.Length == 0 && XAxis.High.Length == 0 ? 0 : xPadding * 2);
            halfHeight = MathF.Max(minimumHeight, configured.Height.HasValue ? (configured.Height.Value - top - chart.Margin - (plotPadding * 2) - axisHeight) / 2 : halfHeight);
        }
        bool named = true;
        if (canvas.HasWidth || canvas.HasHeight) {
            Vector2 room = canvas.Room(top, float.PositiveInfinity, float.PositiveInfinity);
            half = MathF.Min(room.X - beside, room.Y - (chart.Line * 2) - gap) / 2;
            if (half < chart.Em(4)) {
                named = false;
                beside = 0;
                half = MathF.Max(1, MathF.Min(room.X, room.Y) / 2);
            }
            halfHeight = half;
        }
        // Mermaid 13 wraps an axis label at 0.9 of its span: its half when the axis has an end label, else the whole side
        // (diagram-quadrant layout/layout.ts WRAP_RATIO, xAxisLabels, yAxisLabels).
        if (HasLook && named) {
            float yWrap = MathF.Max(1, (YAxis.High.Length == 0 ? halfHeight * 2 : halfHeight) * WrapRatio);
            (low, high) = (Wrap(YAxis.Low, yFont, yWrap), Wrap(YAxis.High, yFont, yWrap));
            beside = MathF.Max(YAxis.Low.Length == 0 ? 0 : low.Size.Y, YAxis.High.Length == 0 ? 0 : high.Size.Y);
            if (beside > 0)
                beside += metrics?.YAxisPadding.HasValue == true ? yPadding * 2 : gap;
        }
        float xWrap = HasLook ? MathF.Max(1, (XAxis.High.Length == 0 ? half * 2 : half) * WrapRatio) : MathF.Max(1, half - gap);
        PixelText near = HasLook ? Wrap(XAxis.Low, xFont, xWrap) : chart.Fit(XAxis.Low, xFont, xWrap, 2), far = HasLook ? Wrap(XAxis.High, xFont, xWrap) : chart.Fit(XAxis.High, xFont, xWrap, 2);
        if (!HasLook) {
            int lines = Math.Max(1, (int)((halfHeight - gap) / yFont.LineHeight));
            (low, high) = (chart.Fit(YAxis.Low, yFont, chart.Em(8), lines), chart.Fit(YAxis.High, yFont, chart.Em(8), lines));
        }
        float xAxisHeight = named && (XAxis.Low.Length > 0 || XAxis.High.Length > 0) ? MathF.Max(near.Size.Y, far.Size.Y) + (xPadding * 2) : 0;
        top += plotPadding + (xTop ? xAxisHeight : 0);
        float axisBottomOverhang = 0;
        if (HasLook && named) {
            float highCenter = halfHeight / 2;
            float lowCenter = YAxis.High.Length == 0 ? (halfHeight * 2) - (low.Size.X / 2) : halfHeight * 1.5f;
            float highWidth = YAxis.High.Length == 0 ? 0 : high.Size.X;
            float lowWidth = YAxis.Low.Length == 0 ? 0 : low.Size.X;
            float axisTop = MathF.Min(highCenter - (highWidth / 2), lowCenter - (lowWidth / 2));
            top = MathF.Max(top, chart.Margin - axisTop);
            axisBottomOverhang = MathF.Max(0, MathF.Max(highCenter + (highWidth / 2), lowCenter + (lowWidth / 2)) - (halfHeight * 2));
        }
        float left = chart.Margin + plotPadding + (yRight ? 0 : beside);
        if (canvas.HasWidth)
            left += MathF.Max(0, (canvas.Room(top, 0, 0).X - beside - (half * 2)) / 2);
        var placed = new List<(float X, float Y, float Width, float Height)>();
        List<(PixelText Text, float X, float Y, int Fill, int Ink)>? covering = null;
        for (int i = 0; i < 4; i++) {
            float x = left + (i is 0 or 3 ? half : 0), y = top + (i >= 2 ? halfHeight : 0);
            int fill = HasLook || chart.Options.Theme is not null ? chart.Options.Theme?.QuadrantFills?[i].Rgb ?? (i switch { 0 => 0xececfe, 1 => 0xf1f1ff, 2 => 0xf6f6ff, _ => 0xfbfbff }) : chart.Color(i == 0 ? 4 : i == 1 ? 0 : i == 2 ? 6 : 1);
            chart.Fill(x, y, half, halfHeight, fill, HasLook || chart.Options.Theme is not null ? (byte)255 : (byte)45);
            if (Parts is { AxisFirst: var first })
                chart.Scene.Area(first + i, new(x, y), new(x + half, y + halfHeight));
            if (named) {
                float textTop = 0;
                PixelText label = HasLook ? Wrap(Quarters[i], quadrantFont, half * WrapRatio) : QuarterName(i, x, y, out textTop);
                if (!HasLook && !ClearOfPoints(new(x + ((half - label.Size.X) / 2), textTop), label.Size)) {
                    // Nowhere to stand clear: over the points, on its quarter's own ground.
                    (covering ??= []).Add((label, x + (half / 2), textTop, fill, QuadrantTextColor(chart, i)));
                    placed.Add((x + (half / 2), textTop, label.Size.X, label.Size.Y));
                    continue;
                }
                if (HasLook)
                    textTop = Items.Count == 0 ? y + ((halfHeight - label.Size.Y) / 2) : y + (metrics?.QuadrantTopPadding ?? chart.Em(5f / 16));
                Paint(label, x + (half / 2), textTop, GeometryAnchor.Middle,
                    color: HasLook || chart.Options.Theme is not null ? QuadrantTextColor(chart, i) : PixelScene.Foreground,
                    decoration: HasLook ? LabelDecoration.None : LabelDecoration.Bold);
                if (quadrantFont.Size > 0)
                    placed.Add((x + (half / 2), textTop, label.Size.X, label.Size.Y));
            }
        }
        if (HasLook || chart.Options.Theme is not null) {
            DiagramTheme? theme = chart.Options.Theme;
            chart.Outline(left, top, half * 2, halfHeight * 2, Border(theme?.QuadrantExternalBorder?.Rgb), (metrics?.ExternalBorderWidth * 0.8f) ?? 1.6f);
            // Unset, both borders are primaryBorderColor (diagram-quadrant theme/table.ts): classic #c7c7f1, forest #abb594, neutral #d4d4d4.
            int stroke = Border(theme?.QuadrantInternalBorder?.Rgb);
            chart.Scene.StrokeLine(new(left + half, top), new(left + half, top + (halfHeight * 2)), stroke, (metrics?.InternalBorderWidth * 0.8f) ?? 0.8f);
            chart.Scene.StrokeLine(new(left, top + halfHeight), new(left + (half * 2), top + halfHeight), stroke, (metrics?.InternalBorderWidth * 0.8f) ?? 0.8f);
        }
        else {
            chart.Outline(left, top, half * 2, halfHeight * 2, line: (metrics?.ExternalBorderWidth * 0.8f) ?? 1);
            if (metrics?.InternalBorderWidth is float lineWidth) {
                chart.Scene.StrokeLine(new(left + half, top), new(left + half, top + (halfHeight * 2)), PixelScene.Foreground, lineWidth * 0.8f);
                chart.Scene.StrokeLine(new(left, top + halfHeight), new(left + (half * 2), top + halfHeight), PixelScene.Foreground, lineWidth * 0.8f);
            }
            else {
                chart.Rule(left + half, top, left + half, top + (halfHeight * 2));
                chart.Rule(left, top + halfHeight, left + (half * 2), top + halfHeight);
            }
        }
        float right = left + (half * 2), bottom = top + (halfHeight * 2);
        for (int i = 0; i < Items.Count; i++) {
            QuadrantItem item = Items[i];
            float x = left + ((float)item.X * half * 2), y = bottom - ((float)item.Y * halfHeight * 2);
            float radius = item.Radius ?? metrics?.PointRadius ?? chart.Em(HasLook ? 0.3125f : 0.32f), width = item.StrokeWidth ?? (item.Stroke is null ? 0 : 1);
            int color = (item.Color ?? (chart.Options.Theme is { } pointTheme ? pointTheme.QuadrantPoint ?? pointTheme.Text : HasLook ? PixelScene.Foreground : chart.Color(i))).Rgb;
            chart.Scene.FillEllipse(new(x, y), new(radius), color);
            if (width > 0)
                chart.Scene.StrokeEllipse(new(x, y), new(radius), item.Stroke ?? color, width);
            radius += width / 2;
            // A small point is still easy to be on.
            float reach = MathF.Max(radius, chart.Em(0.6f));
            canvas.Add(x - reach, y - reach, reach * 2, reach * 2, i, item.Y);
            if (!named)
                continue;
            if (HasLook) {
                // Mermaid 13 does not wrap a point's label.
                PixelText text = Wrap(item.Name, pointFont, float.PositiveInfinity);
                // Mermaid 13 hangs a point's label pointTextPadding (5) below the point's centre, centred on it, wherever other
                // labels are (diagram-quadrant layout/layout.ts points). Mermaid lets a label near the edge run off the chart,
                // where the browser clips it (render/render.ts, D224); here it stays in the square, so it is read whole.
                float hungX = Math.Clamp(x, left + (text.Size.X / 2), MathF.Max(left + (text.Size.X / 2), right - (text.Size.X / 2)));
                float hungY = MathF.Max(top, MathF.Min(y + (metrics?.PointTextPadding ?? 5), bottom - text.Size.Y));
                Paint(text, hungX, hungY, GeometryAnchor.Middle, (chart.Options.Theme?.QuadrantPointText ?? PixelScene.Foreground).Rgb);
            }
        }
        foreach ((PixelText text, float x, float y, int fill, int ink) in covering ?? []) {
            Vector2 reach = new((text.Size.X / 2) + 3, 0);
            chart.Scene.FillRectangle(new Vector2(x, y) - reach, new Vector2(x, y + text.Size.Y) + reach, 2, new RgbaColor(chart.Options.Theme is null ? PixelScene.Backdrop : fill, 220));
            Paint(text, x, y, GeometryAnchor.Middle, chart.Options.Theme is null ? PixelScene.Foreground : ink, LabelDecoration.Bold);
        }
        if (named && !HasLook)
            NameItems();
        for (int i = 0; i < Items.Count && !named && !HasLook; i++)
            canvas.OmittedNames += Items[i].Name.Length > 0 ? 1 : 0;
        float under = plotPadding;
        if (named) {
            int yColor = (HasLook ? chart.Options.Theme?.QuadrantYAxisText ?? PixelScene.Foreground : PixelScene.Foreground).Rgb;
            int xColor = (HasLook ? chart.Options.Theme?.QuadrantXAxisText ?? PixelScene.Foreground : PixelScene.Foreground).Rgb;
            if (HasLook) {
                VerticalAxis(high, top + (halfHeight / 2));
                // A lone start label runs up from the square's foot (layout.ts yAxisLabels: start-anchored, turned -90).
                VerticalAxis(low, YAxis.High.Length == 0 ? top + (halfHeight * 2) - (low.Size.X / 2) : top + (halfHeight * 1.5f));
            }
            else {
                float axisX = yRight ? right + plotPadding + yPadding : left - plotPadding - yPadding;
                Paint(high, axisX, top + (halfHeight / 2) - (high.Size.Y / 2), yRight ? GeometryAnchor.Start : GeometryAnchor.End, yColor);
                Paint(low, axisX, top + (halfHeight * (YAxis.High.Length == 0 ? 1 : 1.5f)) - (low.Size.Y / 2), yRight ? GeometryAnchor.Start : GeometryAnchor.End, yColor);
            }
            float axisTop = xTop ? top - plotPadding - xAxisHeight + xPadding : bottom + plotPadding + xPadding;
            // Mermaid 13 (diagram-quadrant layout.ts xAxisLabels): with an end label both are centred in their halves; a lone
            // start label is start-anchored at the square's left edge.
            if (HasLook && XAxis.High.Length == 0)
                Paint(near, left, axisTop, GeometryAnchor.Start, xColor);
            else
                Paint(near, left + (half * (XAxis.High.Length == 0 ? 1 : 0.5f)), axisTop, GeometryAnchor.Middle, xColor);
            Paint(far, left + (half * 1.5f), axisTop, GeometryAnchor.Middle, xColor);
            under += xTop ? 0 : xAxisHeight;

            void VerticalAxis(PixelText text, float y) {
                float x = yRight ? right + plotPadding + yPadding + (yFont.LineHeight / 2) : left - plotPadding - yPadding - text.Size.Y + (yFont.LineHeight / 2);
                foreach ((string line, float width) in text.Lines) {
                    if (yFont.Size > 0)
                        chart.Put(line, yFont, x, y, width, yColor, anchor: GeometryAnchor.Middle, rotation: -90);
                    x += yFont.LineHeight;
                }
            }
        }
        // A host's names go beside their points where they touch no other text and no point; the canvas says how many found no place.
        void NameItems() {
            for (int i = 0; i < Items.Count; i++) {
                float reach = Items[i].Radius ?? chart.Em(0.32f);
                placed.Add((left + ((float)Items[i].X * half * 2), bottom - ((float)Items[i].Y * halfHeight * 2) - reach, reach * 2, reach * 2));
            }
            foreach (QuadrantItem item in Items) {
                if (item.Name.Length == 0)
                    continue;
                PixelText text = chart.Fit(item.Name, pointFont, MathF.Min(half - 4, chart.Em(12)), 2);
                float x = left + ((float)item.X * half * 2), y = bottom - ((float)item.Y * halfHeight * 2);
                float reach = (item.Radius ?? chart.Em(0.32f)) + ((item.StrokeWidth ?? (item.Stroke is null ? 0 : 1)) / 2) + 1, wide = text.Size.X / 2, high = text.Size.Y;
                float centered = Math.Clamp(x, left + wide + 2, MathF.Max(left + wide + 2, right - wide - 2)), line = pointFont.LineHeight;
                ReadOnlySpan<(float X, float Y)> places = [(centered, y + reach), (centered, y - reach - high), (x + reach + wide + 2, y - (high / 2)), (x - reach - wide - 2, y - (high / 2)), (centered, y + reach + line), (centered, y - reach - high - line)];
                canvas.OmittedNames++;
                foreach ((float atX, float atY) in places) {
                    if (!Free(atX, atY, text.Size))
                        continue;
                    placed.Add((atX, atY, text.Size.X, high));
                    Paint(text, atX, atY, GeometryAnchor.Middle, PixelScene.Foreground);
                    canvas.OmittedNames--;
                    break;
                }
            }
        }

        // A quarter's name at its top, or else at its foot or as far down as it must be to clear the points, with fewer lines before it covers one.
        PixelText QuarterName(int quarter, float x, float y, out float textTop) {
            int lines = Math.Clamp((int)(halfHeight / quadrantFont.LineHeight / 3), 1, 3);
            PixelText text;
            do {
                text = chart.Fit(Quarters[quarter], quadrantFont, MathF.Max(1, half - (gap * 2)), lines, true);
                float room = halfHeight - (gap * 2) - text.Size.Y;
                for (int step = 0; step <= 8; step++) {
                    // The top, the foot, then between them from the top down.
                    textTop = y + gap + (MathF.Max(0, room) * (step == 0 ? 0 : step == 1 ? 1 : (step - 1) / 8f));
                    if (ClearOfPoints(new(x + ((half - text.Size.X) / 2), textTop), text.Size))
                        return text;
                }
            } while (--lines > 0);
            textTop = y + gap;
            return text;
        }

        bool ClearOfPoints(Vector2 corner, Vector2 size) {
            foreach (QuadrantItem item in Items) {
                Vector2 at = new(left + ((float)item.X * half * 2), top + (halfHeight * 2) - ((float)item.Y * halfHeight * 2));
                float reach = (item.Radius ?? chart.Em(0.32f)) + 1;
                if (Vector2.DistanceSquared(at, Vector2.Clamp(at, corner, corner + size)) < reach * reach)
                    return false;
            }
            return true;
        }

        // A host's borders are seen on the page and on the quarters.
        int Border(int? own) {
            DiagramTheme? theme = chart.Options.Theme;
            int color = (own ?? theme?.PrimaryBorder ?? theme?.NodeStroke ?? PixelScene.Foreground).Rgb;
            if (HasLook || theme is null)
                return color;
            color = MarkStyle.Visible(color, theme.Background.Rgb, keepHue: true);
            for (int i = 0; i < 4 && theme.QuadrantFills is { } fills; i++)
                color = MarkStyle.Visible(color, fills[i].Rgb, keepHue: true);
            return color;
        }

        bool Free(float x, float y, Vector2 size) {
            if (x - (size.X / 2) < left || x + (size.X / 2) > right || y < top || y + size.Y > bottom)
                return false;
            foreach ((float otherX, float otherY, float width, float height) in placed) {
                if (y < otherY + height && y + size.Y > otherY && MathF.Abs(otherX - x) < (width + size.X) / 2)
                    return false;
            }

            return true;
        }

        canvas.Finish(right + plotPadding + (yRight ? beside : 0) + chart.Margin, bottom + MathF.Max(under, axisBottomOverhang) + chart.Margin);

        PixelText Wrap(string value, LabelFont font, float width, bool bold = false, float? lineHeight = null) {
            return chart.Wrap(value, font, width, bold, lineHeight);
        }

        void Paint(PixelText text, float x, float y, GeometryAnchor anchor, int color, LabelDecoration decoration = LabelDecoration.None) {
            if (text.Font.Size == 0)
                return;
            if (text.IsStyled) {
                chart.Block(text, x, y, anchor, color, decoration);
                return;
            }
            float lineHeight = text.Size.Y / text.Lines.Count;
            foreach ((string? line, float width) in text.Lines) {
                float left = anchor == GeometryAnchor.Middle ? x - (width / 2) : anchor == GeometryAnchor.End ? x - width : x;
                chart.Put(line, text.Font, left, y + (lineHeight / 2), width, color, decoration, lineHeight: lineHeight);
                y += lineHeight;
            }
        }

    }

    /// <summary>
    /// Mermaid 13's quadrant chart (diagram-quadrant layout/layout.ts layoutQuadrant, render/render.ts): the square the
    /// chart's width and height leave after the padding, the axis bands and the title band; each label anchored as v12's
    /// builder put it, a label of several lines growing away from the square (lifts); the points drawn last first; and the
    /// drawing the chart's box grown over whatever reaches past it, rounded out to whole pixels (bounds).
    /// </summary>
    private void DrawMermaid(ContentCanvas canvas) {
        PixelChart chart = canvas.Chart;
        QuadrantMetrics m = Look?.Metrics ?? default;
        // Mermaid 13's defaults are pixels at its 16 px font (diagram-quadrant generated/config-defaults.ts); an unset one scales
        // with the chart's font, and a configured one is taken as written.
        float width = m.Width ?? Px(500), height = m.Height ?? Px(500), padding = m.Padding ?? Px(5), titlePadding = m.TitlePadding ?? Px(10);
        float xPadding = m.XAxisPadding ?? Px(5), yPadding = m.YAxisPadding ?? Px(5), pointPadding = m.PointTextPadding ?? Px(5);
        LabelFont titleFont = chart.Font with { Size = m.TitleFontSize ?? Px(20) }, xFont = chart.Font with { Size = m.XAxisFontSize ?? Px(16) };
        LabelFont yFont = chart.Font with { Size = m.YAxisFontSize ?? Px(16) }, quadrantFont = chart.Font with { Size = m.QuadrantFontSize ?? Px(16) };
        LabelFont pointFont = chart.Font with { Size = m.PointFontSize ?? Px(12) };
        string? heading = string.IsNullOrEmpty(canvas.Title) ? chart.Caption : canvas.Title;
        chart.BeginUntitled(heading, 0);
        bool hasPoints = Items.Count > 0, yRight = m.YAxisPosition == QuadrantAxisPosition.Right;
        // v12 moves the x axis below the square once there is any point.
        bool xTop = !hasPoints && m.XAxisPosition != QuadrantAxisPosition.Bottom;
        bool showX = XAxis.Low.Length > 0 || XAxis.High.Length > 0, showY = YAxis.Low.Length > 0 || YAxis.High.Length > 0;
        float xSpace = showX ? (xPadding * 2) + xFont.Size : 0, ySpace = showY ? (yPadding * 2) + yFont.Size : 0;
        float titleSpace = string.IsNullOrEmpty(heading) ? 0 : titleFont.Size + (titlePadding * 2);
        float left = padding + (yRight ? 0 : ySpace), top = padding + (xTop ? xSpace : 0) + titleSpace;
        // Mermaid 13 clamps a square the chart leaves no room for to nothing, and v12 drew it with a negative size; here it
        // is held to 4 em each way, so its quadrants and points stay apart (deliberate-differences.json, quadrant charts).
        float least = chart.Em(4);
        float side = MathF.Max(least, width - (padding * 2) - ySpace), tall = MathF.Max(least, height - (padding * 2) - xSpace - titleSpace);
        float halfW = side / 2, halfH = tall / 2;
        var labels = new List<Anchored>(Items.Count + 9);
        for (int i = 0; i < 4; i++) {
            float x = left + (i is 0 or 3 ? halfW : 0), y = top + (i >= 2 ? halfH : 0);
            if (Quarters[i].Length > 0)
                labels.Add(new(Wrap(Quarters[i], quadrantFont, halfW * WrapRatio), x + (halfW / 2), hasPoints ? y + (m.QuadrantTopPadding ?? Px(5)) : y + (halfH / 2), false, hasPoints, false, 0, QuadrantTextColor(chart, i)));
        }
        float topLift = 0;
        DiagramTheme? theme = chart.Options.Theme;
        if (showX) {
            bool middle = XAxis.High.Length > 0;
            float wrap = (middle ? halfW : side) * WrapRatio, y = xTop ? xPadding + titleSpace : xPadding + top + tall + padding;
            int color = (theme?.QuadrantXAxisText ?? PixelScene.Foreground).Rgb;
            foreach ((string text, float from) in new[] { (XAxis.Low, left), (XAxis.High, left + halfW) }) {
                if (text.Length == 0)
                    continue;
                PixelText block = Wrap(text, xFont, wrap);
                float lift = xTop ? Extra(block) : 0;
                topLift = MathF.Max(topLift, lift);
                labels.Add(new(block, from + (middle ? halfW / 2 : 0), y, !middle, true, false, lift, color));
            }
        }
        if (showY) {
            bool middle = YAxis.High.Length > 0;
            float wrap = (middle ? halfH : tall) * WrapRatio, x = yRight ? yPadding + left + side + padding : yPadding;
            int color = (theme?.QuadrantYAxisText ?? PixelScene.Foreground).Rgb;
            foreach ((string text, float from) in new[] { (YAxis.Low, top + tall), (YAxis.High, top + halfH) }) {
                if (text.Length == 0)
                    continue;
                PixelText block = Wrap(text, yFont, wrap);
                labels.Add(new(block, x, from - (middle ? halfH / 2 : 0), !middle, true, true, yRight ? 0 : Extra(block), color));
            }
        }
        var centers = new Vector2[Items.Count];
        float[] radii = new float[Items.Count];
        for (int i = 0; i < Items.Count; i++) {
            QuadrantItem item = Items[i];
            centers[i] = new(left + ((float)item.X * side), top + tall - ((float)item.Y * tall));
            radii[i] = item.Radius ?? m.PointRadius ?? Px(5);
            if (item.Name.Length > 0)
                labels.Add(new(Wrap(item.Name, pointFont, float.PositiveInfinity), centers[i].X, centers[i].Y + pointPadding, false, true, false, 0, (theme?.QuadrantPointText ?? PixelScene.Foreground).Rgb));
        }
        if (!string.IsNullOrEmpty(heading)) {
            PixelText block = Wrap(heading, titleFont, float.PositiveInfinity);
            labels.Add(new(block, width / 2, titlePadding, false, true, false, Extra(block) + topLift, (theme?.QuadrantTitle ?? theme?.Title ?? PixelScene.Foreground).Rgb));
        }
        // The chart's box grown over the points and the labels, rounded out to whole pixels.
        Vector2 low = Vector2.Zero, high = new(width, height);
        for (int i = 0; i < Items.Count; i++) {
            float reach = radii[i] + (Stroked(Items[i]) ? Items[i].StrokeWidth!.Value / 2 : 0);
            low = Vector2.Min(low, centers[i] - new Vector2(reach));
            high = Vector2.Max(high, centers[i] + new Vector2(reach));
        }
        foreach (Anchored label in labels) {
            (Vector2 a, Vector2 b) = label.Box();
            low = Vector2.Min(low, a);
            high = Vector2.Max(high, b);
        }
        low = new(MathF.Floor(low.X), MathF.Floor(low.Y));
        high = new(MathF.Ceiling(high.X), MathF.Ceiling(high.Y));
        Vector2 shift = -low;
        left += shift.X;
        top += shift.Y;
        for (int i = 0; i < 4; i++) {
            float x = left + (i is 0 or 3 ? halfW : 0), y = top + (i >= 2 ? halfH : 0);
            chart.Fill(x, y, halfW, halfH, (theme?.QuadrantFills?[i] ?? (i switch { 0 => 0xececfe, 1 => 0xf1f1ff, 2 => 0xf6f6ff, _ => 0xfbfbff })).Rgb);
            if (Parts is { AxisFirst: var first })
                chart.Scene.Area(first + i, new(x, y), new(x + halfW, y + halfH));
        }
        // The outer lines meet at the corners by overhanging half their stroke (layout.ts borders), as one outlined rectangle's
        // do; the scene widens a stroke by 1.25, so each width is written at 0.8.
        float outer = m.ExternalBorderWidth ?? 2, inner = m.InternalBorderWidth ?? 1;
        int outerInk = (theme?.QuadrantExternalBorder ?? theme?.PrimaryBorder ?? theme?.NodeStroke ?? PixelScene.Foreground).Rgb;
        int innerInk = (theme?.QuadrantInternalBorder ?? theme?.PrimaryBorder ?? theme?.NodeStroke ?? PixelScene.Foreground).Rgb;
        if (outer > 0)
            chart.Outline(left, top, side, tall, outerInk, outer * 0.8f);
        if (inner > 0) {
            chart.Scene.StrokeLine(new(left + halfW, top), new(left + halfW, top + tall), innerInk, inner * 0.8f);
            chart.Scene.StrokeLine(new(left, top + halfH), new(left + side, top + halfH), innerInk, inner * 0.8f);
        }
        // The last-declared point first, so the first is drawn on top.
        for (int i = Items.Count - 1; i >= 0; i--) {
            QuadrantItem item = Items[i];
            Vector2 at = centers[i] + shift;
            int color = (item.Color ?? (theme is null ? PixelScene.Foreground : theme.QuadrantPoint ?? theme.Text)).Rgb;
            chart.Scene.FillEllipse(at, new(radii[i]), color);
            // v12's unset stroke never drew: only an authored colour with a width is a ring.
            if (Stroked(item))
                chart.Scene.StrokeEllipse(at, new(radii[i]), item.Stroke!.Value, item.StrokeWidth!.Value * 0.8f);
            // A small point is still easy to be on.
            float reach = MathF.Max(radii[i], chart.Em(0.6f));
            canvas.Add(at.X - reach, at.Y - reach, reach * 2, reach * 2, i, item.Y);
        }
        foreach (Anchored label in labels)
            label.Paint(chart, shift);
        canvas.Finish(MathF.Max(1, high.X - low.X), MathF.Max(1, high.Y - low.Y));

        float Px(float pixels) {
            return chart.Em(pixels / 16);
        }

        static bool Stroked(QuadrantItem item) {
            return item.Stroke.HasValue && item.StrokeWidth is > 0;
        }

        static float Extra(PixelText text) {
            return text.Lines.Count > 1 ? text.Size.Y - text.Font.LineHeight : 0;
        }
        // A word wider than its line breaks, as in Mermaid 13: whole, it ran over the label of the next quadrant or axis half.
        PixelText Wrap(string value, LabelFont font, float width) {
            return chart.WrapBounded(value, font, MathF.Max(1, width));
        }
    }

    /// <summary>
    /// A label at its anchor as Mermaid 13 places it: after the anchor or about it, hanging from it or about its middle, turned
    /// a quarter left for a y-axis label, and drawn back by its lift against its lines.
    /// </summary>
    private readonly record struct Anchored(PixelText Text, float X, float Y, bool Start, bool Hanging, bool Turned, float Lift, int Color) {
        private float Left => Start ? 0 : -Text.Size.X / 2;
        private float Top => (Hanging ? 0 : -Text.Size.Y / 2) - Lift;

        internal (Vector2 Low, Vector2 High) Box() {
            Vector2 a = new(Left, Top), b = a + Text.Size;
            // Turned -90°: (x, y) goes to (y, -x).
            return Turned ? (new(X + a.Y, Y - b.X), new(X + b.Y, Y - a.X)) : (new(X + a.X, Y + a.Y), new(X + b.X, Y + b.Y));
        }

        internal void Paint(PixelChart chart, Vector2 shift) {
            if (Text.Font.Size <= 0)
                return;
            // A label of one line is one <text> with dominant-baseline hanging, which a browser puts 0.8 of the ascent above the
            // alphabetic baseline when the face names none (Blink's default), so it rises 0.2 of the ascent from its box; a label
            // of several lines is laid out from its box's top (render/render.ts drawText).
            float lineHeight = Text.Font.LineHeight, y = Top + (lineHeight / 2) - (Hanging && Text.Lines.Count == 1 ? Text.Font.Ascent * 0.2f : 0);
            if (Text.IsStyled) {
                Vector2 at = new Vector2(X, Y) + shift;
                int first = chart.LabelCount;
                chart.Block(Text, at.X + Left, at.Y + Top, color: Color, leftAligned: Start, turned: Turned);
                chart.Turn(first, at, Turned ? -90 : 0);
                return;
            }
            foreach ((string line, float width) in Text.Lines) {
                // A start-anchored label of several lines is left-aligned; a middle-anchored one centres each line.
                float x = Start ? Left + (width / 2) : 0;
                // A reader's own font may draw an arrow or an emoji wider than it is measured here: such a line is held at its anchor.
                if (!Ascii.IsValid(line)) {
                    chart.Put(line, Text.Font, Turned ? X + y + shift.X : X + (Start ? Left : 0) + shift.X, Turned ? Y - (Start ? Left : 0) + shift.Y : Y + y + shift.Y, width, Color,
                        anchor: Start ? GeometryAnchor.Start : GeometryAnchor.Middle, rotation: Turned ? -90 : 0);
                }
                else if (Turned) {
                    chart.Put(line, Text.Font, X + y + shift.X, Y - x + shift.Y, width, Color, anchor: GeometryAnchor.Middle, rotation: -90);
                }
                else {
                    chart.Put(line, Text.Font, X + x - (width / 2) + shift.X, Y + y + shift.Y, width, Color);
                }

                y += lineHeight;
            }
        }
    }

    private static int QuadrantTextColor(PixelChart chart, int index) {
        DiagramTheme? theme = chart.Options.Theme;
        if (theme is null)
            return PixelScene.Foreground;
        if (theme.QuadrantTexts?[index]?.Rgb is int color)
            return color;
        if (!theme.ReduxColorSlots)
            return PixelScene.Foreground;
        int amount = index * 5;
        return (Math.Max(0, ((theme.Text.Rgb >> 16) & 255) - amount) << 16)
            | (Math.Max(0, ((theme.Text.Rgb >> 8) & 255) - amount) << 8)
            | Math.Max(0, (theme.Text.Rgb & 255) - amount);
    }
}
