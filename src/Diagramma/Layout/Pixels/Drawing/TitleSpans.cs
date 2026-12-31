using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>
/// Mermaid 13's <c>clearTitles</c> (core/src/layout/layered/titles.ts), for one group title at a time: a title a route runs
/// through moves along its band to the nearest place <see cref="Gap"/> clear of every route, inside the frame's side
/// padding, the left on a tie; with no such place, to the uncrossed place with the most clearance. Routes and sizes do not
/// change. <see cref="Start"/> with the title, <see cref="Add"/> every route, then <see cref="Clear"/>.
/// </summary>
internal sealed class TitleSpans {
    /// <summary>The room between a moved title and a route (units.ts <c>endLabelAcross</c>).</summary>
    internal const float Gap = 6;
    /// <summary>How far a route may reach into a title and still not count as running through it.</summary>
    internal const float Slack = 0.5f;

    [ThreadStatic] private static TitleSpans? t_shared;

    /// <summary>The centers that would put the title over a route or within <see cref="Gap"/> of it.</summary>
    private readonly List<(float Low, float High)> _taken = [];
    /// <summary>Those joined where they overlap, from the left.</summary>
    private readonly List<(float Low, float High)> _joined = [];
    private Vector2 _title, _text;

    /// <summary>This thread's instance, for the title centered at <paramref name="title"/> of size <paramref name="text"/>.</summary>
    internal static TitleSpans Start(Vector2 title, Vector2 text) {
        TitleSpans spans = t_shared ??= new TitleSpans();
        spans._taken.Clear();
        (spans._title, spans._text) = (title, text);
        return spans;
    }

    /// <summary>
    /// The ends of an edge's <paramref name="route"/> as drawn. A route ends in the middle of its box; at a frame that would be
    /// past its title and the titles of the frames in it, so there it ends where it meets the border.
    /// </summary>
    internal static (Vector2 First, Vector2 Last) Ends(LayeredGraph graph, int edge, ReadOnlySpan<Vector2> route) {
        ref readonly LayeredGraph.Edge link = ref graph.Edges[edge];
        return route.Length < 2 ? default : (AtBorder(graph.Items[link.From], route[0], route[1]), AtBorder(graph.Items[link.To], route[^1], route[^2]));

        static Vector2 AtBorder(in LayeredGraph.Item box, Vector2 end, Vector2 next) {
            Vector2 min = new(box.Left, box.Top), max = new(box.Right, box.Bottom);
            return box.Kind == LayeredGraph.ItemKind.Cluster && Within(end, min, max) && !Within(next, min, max) ? PixelRoutes.Border(end, next, min, max) : end;
        }

        static bool Within(Vector2 point, Vector2 min, Vector2 max) {
            return point.X > min.X && point.X < max.X && point.Y > min.Y && point.Y < max.Y;
        }
    }

    /// <summary>Takes the places in the title's band that an edge's <paramref name="route"/>, in <paramref name="graph"/>'s coordinates, runs through.</summary>
    internal void Add(LayeredGraph graph, int edge, ReadOnlySpan<Vector2> route) {
        float reach = Gap + (_text.X / 2), top = _title.Y - (_text.Y / 2) + Slack, bottom = _title.Y + (_text.Y / 2) - Slack;
        // Most routes are nowhere near the title: a pixel's room for what the closer look rounds.
        if (!Near(route, top - 1, bottom + 1))
            return;
        (Vector2 first, Vector2 last) = Ends(graph, edge, route);
        for (int i = 1; i < route.Length; i++) {
            (Vector2 a, Vector2 b) = (i == 1 ? first : route[i - 1], i == route.Length - 1 ? last : route[i]);
            if (MathF.Min(a.Y, b.Y) < bottom && MathF.Max(a.Y, b.Y) > top)
                _taken.Add((MathF.Min(a.X, b.X) - reach, MathF.Max(a.X, b.X) + reach));
        }

        static bool Near(ReadOnlySpan<Vector2> route, float top, float bottom) {
            bool above = false, below = false;
            foreach (Vector2 point in route) {
                above |= point.Y < bottom;
                below |= point.Y > top;
            }
            return above && below;
        }
    }

    /// <summary>
    /// Where a route may matter to <see cref="Clear"/>: along the title's band as far as the title may move, and a little past it.
    /// A route farther off neither covers a place in the frame nor is the nearest to one.
    /// </summary>
    internal static (Vector2 Min, Vector2 Max) Reach(Vector2 title, Vector2 text, float middle, float width, float padding) {
        float room = MathF.Max(0, (width / 2) - padding - (text.X / 2)), side = (3 * Gap) + (text.X / 2), half = text.Y / 2;
        return (new(MathF.Min(title.X, middle - room) - side, title.Y - half), new(MathF.Max(title.X, middle + room) + side, title.Y + half));
    }

    /// <summary>The title's center, moved where a route runs through it; <paramref name="middle"/>, <paramref name="width"/> and <paramref name="padding"/> are the frame's.</summary>
    internal Vector2 Clear(float middle, float width, float padding) {
        if (_text.X <= 2 * Slack || _text.Y <= 2 * Slack || !Hit(_title.X, Gap + Slack))
            return _title;
        float room = (width / 2) - padding - (_text.X / 2);
        if (room < 0)
            return _title;
        float best = float.NaN;
        // Only an end of the joined spans is clear of every one of them.
        Join(middle - room - 1, middle + room + 1);
        foreach ((float low, float high) in _joined) {
            Consider(low);
            Consider(high);
        }
        return _title with { X = float.IsNaN(best) ? MostClearance(middle - room, middle + room) : best };

        void Consider(float x) {
            if (MathF.Abs(x - middle) > room)
                return;
            float distance = MathF.Abs(x - _title.X), nearest = MathF.Abs(best - _title.X);
            if (float.IsNaN(best) || distance < nearest || (distance == nearest && x < best))
                best = x;
        }
    }

    /// <summary>Joins the spans that reach into the range the title may move in; the others have no end there.</summary>
    private void Join(float from, float to) {
        _joined.Clear();
        foreach ((float Low, float High) span in _taken) {
            if (span.High >= from && span.Low <= to)
                _joined.Add(span);
        }

        Span<(float Low, float High)> spans = CollectionsMarshal.AsSpan(_joined);
        spans.Sort(static (a, b) => a.Low.CompareTo(b.Low));
        int last = 0;
        for (int i = 1; i < spans.Length; i++) {
            if (spans[i].Low < spans[last].High)
                spans[last].High = MathF.Max(spans[last].High, spans[i].High);
            else
                spans[++last] = spans[i];
        }
        CollectionsMarshal.SetCount(_joined, last + 1);
    }

    private bool Hit(float x, float inset) {
        foreach ((float low, float high) in _taken) {
            if (x > low + inset && x < high - inset)
                return true;
        }
        return false;
    }

    /// <summary>Mermaid's <c>bestClearanceX</c>: the uncrossed center with the most clearance, at a bound or midway between routes; the nearest, then the left, on a tie.</summary>
    private float MostClearance(float low, float high) {
        CollectionsMarshal.AsSpan(_taken).Sort(static (a, b) => a.Low.CompareTo(b.Low));
        float x = _title.X, bestX = x, bestClearance = float.NegativeInfinity;
        Pick(low, Bound(low));
        Pick(high, Bound(high));
        float reach = _taken[0].High - Gap;
        for (int i = 1; i < _taken.Count; i++) {
            float start = _taken[i].Low + Gap, middle = (reach + start) / 2;
            if (middle > low && middle < high)
                Pick(middle, (start - reach) / 2);
            reach = MathF.Max(reach, _taken[i].High - Gap);
        }
        return bestX;

        void Pick(float c, float clearance) {
            if (clearance < -Slack)
                return;
            float order = bestClearance - clearance;
            if (order == 0)
                order = MathF.Abs(c - x) - MathF.Abs(bestX - x);
            if (order == 0)
                order = c - bestX;
            if (order < 0)
                (bestClearance, bestX) = (clearance, c);
        }

        float Bound(float c) {
            float least = float.PositiveInfinity;
            foreach ((float a, float b) in _taken)
                least = MathF.Min(least, MathF.Max(a + Gap - c, c - b + Gap));
            return least;
        }
    }
}
