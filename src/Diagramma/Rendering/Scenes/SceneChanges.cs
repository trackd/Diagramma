using System.Numerics;
using Diagramma.Mermaid.Comparison;

namespace Diagramma.Rendering;

/// <summary>The outlines of a comparison: what changed in each part, for as long as the scene is there.</summary>
public sealed partial class PixelScene {
    private DiagramChangeKind?[]? _changes;

    /// <summary>Outlines the parts that changed, by the index of each; <see cref="MarkPart"/> marks over them.</summary>
    /// <param name="changes">What happened to each part.</param>
    /// <param name="over">Whether the outlines go over all of the drawing, for a type that draws one box with its texts after the other.</param>
    internal void MarkChanges(DiagramChangeKind?[] changes, bool over) {
        if (over)
            _marksAt = _count;
        (_changes, MarkedPart) = (changes, -2);
        MarkPart(-1);
        InkNotes();
    }

    private static int InkOf(DiagramChangeKind kind, bool dark) => kind switch {
        DiagramChangeKind.Added => dark ? 0x3fb950 : 0x1a7f37,
        DiagramChangeKind.Removed => dark ? 0xf85149 : 0xcf222e,
        _ => dark ? 0xd29922 : 0x9a6700,
    };

    /// <summary>Gives the members of classes and entities that changed the colour of their mark, which the layout has carried this far.</summary>
    private void InkNotes() {
        bool dark = Look is { DarkPage: true };
        foreach (ref GeometryLabel label in _labels.AsSpan(0, _labelCount)) {
            if (MemberNote.KindOf(label.Decoration) is { } kind)
                label = label with { Color = InkOf(kind, dark), Decoration = label.Decoration & ~MemberNote.Bits };
        }
    }

    private void OutlineChanges(DiagramChangeKind?[] changes) {
        bool dark = Look is { DarkPage: true };
        var gone = new StrokePattern(7, 4);
        var other = new StrokePattern(2, 3);
        LineEnds? ends = null;
        ReadOnlySpan<SceneArea> areas = PartAreas;
        for (int i = 0; i < areas.Length; i++) {
            ref readonly SceneArea area = ref areas[i];
            if ((uint)area.Part >= (uint)changes.Length || changes[area.Part] is not { } kind)
                continue;
            (int rgb, float width, StrokePattern? pattern) = kind switch {
                DiagramChangeKind.Added => (InkOf(kind, dark), 3f, default(StrokePattern?)),
                DiagramChangeKind.Removed => (InkOf(kind, dark), 2.4f, gone),
                _ => (InkOf(kind, dark), 2.8f, other),
            };
            // What is under a broken line would show in its gaps, so the page's colour goes under it.
            if (!area.Line) {
                Stroke(area, Backdrop, width + 1, null);
                Stroke(area, rgb, width, pattern);
                continue;
            }
            ReadOnlySpan<Vector2> line = area.Chain.IsEmpty ? area.Points : MarkedLine(area.Chain);
            if (line.Length < 2)
                continue;
            // Its markers are drawn again over it, and it stops in them: a thick line would show on both sides of a tip.
            ends ??= new LineEnds(this);
            ends.Clear();
            // A new line that is broken itself, as a reply is, stays so.
            if (kind == DiagramChangeKind.Added)
                pattern = ends.PatternOf(line[0], line[^1]);
            (float first, float last) = (ends.Find(area.Part, line[0], line[1], line[^1]), ends.Find(area.Part, line[^1], line[^2], line[0]));
            line = Shortened(Shortened(line, last), first);
            _partMarks!.StrokePolyline(line, new RgbaColor(Backdrop), width + 1, false);
            _partMarks.StrokePolyline(line, new RgbaColor(rgb), width, pattern is not null, pattern);
            ends.Draw(new(rgb), _partMarks);
        }

        void Stroke(in SceneArea area, int rgb, float width, StrokePattern? pattern) {
            var ink = new RgbaColor(rgb);
            if (area.Points is { } points) {
                _partMarks!.StrokePolygon(points, ink, width, pattern);
            }
            else if (_parts[area.Part].Kind != ScenePartKind.Edge) {
                // Around a line of text or a dot there is no room for more than a thin line.
                Vector2 size = area.Max - area.Min, room = new(size.Y >= 20 ? 0 : size.X > 20 ? 2 : -2);
                _partMarks!.StrokeRectangle(area.Min - room, area.Max + room, 0, ink, size.X < 20 && size.Y < 20 ? width - 1 : width, pattern);
            }
        }
    }

    /// <summary>The line without so much of its end, and the other way round, so that twice shortens both ends.</summary>
    private static Vector2[] Shortened(ReadOnlySpan<Vector2> line, float less) {
        int count = line.Length;
        Vector2 end = line[^1];
        while (count > 2 && Vector2.Distance(end, line[count - 2]) is var length && length <= less) {
            less -= length;
            end = line[--count - 1];
        }
        Vector2 before = line[count - 2];
        float left = Vector2.Distance(end, before);
        if (less > 0 && left > less)
            end = Between.Lerp(end, before, less / left);
        Vector2[] turned = line[..count].ToArray();
        turned[^1] = end;
        Array.Reverse(turned);
        return turned;
    }

    /// <summary>
    /// Finds the arrowhead, diamond, fork or other marker at the end of a line, and draws it again in another colour. Each type draws its own,
    /// so they are known by where they are: small, on the line's axis, near its end, and not in the box it goes to.
    /// </summary>
    private sealed class LineEnds {
        private const float Reach = 42, Aside = 6;
        private readonly PixelScene _scene;
        /// <summary>The small shapes, by the squares of <see cref="Reach"/> that their middles are in.</summary>
        private readonly Dictionary<(int, int), List<(int Command, Vector2 Middle)>> _small = [];
        /// <summary>The first area of each part, and behind each area the next of its part.</summary>
        private readonly int[] _first, _next;
        private readonly List<int> _found = [];
        /// <summary>The broken lines, by the squares that they start in.</summary>
        private Dictionary<(int, int), List<(int Command, Vector2 From, Vector2 To)>>? _broken;

        public LineEnds(PixelScene scene) {
            _scene = scene;
            for (int i = 0; i < scene._count; i++) {
                if (!TryMiddle(scene._commands[i], out Vector2 middle))
                    continue;
                (int, int) square = Square(middle);
                if (!_small.TryGetValue(square, out List<(int Command, Vector2 Middle)>? shapes))
                    _small[square] = shapes = [];
                shapes.Add((i, middle));
            }
            (_first, _next) = (new int[scene._parts.Length], new int[scene._areaCount]);
            _first.AsSpan().Fill(-1);
            for (int i = scene._areaCount - 1; i >= 0; i--) {
                int part = scene._areas[i].Part;
                if ((uint)part < (uint)_first.Length)
                    (_next[i], _first[part]) = (_first[part], i);
            }
        }

        private static (int, int) Square(Vector2 point) => ((int)MathF.Floor(point.X / Reach), (int)MathF.Floor(point.Y / Reach));

        private bool TryMiddle(in PixelCommand command, out Vector2 middle) {
            Vector2 min, max;
            switch (command.Kind) {
                case PixelCommandKind.FillEllipse or PixelCommandKind.StrokeEllipse:
                    (min, max) = (command.A - command.B, command.A + command.B);
                    break;
                case PixelCommandKind.StrokeLine:
                    (min, max) = (Vector2.Min(command.A, command.B), Vector2.Max(command.A, command.B));
                    break;
                case PixelCommandKind.FillPolygon or PixelCommandKind.StrokePolygon or PixelCommandKind.StrokePolyline or PixelCommandKind.StrokeBezier when command.Count > 0:
                    (min, max) = (new(float.PositiveInfinity), new(float.NegativeInfinity));
                    foreach (Vector2 point in _scene._points.AsSpan(command.First, command.Count))
                        (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
                    break;
                default:
                    middle = default;
                    return false;
            }
            middle = (min + max) / 2;
            return !command.Shadow && max.X - min.X <= 26 && max.Y - min.Y <= 26;
        }

        public void Clear() => _found.Clear();

        /// <summary>The dashes of the line drawn between two points, or null when it is solid.</summary>
        public StrokePattern? PatternOf(Vector2 from, Vector2 to) {
            if (_broken is null) {
                _broken = [];
                for (int i = 0; i < _scene._count; i++) {
                    PixelCommand command = _scene._commands[i];
                    if (!command.Dotted || command.Kind is not (PixelCommandKind.StrokeLine or PixelCommandKind.StrokePolyline or PixelCommandKind.StrokeBezier))
                        continue;
                    (Vector2 first, Vector2 last) = command.Kind == PixelCommandKind.StrokeLine ? (command.A, command.B)
                        : (_scene._points[command.First], _scene._points[command.First + command.Count - 1]);
                    if (!_broken.TryGetValue(Square(first), out List<(int Command, Vector2 From, Vector2 To)>? lines))
                        _broken[Square(first)] = lines = [];
                    lines.Add((i, first, last));
                }
            }
            for (int turn = 0; turn < 2 && _broken.Count > 0; turn++) {
                (int column, int row) = Square(from);
                for (int x = column - 1; x <= column + 1; x++) {
                    for (int y = row - 1; y <= row + 1; y++) {
                        if (!_broken.TryGetValue((x, y), out List<(int Command, Vector2 From, Vector2 To)>? lines))
                            continue;
                        foreach ((int command, Vector2 first, Vector2 last) in lines) {
                            // It may stop before its head does.
                            if (Vector2.Distance(first, from) < 14 && Vector2.Distance(last, to) < 14)
                                return Wider(_scene._commands[command]);
                        }
                    }
                }
                (from, to) = (to, from);
            }
            return null;
        }

        /// <summary>The dashes of a line for one drawn thick, so that its gaps stay open.</summary>
        private StrokePattern Wider(in PixelCommand command) =>
            command.PatternIn(_scene._dashes, Math.Clamp(3 / Math.Max(command.Width, 1), 1, 2)) ?? new StrokePattern(4, 4);

        /// <summary>Finds the marker at one end, which is nearer to it than to the <paramref name="other"/>; returns how much of the line it covers.</summary>
        public float Find(int part, Vector2 end, Vector2 before, Vector2 other) {
            Vector2 back = before - end;
            if (back.LengthSquared() < 0.0001f)
                return 0;
            back = Vector2.Normalize(back);
            var side = new Vector2(-back.Y, back.X);
            ScenePart line = _scene._parts[part];
            (int column, int row) = Square(end);
            float covered = 0;
            // One that ends inside what it goes to, as in a domain or a section, has its marker there too.
            bool outsideFrom = !IsIn(line.From, end + (back * 6)), outsideTo = !IsIn(line.To, end + (back * 6));
            for (int x = column - 1; x <= column + 1; x++) {
                for (int y = row - 1; y <= row + 1; y++) {
                    if (!_small.TryGetValue((x, y), out List<(int Command, Vector2 Middle)>? shapes))
                        continue;
                    foreach ((int command, Vector2 middle) in shapes) {
                        Vector2 away = middle - end;
                        if (MathF.Abs(Vector2.Dot(away, back)) > Reach || MathF.Abs(Vector2.Dot(away, side)) > Aside || (outsideFrom && IsIn(line.From, middle)) || (outsideTo && IsIn(line.To, middle))
                            || Vector2.DistanceSquared(middle, other) < away.LengthSquared() || IsLine(_scene._commands[command]) || _found.Contains(command)) {
                            continue;
                        }

                        _found.Add(command);
                        if (_scene._commands[command].Kind == PixelCommandKind.FillPolygon)
                            covered = Math.Max(covered, Vector2.Dot(away, back));
                    }
                }
            }
            return covered;
        }

        /// <summary>Draws the markers found since <see cref="Clear"/>.</summary>
        public void Draw(RgbaColor ink, PixelSceneBuilder marks) {
            _found.Sort();
            for (int i = 0; i < _found.Count; i++) {
                PixelCommand shape = _scene._commands[_found[i]];
                // A hollow marker is filled first, and keeps that.
                bool hollow = i + 1 < _found.Count && shape.Kind == PixelCommandKind.FillEllipse && _scene._commands[_found[i + 1]] is { Kind: PixelCommandKind.StrokeEllipse } outline
                    && Vector2.DistanceSquared(outline.A, shape.A) < 0.01f;
                if (!hollow)
                    shape = shape with { Ink = ink };
                if (shape.HasPoints) {
                    ReadOnlySpan<Vector2> points = _scene._points.AsSpan(shape.First, shape.Count);
                    shape = shape with { First = marks.Points.Count };
                    marks.Points.AddRange(points);
                }
                marks.Commands.Add(shape);
            }
        }

        /// <summary>Whether it can be a short line itself: a fork is of curves too, which end beside each other.</summary>
        private bool IsLine(in PixelCommand command) {
            if (command.Dotted)
                return true;
            if (command.Kind is not (PixelCommandKind.StrokeBezier or PixelCommandKind.StrokePolyline))
                return false;
            Vector2 min = new(float.PositiveInfinity), max = -min;
            foreach (Vector2 point in _scene._points.AsSpan(command.First, command.Count))
                (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
            return max.X - min.X < 1 || max.Y - min.Y < 1;
        }

        private bool IsIn(int part, Vector2 point) {
            for (int area = (uint)part < (uint)_first.Length ? _first[part] : -1; area >= 0; area = _next[area]) {
                if (!_scene._areas[area].Line && _scene._areas[area].Contains(point))
                    return true;
            }
            return false;
        }
    }
}
