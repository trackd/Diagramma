using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>What an edge ends with.</summary>
internal enum EdgeMarker : byte { None, Arrow, Triangle, Diamond, HollowDiamond, ExactlyOne, ZeroOrOne, ZeroOrMore, OneOrMore, Circle, Cross }
/// <summary>
/// How a route is drawn. <see cref="RoundedOrthogonal"/> takes a route that is already at right angles, as
/// <see cref="OrthogonalRoutes"/> makes, and rounds its corners without adding steps of its own. It is Mermaid 13's `rounded`.
/// <see cref="Sweep"/> and <see cref="SweepVertical"/> are its `curved`: one S along a flow across or down between points not in line.
/// </summary>
internal enum EdgeCurve : byte { Basis, Linear, Step, RoundedStep, RoundedStepVertical, RoundedOrthogonal, Sweep, SweepVertical, StepBefore, StepAfter }

/// <summary>Draws routed edges: clips them to their shapes, smooths them, and adds arrowheads.</summary>
internal sealed class PixelEdges {
    internal const float EntityMarkerHalfWidth = 9;
    /// <summary>How far a rounded corner reaches along each of its lines, by default.</summary>
    internal const float DefaultCornerRadius = 5;
    /// <summary>How far a rounded corner reaches along each of its lines (the grid engine's <c>grid.edgeCornerRadius</c>).</summary>
    internal float CornerRadius { get; set; } = DefaultCornerRadius;
    private const float HeadLength = 9, HeadWidth = 8;
    private readonly List<Vector2> _route = [];
    private readonly List<Vector2> _curve = [];
    private readonly List<Vector2> _trimmed = [];

    /// <summary>
    /// An arrowhead's gap from the outline, length and width from the theme (Mermaid 13's <c>arrowheads</c>,
    /// shared/src/svg/arrowheads.ts), for the types that read them; zero for the fixed head the others draw.
    /// </summary>
    internal Vector3 Arrowhead { get; set; }
    /// <summary>The theme's circle and cross ends, for the types that read them; null for the fixed ones the others draw.</summary>
    internal HeadTokens? Heads { get; set; }
    /// <summary>The width a fixed head and the gaps at labels are sized for where it is not the line's own.</summary>
    internal float? Weight { get; set; }

    /// <summary>
    /// How far from a label's box a line's own path ends: its width, but a line made wider than a thick link's ends with its ink at the
    /// box, as Mermaid 13's runs up to it: a round or square end reaches half the width on, or under a box that hides it.
    /// </summary>
    private float LabelGap(float width, StrokePattern? pattern) =>
        Weight is > WidestOwn and var weight ? HiddenByLabels || pattern is { Cap: StrokeCap.Butt } ? 0 : weight / 2 : Weight ?? width;

    /// <summary>Whether every label's box is painted over the lines, in a colour that nothing shows through.</summary>
    internal bool HiddenByLabels { get; set; }

    /// <summary>The weight of a thick link, the widest a line has unless its author says so.</summary>
    private const float WidestOwn = 2.6f;

    /// <summary>Whether a circle end is a dot in the line's colour, as Mermaid 13's usecase draws one (diagram-usecase render/markers.ts).</summary>
    internal bool FilledCircles { get; set; }

    /// <summary>How far out an ER zero-or-more circle's centre sits (<see cref="ThemeTokens.ErZeroOrMoreCircleOffset"/>).</summary>
    internal float ErZeroOrMore { get; set; } = 28;

    /// <summary>Class's relationship marker geometry (<see cref="ThemeTokens.ClassMarkers"/>).</summary>
    internal ClassMarkerTokens ClassMarkers { get; set; } = ThemeTokens.Classic.ClassMarkers;

    /// <summary>The widest line a requirement marker is drawn with, however wide its relation is (<c>maxMarkerStroke</c>).</summary>
    internal const float RequirementMarkerWidth = 8;
    /// <summary>Requirement's chevron scale (<see cref="ThemeTokens.RelationArrowScale"/>).</summary>
    internal float RequirementArrowScale { get; set; } = 1;

    /// <summary>The last edge's points after clipping, first and last on the outlines.</summary>
    internal ReadOnlySpan<Vector2> Route => CollectionsMarshal.AsSpan(_route);
    /// <summary>The last edge's Bézier chain, up to its arrowhead.</summary>
    internal ReadOnlySpan<Vector2> Curve => CollectionsMarshal.AsSpan(_curve);

    internal void Draw(PixelSceneBuilder scene, ReadOnlySpan<Vector2> route, ReadOnlySpan<Vector2> from, ReadOnlySpan<Vector2> to,
        int stroke, float width, bool dotted, bool head) => Draw(scene, route, from, to, stroke, width, dotted, EdgeMarker.None, head ? EdgeMarker.Arrow : EdgeMarker.None);

    /// <summary>How far a marker reaches from the outline at the default width; the line starts there, so nothing shows through hollow markers.</summary>
    internal static float Length(EdgeMarker marker) => marker switch {
        EdgeMarker.Arrow => HeadLength,
        EdgeMarker.Triangle => 14,
        EdgeMarker.Diamond or EdgeMarker.HollowDiamond => 18,
        EdgeMarker.Circle => 9,
        EdgeMarker.Cross => 0,
        EdgeMarker.None => 0,
        _ => 18,
    };

    /// <summary>
    /// How far a class marker reaches along its line at most, outline included, whatever the theme, so that no theme moves the layout
    /// (diagram-class layout/prepare.ts <c>MARKER_ROOM</c>).
    /// </summary>
    internal static float ClassRoom(EdgeMarker marker) => marker switch {
        EdgeMarker.None => 0,
        EdgeMarker.Triangle => 19,
        EdgeMarker.Arrow => 13,
        EdgeMarker.Circle => 14,
        _ => 20,
    };

    internal void Draw(PixelSceneBuilder scene, ReadOnlySpan<Vector2> route, ReadOnlySpan<Vector2> from, ReadOnlySpan<Vector2> to,
        int stroke, float width, bool dotted, EdgeMarker start, EdgeMarker end, EdgeCurve curve = EdgeCurve.Basis, StrokePattern? pattern = null, bool er13 = false, int markerFill = PixelScene.Backdrop, int? headFill = null, bool class13 = false, bool requirement13 = false,
        PixelLabelObstacles.LabelGrid? labels = null, int part = -1, bool clipFrom = true, bool clipTo = true, bool loop = false, bool shrinks = true) {
        _route.Clear();
        bool stepped = IsStep(curve);
        if (curve is EdgeCurve.RoundedStep or EdgeCurve.RoundedStepVertical or EdgeCurve.RoundedOrthogonal) {
            if (curve == EdgeCurve.RoundedOrthogonal)
                _route.AddRange(route);
            else
                Step(route, _route, curve == EdgeCurve.RoundedStepVertical);
            if (clipFrom)
                ClipStep(_route, from, true, loop);
            if (clipTo)
                ClipStep(_route, to, false, loop);
        }
        else {
            _route.AddRange(route);
        }

        Span<Vector2> points = CollectionsMarshal.AsSpan(_route);
        if (curve is not (EdgeCurve.RoundedStep or EdgeCurve.RoundedStepVertical or EdgeCurve.RoundedOrthogonal)) {
            bool swept = stepped || curve is EdgeCurve.Sweep or EdgeCurve.SweepVertical, along = stepped ? StepsDown : curve == EdgeCurve.SweepVertical;
            if (clipFrom)
                points[0] = swept ? ClipAhead(from, points[1], points[0], along) : PixelShapes.Clip(from, points[1], points[0]);
            if (clipTo)
                points[^1] = swept ? ClipAhead(to, points[^2], points[^1], along) : PixelShapes.Clip(to, points[^2], points[^1]);
            if (stepped) {
                TurnSteps(_route, curve, StepsDown, ThemedTrim(start, Arrowhead, Heads) ?? Length(start), ThemedTrim(end, Arrowhead, Heads) ?? Length(end));
                points = CollectionsMarshal.AsSpan(_route);
            }
        }
        Vector2 first = points[0], last = points[^1];
        Vector2 forward = Direction(points[1] - first), back = Direction(points[^2] - last);
        bool sweep = curve is EdgeCurve.Sweep or EdgeCurve.SweepVertical, down = curve == EdgeCurve.SweepVertical;
        // A curve's end that is not in line with the point before it leaves and arrives along the flow, as Mermaid 13's `unit`.
        if (sweep) {
            forward = AlongFlow(points[1] - first, down) ?? forward;
            back = AlongFlow(points[^2] - last, down) ?? back;
        }
        // Mermaid 13 draws a cardinality's mark whole, also over a bend (diagram-er render/edges.ts).
        shrinks |= !er13;
        if (shrinks) {
            Lengthen(points, 0, 1, forward, start, er13, class13, ClassMarkers);
            Lengthen(points, points.Length - 1, -1, back, end, er13, class13, ClassMarkers);
        }
        float startScale = 1, endScale = 1;
        if (shrinks && (er13 || class13 || requirement13)) {
            float startLength = er13 ? ErLength(start) : requirement13 && start == EdgeMarker.Arrow ? 20 * RequirementArrowScale : requirement13 && start == EdgeMarker.Diamond ? 20 : ClassLength(start, ClassMarkers);
            float endLength = er13 ? ErLength(end) : requirement13 && end == EdgeMarker.Arrow ? 20 * RequirementArrowScale : requirement13 && end == EdgeMarker.Diamond ? 20 : ClassLength(end, ClassMarkers);
            // A curve runs along the flow at its ends, so a head there has the room of its leg along it.
            float startRoom = sweep ? MathF.Abs(Vector2.Dot(points[1] - first, forward)) : StraightRoom(points, 0, 1, forward);
            float endRoom = sweep ? MathF.Abs(Vector2.Dot(points[^2] - last, back)) : StraightRoom(points, points.Length - 1, -1, back);
            startScale = startLength == 0 ? 1 : MathF.Min(1, startRoom / startLength);
            endScale = endLength == 0 ? 1 : MathF.Min(1, endRoom / endLength);
            float distance = Vector2.Distance(first, last);
            if (startLength + endLength > 0 && MathF.Abs(startRoom - distance) < 0.01f && MathF.Abs(endRoom - distance) < 0.01f) {
                float shared = MathF.Min(1, distance / (startLength + endLength));
                startScale = MathF.Min(startScale, shared);
                endScale = MathF.Min(endScale, shared);
            }
        }
        float startTrim = er13 || (requirement13 && start == EdgeMarker.Arrow) ? 0
            : requirement13 && start == EdgeMarker.Diamond ? 20 * startScale : class13 ? ClassTrim(start, startScale, ClassMarkers) : Trim(start, Vector2.Distance(first, points[1]));
        float endTrim = er13 || (requirement13 && end == EdgeMarker.Arrow) ? 0
            : requirement13 && end == EdgeMarker.Diamond ? 20 * endScale : class13 ? ClassTrim(end, endScale, ClassMarkers) : Trim(end, Vector2.Distance(last, points[^2]));
        Span<Vector2> line = points;
        if (class13 || requirement13) {
            _trimmed.Clear();
            _trimmed.AddRange(points);
            while (_trimmed.Count > 2 && Consumed(_trimmed[1], first, forward, startTrim))
                _trimmed.RemoveAt(1);
            while (_trimmed.Count > 2 && Consumed(_trimmed[^2], last, back, endTrim))
                _trimmed.RemoveAt(_trimmed.Count - 2);
            line = CollectionsMarshal.AsSpan(_trimmed);
        }
        // The line stops inside a filled head, so its round cap does not blunt the tip, and at the foot of other markers.
        line[0] = first + (forward * startTrim);
        line[^1] = last + (back * endTrim);
        if (curve is EdgeCurve.RoundedStep or EdgeCurve.RoundedStepVertical or EdgeCurve.RoundedOrthogonal)
            Rounded(line, _curve, CornerRadius);
        else if (sweep)
            Sweep(line, _curve, down, start != EdgeMarker.None, end != EdgeMarker.None);
        else if (stepped || curve == EdgeCurve.Linear)
            Linear(line, _curve);
        else
            Basis(line, _curve);
        points[0] = first;
        points[^1] = last;
        if (_breaks.Count > 0 && curve is EdgeCurve.RoundedStep or EdgeCurve.RoundedStepVertical or EdgeCurve.RoundedOrthogonal) {
            // `gap` hops: the line breaks over each, so each piece between is stroked on its own.
            ReadOnlySpan<Vector2> all = Curve;
            int pieceFrom = 0;
            for (int b = 0; b <= _breaks.Count; b++) {
                int pieceTo = b < _breaks.Count ? _breaks[b] + 1 : all.Length;
                if (labels is { Count: > 0 })
                    PixelLabelObstacles.StrokeBezier(scene, all[pieceFrom..pieceTo], labels, LabelGap(width, pattern), stroke, width, part, out _, out _, pattern, dotted);
                else
                    scene.StrokeBezier(all[pieceFrom..pieceTo], stroke, width, dotted, pattern);
                pieceFrom = pieceTo;
            }
            if (part >= 0 && labels is not { Count: > 0 })
                scene.Curve(part, Curve);
        }
        else if (labels is { Count: > 0 }) {
            PixelLabelObstacles.StrokeBezier(scene, Curve, labels, LabelGap(width, pattern), stroke, width, part, out _, out _, pattern, dotted);
        }
        else {
            scene.StrokeBezier(Curve, stroke, width, dotted, pattern);
            if (part >= 0)
                scene.Curve(part, Curve);
        }
        if (er13) {
            MarkEr(scene, start, first, forward, stroke, width, markerFill, startScale, ErZeroOrMore);
            MarkEr(scene, end, last, back, stroke, width, markerFill, endScale, ErZeroOrMore);
        }
        else if (class13) {
            MarkClass(scene, start, first, forward, stroke, startScale, ClassMarkers, markerFill);
            MarkClass(scene, end, last, back, stroke, endScale, ClassMarkers, markerFill);
        }
        else if (requirement13) {
            MarkRequirement(scene, start, first, forward, stroke, width, startScale, RequirementArrowScale);
            MarkRequirement(scene, end, last, back, stroke, width, endScale, RequirementArrowScale);
        }
        else {
            Mark(scene, start, first, forward, headFill ?? stroke, width, Arrowhead, FilledCircles, Weight, Heads);
            Mark(scene, end, last, back, headFill ?? stroke, width, Arrowhead, FilledCircles, Weight, Heads);
        }

        static void MarkRequirement(PixelSceneBuilder scene, EdgeMarker marker, Vector2 tip, Vector2 back, int stroke, float width, float scale, float arrowScale) {
            if (marker == EdgeMarker.Diamond) {
                Vector2 cross = new(-back.Y, back.X);
                Vector2 center = tip + (back * (10 * scale));
                scene.StrokeEllipse(center, new(9 * scale), stroke, width);
                scene.StrokeLine(center - (back * (9 * scale)), center + (back * (9 * scale)), stroke, width);
                scene.StrokeLine(center - (cross * (9 * scale)), center + (cross * (9 * scale)), stroke, width);
                return;
            }
            width = MathF.Min(width, RequirementMarkerWidth * PixelScene.LinePixel);
            if (marker != EdgeMarker.Arrow) {
                Mark(scene, marker, tip, back, stroke, width);
                return;
            }
            Vector2 side = new(-back.Y, back.X);
            // diagram-requirement render/markers.ts: the 20 × 20 chevron and its stroke at the theme's relationArrowScale.
            float length = 20 * arrowScale, half = 10 * arrowScale;
            scene.StrokePolyline([tip + (((back * length) + (side * half)) * scale), tip, tip + (((back * length) - (side * half)) * scale)], stroke, width * arrowScale, false);
        }

        // The route leaves a shape straight for a few pixels. A longer marker needs a longer straight, as far as the
        // next point leaves room for it.
        static bool Consumed(Vector2 point, Vector2 tip, Vector2 along, float trim) {
            Vector2 offset = point - tip, side = new(-along.Y, along.X);
            return MathF.Abs(Vector2.Dot(offset, side)) < 0.01f && Vector2.Dot(offset, along) <= trim;
        }

        static void Lengthen(Span<Vector2> points, int tip, int step, Vector2 along, EdgeMarker marker, bool er13, bool class13, ClassMarkerTokens markers) {
            float needed = (er13 ? ErLength(marker) : class13 ? ClassLength(marker, markers) : Length(marker)) + 4;
            if (marker is EdgeMarker.None or EdgeMarker.Arrow || points.Length < 4 || Vector2.Distance(points[tip], points[tip + step]) >= needed)
                return;
            float room = Vector2.Dot(points[tip + (step * 2)] - points[tip], along);
            float length = MathF.Min(needed, room - 2);
            if (length > Vector2.Distance(points[tip], points[tip + step]))
                points[tip + step] = points[tip] + (along * length);
        }

        static float StraightRoom(ReadOnlySpan<Vector2> points, int tip, int step, Vector2 along) {
            float room = 0;
            Vector2 side = new(-along.Y, along.X);
            for (int i = tip + step; i >= 0 && i < points.Length; i += step) {
                Vector2 offset = points[i] - points[tip];
                float distance = Vector2.Dot(offset, along);
                if (MathF.Abs(Vector2.Dot(offset, side)) > 0.01f || distance < room)
                    break;
                room = distance;
            }
            return room;
        }

        static float ErLength(EdgeMarker marker) {
            return marker switch {
                EdgeMarker.ExactlyOne => 15,
                EdgeMarker.ZeroOrOne => 27,
                EdgeMarker.OneOrMore => 24,
                EdgeMarker.ZeroOrMore => 34,
                _ => 0,
            };
        }

        // Mermaid 13's class markers (diagram-class render/markers.ts): every one 12 across, outline included; the diamonds
        // 17 long and 0.25 short of the outline, the dependency arrow 9 long with its notch 4 back, the triangle as long and
        // the composition and dependency tips as far back as the theme's tokens say (ClassMarkerTokens).
        static float ClassGap(EdgeMarker marker, ClassMarkerTokens m) {
            return marker switch {
                EdgeMarker.Arrow => m.DependencyGap,
                EdgeMarker.Triangle => m.ExtensionGap,
                EdgeMarker.Diamond => m.CompositionGap,
                _ => 0.25f,
            };
        }

        // How far the marker reaches along the line from the outline; the line is lengthened and scaled to fit it.
        static float ClassLength(EdgeMarker marker, ClassMarkerTokens m) {
            return marker switch {
                EdgeMarker.Arrow => m.DependencyGap + 9,
                EdgeMarker.Triangle => m.ExtensionGap + m.ExtensionLength,
                EdgeMarker.Diamond or EdgeMarker.HollowDiamond => ClassGap(marker, m) + 17,
                // A lollipop: 12 across, 1.5 off the outline (render/markers.ts LOLLIPOP, LOLLIPOP_GAP).
                EdgeMarker.Circle => 13.5f,
                _ => Length(marker),
            };
        }

        // Mermaid's `markerTrim`: the line stops at the marker's back, or at the dependency arrow's notch.
        static float ClassTrim(EdgeMarker marker, float scale, ClassMarkerTokens m) {
            return (marker == EdgeMarker.Arrow ? m.DependencyGap + 4 : ClassLength(marker, m)) * scale;
        }

        // Each outline is the theme's classMarkerStrokeWidth or classFilledMarkerStrokeWidth (diagram-class render/markers.ts).
        static void MarkClass(PixelSceneBuilder scene, EdgeMarker marker, Vector2 tip, Vector2 back, int stroke, float scale, ClassMarkerTokens m, int fill) {
            Vector2 side = new(-back.Y, back.X);
            Vector2 At(float along, float across) {
                return tip + (((back * along) + (side * across)) * scale);
            }

            bool filled = marker is EdgeMarker.Arrow or EdgeMarker.Diamond;
            float outline = filled ? m.FilledWidth : m.HollowWidth, gap = ClassGap(marker, m);
            // The tip sits half the outline back, so the outline's tip is the shape's; across, the outline stays inside 12.
            float half = 6 - (outline / 2), front = gap + (outline / 2);
            switch (marker) {
                case EdgeMarker.Arrow: {
                    float foot = gap + 9;
                    Fill([At(front, 0), At(foot, half), At(gap + 4, 0), At(foot, -half)]);
                    break;
                }
                case EdgeMarker.Triangle:
                    Outline([At(front, 0), At(gap + m.ExtensionLength, half), At(gap + m.ExtensionLength, -half)], outline);
                    break;
                case EdgeMarker.Diamond or EdgeMarker.HollowDiamond: {
                    float middle = gap + ((17 + (outline / 2)) / 2), far = gap + 17;
                    if (filled)
                        Fill([At(front, 0), At(middle, half), At(far, 0), At(middle, -half)]);
                    else
                        Outline([At(front, 0), At(middle, half), At(far, 0), At(middle, -half)], outline);
                    break;
                }
                case EdgeMarker.Circle: {
                    // Filled with the box fill, its outline inside the 12 px (render/markers.ts marker, `r: half`).
                    Vector2 center = At(1.5f + 6, 0), radius = new(half * scale);
                    scene.FillEllipse(center, radius, fill);
                    if (outline > 0)
                        scene.StrokeEllipse(center, radius, stroke, outline * PixelScene.LinePixel);
                    break;
                }
                default:
                    Mark(scene, marker, tip, back, stroke, outline * PixelScene.LinePixel);
                    break;
            }

            // A filled marker is outlined too where the theme gives it an outline (the classic family's 1 px).
            void Fill(ReadOnlySpan<Vector2> points) {
                scene.FillPolygon(points, stroke);
                Outline(points, m.FilledWidth);
            }

            void Outline(ReadOnlySpan<Vector2> points, float width) {
                if (width > 0)
                    scene.StrokePolygon(points, stroke, width * PixelScene.LinePixel);
            }
        }

        static void MarkEr(PixelSceneBuilder scene, EdgeMarker marker, Vector2 tip, Vector2 back, int stroke, float width, int fill, float scale, float zeroOrMore) {
            Vector2 side = new(-back.Y, back.X);
            Vector2 At(float along, float across) {
                return tip + (((back * along) + (side * across)) * scale);
            }

            void Bar(float along) {
                scene.StrokeLine(At(along, -EntityMarkerHalfWidth), At(along, EntityMarkerHalfWidth), stroke, width);
            }

            void Circle(float along) {
                Vector2 center = At(along, 0), radius = new(6 * scale);
                scene.FillEllipse(center, radius, fill);
                scene.StrokeEllipse(center, radius, stroke, width);
            }
            void Fork(float across) {
                Vector2 a = At(0, across), control = At(9, across), b = At(18, 0);
                scene.StrokeBezier([a, Between.Lerp(a, control, 2 / 3f), Between.Lerp(b, control, 2 / 3f), b], stroke, width, false);
            }
            switch (marker) {
                case EdgeMarker.ExactlyOne:
                    Bar(9);
                    Bar(15);
                    break;
                case EdgeMarker.ZeroOrOne:
                    Bar(9);
                    Circle(21);
                    break;
                case EdgeMarker.OneOrMore:
                    Fork(-EntityMarkerHalfWidth);
                    Fork(EntityMarkerHalfWidth);
                    Bar(24);
                    break;
                case EdgeMarker.ZeroOrMore:
                    Fork(-EntityMarkerHalfWidth);
                    Fork(EntityMarkerHalfWidth);
                    Circle(zeroOrMore);
                    break;
            }
        }

        float Trim(EdgeMarker marker, float room) {
            // Mermaid 13's `pointTrim`: past the gap and under the head, so the line never shows past the tip.
            if (ThemedTrim(marker, Arrowhead, Heads) is { } themed)
                return marker == EdgeMarker.Arrow || _route.Count > 2 ? themed : MathF.Min(themed, room * 0.45f);
            float length = marker == EdgeMarker.Arrow ? HeadLength * HeadScale(Weight ?? width) * 0.8f : Length(marker);
            // Two points: both ends share the room. A long marker on a short edge may overlap it, never turn it around.
            return marker == EdgeMarker.Arrow ? length : MathF.Min(length, _route.Count == 2 ? room * 0.45f : room);
        }
    }

    /// <summary>Mermaid 13's <c>markerTrim</c> (shared/src/svg/arrowheads.ts): where the line under a themed head ends; null for a fixed one.</summary>
    internal static float? ThemedTrim(EdgeMarker marker, Vector3 arrowhead, HeadTokens? heads) => (marker, heads) switch {
        (EdgeMarker.Arrow, _) when arrowhead.Y > 0 => arrowhead.X + MathF.Max(0, arrowhead.Y - 1),
        (EdgeMarker.Circle, { } h) => h.CircleGap + (h.CircleSize / 2),
        (EdgeMarker.Cross, { } h) => h.CrossGap + (h.CrossSize / 2),
        _ => null,
    };

    private static Vector2 Direction(Vector2 vector) => vector == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(vector);

    private static float HeadScale(float width) => 1 + ((width - 1) * 0.15f);

    /// <summary>A polyline represented as a Bézier chain.</summary>
    /// <summary>The unit way along the flow a leg runs, or null when the leg is in line (it then keeps its own way).</summary>
    private static Vector2? AlongFlow(Vector2 leg, bool down) {
        float run = down ? leg.Y : leg.X, across = down ? leg.X : leg.Y;
        if (MathF.Abs(run) < 0.01f || MathF.Abs(across) < 0.01f)
            return null;
        return down ? new Vector2(0, MathF.Sign(run)) : new Vector2(MathF.Sign(run), 0);
    }

    private readonly List<Vector2> _legs = [];

    /// <summary>
    /// Mermaid 13's `curved` (shared/src/svg/route.ts, <c>draw</c>): between two points not in line, one S whose handles run
    /// along the flow, |run| times `ease` (a quarter to a half) long; points in line are joined straight, and a right angle is one
    /// wide turn over its two legs, or half of a leg that turns at its other end too. An end with a marker first runs straight for
    /// `lead` (6, or a quarter of the run) before a curve or turn.
    /// </summary>
    private void Sweep(ReadOnlySpan<Vector2> points, List<Vector2> curve, bool down, bool leadStart, bool leadEnd) {
        const float Handle = 0.62f;
        List<Vector2> legs = _legs;
        legs.Clear();
        legs.AddRange(points);
        if (leadEnd && Lead(legs.Count - 1, legs.Count - 2) is { } end)
            legs.Insert(legs.Count - 1, end);
        if (leadStart && Lead(0, 1) is { } start)
            legs.Insert(1, start);
        curve.Clear();
        curve.Add(legs[0]);
        for (int i = 1; i < legs.Count; i++) {
            Vector2 from = curve[^1], to = legs[i];
            if (AlongFlow(to - legs[i - 1], down) is { } way) {
                float along = down ? to.Y - from.Y : to.X - from.X, across = down ? to.X - from.X : to.Y - from.Y;
                Vector2 pull = way * (MathF.Abs(along) * Math.Clamp(4 * MathF.Abs(along) / (MathF.Abs(across) is > 0 and var a ? a : 1), 0.25f, 0.5f));
                curve.Add(from + pull);
                curve.Add(to - pull);
                curve.Add(to);
            }
            else if (Turns(i)) {
                Vector2 into = Direction(to - legs[i - 1]), leave = Direction(legs[i + 1] - to);
                float before = Vector2.Distance(to, legs[i - 1]) / (Turns(i - 1) ? 2 : 1), after = Vector2.Distance(legs[i + 1], to) / (Turns(i + 1) ? 2 : 1);
                Straight(to - (into * before));
                curve.Add(to - (into * (before * (1 - Handle))));
                curve.Add(to + (leave * (after * (1 - Handle))));
                curve.Add(to + (leave * after));
            }
            else if (i == legs.Count - 1 || AlongFlow(legs[i + 1] - to, down) is not null || Vector2.Dot(to - legs[i - 1], legs[i + 1] - to) <= 0) {
                Straight(to);
            }
        }
        if (curve.Count == 1)
            Straight(curve[0], keep: true);

        // Where the straight run before a marker ends, when what follows it is not straight on and leaves 1 px or more for it.
        Vector2? Lead(int tip, int next) {
            Vector2 leg = legs[next] - legs[tip];
            Vector2? way = AlongFlow(leg, down);
            if (way is null && Turns(next))
                way = Direction(leg);
            if (way is not { } unit)
                return null;
            float lead = MathF.Min(6, MathF.Abs(Vector2.Dot(leg, unit)) / 4);
            return lead >= 1 ? legs[tip] + (unit * lead) : null;
        }

        bool Turns(int i) {
            if (i <= 0 || i >= legs.Count - 1)
                return false;
            Vector2 into = legs[i] - legs[i - 1], leave = legs[i + 1] - legs[i];
            return Straightway(into) && Straightway(leave) && (MathF.Abs(into.X) < 0.01f) != (MathF.Abs(leave.X) < 0.01f);
        }

        static bool Straightway(Vector2 leg) {
            return (MathF.Abs(leg.X) < 0.01f) != (MathF.Abs(leg.Y) < 0.01f);
        }

        void Straight(Vector2 end, bool keep = false) {
            Vector2 start = curve[^1];
            if (!keep && MathF.Abs(end.X - start.X) < 0.01f && MathF.Abs(end.Y - start.Y) < 0.01f)
                return;
            curve.Add(Between.Lerp(start, end, 1 / 3f));
            curve.Add(Between.Lerp(start, end, 2 / 3f));
            curve.Add(end);
        }
    }

    /// <summary>Points along the curve <see cref="Sweep"/> draws over a route, close enough for a title to keep clear of it.</summary>
    internal Vector2[] Trace(ReadOnlySpan<Vector2> route, bool down, bool leadStart, bool leadEnd) {
        WorkWatch.Check();
        Sweep(route, _curve, down, leadStart, leadEnd);
        return Traced();
    }

    /// <summary>Points along the curve <see cref="Basis"/> draws over a route.</summary>
    internal Vector2[] TraceBasis(ReadOnlySpan<Vector2> route) {
        WorkWatch.Check();
        Basis(route, _curve);
        return Traced();
    }

    private Vector2[] Traced() {
        const int Pieces = 12;
        var points = new Vector2[1 + ((_curve.Count - 1) / 3 * Pieces)];
        points[0] = _curve[0];
        for (int i = 3, next = 1; i < _curve.Count; i += 3) {
            for (int piece = 1; piece <= Pieces; piece++) {
                float t = piece / (float)Pieces, u = 1 - t;
                points[next++] = (_curve[i - 3] * (u * u * u)) + (_curve[i - 2] * (3 * u * u * t)) + (_curve[i - 1] * (3 * u * t * t)) + (_curve[i] * (t * t * t));
            }
        }

        return points;
    }

    /// <summary>
    /// Where a curve's end meets its box: on the line from the point before it, which runs on past the end as far as the box's
    /// middle, or from the end towards the middle when that line passes the box by (diagram-usecase/src/layout/clip.ts).
    /// </summary>
    private static Vector2 ClipAhead(ReadOnlySpan<Vector2> outline, Vector2 before, Vector2 end, bool down) {
        Vector2 low = outline[0], high = outline[0];
        foreach (Vector2 point in outline)
            (low, high) = (Vector2.Min(low, point), Vector2.Max(high, point));
        Vector2 middle = (low + high) / 2, leg = end - before;
        float run = down ? leg.Y : leg.X, reach = down ? middle.Y - before.Y : middle.X - before.X;
        if (MathF.Abs(run) >= 0.01f && reach / run >= 1) {
            Vector2 inside = before + (leg * (reach / run)), hit = PixelShapes.Clip(outline, before, inside);
            if (hit != inside)
                return hit;
        }
        return PixelShapes.Clip(outline, end, middle) is var step && step != middle ? step : end;
    }

    internal static void Linear(ReadOnlySpan<Vector2> points, List<Vector2> curve) {
        curve.Clear();
        curve.Add(points[0]);
        for (int i = 1; i < points.Length; i++) {
            curve.Add(Between.Lerp(points[i - 1], points[i], 1 / 3f));
            curve.Add(Between.Lerp(points[i - 1], points[i], 2 / 3f));
            curve.Add(points[i]);
        }
    }

    /// <summary>Whether a curve is one of the three that turn at right angles without rounding.</summary>
    internal static bool IsStep(EdgeCurve? curve) => curve is EdgeCurve.Step or EdgeCurve.StepBefore or EdgeCurve.StepAfter;

    /// <summary>Whether the flow the steps of a route turn along runs up and down.</summary>
    internal bool StepsDown { get; set; }

    /// <summary>
    /// The right-angled turns of a step curve over a route that ends on its outlines (Mermaid 13's <c>Legs.step</c> and
    /// <c>movedStep</c>, shared/src/svg/route.ts): two between points not in line, halfway or near one of the two, and the crossing of
    /// a route that has just one near the same end. The trims are the room of the marks.
    /// </summary>
    private static void TurnSteps(List<Vector2> route, EdgeCurve kind, bool down, float startTrim, float endTrim) {
        if (kind != EdgeCurve.Step && route.Count == 4) {
            Vector2 a = route[0], b = route[1], c = route[2], d = route[3];
            if (Level(a.X - b.X) && Level(b.Y - c.Y) && Level(c.X - d.X)) {
                if (Between(b.Y, a.Y, d.Y))
                    (route[1], route[2]) = Corner(a.Y, d.Y, startTrim, endTrim) is var y ? (b with { Y = y }, c with { Y = y }) : default;
            }
            else if (Level(a.Y - b.Y) && Level(b.X - c.X) && Level(c.Y - d.Y) && Between(b.X, a.X, d.X)) {
                (route[1], route[2]) = Corner(a.X, d.X, startTrim, endTrim) is var x ? (b with { X = x }, c with { X = x }) : default;
            }

            return;
        }
        for (int i = 1; i < route.Count; i++) {
            Vector2 from = route[i - 1], to = route[i];
            if (Level(from.X - to.X) || Level(from.Y - to.Y))
                continue;
            float turn = Corner(down ? from.Y : from.X, down ? to.Y : to.X, i == 1 ? startTrim : 0, i == route.Count - 1 ? endTrim : 0);
            route.Insert(i, down ? new(from.X, turn) : new(turn, from.Y));
            route.Insert(i + 1, down ? new(to.X, turn) : new(turn, to.Y));
            i += 2;
        }

        static bool Level(float apart) {
            return MathF.Abs(apart) < 0.01f;
        }

        // The crossing moves only where it lies between the ends and clear of their marks: a route round a box turns back.
        bool Between(float at, float from, float to) {
            int sign = MathF.Sign(to - from);
            return sign != 0 && sign * (at - (from + (sign * startTrim))) > 0 && sign * (to - (sign * endTrim) - at) > 0;
        }

        float Corner(float from, float to, float startTrim, float endTrim) {
            int sign = MathF.Sign(to - from);
            float inset = MathF.Min(StepInset, MathF.Max(0, MathF.Abs(to - from) - startTrim - endTrim) / 4);
            return kind switch {
                EdgeCurve.StepBefore => from + (sign * (startTrim + inset)),
                EdgeCurve.StepAfter => to - (sign * (endTrim + inset)),
                _ => (from + to) / 2,
            };
        }
    }

    /// <summary>How far from the mark at an end <c>stepBefore</c> and <c>stepAfter</c> turn (shared/src/svg/route.ts STEP_INSET).</summary>
    private const float StepInset = 12;

    /// <summary>A d3-style midpoint step polyline, with duplicate points removed.</summary>
    internal static void Step(ReadOnlySpan<Vector2> points, List<Vector2> result, bool vertical = false) {
        result.Clear();
        result.Add(points[0]);
        for (int i = 1; i < points.Length; i++) {
            Vector2 previous = points[i - 1], next = points[i];
            if (vertical) {
                float middle = (previous.Y + next.Y) / 2;
                Add(new(previous.X, middle));
                Add(new(next.X, middle));
            }
            else {
                float middle = (previous.X + next.X) / 2;
                Add(new(middle, previous.Y));
                Add(new(middle, next.Y));
            }
            Add(next);
        }
        if (result.Count == 1)
            result.Add(result[0]);

        void Add(Vector2 point) {
            if (point != result[^1])
                result.Add(point);
        }
    }

    /// <summary>
    /// The next edge's line hops (Mermaid 13's <c>lineHops</c>, core/src/layout/hops), where they are in the drawing, or null;
    /// <see cref="HopGap"/> breaks the line at each instead of arcing over it. Only a rounded route draws them: they fall on its
    /// straight runs.
    /// </summary>
    internal List<LineHops.Placed>? Hops { get; set; }
    internal bool HopGap { get; set; }
    /// <summary>Where a <c>gap</c> hop breaks the line, as indices into <see cref="Curve"/>.</summary>
    private readonly List<int> _breaks = [];
    // The hops on the run being drawn, by where they are along it.
    private readonly List<(float Along, int Hop)> _onRun = [];

    private void Rounded(ReadOnlySpan<Vector2> points, List<Vector2> curve, float radius) {
        curve.Clear();
        _breaks.Clear();
        List<LineHops.Placed>? hops = Hops;
        bool gap = HopGap;
        List<int> breaks = _breaks;
        curve.Add(points[0]);
        for (int i = 1; i < points.Length; i++) {
            Vector2 corner = points[i];
            if (i == points.Length - 1) {
                Line(corner);
                break;
            }
            Vector2 incoming = points[i - 1] - corner, outgoing = points[i + 1] - corner;
            float before = incoming.Length(), after = outgoing.Length();
            if (before == 0 || after == 0 || MathF.Abs(Vector2.Dot(incoming / before, outgoing / after)) > 0.999f) {
                Line(corner);
                continue;
            }
            float r = MathF.Min(radius, MathF.Min(before, after) / 2);
            Vector2 a = corner + (incoming * (r / before)), b = corner + (outgoing * (r / after));
            Line(a);
            const float control = 0.55228475f;
            curve.Add(a + ((corner - a) * control));
            curve.Add(b + ((corner - b) * control));
            curve.Add(b);
        }

        void Line(Vector2 end) {
            if (hops is not null)
                Hop(end);
            Straight(end);
        }

        void Straight(Vector2 end) {
            Vector2 start = curve[^1];
            curve.Add(Between.Lerp(start, end, 1 / 3f));
            curve.Add(Between.Lerp(start, end, 2 / 3f));
            curve.Add(end);
        }

        // The hops on this straight run, in order along it; one a corner or the clipped end cut into is not drawn (hops.ts).
        void Hop(Vector2 end) {
            Vector2 start = curve[^1], run = end - start;
            float length = run.Length();
            if (length == 0)
                return;
            Vector2 direction = run / length;
            // The hops on this run's line, by where they are along it (then in list order): the next one drawn is the first
            // that starts past where the line has got to, which only moves on, by at least a hop's width, so none passed is
            // drawn later. A hop at a place that is not a number takes the search over every hop for each.
            List<(float Along, int Hop)> onRun = _onRun;
            onRun.Clear();
            bool ordered = true;
            LaneWork.Spend(hops!.Count);
            for (int k = 0; k < hops!.Count; k++) {
                LineHops.Placed hop = hops[k];
                if (Vector2.Dot(hop.Direction, direction) is > -0.999f and < 0.999f)
                    continue;
                Vector2 offset = hop.Center - start;
                float along = Vector2.Dot(offset, direction);
                if (MathF.Abs((offset.X * direction.Y) - (offset.Y * direction.X)) > 0.5f || along + hop.HalfWidth > length)
                    continue;
                ordered &= float.IsFinite(along) && float.IsFinite(hop.HalfWidth) && hop.HalfWidth > 0;
                onRun.Add((along, k));
            }
            if (onRun.Count == 0)
                return;
            if (ordered)
                CollectionsMarshal.AsSpan(onRun).Sort(static (x, y) => x.Along != y.Along ? x.Along.CompareTo(y.Along) : x.Hop.CompareTo(y.Hop));
            int passed = 0;
            for (; ; ) {
                float nearest = float.PositiveInfinity;
                int next = -1;
                float from = Vector2.Dot(curve[^1] - start, direction);
                if (ordered && float.IsFinite(from)) {
                    for (; passed < onRun.Count; passed++) {
                        if (onRun[passed].Along - hops[onRun[passed].Hop].HalfWidth >= from) {
                            next = onRun[passed++].Hop;
                            break;
                        }
                    }
                }
                else {
                    for (int k = 0; k < hops!.Count; k++) {
                        LineHops.Placed hop = hops[k];
                        if (Vector2.Dot(hop.Direction, direction) is > -0.999f and < 0.999f)
                            continue;
                        Vector2 offset = hop.Center - start;
                        float along = Vector2.Dot(offset, direction);
                        if (MathF.Abs((offset.X * direction.Y) - (offset.Y * direction.X)) > 0.5f
                            || along - hop.HalfWidth < from || along + hop.HalfWidth > length || along >= nearest) {
                            continue;
                        }

                        (nearest, next) = (along, k);
                    }
                }
                if (next < 0)
                    return;
                const float Kappa = 0.55228475f;
                LineHops.Placed placed = hops[next];
                Vector2 before = placed.Center - (direction * placed.HalfWidth), after = placed.Center + (direction * placed.HalfWidth);
                Straight(before);
                if (gap) {
                    breaks.Add(curve.Count - 1);
                    curve.Add(after);
                    continue;
                }
                Vector2 top = placed.Center + (placed.Normal * placed.Height);
                curve.Add(before + (placed.Normal * (Kappa * placed.Height)));
                curve.Add(top - (direction * (Kappa * placed.HalfWidth)));
                curve.Add(top);
                curve.Add(top + (direction * (Kappa * placed.HalfWidth)));
                curve.Add(after + (placed.Normal * (Kappa * placed.Height)));
                curve.Add(after);
            }
        }
    }

    /// <summary>
    /// Cuts a right-angled route where it leaves its first box, or enters its last. A link from a box to itself (<paramref name="loop"/>)
    /// that starts on the outline and leads out is whole: it meets the outline again only at its other end.
    /// </summary>
    private static void ClipStep(List<Vector2> points, ReadOnlySpan<Vector2> outline, bool start, bool loop) {
        int step = start ? 1 : -1;
        int first = start ? 0 : points.Count - 1;
        for (int i = first; i + step >= 0 && i + step < points.Count; i += step) {
            Vector2 inside = points[i];
            Vector2 clipped = PixelShapes.Clip(outline, points[i + step], inside);
            if (clipped == inside) {
                if (loop && Outside(outline, points[i + step]))
                    return;
                continue;
            }
            if (start) {
                points.RemoveRange(0, i);
                points[0] = clipped;
            }
            else {
                points.RemoveRange(i + 1, points.Count - i - 1);
                points[^1] = clipped;
            }
            return;
        }
    }

    /// <summary>
    /// Has a right-angled route begin where it leaves its first box for good and end where it enters its last, straight along its
    /// first and last legs, which run on where a round box does not reach its bounds.
    /// </summary>
    internal static void CutToOutlines(List<Vector2> route, ReadOnlySpan<Vector2> from, ReadOnlySpan<Vector2> to) {
        int first = 0, last = route.Count - 1;
        for (int i = 1; i < last && !from.IsEmpty; i++) {
            if (!Outside(from, route[i]))
                first = i;
        }

        for (int i = last - 1; i > first && !to.IsEmpty; i--) {
            if (!Outside(to, route[i]))
                last = i;
        }

        if (last < route.Count - 1)
            route.RemoveRange(last + 1, route.Count - last - 1);
        route.RemoveRange(0, first);
        (Vector2 start, Vector2 end) = (route[0], route[^1]);
        (route[0], route[^1]) = (Reach(from, route[1], start), Reach(to, route[^2], end));

        static Vector2 Reach(ReadOnlySpan<Vector2> outline, Vector2 before, Vector2 end) {
            bool upright = MathF.Abs(before.X - end.X) < 0.01f;
            if (outline.IsEmpty || (!upright && MathF.Abs(before.Y - end.Y) >= 0.01f))
                return end;
            (Vector2 low, Vector2 high) = (outline[0], outline[0]);
            foreach (Vector2 point in outline)
                (low, high) = (Vector2.Min(low, point), Vector2.Max(high, point));
            Vector2 middle = (low + high) / 2, inside = upright ? before with { Y = middle.Y } : before with { X = middle.X };
            return PixelShapes.Clip(outline, before, inside) is var hit && hit != inside ? hit : end;
        }
    }

    /// <summary>Whether a point is outside an outline: a ray from it crosses the outline an even number of times.</summary>
    private static bool Outside(ReadOnlySpan<Vector2> outline, Vector2 point) {
        if (outline.IsEmpty)
            return false;
        bool outside = true;
        Vector2 a = outline[^1];
        foreach (Vector2 b in outline) {
            if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < ((b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y)) + a.X)
                outside = !outside;
            a = b;
        }
        return outside;
    }

    /// <summary>Draws a marker whose tip is at <paramref name="tip"/> and that reaches along <paramref name="back"/>.</summary>
    internal static void Mark(PixelSceneBuilder scene, EdgeMarker marker, Vector2 tip, Vector2 back, int stroke, float width, Vector3 head = default, bool filledCircle = false, float? weight = null, HeadTokens? heads = null) {
        WorkWatch.Check();
        var side = new Vector2(-back.Y, back.X);
        switch (marker) {
            case EdgeMarker.Arrow when head.Y > 0: {
                Vector2 point = tip + (back * head.X), foot = point + (back * head.Y), half = side * head.Z / 2;
                scene.FillPolygon([point, foot + half, foot - half], stroke);
                return;
            }
            case EdgeMarker.Arrow: {
                float scale = HeadScale(weight ?? width);
                Vector2 foot = tip + (back * HeadLength * scale), half = side * HeadWidth * scale / 2;
                scene.FillPolygon([tip, foot + half, foot - half], stroke);
                return;
            }
            case EdgeMarker.Circle when heads is { } themed:
                scene.FillEllipse(At(themed.CircleGap + (themed.CircleSize / 2), 0), new(themed.CircleSize / 2), stroke);
                return;
            case EdgeMarker.Cross when heads is { } themed: {
                float half = themed.CrossSize / 2, near = themed.CrossGap, far = near + themed.CrossSize, themedArm = themed.CrossStroke * PixelScene.LinePixel;
                scene.StrokeLine(At(near, half), At(far, -half), stroke, themedArm);
                scene.StrokeLine(At(near, -half), At(far, half), stroke, themedArm);
                return;
            }
            case EdgeMarker.Circle when filledCircle:
                // An 11 px dot 1.1 px off the outline (diagram-usecase render/metrics.ts MARKER circleSize, circleGap).
                scene.FillEllipse(At(1.1f + 5.5f, 0), new(5.5f), stroke);
                return;
            case EdgeMarker.Circle:
                scene.StrokeEllipse(At(4.5f, 0), new(4.5f), stroke, width);
                return;
            case EdgeMarker.Cross:
                // Usecase's cross is 2 px whatever its line (diagram-usecase render/metrics.ts crossStroke).
                float arm = filledCircle ? 2 * PixelScene.LinePixel : width * 1.2f;
                scene.StrokeLine(At(2, 4.5f), At(11, -4.5f), stroke, arm);
                scene.StrokeLine(At(2, -4.5f), At(11, 4.5f), stroke, arm);
                return;
            case EdgeMarker.Triangle:
                // Usecase's extension is 1 px whatever its line (diagram-usecase render/metrics.ts extensionStroke).
                scene.StrokePolygon([tip, At(14, 7), At(14, -7)], stroke, filledCircle ? PixelScene.LinePixel : width);
                return;
            case EdgeMarker.Diamond:
                scene.FillPolygon([tip, At(9, 5.5f), At(18, 0), At(9, -5.5f)], stroke);
                return;
            case EdgeMarker.HollowDiamond:
                scene.StrokePolygon([tip, At(9, 5.5f), At(18, 0), At(9, -5.5f)], stroke, width);
                return;
            case EdgeMarker.ExactlyOne:
                scene.StrokeLine(tip, At(18, 0), stroke, width);
                scene.StrokeLine(At(7, 6), At(7, -6), stroke, width);
                scene.StrokeLine(At(12, 6), At(12, -6), stroke, width);
                return;
            case EdgeMarker.ZeroOrOne:
                scene.StrokeLine(tip, At(10, 0), stroke, width);
                scene.StrokeLine(At(6, 6), At(6, -6), stroke, width);
                scene.StrokeEllipse(At(14, 0), new(4), stroke, width);
                return;
            case EdgeMarker.ZeroOrMore or EdgeMarker.OneOrMore:
                scene.StrokeLine(At(10, 0), At(0, 6), stroke, width);
                scene.StrokeLine(At(10, 0), At(0, -6), stroke, width);
                scene.StrokeLine(tip, At(marker == EdgeMarker.ZeroOrMore ? 10 : 18, 0), stroke, width);
                if (marker == EdgeMarker.ZeroOrMore)
                    scene.StrokeEllipse(At(14, 0), new(4), stroke, width);
                else
                    scene.StrokeLine(At(14, 6), At(14, -6), stroke, width);
                return;
        }

        Vector2 At(float along, float across) {
            return tip + (back * along) + (side * across);
        }
    }

    /// <summary>
    /// A uniform cubic B-spline through the first and last points, as a Bézier chain: d3's <c>curveBasis</c>, Mermaid's
    /// default. It stays inside the hull of every four consecutive points.
    /// </summary>
    internal static void Basis(ReadOnlySpan<Vector2> points, List<Vector2> curve) {
        curve.Clear();
        curve.Add(points[0]);
        if (points.Length == 2) {
            Straight(points[1]);
            return;
        }
        Straight(((5 * points[0]) + points[1]) / 6);
        for (int i = 2; i <= points.Length; i++) {
            Vector2 a = points[i - 2], b = points[i - 1], c = points[Math.Min(i, points.Length - 1)];
            curve.Add(((2 * a) + b) / 3);
            curve.Add((a + (2 * b)) / 3);
            curve.Add((a + (4 * b) + c) / 6);
        }
        Straight(points[^1]);

        void Straight(Vector2 end) {
            Vector2 start = curve[^1];
            curve.Add(Between.Lerp(start, end, 1 / 3f));
            curve.Add(Between.Lerp(start, end, 2 / 3f));
            curve.Add(end);
        }
    }
}
