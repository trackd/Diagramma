using System.Numerics;
using PaintRole = Diagramma.Mermaid.Diagrams.ZenUml.ZenUmlThemeColors.Role;

namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>The rows and frames as Mermaid 13 draws them (diagram-zenuml/src/render), where the layout has put them.</summary>
internal sealed partial class ZenUmlPixelLayout {
    /// <summary>13.0.0's dashes of results and creations.</summary>
    private static readonly (float, float) s_dash = (6, 4);
    /// <summary>13.0.0's dashes of a group's outline.</summary>
    private static readonly (float, float) s_group = (4, 3);
    /// <summary>A head's length and half its width.</summary>
    private const float HeadLength = 5.15f, HeadHalf = 3.25f;
    /// <summary>The height of a number's badge, and its room left and right of the number.</summary>
    private const float BadgeHeight = 16, BadgePad = 4;

    private int FragmentBorder => Paint(PaintRole.FragmentBorder, _roles.FragmentBorder.GetValueOrDefault());
    private int FragmentText => Paint(PaintRole.FragmentText, _roles.FragmentText.GetValueOrDefault());
    private int MessageInk => Paint(PaintRole.MessageText, _roles.MessageText.GetValueOrDefault());

    /// <summary>Draws an occurrence on the callee of each call, down to its end; one in another stands 7 px to its right.</summary>
    private void DrawActivations() {
        int fill = Paint(PaintRole.ActivationFill, _roles.ActivationFill.GetValueOrDefault()), border = Paint(PaintRole.ActivationBorder, _roles.ActivationBorder.GetValueOrDefault());
        foreach (Item item in _items) {
            if (item.Kind == ItemKind.Message && item.MessageKind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Create) {
                float left = _columns[item.To].X + ((item.ToDepth - 1) * OccurrenceHalf), height = item.Bottom - item.Top;
                _chart.Fill(left + 0.5f, item.Top + 0.5f, OccurrenceWidth - 1, height - 1, fill, radius: 1.5f);
                _chart.Outline(left + 0.5f, item.Top + 0.5f, OccurrenceWidth - 1, height - 1, border, PixelScene.LinePixel, 1.5f);
            }
        }
    }

    private void Message(Item item) {
        int part = _chart.Scene.Part(ScenePartKind.Edge, string.Empty, item.Label, _columns[item.From].Part, _columns[item.To].Part, true, _document.Row(item.Row).Span,
            // An assigned call's result has the id of the call.
            ast: item.Result && AstNames.Told((this, item.Row)) is int call ? AstName.SameAs(call) : null);
        if (AstNames.On && !item.Result)
            AstNames.Tell((this, item.Row), part);
        PixelText text = item.Text!;
        bool create = item.MessageKind == ZenUmlStatementKind.Create, dashed = create || item.MessageKind == ZenUmlStatementKind.Return;
        bool open = item.MessageKind != ZenUmlStatementKind.Sync;
        StrokePattern? dash = dashed ? s_dash : null;
        float left, top, baseline;
        if (item.From == item.To) {
            float at = End(item.From, item.FromDepth);
            if (item.MessageKind == ZenUmlStatementKind.Return) {
                baseline = item.Line;
                left = at + 20;
                ReturnMark(new(at + 4, item.Line - 11));
                _chart.Scene.Area(part, new(at + 4, item.Line - 11), new(at + 16, item.Line + 1));
            }
            else {
                baseline = item.Line - (open && !create ? 7 : 4);
                left = at + 5;
                float tip = at + (open && !create ? 0.5f : OccurrenceHalf + 0.5f), end = item.Line + 13;
                Buffer16<Vector2> buffer = default;
                Span<Vector2> loop = buffer[..6];
                (loop[0], loop[1], loop[2]) = (new(at, item.Line), new(at + 26, item.Line), new(at + 28, item.Line + 2));
                (loop[3], loop[4], loop[5]) = (new(at + 28, end - 2), new(at + 26, end), new(tip, end));
                int line = ArrowInk(at, at + 28, out int edge);
                if (edge >= 0)
                    _chart.Scene.StrokePolyline(loop, edge, PixelScene.LinePixel * 3, false);
                _chart.Scene.StrokePolyline(loop, line, PixelScene.LinePixel, false);
                Head(loop[5], 1, open);
                _chart.Scene.Line(part, loop.ToArray());
            }
            if (text.Size.X > 0) {
                Clear(left, baseline - text.Font.Ascent - ((text.Lines.Count - 1) * text.Font.LineHeight), text.Size.X,
                    MathF.Min(baseline - text.Font.Ascent + text.Font.LineHeight, item.MessageKind == ZenUmlStatementKind.Return ? float.MaxValue : item.Line - 0.5f));
            }

            top = DrawOn(text, left, baseline, InkOn(MessageInk, left - 2, left + text.Size.X + 2));
        }
        else {
            MessageEnds(item, out float from, out float to);
            float back = MathF.Sign(from - to);
            baseline = item.Line - (create ? 3 : LabelRise);
            int line = ArrowInk(MathF.Min(from, to), MathF.Max(from, to), out int edge);
            if (edge >= 0)
                _chart.Scene.StrokeLine(new(from, item.Line), new(to, item.Line), edge, PixelScene.LinePixel * 3, dash);
            _chart.Scene.StrokeLine(new(from, item.Line), new(to, item.Line), line, PixelScene.LinePixel, dash);
            Head(new(to, item.Line), back, open);
            _chart.Scene.Line(part, new(from, item.Line), new(to, item.Line));
            float middle = LabelMiddle(item, from, to);
            left = middle - (text.Size.X / 2);
            // The lifelines and occurrences that the text crosses stop short of it.
            if (text.Size.X > 0)
                Clear(left, baseline - text.Font.Ascent - ((text.Lines.Count - 1) * text.Font.LineHeight), text.Size.X, item.Line - 0.5f);
            top = DrawOn(text, middle, baseline, InkOn(MessageInk, left - 2, left + text.Size.X + 2), GeometryAnchor.Middle);
        }
        if (item.NumberText is { } number) {
            float right = NumberRight(item);
            if (create) { // 13.0.0 leaves the number of a creation bare
                DrawOn(number, right, baseline, InkOn(SequenceColor, right - number.Size.X, right), GeometryAnchor.End);
            }
            else {
                if (item.From == item.To && item.MessageKind == ZenUmlStatementKind.Async)
                    baseline -= 2;
                float badge = right - number.Size.X - (BadgePad * 2);
                // At a narrow host's width the number reaches the side of a frame round it, which stops short of it too.
                foreach (FrameItem frame in _open) {
                    if (frame.Left > badge - 1 && frame.Left < right)
                        _chart.Fill(frame.Left, baseline - 13 - Overflow(number), 1, BadgeHeight + Overflow(number), Under(badge, right));
                }

                Badge(badge, baseline - 13, number);
                DrawOn(number, right - BadgePad, baseline - 1, InkOn(SequenceColor, badge, right), GeometryAnchor.End);
            }
        }
        if (text.Size.X > 0)
            _chart.Scene.Area(part, new(left, top), new(left + text.Size.X, top + text.Size.Y));
    }

    private void Clear(float left, float top, float width, float bottom) =>
        _chart.Fill(left - 2, top, width + 4, bottom - top, Under(left - 2, left + width + 2), radius: 2);

    /// <summary>The faint box behind a number whose last line's box would start at <paramref name="top"/>.</summary>
    private void Badge(float left, float top, PixelText number) =>
        _chart.Fill(left, top - Overflow(number), number.Size.X + (BadgePad * 2), BadgeHeight + Overflow(number), SequenceColor, NumberBadgeAlpha, 2);

    /// <summary>A head whose tip is at <paramref name="tip"/>, its foot on the side of <paramref name="back"/>.</summary>
    private void Head(Vector2 tip, float back, bool open) {
        Buffer16<Vector2> buffer = default;
        Span<Vector2> points = buffer[..3];
        (points[0], points[1], points[2]) = (new(tip.X + (back * HeadLength), tip.Y - HeadHalf), tip, new(tip.X + (back * HeadLength), tip.Y + HeadHalf));
        int line = ArrowInk(MathF.Min(points[0].X, tip.X), MathF.Max(points[0].X, tip.X), out int edge);
        if (edge >= 0)
            _chart.Scene.StrokePolyline(points, edge, PixelScene.LinePixel * 3, false);
        if (open) {
            _chart.Scene.StrokePolyline(points, line, PixelScene.LinePixel, false);
            _chart.Scene.RoundLast();
        }
        else {
            _chart.Scene.FillPolygon(points, line);
            _chart.Scene.StrokePolygon(points, line, PixelScene.LinePixel);
        }
    }

    /// <summary>The 12 px mark, an arrow back in a circle, that stands for the line of a participant's return to itself.</summary>
    private void ReturnMark(Vector2 at) {
        int line = InkOn(_line, at.X, at.X + 12);
        _chart.Scene.StrokeEllipse(at + new Vector2(6), new(5.5f), line, PixelScene.LinePixel);
        Buffer16<Vector2> buffer = default;
        Span<Vector2> points = buffer[..4];
        (points[0], points[1], points[2], points[3]) = (at + new Vector2(5, 8.5f), at + new Vector2(8.5f, 8.5f), at + new Vector2(8.5f, 5), at + new Vector2(3, 5));
        _chart.Scene.StrokePolyline(points, line, PixelScene.LinePixel, false);
        (points[0], points[1], points[2]) = (at + new Vector2(5, 3), at + new Vector2(3, 5), at + new Vector2(5, 7));
        _chart.Scene.StrokePolyline(points[..3], line, PixelScene.LinePixel, false);
    }

    /// <summary>A part named by its kind and its place among those of the kind.</summary>
    private static AstName? Nth(string prefix, string kind = "", string suffix = "") => AstNames.On ? new(prefix, kind, suffix, AstName.Counted) : null;

    private void Frame(FrameItem item) {
        // Mermaid 13 leaves a fragment's body unfilled (render/render.ts fragment frame, fill none).
        _chart.Outline(item.Left + 0.5f, item.Y + 0.5f, item.Right - item.Left - 1, item.Bottom - item.Y - 1, FragmentBorder, PixelScene.LinePixel, 3.5f);
        if (item.Rules is { } rules) {
            float left = _columns[item.LeftColumn < _columns.Count ? item.LeftColumn : 0].X + 1;
            foreach (float y in rules)
                _chart.Scene.StrokeLine(new(left, y), new(item.Right - 0.5f, y), FragmentBorder, PixelScene.LinePixel);
        }
        int part = _chart.Scene.Part(ScenePartKind.Group, string.Empty, item.Label, sourceSpan: _document.Row(item.Row).Span, ast: Nth("f:", AstNames.On ? item.Fragment.ToString().ToLowerInvariant() : string.Empty, "#"));
        _chart.Scene.Area(part, new(item.Left, item.Y), new(item.Right, item.Bottom));
    }

    private void FrameCaption(FrameItem item) {
        Tab(item, item.Left + 1, item.Tab, item.TabWidth, item.TabHeight, (int)item.Fragment);
        Guard(item, item.Left + 5, item.Tab + item.TabHeight + 19);
    }

    /// <summary>
    /// The tab at a frame's top left: its number, icon and word, the lower right corner cut (render/fragment-header.ts).
    /// It is painted after lifelines and occurrences, so they cannot run through it.
    /// </summary>
    private void Tab(Item item, float left, float top, float width, float height, int icon) {
        float right = left + width, bottom = top + height, inset = NumberInset(item);
        _chart.Scene.FillPolygon([new(left, top), new(right, top), new(right, bottom - TabCut), new(right - TabCut, bottom), new(left, bottom)],
            Paint(PaintRole.FragmentFill, _roles.FragmentFill.GetValueOrDefault()));
        _chart.Scene.StrokePolyline([new(right - 0.5f, top), new(right - 0.5f, bottom - TabCut - 0.5f), new(right - TabCut - 0.5f, bottom - 0.5f), new(left, bottom - 0.5f)],
            FragmentBorder, PixelScene.LinePixel, false);
        if (item.NumberText is { } number) {
            Badge(left + 4, top + 4 + Overflow(number), number);
            Draw(number, left + 8, top + 11.5f - (number.Font.LineHeight / 2), FragmentText);
        }
        FragmentIcon((ZenUmlFragmentKind)icon, new(left + 4 + inset, top), FragmentText);
        PixelText word = item.Heading!;
        Draw(word, left + 26 + inset, top + 10.5f - (word.Font.LineHeight / 2), FragmentText);
    }

    /// <summary>A condition behind its keyword, its first line on <paramref name="baseline"/>.</summary>
    private void Guard(GuardItem item, float left, float baseline) {
        if (!item.Section && GuardWidth(item) is > 0 and var width)
            Clear(left, baseline - _options.Font.Ascent, width, baseline - _options.Font.Ascent + MathF.Max(_options.Font.LineHeight, item.Text?.Size.Y ?? 0));
        if (item.Guard is { } keyword)
            DrawOn(keyword, left, baseline, item.Section ? MessageInk : SequenceColor);
        if (item.Text is { } text)
            Draw(text, left + TextLeft(item), baseline - text.Font.Ascent, MessageInk);
    }

    private void Branch(GuardItem item) {
        var frame = (FrameItem)_items[item.Match];
        _chart.Scene.StrokeLine(new(frame.Left + 1, item.Y + 0.5f), new(frame.Right - 0.5f, item.Y + 0.5f), FragmentBorder, PixelScene.LinePixel);
        if (item.Section) // a catch or finally stands in a box of the drawing's ground
            _chart.Fill(frame.Left + 1, item.Y + 1, GuardWidth(item) + 8, 20 + Overflow(item.Text), _background);
        Guard(item, frame.Left + 5, item.Y + (item.Section ? 16 : 20));
    }

    private void Reference(Item item) {
        (float left, float right) = ReferenceBounds(item);
        PixelText text = item.Text!;
        _chart.Fill(left + 0.5f, item.Y + 0.5f, right - left - 1, item.Bottom - item.Y - 1, _background, radius: 3.5f);
        _chart.Outline(left + 0.5f, item.Y + 0.5f, right - left - 1, item.Bottom - item.Y - 1, FragmentBorder, PixelScene.LinePixel, 3.5f);
        Tab(item, left + 1, item.Y + 1, TabWidth(item), FragmentTab, 0);
        Draw(text, (left + right) / 2, item.Y + 38.5f - (text.Font.LineHeight / 2), FragmentText, GeometryAnchor.Middle);
        int part = _chart.Scene.Part(ScenePartKind.Group, string.Empty, item.Label, sourceSpan: _document.Row(item.Row).Span, ast: Nth("ref:"));
        _chart.Scene.Area(part, new(left, item.Y), new(right, item.Bottom));
    }

    /// <summary>A divider: its name in a box on a line across all columns.</summary>
    private void Divider(Item item) {
        PixelText text = item.Text!;
        float middle = _left + (_slotsRight / 2), width = DividerWidth(item), left = middle - (width / 2), top = (item.Line * 2) - item.Bottom;
        int border = Paint(PaintRole.DividerBorder, _roles.DividerBorder.GetValueOrDefault());
        if (left > _left) {
            _chart.Scene.StrokeLine(new(_left, item.Line), new(left, item.Line), border, PixelScene.LinePixel);
            _chart.Scene.StrokeLine(new(left + width, item.Line), new(_left + _slotsRight, item.Line), border, PixelScene.LinePixel);
        }
        _chart.Fill(left + 0.5f, top + 0.5f, width - 1, item.Bottom - top - 1, Paint(PaintRole.DividerFill, _roles.DividerFill.GetValueOrDefault()), radius: 4);
        _chart.Outline(left + 0.5f, top + 0.5f, width - 1, item.Bottom - top - 1, border, PixelScene.LinePixel, 4);
        Draw(text, middle, item.Line - (text.Size.Y / 2), Paint(PaintRole.DividerText, _roles.DividerText.GetValueOrDefault()), GeometryAnchor.Middle);
        int part = _chart.Scene.Part(ScenePartKind.Group, string.Empty, item.Label, sourceSpan: _document.Row(item.Row).Span, ast: Nth("div:"));
        _chart.Scene.Area(part, new(left, top), new(left + width, item.Bottom));
    }

    /// <summary>A comment: its text alone, in zenumlCommentColor (textColor), on lines of 20 px (diagram-zenuml/src/render/render.ts:205-250).</summary>
    private void Comment(Item item) {
        float left = CommentLeft(item);
        if (item.Text!.Size.X > 0)
            Clear(left + 2, item.Y, item.Text.Size.X - 2, item.Y + CommentHeight(item)); // not the occurrence it stands beside
        _chart.Block(item.Text!, left, item.Y, GeometryAnchor.Start, InkOn(Paint(PaintRole.Comment, _roles.Comment.GetValueOrDefault()), left, left + item.Text.Size.X + 2), lineHeight: CommentLineHeight, leftAligned: true);
        int subject = _columns[item.To].Row == -2 ? -1 : _columns[item.To].Part;
        int part = _chart.Scene.Part(ScenePartKind.Note, string.Empty, item.Label, from: subject,
            sourceSpan: Statement(item.Row).CommentSource);
        _chart.Scene.Area(part, new(left, item.Y), new(left + item.Text!.Size.X, item.Y + CommentHeight(item)));
    }

    /// <summary>
    /// Mermaid 13's fragment icons (render/icons/fragment.ts, from ZenUML Core, MIT) in a box 20 px wide and 24 high; its lines of
    /// 1.5 in a 24 px square are 1.25 px there. <see cref="ZenUmlFragmentKind.None"/> is a reference's.
    /// </summary>
    private void FragmentIcon(ZenUmlFragmentKind kind, Vector2 origin, int color) {
        const float scale = 20 / 24f, line = 1.25f * PixelScene.LinePixel;
        PixelSceneBuilder scene = _chart.Scene;
        switch (kind) {
            case ZenUmlFragmentKind.None:
                scene.StrokePolyline([At(10, 6), At(18, 6), At(19.4f, 6.6f), At(20, 8), At(20, 16), At(19.4f, 17.4f), At(18, 18), At(10, 18)], color, line, false);
                scene.RoundLast();
                scene.StrokePolyline([At(10, 6), At(6, 12), At(10, 18)], color, line, false);
                scene.RoundLast();
                break;
            case ZenUmlFragmentKind.Alt:
                scene.StrokePolygon([At(12, 8), At(20, 12), At(12, 16), At(4, 12)], color, line);
                scene.RoundLast();
                break;
            case ZenUmlFragmentKind.Opt:
                scene.StrokeEllipse(At(12, 12), new(7 * scale), color, line, (3 * scale, 2 * scale));
                break;
            case ZenUmlFragmentKind.Par:
                scene.StrokeLine(At(5, 10), At(19, 10), color, line);
                scene.StrokeLine(At(5, 14), At(19, 14), color, line);
                break;
            case ZenUmlFragmentKind.Critical:
                scene.StrokePolygon([At(12, 5), At(19, 12), At(12, 19), At(5, 12)], color, line);
                scene.RoundLast();
                scene.StrokeLine(At(12, 9), At(12, 13), color, line);
                scene.StrokeLine(At(12, 15), At(12, 15.6f), color, line);
                break;
            case ZenUmlFragmentKind.Loop:
                Outline(LoopIcon);
                break;
            case ZenUmlFragmentKind.Try:
                Outline(TryIcon);
                Bar(8.68f, 8.32f, 15.53f, 9.63f);
                Bar(9.47f, 10.42f, 15.53f, 11.74f);
                Bar(8.68f, 12.53f, 15.53f, 13.84f);
                break;
            default: // a section: a box between two dotted lines, drawn in a square of 15
                const float unit = 20 / 15f;
                scene.StrokeRectangle(origin + (new Vector2(1.5f, 6) * unit), origin + (new Vector2(13.5f, 12) * unit), 0.5f * unit, color, unit * PixelScene.LinePixel);
                for (int i = 0; i < 7; i++) {
                    scene.FillEllipse(origin + (new Vector2(1.5f + (i * 2), 3) * unit), new(0.5f * unit), color);
                    scene.FillEllipse(origin + (new Vector2(1.5f + (i * 2), 15) * unit), new(0.5f * unit), color);
                }
                break;
        }

        Vector2 At(float x, float y) {
            return origin + new Vector2(x * scale, (y * scale) + 2);
        }

        void Bar(float left, float top, float right, float bottom) {
            scene.FillRectangle(origin + new Vector2(left, top), origin + new Vector2(right, bottom), 0, color);
        }

        void Outline(ReadOnlySpan<short> hundredths) {
            Buffer128<Vector2> buffer = default;
            Span<Vector2> points = buffer[..(hundredths.Length / 2)];
            for (int i = 0; i < points.Length; i++)
                points[i] = origin + (new Vector2(hundredths[i * 2], hundredths[(i * 2) + 1]) / 100);
            scene.FillPolygon(points, color);
        }
    }

    /// <summary>The outlines of the loop and try icons, flattened, in hundredths of a pixel.</summary>
    private static ReadOnlySpan<short> LoopIcon => [
        1875, 399, 125, 399, 62, 416, 17, 461, 0, 524, 0, 1649, 17, 1712, 62, 1757, 125, 1774, 437, 1774, 471, 1760, 493, 1733, 500, 1711, 493, 1690, 472,
        1662, 437, 1648, 201, 1648, 163, 1638, 136, 1611, 126, 1572, 126, 602, 136, 564, 163, 537, 201, 527, 1799, 525, 1838, 535, 1865, 562, 1875, 600, 1875,
        1572, 1865, 1611, 1838, 1638, 1799, 1648, 1012, 1648, 1160, 1513, 1174, 1493, 1177, 1471, 1166, 1450, 1156, 1435, 1134, 1423, 1111, 1423, 1090, 1435,
        836, 1666, 835, 1666, 835, 1667, 819, 1682, 811, 1692, 806, 1703, 805, 1714, 806, 1726, 811, 1736, 819, 1746, 835, 1762, 836, 1762, 1086, 1988, 1107,
        2000, 1131, 2000, 1152, 1988, 1162, 1972, 1173, 1952, 1170, 1929, 1156, 1909, 1006, 1774, 1875, 1774, 1938, 1757, 1983, 1712, 2000, 1649, 2000, 524,
        1983, 461, 1938, 416, 1875, 399,
    ];
    private static ReadOnlySpan<short> TryIcon => [
        684, 700, 711, 700, 711, 832, 684, 832, 633, 842, 591, 870, 563, 912, 553, 963, 553, 1332, 563, 1383, 591, 1425, 633, 1453, 684, 1463, 711, 1463, 711,
        1358, 888, 1529, 711, 1700, 711, 1595, 684, 1595, 582, 1574, 498, 1518, 442, 1434, 421, 1332, 421, 963, 442, 861, 498, 777, 582, 721, 684, 700,
    ];
}
