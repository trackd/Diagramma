using System.Linq;
using System.Numerics;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Cynefin;

/// <summary>Cynefin diagrams in pixels: four domains around confusion, each with how one acts in it and what is in it, and arrows between them.</summary>
internal static class CynefinLayout {
    private static readonly string[] s_itemPrefixes = ["i:complex/", "i:complicated/", "i:clear/", "i:chaotic/", "i:confusion/"];

    private readonly record struct Item(PixelText Text, SourceSpan Span, string Whole) {
        internal Vector2 Size => Text.Size;
        internal TextLines Lines => Text.Lines;
    }
    private static readonly string[] s_names = ["Complex", "Complicated", "Clear", "Chaotic", "Confusion"];
    private static readonly string[] s_ids = ["complex", "complicated", "clear", "chaotic", "confusion"];
    private static readonly string[] s_groupText = ["Complex\nProbe → Sense → Respond", "Complicated\nSense → Analyse → Respond",
        "Clear\nSense → Categorise → Respond", "Chaotic\nAct → Sense → Respond", "Confusion"];
    private static readonly string[] s_ways = ["Probe → Sense → Respond", "Sense → Analyse → Respond", "Sense → Categorise → Respond", "Act → Sense → Respond", ""];
    private static readonly string[] s_practices = ["Emergent Practices", "Good Practices", "Best Practices", "Novel Practices", "Disorder"];
    private static readonly string[] s_details = ["Probe → Sense → Respond\nEmergent Practices", "Sense → Analyse → Respond\nGood Practices",
        "Sense → Categorise → Respond\nBest Practices", "Act → Sense → Respond\nNovel Practices", "Disorder"];

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        (float Width, float Height, float Padding)? sourceCanvas = CynefinConfiguration.CynefinCanvas(document);
        (float? Amplitude, double? Seed) boundaries = CynefinConfiguration.CynefinBoundaries(document);
        // Keep the boundary's stroke inside the drawing even when the authored padding is zero.
        var chart = new PixelChart(sourceCanvas.HasValue ? options with { Margin = MathF.Max(sourceCanvas.Value.Padding, 1) } : options, caption);
        bool showDescriptions = CynefinConfiguration.CynefinDescriptions(document) ?? true;
        (scene, size) = (chart.Scene, default);
        string? title = null;
        var items = new List<Item>[5];
        for (int i = 0; i < 5; i++)
            items[i] = [];
        Buffer16<SourceSpan?> domainSpansBuffer = default;
        Span<SourceSpan?> domainSpans = domainSpansBuffer[..5];
        domainSpans.Clear();
        var moves = new List<(int From, int To, PixelText? Label, string Text, SourceSpan Span, Vector2 LabelAt)>();
        int count = 0;
        for (int row = 1; row < document.NodeCount; row++) {
            switch (document.Row(row).Kind) {
                case SyntaxKind.Title: {
                    SourceSpan text = new Title(new SyntaxNode(document, row)).TextSpan;
                    LabelWarnings.CheckWritten(document, text);
                    title = LabelMarkup.Decode(document, chart, document.Text(text));
                    if (!ValidDiagramLabel(title))
                        return Fail(document, text, DiagnosticCode.InvalidLabelText);
                    break;
                }
                case SyntaxKind.CynefinDomain: {
                    var domain = new CynefinDomain(new SyntaxNode(document, row));
                    if (domain.IsEffective)
                        domainSpans[(int)domain.Kind] = domain.Node.Span;
                    break;
                }
                case SyntaxKind.CynefinItem: {
                    var item = new CynefinItem(new SyntaxNode(document, row));
                    if (!item.Owner.IsEffective)
                        break;
                    if (++count > options.MaxNodes)
                        return Fail(document, item.LabelSpan, DiagnosticCode.TooManyNodes, Cap.Nodes(options.MaxNodes, "items", host: true));
                    LabelWarnings.Check(document, item.LabelSpan, item.Label, (item.LabelForm & TextForm.Markdown) != 0 || ThemeReader.MarkdownAlwaysOn(document));
                    if (!Text(item.Label, item.LabelForm, out string text))
                        return Fail(document, item.LabelSpan, DiagnosticCode.InvalidLabelText);
                    PixelText block = chart.Wrap(text, chart.Em(13));
                    items[(int)item.Owner.Kind].Add(new(block, item.Node.Span, text));
                    if (AstNames.On)
                        AstNames.Tell(item.Node.Span, item.LabelForm == TextForm.Plain ? item.Label.ToString() : MermaidText.UnescapeLangium(item.Label, new char[item.Label.Length], lineFeeds: true).ToString());
                    break;
                }
                case SyntaxKind.CynefinTransition: {
                    var move = new CynefinTransition(new SyntaxNode(document, row));
                    if (moves.Count == options.MaxEdges)
                        return Fail(document, document.Row(row).Span, DiagnosticCode.TooManyEdges, Cap.Edges(options.MaxEdges, "transitions", host: true));
                    LabelWarnings.Check(document, move.LabelSpan, move.Label, (move.LabelForm & TextForm.Markdown) != 0 || ThemeReader.MarkdownAlwaysOn(document));
                    if (!Text(move.Label, move.LabelForm, out string text))
                        return Fail(document, move.LabelSpan, DiagnosticCode.InvalidLabelText);
                    if (move.From == move.To) {
                        document.Report(DiagnosticSeverity.Warning, document.Row(row).Span, DiagnosticCode.NotRendered);
                        break;
                    }
                    moves.Add(((int)move.From, (int)move.To, text.Length == 0 ? null : chart.Wrap(text, chart.Em(9)), text, move.Node.Span, default));
                    break;
                }
            }
        }

        string? overflowItems = null;
        if (items[4].Count > 3) {
            int omitted = items[4].Count - 3;
            overflowItems = string.Join('\n', items[4].Skip(3).Select(item => item.Whole.Replace('\n', ' ')));
            var overflowSpan = SourceSpan.FromBounds(items[4][3].Span.Start, items[4][^1].Span.End);
            items[4].RemoveRange(3, omitted);
            string summary = $"+{omitted} more";
            items[4].Add(new(chart.Wrap(summary, chart.Em(13)), overflowSpan, summary));
        }
        // Mermaid 13 has one cynefin layout in every theme: author text unwrapped, a +N more badge, the theme giving only colours.
        size = DrawModern(chart, title, items, moves, showDescriptions, overflowItems, sourceCanvas, boundaries, domainSpans);
        return true;
        static Vector2 DrawModern(PixelChart chart, string? title, List<Item>[] items,
            List<(int From, int To, PixelText? Label, string Text, SourceSpan Span, Vector2 LabelAt)> moves, bool showDescriptions, string? overflowItems,
            (float Width, float Height, float Padding)? canvas, (float? Amplitude, double? Seed) boundaries, ReadOnlySpan<SourceSpan?> domainSpans) {
            float s = chart.Font.Size / 16;
            // Mermaid 13 (layout.ts): the canvas sits `padding` inside the drawing; a smaller padding grows by the strokes it cuts.
            float padding = canvas.HasValue ? MathF.Max(canvas.Value.Padding, s) : 40 * s;
            float width = canvas?.Width ?? (800 * s);
            float halfHeight = canvas.HasValue ? MathF.Max(canvas.Value.Height / 2, 112 * s) : 300 * s;
            // Mermaid 13's fifteen cynefin variables (diagram-cynefin render/paint.ts); a host-built theme without them draws in
            // its own text and line colours, over the backgrounds of a light or dark page.
            DiagramTheme theme = chart.Options.Theme ?? DiagramTheme.Mermaid12;
            int background = theme.Background.Rgb;
            bool dark = ((((background >> 16) & 255) * 299) + (((background >> 8) & 255) * 587) + ((background & 255) * 114)) < 128000;
            bool resolved = theme.Cynefin is { IsSet: true } set && set.Canvas == (theme.Background, theme.Line, theme.Text);
            CynefinThemeColors paint = resolved ? theme.Cynefin : CynefinThemeColors.FromCanvas(theme.Line.Rgb, theme.Text.Rgb, theme.Text.Rgb, dark);
            IReadOnlyList<int> fills = paint.Backgrounds;
            int ink = paint.Text, labelInk = paint.Label, boundary = paint.Boundary;
            LabelFont domainFont = chart.Font with { Size = paint.DomainFontSize * s };
            LabelFont subtitleFont = chart.Font with { Size = (paint.ItemFontSize - 1) * s };
            LabelFont itemFont = chart.Font with { Size = paint.ItemFontSize * s };
            LabelFont headingFont = chart.Font with { Size = (paint.DomainFontSize + 2) * s };
            // Item lines are 14 px apart at the 12 px item font.
            float itemLine = paint.ItemFontSize * 7 / 6 * s;
            bool fitting = !canvas.HasValue && chart.Options.Width is { } hint && float.IsFinite(hint) && hint > 0 && hint < width + (2 * padding);
            if (fitting) {
                padding = MathF.Min(padding, 8 * s);
                float minimum = 0;
                foreach (string name in s_names)
                    minimum = MathF.Max(minimum, domainFont.Measure(name, true) + (16 * s));
                width = MathF.Min(width, MathF.Max(2 * minimum, chart.Options.Width!.Value - (2 * padding)));
            }
            PixelText?[]? descriptions = fitting && showDescriptions ? new PixelText?[5] : null;
            if (descriptions is not null) {
                for (int i = 0; i < descriptions.Length; i++)
                    descriptions[i] = chart.WrapBounded(s_details[i], subtitleFont, MathF.Max(1, (width / 2) - (48 * s)));
            }

            string? heading = string.IsNullOrEmpty(title) ? chart.Caption : title;
            PixelText? headingText = string.IsNullOrEmpty(heading) ? null : fitting ? chart.WrapBounded(heading, headingFont, width, bold: true)
                : chart.Wrap(heading, headingFont, float.PositiveInfinity, true);
            // Mermaid 13 centres the title's last line half the padding above the canvas, more lines growing up, and grows the
            // drawing by what leaves it. A padding under the title's line keeps the title clear of the canvas.
            float titleAbove = canvas.HasValue ? MathF.Max(canvas.Value.Padding / 2, headingFont.LineHeight / 2) : fitting ? 0 : 20 * s;
            float titleRoom = headingText is null ? 0 : fitting ? headingText.Size.Y + (8 * s)
                : MathF.Max(0, titleAbove - (headingFont.LineHeight / 2) + headingText.Size.Y - padding);
            if (canvas.HasValue) {
                // Grow small requested canvases for readable labels rather than shrinking fonts or clipping.
                float outerWidth = 0, middleWidth = 0, topEnd = 0, middleEnd = 0;
                for (int i = 0; i < 5; i++) {
                    float needed = domainFont.Measure(s_names[i], true);
                    if (showDescriptions)
                        needed = MathF.Max(needed, MathF.Max(subtitleFont.Measure(s_ways[i]), subtitleFont.Measure(s_practices[i])));
                    float below = ItemOffset(i);
                    foreach (Item item in items[i]) {
                        Vector2 size = chart.Wrap(item.Whole, itemFont, chart.Em(12), false, itemLine).Size;
                        needed = MathF.Max(needed, size.X + (20 * s));
                        below += MathF.Max(26 * s, size.Y + (12 * s)) + (4 * s);
                    }
                    if (i == 4) {
                        (middleWidth, middleEnd) = (needed, below);
                    }
                    else {
                        outerWidth = MathF.Max(outerWidth, needed);
                        if (i < 2)
                            topEnd = MathF.Max(topEnd, (halfHeight / 2) + below);
                    }
                    width = MathF.Max(width, i == 4 ? (needed + (10 * s)) / 0.3f : 2 * (needed + (20 * s)));
                }
                // Domain text is centered a quarter-width from the middle. Reserve a separate
                // centre column when it shares rows with a domain's text or badges, over the middle or under it.
                float nameTop = ((showDescriptions ? 10 : 0) * s) + (domainFont.LineHeight / 2), domainTop = ((showDescriptions ? 30 : 0) * s) + (domainFont.LineHeight / 2);
                if (topEnd > MathF.Max(halfHeight, topEnd) - nameTop || middleEnd > (halfHeight / 2) - domainTop)
                    width = MathF.Max(width, 2 * (outerWidth + middleWidth + (20 * s)));
                width = MathF.Max(width, headingText?.Size.X ?? 0);
            }
            var texts = new List<Item>[5];
            for (int i = 0; i < texts.Length; i++) {
                texts[i] = new List<Item>(items[i].Count);
                foreach (Item item in items[i]) {
                    texts[i].Add(new Item(fitting
                        ? chart.WrapBounded(item.Whole, itemFont, MathF.Max(1, i == 4 ? (width * 0.45f) - (20 * s) : (width / 2) - (36 * s)), lineHeight: itemLine)
                        : chart.WrapBounded(item.Whole, itemFont, width * 0.4f, lineHeight: itemLine), item.Span, item.Whole));
                }
            }
            // A loop, as in Folds: LINQ boxes the list's enumerator or not depending on how warm the JIT is.
            float ItemsHeight(int domain) {
                double sum = 0;
                foreach (Item text in texts[domain])
                    sum += MathF.Max(26 * s, text.Size.Y + (12 * s)) + (4 * s);
                return (float)sum;
            }
            float RowHeight(int first, int second) {
                return MathF.Max(halfHeight,
                MathF.Max(Needed(first), Needed(second)));
            }

            float ItemOffset(int domain) {
                return descriptions is null ? (showDescriptions ? domain == 4 ? 22 : 25 : domain == 4 ? 14 : 15) * s
                            : domain == 4 ? 22 * s : MathF.Max(25 * s, descriptions[domain]!.Size.Y - (16.8f * s) + (8 * s));
            }

            float Needed(int domain) {
                return (halfHeight / 2) + ItemOffset(domain) + ItemsHeight(domain);
            }

            float upper = RowHeight(0, 1), lower = RowHeight(2, 3), height = upper + lower;
            float bottomOffset = halfHeight / 2;
            float radiusY = halfHeight * 0.3f;
            float centerWidth = domainFont.Measure(s_names[4], true);
            if (fitting) {
                foreach (Item item in texts[4])
                    centerWidth = MathF.Max(centerWidth, item.Size.X + (20 * s));
            }

            float radiusX = fitting ? MathF.Max(width * 0.15f, (centerWidth / 2) + (16 * s)) : width * 0.15f;
            if (fitting) {
                float middleEnd = ItemOffset(4) + ItemsHeight(4);
                radiusY = MathF.Max(radiusY, middleEnd + (8 * s));
                float y = ItemOffset(4);
                foreach (Item item in texts[4]) {
                    float boxHeight = MathF.Max(26 * s, item.Size.Y + (12 * s));
                    float horizontal = ((item.Size.X / 2) + (14 * s)) / radiusX;
                    // The bottom corners, not only the badge centres, must fit the ellipse.
                    radiusY = MathF.Max(radiusY, (y + boxHeight + (4 * s)) / MathF.Sqrt(MathF.Max(0.01f, 1 - (horizontal * horizontal))));
                    y += boxHeight + (4 * s);
                }
                upper = MathF.Max(halfHeight, MathF.Max(Needed(0), Needed(1)) + radiusY + (8 * s));
                bottomOffset = MathF.Max(bottomOffset, MathF.Max(middleEnd, radiusY) + ((showDescriptions ? 48 : 20) * s));
                lower = MathF.Max(halfHeight, MathF.Max(Needed(2), Needed(3)) + bottomOffset - (halfHeight / 2));
                height = upper + lower;
            }
            if (canvas.HasValue) {
                float confusionEnd = ((showDescriptions ? 22 : 14) * s) + ItemsHeight(4);
                lower = MathF.Max(lower, confusionEnd + (4 * s));
                height = upper + lower;
            }
            float originTop = padding + titleRoom;
            Vector2 center = new(padding + (width / 2), originTop + upper);
            Vector2 radii = new(radiusX, radiusY);
            chart.Begin(title, headingFont, bold: true, center: center.X, color: resolved ? labelInk : null,
                middle: fitting ? padding + (headingFont.LineHeight / 2) : originTop - titleAbove - ((headingText?.Size.Y ?? headingFont.LineHeight) - headingFont.LineHeight), emptyHeight: 0,
                wrapWidth: fitting ? width : float.PositiveInfinity);
            var points = new Vector2[5];
            for (int i = 0; i < 4; i++) {
                bool bottom = i is 2 or 3;
                Vector2 min = new(padding + (i is 1 or 2 ? width / 2 : 0), originTop + (bottom ? upper : 0));
                Vector2 dimensions = new(width / 2, bottom ? lower : upper);
                points[i] = min + new Vector2(width / 4, bottom ? bottomOffset : halfHeight / 2);
                int group = chart.Scene.Part(ScenePartKind.Group, s_ids[i], showDescriptions ? s_groupText[i] : s_names[i], sourceSpan: domainSpans[i], ast: AstNames.On && domainSpans[i] is null ? new(null, s_ids[i]) : null);
                chart.Scene.Area(group, min, min + dimensions);
                chart.Scene.FillRectangle(min, min + dimensions, 0, new RgbaColor(fills[i], 102));
            }
            points[4] = center;
            int confusion = chart.Scene.Part(ScenePartKind.Group, "confusion", s_names[4], sourceSpan: domainSpans[4], ast: AstNames.On && domainSpans[4] is null ? new(null, "confusion") : null);
            // What each domain says: its name, its way of working and its items, in one block.
            var blocks = new (Vector2 Min, Vector2 Max)[5];
            for (int i = 0; i < 5; i++) {
                Vector2 p = points[i];
                int labels = chart.Labels.Count;
                Put(s_names[i], domainFont, p.X, p.Y - ((showDescriptions ? i == 4 ? 10 : 30 : 0) * s), LabelDecoration.Bold, labelInk);
                if (descriptions is not null && i != 4)
                    chart.Block(descriptions[i]!, p.X, p.Y - (16.8f * s), GeometryAnchor.Middle, ink, LabelDecoration.Italic, descriptions[i]!.Font.LineHeight);
                else if (showDescriptions && i != 4)
                    Put(s_ways[i], subtitleFont, p.X, p.Y - (10 * s), LabelDecoration.Italic);
                if (showDescriptions && (descriptions is null || i == 4))
                    Put(s_practices[i], subtitleFont, p.X, p.Y + ((i == 4 ? 8 : 5) * s), LabelDecoration.Italic);
                (Vector2 low, Vector2 high) = (p, p);
                for (; labels < chart.Labels.Count; labels++) {
                    GeometryLabel said = chart.Labels[labels];
                    low = Vector2.Min(low, new(said.Left, said.Y - (said.LineHeight / 2)));
                    high = Vector2.Max(high, new(said.Left + said.Width, said.Y + (said.LineHeight / 2)));
                }
                blocks[i] = (low, high);
            }
            for (int moveIndex = 0; moveIndex < moves.Count; moveIndex++) {
                (int from, int to, PixelText? label, string? retained, SourceSpan sourceSpan, Vector2 _) = moves[moveIndex];
                if (label is null)
                    continue;
                Vector2 a = points[from], b = points[to], delta = b - a;
                Vector2 control = ((a + b) / 2) + (new Vector2(-delta.Y, delta.X) * 0.15f);
                Vector2 at = control - new Vector2(0, 10 * s);
                if (fitting) {
                    label = chart.WrapBounded(retained, subtitleFont, MathF.Max(1, width * 0.4f));
                    at = ClearCaption(at, label.Size);
                    chart.Block(label, at.X, at.Y - (label.Size.Y / 2), GeometryAnchor.Middle, ink, lineHeight: label.Font.LineHeight);
                }
                else if (label.IsStyled || !retained.Contains('\n')) {
                    Put(label.IsStyled ? retained : label.Whole, subtitleFont, at.X, at.Y, LabelDecoration.None);
                }
                else {
                    // A label of several lines grows up from its place.
                    label = chart.Wrap(retained, subtitleFont, float.PositiveInfinity);
                    at.Y -= label.Size.Y - label.Font.LineHeight;
                    chart.Block(label, at.X, at.Y - (label.Font.LineHeight / 2), GeometryAnchor.Middle, ink, lineHeight: label.Font.LineHeight);
                }
                moves[moveIndex] = (from, to, label, retained, sourceSpan, at);
            }
            Vector2 boundaryMin = new(padding, originTop), boundaryMax = boundaryMin + new Vector2(width, height);
            float amplitude = boundaries.Amplitude ?? (8 * s);
            double seed = boundaries.Seed ?? 0;
            PixelLabelObstacles.StrokeBezier(chart.Scene, BoundaryCurve(true, boundaryMin, boundaryMax, center, amplitude, seed), chart.Labels, 10 * s, boundary, paint.BoundaryWidth * s, -1, out _, out _, (6 * s, 3 * s));
            PixelLabelObstacles.StrokeBezier(chart.Scene, BoundaryCurve(false, boundaryMin, boundaryMax, center, amplitude, seed), chart.Labels, 10 * s, boundary, paint.BoundaryWidth * s, -1, out _, out _, (6 * s, 3 * s));
            PixelLabelObstacles.StrokeBezier(chart.Scene,
                [center, center + new Vector2(24 * s, lower * 0.2f), center + new Vector2(-36 * s, lower * 0.55f), center + new Vector2(12 * s, lower * 0.75f),
                center + new Vector2(-24 * s, lower * 0.85f), center + new Vector2(7.2f * s, lower * 0.95f), center + new Vector2(0, lower)],
                chart.Labels, 6 * s, paint.Cliff, paint.CliffWidth * s, -1, out _, out _);
            chart.Scene.FillEllipse(center, radii, new RgbaColor(fills[4], 128));
            chart.Scene.StrokeEllipse(center, radii, boundary, 1.5f * s, (4 * s, 2 * s));
            Buffer128<Vector2> ellipseBuffer = default;
            Span<Vector2> ellipse = ellipseBuffer;
            ellipse = ellipse[..PixelPainter.Arc(ellipse, center.X, center.Y, radii.X, radii.Y, 0, Math.Tau, false)];
            chart.Scene.Area(confusion, ellipse.ToArray());

            for (int i = 0; i < 5; i++) {
                Vector2 p = points[i];
                float y = p.Y + ItemOffset(i);
                foreach (Item text in texts[i]) {
                    float badgeWidth = text.Size.X + (20 * s), badgeHeight = MathF.Max(26 * s, text.Size.Y + (12 * s));
                    float left = p.X - (badgeWidth / 2);
                    chart.Fill(left, y, badgeWidth, badgeHeight, fills[i], 242, 4 * s);
                    chart.Outline(left, y, badgeWidth, badgeHeight, boundary, s, 4 * s);
                    float lineY = y + ((badgeHeight - text.Size.Y) / 2) + (itemLine / 2);
                    if (text.Text.IsStyled) {
                        chart.Block(text.Text, p.X, lineY - (itemLine / 2), GeometryAnchor.Middle, ink);
                    }
                    else {
                        foreach ((string line, float lineWidth) in text.Lines) {
                            chart.Put(line, itemFont, p.X - (lineWidth / 2), lineY, lineWidth, ink, lineHeight: canvas.HasValue || fitting ? itemLine : null);
                            lineY += itemLine;
                        }
                    }
                    bool overflow = i == 4 && overflowItems is not null && ReferenceEquals(text.Text, texts[4][^1].Text);
                    string retained = overflow ? text.Whole + "\n" + overflowItems : text.Whole;
                    chart.Scene.Area(chart.Scene.Part(ScenePartKind.Node, string.Empty, retained, sourceSpan: text.Span,
                        ast: !overflow && AstNames.Written(text.Span) is { } written ? new(s_itemPrefixes[i], written) : AstName.None),
                        new(left, y), new(left + badgeWidth, y + badgeHeight));
                    blocks[i] = (Vector2.Min(blocks[i].Min, new(left, y)), Vector2.Max(blocks[i].Max, new(left + badgeWidth, y + badgeHeight)));
                    y += badgeHeight + (4 * s);
                }
            }
            foreach ((int from, int to, PixelText? label, string text, SourceSpan sourceSpan, Vector2 labelAt) in moves) {
                Vector2 a = points[from], b = points[to], delta = b - a;
                Vector2 control = ((a + b) / 2) + (new Vector2(-delta.Y, delta.X) * 0.15f);
                Vector2 c1 = a + ((control - a) * (2f / 3)), c2 = b + ((control - b) * (2f / 3));
                Span<Vector2> curve = [a, c1, c2, b];
                BetweenBlocks(curve, blocks[from], blocks[to], 7 * s, paint.ArrowWidth * 12 * s);
                int part = chart.Scene.Part(ScenePartKind.Edge, string.Empty, text, from, to, true, sourceSpan: sourceSpan);
                if (PixelLabelObstacles.StrokeBezier(chart.Scene, curve, chart.Labels, 7 * s, paint.Arrow, paint.ArrowWidth * s, part, out Vector2 tip, out Vector2 back)) {
                    Vector2 side = new(-back.Y, back.X);
                    float head = paint.ArrowWidth * 3 * s;
                    chart.Scene.FillPolygon([tip, tip + (back * 2 * head) + (side * head), tip + (back * 2 * head) - (side * head)], paint.Arrow);
                }
                if (label is not null) {
                    Vector2 half = fitting || text.Contains('\n') ? label.Size / 2 : new(chart.Width(label.IsStyled ? text : label.Whole, subtitleFont) / 2, subtitleFont.Size / 2);
                    chart.Scene.Area(part, labelAt - half, labelAt + half);
                }
            }
            // The cliff's 4 px stroke ends on the canvas's bottom edge.
            chart.Finish(width + (padding * 2), height + (padding * 2) + titleRoom + (canvas.HasValue ? MathF.Max(0, (2 * s) - padding) : 0));
            return chart.Size;

            Vector2 ClearCaption(Vector2 preferred, Vector2 extent) {
                Vector2 half = (extent / 2) + new Vector2(3 * s, 2 * s), best = preferred;
                int bestScore = int.MaxValue;
                for (int candidate = 0; candidate <= 64; candidate++) {
                    float distance = (candidate + 3) / 4 * 16 * s;
                    Vector2 offset = candidate == 0 ? default : ((candidate - 1) % 4) switch {
                        0 => new(0, -distance),
                        1 => new(0, distance),
                        2 => new(-distance, 0),
                        _ => new(distance, 0),
                    };
                    var at = Vector2.Clamp(preferred + offset, new(padding + half.X, originTop + half.Y),
                        Vector2.Max(new(padding + half.X, originTop + half.Y), new(padding + width - half.X, originTop + height - half.Y)));
                    Vector2 min = at - half, max = at + half;
                    int score = OnEllipse(at - center, half, radii) ? 1 : 0;
                    for (int i = 0; i < chart.Labels.Count; i++) {
                        GeometryLabel old = chart.Labels[i];
                        if (Overlaps(min, max, old.Left, old.Y - (old.LineHeight / 2), old.Left + old.Width, old.Y + (old.LineHeight / 2)))
                            score++;
                    }
                    for (int i = 0; i < texts.Length; i++) {
                        float y = points[i].Y + ItemOffset(i);
                        foreach (Item item in texts[i]) {
                            float boxWidth = item.Size.X + (20 * s), boxHeight = MathF.Max(26 * s, item.Size.Y + (12 * s));
                            if (Overlaps(min, max, points[i].X - (boxWidth / 2), y, points[i].X + (boxWidth / 2), y + boxHeight))
                                score++;
                            y += boxHeight + (4 * s);
                        }
                    }
                    if (score == 0)
                        return at;
                    if (score < bestScore)
                        (best, bestScore) = (at, score);
                }
                return best;
            }

            // Whether an ellipse round the origin runs through a box: the box's nearest point is in it and its farthest corner is not.
            static bool OnEllipse(Vector2 at, Vector2 half, Vector2 radii) {
                return (Vector2.Max(Vector2.Abs(at) - half, Vector2.Zero) / radii).LengthSquared() < 1 && ((Vector2.Abs(at) + half) / radii).LengthSquared() > 1;
            }

            static bool Overlaps(Vector2 min, Vector2 max, float left, float top, float right, float bottom) {
                return min.X < right && max.X > left && min.Y < bottom && max.Y > top;
            }

            void Put(string text, LabelFont font, float x, float y, LabelDecoration decoration, int? color = null) {
                float measured = chart.Width(text, font);
                chart.Put(text, font, x - (measured / 2), y, measured, color ?? ink, decoration,
                    lineHeight: null);
            }
        }

        // In a string a backslash escapes any character, and \n is a line feed, as Mermaid 13's shared `stringValue` reads it.
        bool Text(ReadOnlySpan<char> written, TextForm form, out string text) {
            text = LabelMarkup.Decode(document, chart, form == TextForm.Plain ? written : MermaidText.UnescapeLangium(written, stackalloc char[128], lineFeeds: true), markdown: (form & TextForm.Markdown) != 0, quoted: form != TextForm.Plain);
            return ValidDiagramLabel(text, literal: true);
        }
    }

    /// <summary>
    /// Takes off a transition's ends what lies in the blocks of the domains it joins, so it starts and ends beside them and not in a gap
    /// between their words. One with less than <paramref name="least"/> left between the two stays whole.
    /// </summary>
    private static void BetweenBlocks(Span<Vector2> curve, (Vector2 Min, Vector2 Max) from, (Vector2 Min, Vector2 Max) to, float gap, float least) {
        const int steps = 64;
        ReadOnlySpan<Vector2> whole = [curve[0], curve[1], curve[2], curve[3]];
        float start = Leaves(whole, from, gap, 0, 1f / steps), end = Leaves(whole, to, gap, 1, -1f / steps);
        if (start >= end || Vector2.Distance(At(whole, start), At(whole, end)) < least)
            return;
        // The part from start to end, by its tangents at both.
        Vector2 a = At(whole, start), b = At(whole, end);
        float third = (end - start) / 3;
        (curve[0], curve[1], curve[2], curve[3]) = (a, a + (Slope(whole, start) * third), b - (Slope(whole, end) * third), b);

        // Where the curve, followed from one end, is first out of a block with the gap round it.
        static float Leaves(ReadOnlySpan<Vector2> curve, (Vector2 Min, Vector2 Max) block, float gap, float at, float step) {
            (Vector2 min, Vector2 max) = (block.Min - new Vector2(gap), block.Max + new Vector2(gap));
            for (int i = 0; i < steps && Inside(At(curve, at)); i++)
                at += step;
            if (at is 0 or 1)
                return at;
            float inside = at - step;
            for (int i = 0; i < 12; i++) {
                float middle = (inside + at) / 2;
                if (Inside(At(curve, middle)))
                    inside = middle;
                else
                    at = middle;
            }
            return at;

            bool Inside(Vector2 point) {
                return point.X >= min.X && point.X <= max.X && point.Y >= min.Y && point.Y <= max.Y;
            }
        }

        static Vector2 At(ReadOnlySpan<Vector2> c, float t) {
            float u = 1 - t;
            return (c[0] * (u * u * u)) + (c[1] * (3 * u * u * t)) + (c[2] * (3 * u * t * t)) + (c[3] * (t * t * t));
        }

        static Vector2 Slope(ReadOnlySpan<Vector2> c, float t) {
            float u = 1 - t;
            return ((c[1] - c[0]) * (3 * u * u)) + ((c[2] - c[1]) * (6 * u * t)) + ((c[3] - c[2]) * (3 * t * t));
        }
    }

    private static Vector2[] BoundaryCurve(bool vertical, Vector2 min, Vector2 max, Vector2 center, float amplitude, double seed) {
        const int segments = 7;
        float length = vertical ? max.Y - min.Y : max.X - min.X;
        double start = seed + (vertical ? 0 : 100);
        Buffer16<Vector2> buffer = default;
        Span<Vector2> points = buffer;
        for (int i = 0; i <= segments; i++) {
            float jitter = ((Random(start + (i * (vertical ? 17 : 23))) * 2) - 1) * amplitude;
            float along = (vertical ? min.Y : min.X) + (length * i / segments);
            points[i] = vertical ? new(center.X + jitter, along) : new(along, center.Y + jitter);
        }
        var curve = new Vector2[(segments * 3) + 1];
        curve[0] = points[0];
        for (int i = 0; i < segments; i++) {
            Vector2 a = points[i], b = points[i + 1];
            float offset = amplitude * 1.5f * (i % 2 == 0 ? 1 : -1) *
                Random(start + (i * (vertical ? 31 : 37)) + (vertical ? 7 : 11));
            Vector2 middle = (a + b) / 2;
            curve[(i * 3) + 1] = vertical ? new(a.X + offset, middle.Y) : new(middle.X, a.Y + offset);
            curve[(i * 3) + 2] = vertical ? new(b.X - offset, middle.Y) : new(middle.X, b.Y - offset);
            curve[(i * 3) + 3] = b;
        }
        // Keep even the control hull inside a small requested framework.
        for (int i = 0; i < curve.Length; i++)
            curve[i] = Vector2.Clamp(curve[i], min, max);
        return curve;

        static float Random(double seed) {
            unchecked {
                // JavaScript truncates and wraps after adding the hash constant. Retain the
                // fractional seed until here, including negative fractions and large finite values.
                uint t = (uint)(long)(Math.Truncate(seed + 0x6d2b79f5) % 4294967296d);
                t = (t ^ (t >> 15)) * (t | 1);
                t ^= t + ((t ^ (t >> 7)) * (t | 61));
                return (t ^ (t >> 14)) / 4294967296f;
            }
        }
    }

    private static bool Fail(MermaidDocument document, SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        document.Error(span, code, cap);
        return false;
    }
}
