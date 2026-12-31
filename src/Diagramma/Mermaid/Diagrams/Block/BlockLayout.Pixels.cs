using System.Numerics;
using System.Runtime.InteropServices;
using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Block;

internal static partial class BlockLayout {
    /// <summary>The room a route needs between a composite's title and its first row, where tags widen the gaps.</summary>
    private const float Inset = PixelRouter.Clear * 1.6f;
    /// <summary>How far apart parallel edges between one pair of blocks are drawn.</summary>
    private const float ParallelGap = 8;

    /// <summary>What a route runs straight to its end where that has an arrowhead: the head, and the rounded corner before it.</summary>
    private const float HeadRun = 13;

    /// <summary>The length of a straight line with a head at both ends that leaves a piece of the line between them.</summary>
    private const float TwoHeads = (2 * HeadRun) + 8;
    /// <summary>Mermaid 13's margin around a block diagram (diagram-block layout/metrics.ts `margin`), until the host sets one.</summary>
    private const float BlockMargin = 5;
    /// <summary>The gap a tag keeps from a block border it slides off where the edge has room (Mermaid 13's `labelClearance`, #1362).</summary>
    private const float TagClearance = 2;
    /// <summary>Mermaid 13 never wraps a block or edge label (diagram-block layout/layout.ts: v12 passed <c>wrappingWidth: Infinity</c>).</summary>
    private const float NoWrap = float.PositiveInfinity;
    /// <summary>Half of Mermaid 13's <c>labelPatch</c> (16 × 8 px): the room around an edge label's text inside its tag.</summary>
    private static readonly Vector2 TagPatch = new(8, 4);

    /// <summary>A block's measured needs, then its place.</summary>
    private sealed class Cell(Item item) {
        internal readonly Item Item = item;
        internal PixelText? Text;
        /// <summary>The label's size; none for a label of spaces alone (`" "`), which Mermaid 13 measures as empty. A no-break space counts.</summary>
        internal Vector2 TextSize;
        internal Vector2 Size, Min, Max;
        internal float? Padding;
        /// <summary>The shape a leaf is drawn as.</summary>
        internal ShapeKind Shape = ShapeKind.Rectangle;
        internal List<Cell> Children = [];
        internal int Columns;
        internal int Column, Row;
        internal float ColumnWidth;
        /// <summary>A composite's title and the space below it, above its blocks.</summary>
        internal float Band;
        internal float[] Heights = [];
        /// <summary>What a label adds to the gutter after each column and each row; none of them has more until a label needs it.</summary>
        internal float[]? ColumnRoom, RowRoom;
        /// <summary>Where the gutter after each column and each row starts and ends, once a tag asks after the blocks were placed.</summary>
        internal (float Start, float End)[]? ColumnGutters, RowGutters;
        internal int Color = PixelScene.Foreground;
        internal int Part = -1;
    }

    /// <summary>What a line or a tag keeps off: a block, or the title of a composite (no <see cref="Block"/>).</summary>
    private struct Obstacle(Vector2 min, Vector2 max, Cell? block) {
        internal readonly Vector2 Min = min, Max = max;
        internal readonly Cell? Block = block;
        internal float Reach;
    }

    /// <summary>
    /// The part of a line that runs outside all the blocks, on <see cref="Side"/>: how far out, from where to where, and half the room its
    /// tag takes there.
    /// </summary>
    private readonly record struct OuterRun(Vector2 Side, float Out, float Low, float High, float Half, Cell From, Cell To);

    /// <summary>One end of a block's link to itself: where it meets the block, how far out it would run there, and how far it can.</summary>
    private readonly record struct End(Vector2 Port, Vector2 Side, float Wanted, float Out);

    private const float ThickLine = 3.5f;
    /// <summary>The rounded corner behind a loop's head.</summary>
    private const float LoopCorner = 6;
    /// <summary>How near a block has to be to stand in a loop's way.</summary>
    private const float LoopReach = 40;

    private static bool Draw(PixelChart chart, Group root, List<BoundaryEdge> edges, float? padding, out int straight) {
        straight = 0;
        float margin = chart.Options.HasMargin ? chart.Margin : BlockMargin;
        float top = chart.Begin(null, emptyHeight: margin);
        // The gutters are Mermaid 13's (diagram-block: `padding`, 8 by default): a route around a block runs down the middle of
        // one. A tag that would cover a block widens the one gutter it stands in (deliberate, block edges), so the blocks are
        // placed again; where that is not enough, every gutter takes the largest tag. An arrowhead on a turn, or two on a short
        // line, widen their one gutter too, after the tags and only while each of those keeps its place.
        Vector2 gap = new(padding ?? Gap(chart));
        var cell = new Cell(new Item(null) { Children = root }) { Padding = padding };
        if (!Measure(chart, cell))
            return false;
        var origin = new Vector2(margin, top);
        // Twice the usual share up to 250 edges. Past those most edges of a large diagram find none left either way, and twice as many took four seconds.
        // One budget of search steps for every pass; a pass more is made only when what is left has ample room for one: wider gaps take several times the steps.
        var work = new PixelRouter.SearchWork(edges.Count > 250 ? 1 : 2);
        int plain = 0;
        bool searched = true;
        var router = new PixelRouter { Work = work };
        var cells = new Dictionary<string, Cell>(StringComparer.Ordinal);
        var routes = new List<(List<Vector2> Route, BoundaryEdge Edge, Vector2 At)>();
        var pairs = new Dictionary<(string, string), int>();
        var captions = new List<(Vector2 Min, Vector2 Max)>();
        var obstacles = new List<Obstacle>();
        var outer = new List<OuterRun>();
        // Of each block, the corners its links to itself have taken; and the blocks with several of those.
        var loops = new Dictionary<Cell, int>();
        var repeated = new HashSet<string>(StringComparer.Ordinal);
        var beside = new List<(Vector2 Min, Vector2 Max)>();
        var once = new HashSet<string>(StringComparer.Ordinal);
        foreach (BoundaryEdge edge in edges) {
            if (!edge.Invisible && edge.From == edge.To && !once.Add(edge.From))
                repeated.Add(edge.From);
        }

        float clearance;
        // The gutters each tag stood in before the heads took room beside them, and what they took, to give back.
        List<(Cell Grid, int Index)?>? stood = null;
        var taken = new List<(float[] Widths, int Index, float Before)>();
        for (int pass = 0; ; pass++) {
            long left = work.Left;
            clearance = MathF.Min(PixelRouter.Clear, gap.X / 2);
            Fit(chart, cell, gap);
            if (MermaidLimits.Oversized(cell.Size)) {
                chart.Size = cell.Size;
                return false;
            }
            Place(chart, cell, origin, origin + cell.Size, gap);
            // Spaces around the blocks draw nothing, so the drawing ends at the blocks (diagram-block layout/layout.ts `boundsOf`).
            Trim(chart, cell);
            Paint(chart, cell, router, cells, true);
            Collect();
            if (!RouteEdges())
                return false;
            if (stood is null ? pass == 2 || (left - work.Left) * 6 > work.Left || !Widen(pass == 1) : taken.Count == 0 || !GiveBack())
                break;
            router = new PixelRouter { Work = work };
            plain = 0;
            routes.Clear();
            pairs.Clear();
            captions.Clear();
            outer.Clear();
            loops.Clear();
        }
        straight = plain;
        // Routes may run around the outside: make room on every side.
        Vector2 low = cell.Min, high = cell.Max;
        float outline = (chart.Options.Theme?.Tokens ?? ThemeTokens.Classic).StrokeWidth;
        foreach ((List<Vector2> route, BoundaryEdge edge, Vector2 at) in routes) {
            foreach (Vector2 point in route)
                (low, high) = (Vector2.Min(low, point - new Vector2(2)), Vector2.Max(high, point + new Vector2(2)));
            if (edge.Label.Length > 0) {
                Vector2 half = (chart.Wrap(edge.Label, Font(chart), NoWrap).Size / 2) + TagPatch;
                (low, high) = (Vector2.Min(low, at - half), Vector2.Max(high, at + half));
            }
        }
        // A head is wider than its line. It may stand in the margin, but not leave the drawing.
        foreach ((List<Vector2> route, BoundaryEdge edge, _) in routes) {
            float width = HeadLine(edge);
            Hold(PixelRouter.HeadBounds(edge.FromMarker, route[0], route[1], width, chart.Options.Theme));
            Hold(PixelRouter.HeadBounds(edge.ToMarker, route[^1], route[^2], width, chart.Options.Theme));
        }
        Vector2 shift = origin - low;
        Move(cell, shift);
        Paint(chart, cell, router, cells, false);
        var parts = new List<int>();
        foreach ((List<Vector2> route, BoundaryEdge edge, _) in routes) {
            int part = chart.Scene.Part(ScenePartKind.Edge, string.Empty, edge.Label, cells[edge.From].Part, cells[edge.To].Part, edge.FromMarker != edge.ToMarker, sourceSpan: edge.SourceSpan);
            parts.Add(part);
            var shifted = new Vector2[route.Count];
            for (int i = 0; i < shifted.Length; i++)
                shifted[i] = route[i] + shift;
            chart.Scene.Line(part, shifted);
            // Mermaid 13 draws an edge as wide as a block's outline (`strokeWidth`), and a thick one 3.5 px; a dotted one is 2 2 cut square
            // (diagram-block render/edges.ts dottedEdge).
            PixelRouter.Draw(chart.Scene, new List<Vector2>(shifted), edge.FromMarker, edge.ToMarker, PixelScene.Foreground,
                (edge.Thick ? ThickLine : outline) * PixelScene.LinePixel, edge.Dotted, pattern: edge.Dotted ? (2, 2) : null, heads: chart.Options.Theme, headFill: chart.Options.Theme?.Arrowhead);
        }
        chart.Scene.MarkHere();
        for (int i = 0; i < routes.Count; i++) {
            (_, BoundaryEdge edge, Vector2 at) = routes[i];
            if (edge.Label.Length == 0)
                continue;
            PixelText text = chart.Wrap(edge.Label, Font(chart), NoWrap);
            // Mermaid 13's tag (D626): the text plus `labelPatch`, rounded 6 px and bordered 1 px in the line colour.
            Vector2 middle = at + shift, half = (text.Size / 2) + TagPatch;
            chart.Scene.FillRectangle(middle - half, middle + half, 6, chart.Options.Theme?.EdgeLabelBackground ?? Behind(cell, middle));
            chart.Scene.StrokeRectangle(middle - half, middle + half, 6, PixelScene.Foreground, PixelScene.LinePixel);
            chart.Scene.Area(parts[i], middle - half, middle + half);
            chart.Block(text, middle.X, middle.Y - (text.Size.Y / 2), GeometryAnchor.Middle, (chart.Options.Theme?.EdgeLabelText ?? PixelScene.Foreground).Rgb, lineHeight: text.Font.LineHeight);
        }
        high += shift;
        return chart.Finish(high.X + margin, high.Y + margin);

        void Hold((Vector2 Min, Vector2 Max)? head) {
            if (head is { } box)
                (low, high) = (Vector2.Min(low, box.Min + new Vector2(margin)), Vector2.Max(high, box.Max - new Vector2(margin)));
        }

        // Every edge's route and the middle of its label; false for an end that is no block.
        bool RouteEdges() {
            searched = true;
            foreach (BoundaryEdge edge in edges) {
                plain += searched ? 0 : 1;
                searched = true;
                // Edges do not place blocks, so one that is not drawn does nothing.
                if (edge.Invisible)
                    continue;
                if (!cells.TryGetValue(edge.From, out Cell? from) || !cells.TryGetValue(edge.To, out Cell? to))
                    return false;
                (string, string) pair = string.CompareOrdinal(edge.From, edge.To) <= 0 ? (edge.From, edge.To) : (edge.To, edge.From);
                int lane = pairs.GetValueOrDefault(pair);
                pairs[pair] = lane + 1;
                PixelText? caption = edge.Label.Length > 0 ? chart.Wrap(edge.Label, Font(chart), NoWrap) : null;
                List<Vector2> route;
                Vector2 at;
                if (from == to && caption is not null) {
                    (route, at) = Outside(from, to, new(0, -1), new(1, 0), caption.Size);
                }
                else if (from == to) {
                    route = Loop(from, edge, lane);
                    at = PixelRouter.Middle(route);
                }
                else {
                    // Mermaid 13 (D441): a straight segment between the two centres, clipped at both outlines, its label at the
                    // centres' midpoint. Parallel edges, which Mermaid overlays, stand a little apart so each stays readable.
                    Vector2 a = (from.Min + from.Max) / 2, b = (to.Min + to.Max) / 2, d = b - a;
                    bool same = d == Vector2.Zero;
                    if (same)
                        d = new(0, 1);
                    Vector2 unit = Vector2.Normalize(d), across = new(-unit.Y, unit.X), offset = Vector2.Zero;
                    bool fits = true;
                    if (lane > 0) {
                        // Apart by the width of a tag across the line, so neither line nor tag hides the other, and inside both blocks.
                        float spacing = MathF.Max(ParallelGap, caption is null ? 0
                            : (MathF.Abs(across.X) * (caption.Size.X + (2 * TagPatch.X))) + (MathF.Abs(across.Y) * (caption.Size.Y + (2 * TagPatch.Y))) + 2);
                        float room = MathF.Min(Vector2.Dot(Vector2.Abs(across), (from.Max - from.Min) / 2), Vector2.Dot(Vector2.Abs(across), (to.Max - to.Min) / 2)) - 2;
                        float wanted = (lane + 1) / 2 * spacing;
                        fits = wanted <= room;
                        offset = across * (MathF.Min(wanted, MathF.Max(0, room)) * (lane % 2 == 1 ? 1 : -1));
                    }
                    Vector2 start = Clip(chart, from, a + offset, unit), end = same ? Clip(chart, to, b + offset, unit) : Clip(chart, to, b + offset, -unit);
                    // A straight line through the middle of another block would read as two edges, so that one keeps a route
                    // around it; so does a parallel edge with no room beside the others between the two blocks.
                    if (!fits || Crosses(start, end, from, to)) {
                        if (lane > 0) {
                            Vector2 way = Way(from, to);
                            Vector2 via = way.X != 0 ? new(0, lane % 2 == 1 ? -1 : 1) : new(lane % 2 == 1 ? -1 : 1, 0);
                            (route, at) = Outside(from, to, via, via, caption?.Size ?? Vector2.Zero);
                        }
                        else {
                            Vector2 way = Way(from, to);
                            route = Route(Side(chart, from, way), way, Side(chart, to, -way), -way);
                            at = PixelRouter.Middle(route);
                            // A tag on the way around stands in the middle of the gutter its run follows, or outside all the blocks.
                            if (caption is not null && !Center(route, ref at)) {
                                Vector2 via = way.X != 0 ? new(0, at.Y > (cell.Min.Y + cell.Max.Y) / 2 ? 1 : -1) : new(at.X > (cell.Min.X + cell.Max.X) / 2 ? 1 : -1, 0);
                                (route, at) = Outside(from, to, via, via, caption.Size);
                            }
                        }
                    }
                    else {
                        route = [start, end];
                        at = ((a + b) / 2) + offset;
                        float ls = Vector2.Dot(start - a, unit), lm = Vector2.Dot(at - offset - a, unit), le = Vector2.Dot(end - a, unit);
                        if (!(MathF.Min(ls, le) <= lm && lm <= MathF.Max(ls, le)))
                            at = (start + end) / 2;
                    }
                }
                if (caption is not null) {
                    Vector2 reach = (caption.Size / 2) + TagPatch;
                    bool Blocked(Vector2 point, float clearance) {
                        if (Covers(point - reach - new Vector2(clearance), point + reach + new Vector2(clearance)))
                            return true;
                        foreach ((Vector2 Min, Vector2 Max) other in captions) {
                            if (Overlaps(point - reach, point + reach, other.Min, other.Max))
                                return true;
                        }
                        return false;
                    }
                    // Mermaid 13 (#1362, `clearTag`) slides a tag that would sit on another block along its edge to the nearest clear
                    // spot that leaves both arrowheads in view, keeping `labelClearance` from the borders where the edge has room for
                    // it and none where it has not; where there is no such spot it stands halfway between the two
                    // outlines, or at the midpoint if that is covered too.
                    if (route.Count == 2 && Blocked(at, 0) && !Slide(TagClearance) && !Slide(0)
                        && Between.Lerp(route[0], route[1], 0.5f) is var half && !Blocked(half, 0)) {
                        at = half;
                    }
                    // In a narrow gutter the tag leaves the arrowhead in view rather than standing halfway.
                    if (route.Count == 2 && Vector2.Distance(route[0], route[1]) is var visible && Chord(route, reach) / 2 is var covered
                        && covered + Shown(edge.FromMarker) is var nearest && visible - covered - Shown(edge.ToMarker) is var furthest && nearest <= furthest) {
                        float place = Vector2.Distance(route[0], at), wanted = Math.Clamp(place, nearest, furthest);
                        if (wanted != place && Between.Lerp(route[0], route[1], wanted / visible) is var shown && !Blocked(shown, 0))
                            at = shown;
                    }

                    bool Slide(float clearance) {
                        Vector2 first = route[0], last = route[1];
                        float length = Vector2.Distance(first, last), middle = Vector2.Distance(first, at), keep = 10 + reach.Length();
                        // Along a very long edge in longer steps, so that the tries stay few.
                        float stride = MathF.Max(2, length / 16384);
                        for (float step = stride; step <= length; step += stride) {
                            float forward = middle + step, backward = middle - step;
                            bool any = false;
                            if (backward >= keep) {
                                any = true;
                                Vector2 candidate = Between.Lerp(first, last, backward / length);
                                if (!Blocked(candidate, clearance)) {
                                    at = candidate;
                                    return true;
                                }
                            }
                            if (forward <= length - keep) {
                                any = true;
                                Vector2 candidate = Between.Lerp(first, last, forward / length);
                                if (!Blocked(candidate, clearance)) {
                                    at = candidate;
                                    return true;
                                }
                            }
                            if (!any)
                                break;
                        }
                        return false;
                    }
                    captions.Add((at - reach, at + reach));
                    router.AddArea(at - reach, at + reach);
                }
                routes.Add((route, edge, at));
            }
            plain += searched ? 0 : 1;
            return true;
        }

        // Makes room for the tags that have none: in the gutter each stands in, or in every one. Where every tag has room, for the arrowheads.
        bool Widen(bool everywhere) {
            bool widened = false;
            Vector2 largest = gap;
            foreach ((List<Vector2> route, BoundaryEdge edge, Vector2 at) in routes) {
                if (edge.Label.Length == 0)
                    continue;
                Vector2 size = chart.Wrap(edge.Label, Font(chart), NoWrap).Size, needed = size + (2 * TagPatch) + new Vector2(Shown(edge.FromMarker) + Shown(edge.ToMarker));
                largest = Vector2.Max(largest, needed);
                if (!Cramped(route, at, (size / 2) + TagPatch, Shown(edge.FromMarker) + Shown(edge.ToMarker)))
                    continue;
                widened = everywhere || Gutter(cells[edge.From], cells[edge.To], route, at, needed) || widened;
            }
            if (!widened) {
                // Room for heads after room for a tag could send its route another way and leave the tag's gutter empty: it is given back then.
                if (everywhere)
                    stood = TagGutters();
                foreach ((List<Vector2> route, BoundaryEdge edge, Vector2 at) in routes) {
                    // A straight line shorter than its two heads: each would lie on the other.
                    if (route.Count == 2 && edge.FromMarker != EdgeMarker.None && edge.ToMarker != EdgeMarker.None && Vector2.Distance(route[0], route[1]) < TwoHeads)
                        widened = Gutter(cells[edge.From], cells[edge.To], route, at, new Vector2(TwoHeads)) || widened;
                    widened = Turns(route, edge.ToMarker, route.Count - 1, -1) || widened;
                    widened = Turns(route, edge.FromMarker, 0, 1) || widened;
                }
                return widened;
            }
            if (!everywhere)
                return true;
            gap = largest;
            foreach (Cell block in cells.Values)
                (block.ColumnRoom, block.RowRoom) = (null, null);
            (cell.ColumnRoom, cell.RowRoom) = (null, null);
            return true;
        }

        // The gutter each tag stands in on its way around the blocks; none for one outside them, on a straight line or absent.
        List<(Cell Grid, int Index)?> TagGutters() {
            var gutters = new List<(Cell Grid, int Index)?>(routes.Count);
            foreach ((List<Vector2> route, BoundaryEdge edge, Vector2 at) in routes) {
                bool rows = Level(route, at) is not { } run || route[run].Y == route[run - 1].Y;
                gutters.Add(edge.Label.Length > 0 && route.Count != 2 && Strip(at, rows) is { } strip ? (strip.Grid, strip.Index) : null);
            }
            return gutters;
        }

        // Takes the heads' room back where a tag left its gutter for it or has too little now; false when all of them are as they were.
        bool GiveBack() {
            List<(Cell Grid, int Index)?> stands = TagGutters();
            bool kept = true;
            for (int i = 0; i < stands.Count; i++)
                kept &= stands[i] == stood![i];
            foreach ((List<Vector2> route, BoundaryEdge edge, Vector2 at) in routes) {
                if (kept && edge.Label.Length > 0)
                    kept = !Cramped(route, at, (chart.Wrap(edge.Label, Font(chart), NoWrap).Size / 2) + TagPatch, Shown(edge.FromMarker) + Shown(edge.ToMarker));
            }
            if (kept)
                return false;
            for (int i = taken.Count - 1; i >= 0; i--)
                taken[i].Widths[taken[i].Index] = taken[i].Before;
            taken.Clear();
            return true;
        }

        // Widens the gutter in which a route turns so near its end that the arrowhead would lie on the turn.
        bool Turns(List<Vector2> route, EdgeMarker marker, int end, int inward) {
            if (marker == EdgeMarker.None || route.Count <= 2 || Vector2.Distance(route[end], route[end + inward]) >= HeadRun)
                return false;
            bool rows = route[end].X == route[end + inward].X;
            return Strip(route[end + inward], rows) is { } strip && Grow(strip.Grid, strip.Index, rows, (2 * HeadRun) - (rows ? gap.Y : gap.X));
        }

        // Whether a tag covers a block, or its straight line shows too little at either end.
        bool Cramped(List<Vector2> route, Vector2 at, Vector2 reach, float ends) {
            if (Covers(at - reach, at + reach))
                return true;
            return route.Count == 2 && route[0] != route[1] && Chord(route, reach) + ends - 1 > Vector2.Distance(route[0], route[1]);
        }

        // How much of a straight line a tag on it hides.
        static float Chord(List<Vector2> route, Vector2 reach) {
            var run = Vector2.Abs(route[1] - route[0]);
            return run.Length() * MathF.Min(run.X > 0 ? 2 * reach.X / run.X : float.PositiveInfinity, run.Y > 0 ? 2 * reach.Y / run.Y : float.PositiveInfinity);
        }

        // What stays in view of a line's end beside its tag: an arrowhead, or a short piece.
        static float Shown(EdgeMarker marker) {
            return marker == EdgeMarker.None ? 6 : 15;
        }

        // Widens the gutter a tag stands in: between the two blocks for a straight line, along the run it sits on for a route.
        bool Gutter(Cell from, Cell to, List<Vector2> route, Vector2 at, Vector2 needed) {
            Cell grid = cell;
            Vector2 room = needed - gap;
            bool rows;
            int index;
            if (route.Count != 2) {
                rows = Level(route, at) is not { } run || route[run].Y == route[run - 1].Y;
                if (Strip(at, rows) is not { } strip)
                    return false;
                (grid, index) = (strip.Grid, strip.Index);
            }
            else {
                Cell? first, last;
                while (true) {
                    (first, last) = (null, null);
                    foreach (Cell child in grid.Children) {
                        if (Holds(child, from))
                            first = child;
                        if (Holds(child, to))
                            last = child;
                    }
                    if (first is null || last is null || (first == last && first.Children.Count == 0))
                        return false;
                    if (first != last)
                        break;
                    grid = first;
                }
                rows = first.Row != last.Row;
                (int low, int high) = rows ? (Math.Min(first.Row, last.Row), Math.Max(first.Row, last.Row))
                    : first.Column < last.Column ? (first.Column + first.Item.Span - 1, last.Column) : (last.Column + last.Item.Span - 1, first.Column);
                index = low;
                float distance = float.PositiveInfinity;
                ReadOnlySpan<(float Start, float End)> gutters = GuttersOf(grid, rows);
                for (int i = low; i < high; i++) {
                    (float start, float end) = gutters[i];
                    float away = MathF.Abs(((start + end) / 2) - (rows ? at.Y : at.X));
                    if (away < distance)
                        (index, distance) = (i, away);
                }
                // Blocks with spaces between them already stand apart: only what is missing is added.
                Vector2 apart = needed - Vector2.Max(from.Min - to.Max, to.Min - from.Max);
                room = new(apart.X > 0 ? apart.X : room.X, apart.Y > 0 ? apart.Y : room.Y);
            }
            return Grow(grid, index, rows, rows ? room.Y : room.X);
        }

        // Gives a gutter at least this much more than its usual width; false when it has that already.
        bool Grow(Cell grid, int index, bool rows, float wanted) {
            float[] widths = rows ? grid.RowRoom ??= new float[grid.Heights.Length] : grid.ColumnRoom ??= new float[grid.Columns];
            if (widths[index] >= wanted)
                return false;
            if (stood is not null)
                taken.Add((widths, index, widths[index]));
            widths[index] = wanted;
            return true;
        }

        // Moves the run a tag stands on to the middle of its gutter; false when it follows none.
        bool Center(List<Vector2> route, ref Vector2 at) {
            if (Level(route, at) is not { } run)
                return true;
            bool rows = route[run].Y == route[run - 1].Y;
            if (Strip(at, rows) is not { } strip)
                return false;
            if (run == 1 || run == route.Count - 1)
                return true;
            Vector2 move = rows ? new(0, strip.Middle - at.Y) : new(strip.Middle - at.X, 0);
            (route[run - 1], route[run], at) = (route[run - 1] + move, route[run] + move, at + move);
            return true;
        }

        // The end of the run a point of a route stands on.
        static int? Level(List<Vector2> route, Vector2 at) {
            for (int i = 1; i < route.Count; i++) {
                if (Vector2.DistanceSquared(at, Vector2.Clamp(at, Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]))) < 0.01f)
                    return i;
            }
            return null;
        }

        // The gutter a point lies in, of the innermost composite around it that has one there, else of the diagram.
        (Cell Grid, int Index, float Middle)? Strip(Vector2 at, bool rows) {
            (Cell Grid, int Index, float Middle)? found = null;
            Cell? grid = cell;
            while (grid is not null) {
                ReadOnlySpan<(float Start, float End)> gutters = GuttersOf(grid, rows);
                float place = rows ? at.Y : at.X;
                for (int i = 0; i < gutters.Length; i++) {
                    (float start, float end) = gutters[i];
                    if (start <= place && place <= end) {
                        found = (grid, i, (start + end) / 2);
                        break;
                    }
                }
                Cell? inner = null;
                foreach (Cell child in grid.Children) {
                    if (child.Children.Count > 0 && Vector2.Clamp(at, child.Min, child.Max) == at)
                        inner = child;
                }
                grid = inner;
            }
            return found;
        }

        // Where the gutter after each row or column starts and ends: from the furthest block before it to the nearest one after it.
        static ReadOnlySpan<(float Start, float End)> GuttersOf(Cell grid, bool rows) {
            if ((rows ? grid.RowGutters : grid.ColumnGutters) is { } known)
                return known;
            var gutters = new (float Start, float End)[Math.Max(0, (rows ? grid.Heights.Length : grid.Columns) - 1)];
            gutters.AsSpan().Fill((rows ? grid.Min.Y : grid.Min.X, rows ? grid.Max.Y : grid.Max.X));
            foreach (Cell child in grid.Children) {
                int before = rows ? child.Row : child.Column + child.Item.Span - 1, after = (rows ? child.Row : child.Column) - 1;
                if (before < gutters.Length)
                    gutters[before].Start = MathF.Max(gutters[before].Start, rows ? child.Max.Y : child.Max.X);
                if (after >= 0)
                    gutters[after].End = MathF.Min(gutters[after].End, rows ? child.Min.Y : child.Min.X);
            }
            for (int i = 1; i < gutters.Length; i++)
                gutters[i].Start = MathF.Max(gutters[i].Start, gutters[i - 1].Start);
            for (int i = gutters.Length - 2; i >= 0; i--)
                gutters[i].End = MathF.Min(gutters[i].End, gutters[i + 1].End);
            return rows ? grid.RowGutters = gutters : grid.ColumnGutters = gutters;
        }

        static bool Holds(Cell cell, Cell wanted) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (cell == wanted)
                return true;
            foreach (Cell child in cell.Children) {
                if (Holds(child, wanted))
                    return true;
            }
            return false;
        }

        // Whether a box covers part of a block or of a composite's title.
        bool Covers(Vector2 low, Vector2 high) {
            ReadOnlySpan<Obstacle> all = CollectionsMarshal.AsSpan(obstacles);
            for (int i = Reaching(all, low.Y); i < all.Length && all[i].Min.Y < high.Y; i++) {
                if (Overlaps(low, high, all[i].Min, all[i].Max))
                    return true;
            }
            return false;
        }

        // The blocks and composites' titles from the top down, each with how far down it and those before it reach.
        void Collect() {
            obstacles.Clear();
            foreach (Cell other in cells.Values) {
                if (other.Children.Count == 0) {
                    obstacles.Add(new(other.Min, other.Max, other));
                }
                else if (other.Text is not null) {
                    (Vector2 min, Vector2 max) = Title(chart, other);
                    obstacles.Add(new(min, max, null));
                }
            }
            obstacles.Sort(static (a, b) => a.Min.Y.CompareTo(b.Min.Y));
            float reach = float.NegativeInfinity;
            foreach (ref Obstacle obstacle in CollectionsMarshal.AsSpan(obstacles))
                obstacle.Reach = reach = MathF.Max(reach, obstacle.Max.Y);
        }

        // The first of them that reaches down to a height; none before it does.
        static int Reaching(ReadOnlySpan<Obstacle> all, float height) {
            int low = 0, high = all.Length;
            while (low < high) {
                int middle = (low + high) / 2;
                if (all[middle].Reach < height)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }

        // A link of a block to itself, round one of its corners: the lower right, then the opposite one, then the others. Where nothing
        // stands beside the block it runs so far out that its heads are on straight pieces; a corner with that room goes first.
        List<Vector2> Loop(Cell block, BoundaryEdge edge, int lane) {
            int used = lane % 4 == 0 ? 0 : loops.GetValueOrDefault(block), best = -1;
            float least = float.PositiveInfinity;
            bool several = lane > 0 || repeated.Contains(edge.From);
            // The blocks close enough to be in its way, and the groups around it.
            Vector2 reach = new(LoopReach);
            beside.Clear();
            foreach (Cell other in cells.Values) {
                if (other == block || !Overlaps(block.Min - reach, block.Max + reach, other.Min, other.Max) || Within(other.Min, other.Max, block.Min, block.Max))
                    continue;
                beside.Add((other.Min, other.Max));
                if (other.Children.Count > 0 && other.Text is not null)
                    beside.Add(Title(chart, other));
            }
            for (int way = 0; way < 8; way++) {
                if ((used & (1 << (way / 2))) != 0)
                    continue;
                End first = At(way, true), last = At(way, false);
                float missing = first.Wanted - first.Out + last.Wanted - last.Out;
                if (missing < least - 0.01f)
                    (best, least) = (way, missing);
            }
            loops[block] = used | (1 << (best / 2));
            End start = At(best, true), end = At(best, false);
            // The search adds `clearance` to each end itself. An end on a slanted or round side is within the block's box, which the search
            // keeps clear of, so it starts at the box's side.
            Vector2 from = start.Port + (start.Side * MathF.Max(start.Out - clearance, Inset(start))), to = end.Port + (end.Side * MathF.Max(end.Out - clearance, Inset(end)));
            List<Vector2> route = Route(from, start.Side, to, end.Side);
            // No way round from so far out: close to the block, then.
            if (route.Count == 2)
                return Route(start.Port, start.Side, end.Port, end.Side);
            if (from != start.Port)
                route[0] = start.Port;
            if (to != end.Port)
                route[^1] = end.Port;
            return route;

            float Inset(End end) {
                return MathF.Max(Vector2.Dot(block.Min - end.Port, end.Side), Vector2.Dot(block.Max - end.Port, end.Side));
            }

            // One end of the loop round a corner (two ways round each), and how far out it can run there.
            End At(int way, bool first) {
                Vector2 across = new(way / 2 % 2 == 0 ? 1 : -1, 0), down = new(0, way / 2 is 0 or 3 ? 1 : -1);
                (Vector2 side, Vector2 other) = way % 2 == 0 == first ? (across, down) : (down, across);
                EdgeMarker marker = first ? edge.FromMarker : edge.ToMarker;
                Vector2 port = Side(chart, block, side), middle = (block.Min + block.Max) / 2;
                float wide = 0, wanted = clearance;
                if (PixelRouter.HeadBounds(marker, Vector2.Zero, Vector2.UnitX, HeadLine(edge), chart.Options.Theme) is { } head)
                    (wide, wanted) = (head.Max.Y - head.Min.Y, MathF.Max(clearance, head.Max.X + LoopCorner));
                // Loops on both sides of a corner share the block's side: each keeps to its own half, a head's width from the other.
                if (several && (Vector2.Dot(block.Max - block.Min, Vector2.Abs(other)) / 2) - LoopCorner is var half && half > 0)
                    port = Clip(chart, block, middle + (other * MathF.Min(half, (MathF.Max(wide, ParallelGap) / 2) + 1)), side);
                return new(port, side, wanted, Math.Clamp(Ahead(port, side, other) - (ParallelGap / 2), clearance, wanted));
            }

            // How far it is from a point on the block's side to what stands before the half of that side the loop runs along.
            float Ahead(Vector2 port, Vector2 side, Vector2 toward) {
                float free = float.PositiveInfinity, from = Vector2.Dot(port, side);
                Vector2 along = Vector2.Abs(toward), corner = port + (toward * (Vector2.Dot(block.Max - block.Min, along) + PixelRouter.Clear));
                float low = MathF.Min(Vector2.Dot(port, along), Vector2.Dot(corner, along)), high = MathF.Max(Vector2.Dot(port, along), Vector2.Dot(corner, along));
                foreach ((Vector2 Min, Vector2 Max) other in beside) {
                    (float first, float last) = (Vector2.Dot(other.Min, side), Vector2.Dot(other.Max, side));
                    // The frame of a group around it, or a block on that side.
                    if (Within(block.Min, block.Max, other.Min, other.Max))
                        free = MathF.Min(free, MathF.Max(first, last) - from);
                    else if (MathF.Min(first, last) >= from - 0.01f && Vector2.Dot(other.Min, along) < high && Vector2.Dot(other.Max, along) > low)
                        free = MathF.Min(free, MathF.Min(first, last) - from);
                }
                return free;
            }

            static bool Within(Vector2 low, Vector2 high, Vector2 min, Vector2 max) {
                return Vector2.Clamp(low, min, max) == low && Vector2.Clamp(high, min, max) == high;
            }
        }

        float HeadLine(BoundaryEdge edge) {
            return (edge.Thick ? ThickLine : (chart.Options.Theme?.Tokens ?? ThemeTokens.Classic).StrokeWidth) * PixelScene.LinePixel;
        }

        List<Vector2> Route(Vector2 start, Vector2 leave, Vector2 end, Vector2 arrive) {
            if (router.TryRoute(start, leave, end, arrive, clearance, out List<Vector2> found) || !work.Spent)
                return found;
            // No search left for it: from side to side without looking what is in the way.
            searched = false;
            Span<Vector2> points = stackalloc Vector2[6];
            var s = new CompassRoutes.Port(start, leave, start, start);
            var e = new CompassRoutes.Port(end, arrive, end, end);
            int count = CompassRoutes.Route(in s, in e, points);
            return count > 1 ? [.. points[..count]] : found;
        }

        (List<Vector2> Route, Vector2 At) Outside(Cell startCell, Cell endCell, Vector2 leave, Vector2 arrive, Vector2 labelSize) {
            Vector2 outsideLow = cell.Min, outsideHigh = cell.Max;
            foreach ((Vector2 Min, Vector2 Max) captionBox in captions) {
                outsideLow = Vector2.Min(outsideLow, captionBox.Min);
                outsideHigh = Vector2.Max(outsideHigh, captionBox.Max);
            }
            Vector2 reserve = (labelSize / 2) + new Vector2(PixelRouter.Clear + 3);
            outsideLow -= reserve;
            outsideHigh += reserve;
            if (leave != arrive)
                outsideHigh.X = MathF.Max(outsideHigh.X, ((startCell.Min.X + startCell.Max.X) / 2) + labelSize.X + (PixelRouter.Clear * 2));
            Vector2 firstPoint = Plane(startCell, leave), lastPoint = Plane(endCell, arrive);
            Vector2 leaving = Side(chart, startCell, leave), entering = Side(chart, endCell, arrive);
            if (leave == arrive) {
                // Another line of the same block's keeps to the outside of those before it: from further along its side, on a track further out.
                var along = Vector2.Abs(new(leave.Y, leave.X));
                int before = 0;
                foreach (OuterRun run in outer) {
                    if (run.Side == leave && (run.From == startCell || run.To == startCell || run.From == endCell || run.To == endCell))
                        before++;
                }

                if (before > 0) {
                    float turn = Vector2.Dot(firstPoint - lastPoint, along) > 0 ? 1 : -1;
                    (firstPoint, leaving) = Beside(startCell, turn, firstPoint, leaving);
                    (lastPoint, entering) = Beside(endCell, -turn, lastPoint, entering);
                }
                float at = Vector2.Dot(firstPoint, leave), half = Vector2.Dot(labelSize, Vector2.Abs(leave)) / 2;
                float low = MathF.Min(Vector2.Dot(firstPoint, along), Vector2.Dot(lastPoint, along)), high = MathF.Max(Vector2.Dot(firstPoint, along), Vector2.Dot(lastPoint, along));
                for (bool moved = true; moved;) {
                    moved = false;
                    foreach (OuterRun run in outer) {
                        float apart = run.Half + half + PixelRouter.Clear;
                        // It only ever moves outwards, so this ends even where a float has no room for the difference.
                        if (run.Side == leave && run.Low < high && run.High > low && MathF.Abs(run.Out - at) < apart - 0.01f && run.Out + apart > at)
                            (at, moved) = (run.Out + apart, true);
                    }
                }
                firstPoint += leave * (at - Vector2.Dot(firstPoint, leave));
                lastPoint += leave * (at - Vector2.Dot(lastPoint, leave));
                outer.Add(new(leave, at, low, high, half, startCell, endCell));
                router.AddRoute([firstPoint, lastPoint]);

                (Vector2 Point, Vector2 Port) Beside(Cell block, float turn, Vector2 point, Vector2 port) {
                    float room = (Vector2.Dot(block.Max - block.Min, along) / 2) - ParallelGap;
                    Vector2 shift = along * (turn * MathF.Min(before * PixelRouter.Clear, room));
                    return room <= 0 ? (point, port) : (point + shift, Clip(chart, block, ((block.Min + block.Max) / 2) + shift, leave));
                }
            }
            List<Vector2> outsidePath = Route(leaving, leave, firstPoint, -leave);
            Vector2 labelPoint = (firstPoint + lastPoint) / 2;
            if (leave != arrive) {
                Vector2 corner = leave.Y != 0 ? new(lastPoint.X, firstPoint.Y) : new(firstPoint.X, lastPoint.Y);
                outsidePath.Add(corner);
                labelPoint = (firstPoint + corner) / 2;
            }
            outsidePath.Add(lastPoint);
            List<Vector2> arriving = Route(lastPoint, -arrive, entering, arrive);
            for (int i = 1; i < arriving.Count; i++)
                outsidePath.Add(arriving[i]);
            if (leave == arrive) {
                Shorten(outsidePath, labelPoint, leave);
                outsidePath.Reverse();
                Shorten(outsidePath, labelPoint, leave);
                outsidePath.Reverse();
            }
            return (outsidePath, labelPoint);

            Vector2 Plane(Cell endpoint, Vector2 side) {
                Vector2 center = (endpoint.Min + endpoint.Max) / 2;
                return side.X != 0 ? new(side.X < 0 ? outsideLow.X : outsideHigh.X, center.Y)
                    : new(center.X, side.Y < 0 ? outsideLow.Y : outsideHigh.Y);
            }
        }

        // A line that comes round a block to the track outside goes straight on to it, where nothing is in the way, instead of back to the
        // middle of its block first.
        void Shorten(List<Vector2> route, Vector2 label, Vector2 side) {
            var along = Vector2.Abs(new(side.Y, side.X));
            for (int i = 2; i + 2 < route.Count; i++) {
                // Out, back along the side, out to the track, and along that.
                Vector2 turn = route[i - 1], back = route[i] - turn, track = route[i + 1];
                if (MathF.Abs(Vector2.Dot(track, side) - outer[^1].Out) > 0.01f || Vector2.Dot(track - route[i], side) < 0.01f || MathF.Abs(Vector2.Dot(track - route[i], along)) > 0.01f || MathF.Abs(Vector2.Dot(back, side)) > 0.01f
                    || MathF.Abs(Vector2.Dot(route[i + 2] - track, side)) > 0.01f || Vector2.Dot(turn - route[i - 2], side) < 0.01f || MathF.Abs(Vector2.Dot(turn - route[i - 2], along)) > 0.01f) {
                    continue;
                }

                Vector2 corner = turn + (side * Vector2.Dot(track - turn, side));
                float at = Vector2.Dot(corner, along), end = Vector2.Dot(route[i + 2], along), tag = Vector2.Dot(label, along);
                if (Covers(Vector2.Min(turn, corner), Vector2.Max(turn, corner)) || (tag - at) * (tag - end) > 0)
                    return;
                float low = MathF.Min(at, end), high = MathF.Max(at, end), height = Vector2.Dot(corner, side);
                for (int k = 0; k < outer.Count - 1; k++) {
                    if (outer[k].Side == side && outer[k].Low < high && outer[k].High > low && MathF.Abs(outer[k].Out - height) < PixelRouter.Clear - 0.01f)
                        return;
                }

                route.RemoveRange(i - 1, 3);
                route.Insert(i - 1, corner);
                outer[^1] = outer[^1] with { Low = MathF.Min(outer[^1].Low, low), High = MathF.Max(outer[^1].High, high) };
                return;
            }
        }

        // Whether the segment passes through the middle half of a block other than its ends.
        bool Crosses(Vector2 first, Vector2 last, Cell start, Cell finish) {
            float bottom = MathF.Max(first.Y, last.Y);
            ReadOnlySpan<Obstacle> all = CollectionsMarshal.AsSpan(obstacles);
            for (int i = Reaching(all, MathF.Min(first.Y, last.Y)); i < all.Length && all[i].Min.Y <= bottom; i++) {
                Cell? other = all[i].Block;
                if (other is null || other == start || other == finish)
                    continue;
                Vector2 quarter = (all[i].Max - all[i].Min) / 4;
                if (SegmentMeets(first, last, all[i].Min + quarter, all[i].Max - quarter))
                    return true;
            }
            return false;
        }

        static bool SegmentMeets(Vector2 first, Vector2 last, Vector2 min, Vector2 max) {
            Vector2 delta = last - first;
            float low = 0, high = 1;
            for (int axis = 0; axis < 2; axis++) {
                float origin = axis == 0 ? first.X : first.Y, step = axis == 0 ? delta.X : delta.Y;
                float lower = axis == 0 ? min.X : min.Y, upper = axis == 0 ? max.X : max.Y;
                if (MathF.Abs(step) < 1e-6f) {
                    if (origin < lower || origin > upper)
                        return false;
                    continue;
                }
                float t0 = (lower - origin) / step, t1 = (upper - origin) / step;
                if (t0 > t1)
                    (t0, t1) = (t1, t0);
                (low, high) = (MathF.Max(low, t0), MathF.Min(high, t1));
                if (low > high)
                    return false;
            }
            return true;
        }

        static bool Overlaps(Vector2 min, Vector2 max, Vector2 otherMin, Vector2 otherMax) {
            return min.X < otherMax.X && max.X > otherMin.X && min.Y < otherMax.Y && max.Y > otherMin.Y;
        }
    }

    /// <summary>The fill of the innermost filled block around a point, else what is behind the drawing.</summary>
    private static int Behind(Cell cell, Vector2 point) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        int fill = cell.Item.Node is { } node && !node.Style.Fill.IsDefault ? node.Style.Fill.Rgb : PixelScene.Backdrop;
        foreach (Cell child in cell.Children) {
            if (child.Children.Count > 0 && Vector2.Clamp(point, child.Min, child.Max) == point && Behind(child, point) is var inner && inner != PixelScene.Backdrop)
                return inner;
        }
        return fill;
    }

    /// <summary>Reads a block's text and shape and gives its children their columns and rows; <see cref="Fit"/> sizes them.</summary>
    private static bool Measure(PixelChart chart, Cell cell) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        Item item = cell.Item;
        if (item.Children is not { } group) {
            if (item.Node is not { } node)
                return true;
            bool bold = ((node.Style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
            cell.Text = chart.Wrap(node.Label, node.Style.Font(Font(chart), chart.Font.Size / 16), NoWrap, bold);
            cell.TextSize = IsBlank(node.Label) ? Vector2.Zero : cell.Text.Size;
            if (!node.Style.Color.IsDefault)
                cell.Color = node.Style.Color.Paint;
            cell.Shape = Shape(chart, node.Shape);
            // A composite with nothing in it is its title's band and the padding, and nothing without a title (diagram-block layout/kinds.ts composite).
            cell.Size = item.Arrow != '\0' ? ArrowSize(chart, cell)
                : node.Shape != ShapeKind.Cluster ? LeafSize(chart, cell, cell.TextSize)
                : cell.TextSize == Vector2.Zero ? Vector2.Zero : cell.TextSize + new Vector2(2 * Padding(chart, cell));
            return true;
        }
        if (group.Items.Count == 0)
            return false;
        int columns = group.Columns;
        int spans = 0;
        foreach (Item child in group.Items)
            spans = checked(spans + child.Span);
        // Columns past the last block take no room (diagram-block layout/grid.ts `xSize`).
        columns = cell.Columns = columns == 0 ? spans : Math.Min(columns, spans);
        int column = 0, row = 0;
        foreach (Item child in group.Items) {
            var inner = new Cell(child) { Padding = cell.Padding };
            if (!Measure(chart, inner))
                return false;
            if (column >= columns) {
                column = 0;
                row++;
            }
            (inner.Column, inner.Row) = (column, row);
            column += child.Span;
            // A block wider than the rest of its row keeps its width, and the next one starts a row (layout/grid.ts `gridAdvance`).
            // Its composite grows to hold it (deliberate, a block wider than its row).
            cell.Columns = Math.Max(cell.Columns, column);
            cell.Children.Add(inner);
        }
        cell.Heights = new float[row + 1];
        if (item.Node is { } composite && !string.IsNullOrWhiteSpace(composite.Label)) {
            // Over the blocks, on one line; a wider title widens the composite.
            bool bold = ((composite.Style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
            cell.Text = chart.Wrap(composite.Label, composite.Style.Font(Font(chart), chart.Font.Size / 16), NoWrap, bold);
            if (!composite.Style.Color.IsDefault)
                cell.Color = composite.Style.Color.Paint;
        }
        return true;
    }

    /// <summary>Sizes a composite and those inside it: their columns, rows and gutters.</summary>
    private static void Fit(PixelChart chart, Cell cell, Vector2 gap) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (cell.Children.Count == 0)
            return;
        float tallest = cell.ColumnWidth = 0;
        foreach (Cell child in cell.Children) {
            Fit(chart, child, gap);
            // A block across several columns asks each for its share of the width, gaps not counted (diagram-block layout/grid.ts `maxChildSize`).
            cell.ColumnWidth = MathF.Max(cell.ColumnWidth, child.Size.X / child.Item.Span);
            tallest = MathF.Max(tallest, child.Size.Y);
        }
        // Mermaid gives every row of a block the height of the tallest one; spaces have none.
        Array.Fill(cell.Heights, tallest);
        float width = (cell.Columns * cell.ColumnWidth) + Gutters(cell.ColumnRoom, cell.Columns - 1, gap.X), pad = Pad(chart, cell);
        if (cell.Text is not null) {
            width = MathF.Max(width, cell.Text.Size.X);
            // The title stands `padding` above the blocks' own padding (diagram-block layout/kinds.ts composite); routes to the
            // first row run between the two.
            cell.Band = cell.Text.Size.Y + (gap.Y > PixelRouter.Clear * 2 ? MathF.Max(pad, Inset) : pad);
        }
        cell.Size = new(width + (2 * pad), Folds.Sum(cell.Heights) + Gutters(cell.RowRoom, cell.Heights.Length - 1, gap.Y) + (2 * pad) + cell.Band);
    }

    /// <summary>The width of a composite's first gutters together.</summary>
    private static float Gutters(float[]? room, int count, float gap) => (count * gap) + (room is null ? 0 : Folds.Sum(room.AsSpan(0, count)));

    /// <summary>Where a composite's title is written.</summary>
    private static (Vector2 Min, Vector2 Max) Title(PixelChart chart, Cell cell) {
        Vector2 size = cell.Text!.Size, min = new((cell.Min.X + cell.Max.X - size.X) / 2, cell.Min.Y + Pad(chart, cell));
        return (min, min + size);
    }

    /// <summary><c>block.padding</c>: 8 px unless the source sets it.</summary>
    private static float Padding(PixelChart chart, Cell cell) => cell.Padding ?? Gap(chart);

    /// <summary>The space a side around a composite's blocks (<c>block.padding</c>); the diagram itself has none.</summary>
    private static float Pad(PixelChart chart, Cell cell) => cell.Item.Node is null ? 0 : Padding(chart, cell);

    // `block.padding`'s default 8 between cells in every theme (diagram-block layout/metrics.ts `BLOCK_METRICS.padding`).
    private static float Gap(PixelChart chart) => 8 * (chart.Font.Size / 16);

    // The theme's `fontSize`: 14 px in the redux family, 16 px in the classic themes (core/src/theme/specs/redux.ts, classic.ts).
    private static LabelFont Font(PixelChart chart) => chart.Options.Theme?.Tokens.Font(chart.Font) ?? chart.Font;

    /// <summary>The shape a leaf is drawn as: Mermaid 13's outline of each kind (diagram-block layout/kinds.ts <c>SHAPE_OF</c>).</summary>
    private static ShapeKind Shape(PixelChart chart, ShapeKind shape) => shape switch {
        ShapeKind.Text or ShapeKind.Cluster => ShapeKind.Rectangle,
        ShapeKind.Parallelogram => PixelShapes.Mermaid13LeanRight,
        ShapeKind.ParallelogramAlternate => PixelShapes.Mermaid13LeanLeft,
        ShapeKind.Trapezoid => PixelShapes.Mermaid13Trapezoid,
        ShapeKind.TrapezoidAlternate => PixelShapes.Mermaid13TrapezoidAlternate,
        ShapeKind.Cylinder => PixelShapes.Mermaid13Cylinder,
        ShapeKind.Hexagon when Tokens(chart).HexagonSlant == ThemeTokens.Redux.HexagonSlant => PixelShapes.Mermaid13Hexagon,
        _ => shape,
    };

    private static ThemeTokens Tokens(PixelChart chart) => chart.Options.Theme?.Tokens ?? ThemeTokens.Classic;

    /// <summary>How far a diamond's tips are rounded and a double circle's rings stand apart; null draws the shape's own.</summary>
    private static float? CornerRadius(PixelChart chart, ShapeKind shape) => shape switch {
        ShapeKind.Decision when Tokens(chart).DiamondRadius > 0 => Tokens(chart).DiamondRadius,
        ShapeKind.DoubleCircle => Tokens(chart).DoubleCircleGap,
        _ => null,
    };

    /// <summary>
    /// A leaf about its label (shared/src/shapes/basic.ts, kit.ts <c>themePads</c>): the theme's own paddings, which in the classic
    /// themes are multiples of <c>block.padding</c>. A rounded block is sized as the square one.
    /// </summary>
    private static Vector2 LeafSize(PixelChart chart, Cell cell, Vector2 text) {
        ThemeTokens tokens = Tokens(chart);
        float scale = chart.Font.Size / 16, padding = Padding(chart, cell), host = 10 * scale;
        switch (cell.Shape) {
            case ShapeKind.Circle:
                return new(MathF.Max(text.Length() + tokens.CirclePadding.Of(padding, host), tokens.CircleMinDiameter * scale));
            case ShapeKind.DoubleCircle:
                return new(text.Length() + (2 * (tokens.DoubleCirclePadding.Of(padding, host) + tokens.DoubleCircleGap)));
            case ShapeKind.Decision:
                return new(text.X + text.Y + (2 * padding));
            case ShapeKind.Stadium: {
                float x = tokens.StadiumPaddingX.Of(padding, host), height = text.Y + tokens.StadiumPaddingY.Of(padding, host);
                float cap = MathF.Sqrt(MathF.Max(0, (height * height) - (text.Y * text.Y)));
                return new(MathF.Max(MathF.Max(text.X + (height / 4) + x, 1.5f * height), text.X + x + height - cap), height);
            }
            case ShapeKind.Hexagon or PixelShapes.Mermaid13Hexagon: {
                float height = text.Y + tokens.HexagonPaddingY.Of(padding, host);
                return new(text.X + (2 * height / tokens.HexagonSlant) + tokens.HexagonPaddingX.Of(padding, host), height);
            }
            case PixelShapes.Asymmetric: {
                float height = text.Y + tokens.OddPaddingY.Of(padding, host);
                return new(text.X + tokens.OddPaddingX.Of(padding, host) + (height / 4), height);
            }
            case ShapeKind.Subroutine:
                return text + new Vector2(tokens.SubroutinePaddingX.Of(padding, host) + (16 * scale), tokens.SubroutinePaddingY.Of(padding, host));
            case PixelShapes.Mermaid13Cylinder:
                return PixelShapes.CylinderSize(cell.Shape, text + new Vector2(tokens.CylinderPaddingX.Of(padding, host), tokens.CylinderPaddingY.Of(padding, host)));
            case >= PixelShapes.Mermaid13LeanRight and <= PixelShapes.Mermaid13TrapezoidAlternate: {
                // The one that is wide at the top is padded on each side.
                int sides = cell.Shape == PixelShapes.Mermaid13TrapezoidAlternate ? 2 : 1;
                float height = text.Y + (sides * padding);
                return new(text.X + (sides * tokens.LeanPaddingX.Of(padding, host)) + (height / 2), height);
            }
            default:
                // At least 12 px of label, and no other floor (kit.ts `box`).
                return new Vector2(MathF.Max(text.X, 12 * scale), text.Y) + (2 * new Vector2(tokens.NodePaddingX.Of(padding, host), tokens.NodePaddingY.Of(padding, host)));
        }
    }

    /// <summary>Whether a label is spaces and line breaks alone.</summary>
    private static bool IsBlank(ReadOnlySpan<char> label) => !label.ContainsAnyExcept(" \t\r\n");

    /// <summary>
    /// A block arrow's body about its label (diagram-block shapes/block-arrow.ts <c>arrowMetrics</c>): <c>block.padding</c> over and
    /// under it, and half that height and half the padding beside it. An arrow to sides across a corner reaches past its body.
    /// </summary>
    private static Vector2 ArrowSize(PixelChart chart, Cell cell) {
        float padding = Padding(chart, cell), height = cell.TextSize.Y + (2 * padding);
        return new Vector2(cell.TextSize.X + height + padding, height) + new Vector2(BlockArrows.IsMixed(cell.Item.Directions) ? 2 * padding : 0);
    }

    /// <summary>Shrinks the diagram's own bounds to what its blocks draw.</summary>
    private static void Trim(PixelChart chart, Cell root) {
        Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
        Buffer16<Vector2> outline = default;
        foreach (Cell child in root.Children) {
            if (child.Item.Node is null)
                continue;
            if (child.Item.Arrow == '\0') {
                (low, high) = (Vector2.Min(low, child.Min), Vector2.Max(high, child.Max));
                continue;
            }
            foreach (Vector2 point in outline[..ArrowOutline(chart, child, outline)])
                (low, high) = (Vector2.Min(low, point), Vector2.Max(high, point));
        }
        (root.Min, root.Max) = low.X <= high.X ? (low, high) : (root.Min, root.Min);
    }

    private static void Place(PixelChart chart, Cell cell, Vector2 min, Vector2 max, Vector2 gap) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        (cell.Min, cell.Max) = (min, max);
        (cell.ColumnGutters, cell.RowGutters) = (null, null);
        if (cell.Children.Count == 0) {
            // These keep their proportions; everything else fills its cell.
            if (cell.Shape is ShapeKind.Circle or ShapeKind.DoubleCircle or ShapeKind.Decision || cell.Item.Arrow != '\0') {
                Vector2 center = (min + max) / 2, size = cell.Size;
                // An arrow across several columns fills them (diagram-block layout/kinds.ts block-arrow).
                if (cell.Item.Arrow != '\0' && cell.Item.Span > 1)
                    size.X = MathF.Max(size.X, max.X - min.X);
                (cell.Min, cell.Max) = (center - (size / 2), center + (size / 2));
            }
            return;
        }
        float pad = Pad(chart, cell), width = (max.X - min.X - (pad * 2) - Gutters(cell.ColumnRoom, cell.Columns - 1, gap.X)) / cell.Columns;
        float extra = MathF.Max(0, max.Y - min.Y - cell.Size.Y) / cell.Heights.Length;
        foreach (Cell child in cell.Children) {
            int next = child.Column + child.Item.Span;
            float left = min.X + pad, y = min.Y + pad + cell.Band + Gutters(cell.RowRoom, child.Row, gap.Y);
            for (int row = 0; row < child.Row; row++)
                y += cell.Heights[row] + extra;
            Place(chart, child, new(left + (child.Column * width) + Gutters(cell.ColumnRoom, child.Column, gap.X), y),
                new(left + (next * width) + Gutters(cell.ColumnRoom, next - 1, gap.X), y + cell.Heights[child.Row] + extra), gap);
        }
    }

    private static void Move(Cell cell, Vector2 shift) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        (cell.Min, cell.Max) = (cell.Min + shift, cell.Max + shift);
        foreach (Cell child in cell.Children)
            Move(child, shift);
    }

    private static void Paint(PixelChart chart, Cell cell, PixelRouter router, Dictionary<string, Cell> cells, bool collect) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (cell.Item.Node is { } node)
            PaintBlock(chart, cell, node, router, cells, collect);
        foreach (Cell child in cell.Children)
            Paint(chart, child, router, cells, collect);
    }

    /// <summary>One block without those in it, on its own so that a level of nesting takes little stack.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void PaintBlock(PixelChart chart, Cell cell, Node node, PixelRouter router, Dictionary<string, Cell> cells, bool collect) {
        Vector2 center = (cell.Min + cell.Max) / 2, size = cell.Max - cell.Min;
        int stroke = node.Style.Stroke.IsDefault ? PixelScene.Foreground : node.Style.Stroke.Paint;
        int? fill = node.Style.Fill.IsDefault ? null : node.Style.Fill.Paint;
        float border = (chart.Options.Theme?.Tokens ?? ThemeTokens.Classic).StrokeWidth;
        if (collect) {
            cells[node.Id] = cell;
            if (cell.Children.Count == 0) {
                router.AddBox(cell.Min, cell.Max);
            }
            else {
                router.AddArea(cell.Min, cell.Max);
                if (cell.Text is not null) {
                    (Vector2 low, Vector2 high) = Title(chart, cell);
                    router.AddBox(low, high);
                }
            }
        }
        else {
            cell.Part = chart.Scene.Part(cell.Children.Count > 0 ? ScenePartKind.Group : ScenePartKind.Node, node.Id, node.Label, sourceSpan: node.SourceSpan, ast: node.Ast);
            if (cell.Children.Count > 0) {
                chart.Scene.Area(cell.Part, cell.Min, cell.Max);
            }
            else {
                PointBuffer outlineBuffer = default;
                Span<Vector2> outline = outlineBuffer;
                int count = cell.Item.Arrow != '\0' ? ArrowOutline(chart, cell, outline)
                    : PixelShapes.Outline(cell.Shape, center, size, outline, CornerRadius(chart, cell.Shape));
                chart.Scene.Area(cell.Part, outline[..count].ToArray());
            }
        }
        if (size == Vector2.Zero)
            return;
        (int Commands, int Labels) start = chart.Scene.Recorded;
        if (!collect && cell.Item.Arrow != '\0') {
            Arrow(chart, cell, fill, stroke, node.Style.LineWidth(border));
        }
        else if (!collect) {
            ShapeKind shape = cell.Shape;
            float? corner = CornerRadius(chart, shape);
            // A block and a composite at every depth cast the theme's shadow (render/paint.ts, on the node's and the frame's outline).
            if (chart.Options.Theme?.CastsShadow == true && fill is not null)
                chart.Scene.FillShadowShape(shape, center, size, corner, GraphDrawing.ShadowOffset(chart.Options.Theme), GraphDrawing.ShadowInk(chart.Options.Theme));
            PixelShapes.Draw(chart.Scene, shape, center, size, fill, stroke, node.Style.LineWidth(border), node.Style.StrokeDash, corner);
        }
        // The fill's opacity too: an author's, and the half that a composite in the classic family has (diagram-block render/paint.ts).
        chart.Scene.Fade(start, node.Style);
        if (!collect && cell.Text is { } text) {
            Vector2 at = cell.Children.Count > 0 || node.Shape == ShapeKind.Cluster ? new(center.X, (Title(chart, cell).Min.Y + Title(chart, cell).Max.Y) / 2) : cell.Item.Arrow != '\0' ? center : center + PixelShapes.LabelOffset(cell.Shape, size);
            if (!text.IsStyled && chart.Options.Theme is { Tokens.Family: not ThemeFamily.Classic }) {
                LabelFont font = text.Font;
                float lineHeight = font.LineHeight, y = at.Y - ((text.Lines.Count - 1) * lineHeight / 2);
                foreach ((string value, float width) in text.Lines) {
                    chart.Put(value, font, at.X, y, width, cell.Color, node.Style.Decoration ?? LabelDecoration.None, GeometryAnchor.Middle, alpha: node.Style.Opacity);
                    y += lineHeight;
                }
            }
            else {
                chart.Block(text, at.X, at.Y - (text.Size.Y / 2), GeometryAnchor.Middle, cell.Color, node.Style.Decoration ?? LabelDecoration.None, alpha: node.Style.Opacity);
            }
        }
    }

    /// <summary>The most points a block arrow's outline has.</summary>
    private const int ArrowPoints = 16;

    /// <summary>A block arrow: a thick arrow with its label on the shaft.</summary>
    private static void Arrow(PixelChart chart, Cell cell, int? fill, int stroke, float width) {
        Span<Vector2> points = stackalloc Vector2[ArrowPoints];
        points = points[..ArrowOutline(chart, cell, points)];
        if (fill is { } inside) {
            if (chart.Options.Theme?.CastsShadow == true)
                GraphDrawing.DropShadow(chart.Scene, points, chart.Options.Theme);
            chart.Scene.FillPolygon(points, inside);
        }
        chart.Scene.StrokePolygon(points, stroke, width);
    }

    /// <summary>A block arrow's outline, written to <paramref name="points"/>; returns how many points it has.</summary>
    private static int ArrowOutline(PixelChart chart, Cell cell, Span<Vector2> points) {
        if (BlockArrows.IsMixed(cell.Item.Directions))
            return MixedArrowOutline(chart, cell, points);
        // Mermaid 13's heads (diagram-block shapes/block-arrow.ts): half the height deep to a side, half the padding deep up or down.
        bool vertical = cell.Item.Arrow is '▲' or '▼';
        bool flip = cell.Item.Arrow is '▲' or '◀';
        Vector2 center = (cell.Min + cell.Max) / 2;
        Vector2 half = (cell.Max - cell.Min) / 2;
        float length = vertical ? half.Y : half.X;
        float across = vertical ? half.X : half.Y;
        float thin = Padding(chart, cell) / 2;
        float head = vertical ? thin : half.Y;
        float shaft = across - (vertical ? half.Y : thin);
        float tail = head - length;
        // Pointing right around the origin; then turned.
        int count = 0;
        if (cell.Item.Both) {
            points[count++] = new(-length, 0);
            points[count++] = new(tail, -across);
        }
        points[count++] = new(tail, -shaft);
        points[count++] = new(length - head, -shaft);
        points[count++] = new(length - head, -across);
        points[count++] = new(length, 0);
        points[count++] = new(length - head, across);
        points[count++] = new(length - head, shaft);
        points[count++] = new(tail, shaft);
        if (cell.Item.Both)
            points[count++] = new(tail, across);
        for (int i = 0; i < count; i++) {
            Vector2 point = flip ? -points[i] : points[i];
            points[i] = center + (vertical ? new(point.Y, point.X) : point);
        }
        return count;
    }

    /// <summary>
    /// Mermaid 13's four-way arrow with a head on each side the source names. Its outlines for two sides across a corner and for
    /// three sides are a triangle and a trapezoid that point to none of them (deliberate difference).
    /// </summary>
    private static int MixedArrowOutline(PixelChart chart, Cell cell, Span<Vector2> points) {
        Vector2 center = (cell.Min + cell.Max) / 2;
        float reach = Padding(chart, cell);
        Vector2 body = ((cell.Max - cell.Min) / 2) - new Vector2(reach);
        int mask = BlockArrows.Mask(cell.Item.Directions), count = 0;
        // Clockwise from the top left corner: each named side gets one tip.
        for (int side = 0; side < 4; side++) {
            (int bit, Vector2 way) = side switch {
                0 => (1, new Vector2(0, -1)),
                1 => (8, new Vector2(1, 0)),
                2 => (2, new Vector2(0, 1)),
                _ => (4, new Vector2(-1, 0)),
            };
            Vector2 along = new(-way.Y, way.X), middle = center + (way * body);
            points[count++] = middle - (along * body);
            if ((mask & bit) == 0)
                continue;
            // The head to a side is a third of the body's height; the one up or down leaves half that height at each corner.
            float half = way.X != 0 ? body.Y / 3 : body.X - body.Y;
            points[count++] = middle - (along * half);
            points[count++] = middle + (way * reach);
            points[count++] = middle + (along * half);
        }
        return count;
    }

    /// <summary>The middle of a side, on the shape's real outline.</summary>
    private static Vector2 Side(PixelChart chart, Cell cell, Vector2 way) {
        Vector2 center = (cell.Min + cell.Max) / 2, size = cell.Max - cell.Min, outside = center + (way * size);
        if (BlockArrows.IsMixed(cell.Item.Directions)) {
            int bit = way.X > 0 ? 8 : way.X < 0 ? 4 : way.Y > 0 ? 2 : 1;
            float inset = (BlockArrows.Mask(cell.Item.Directions) & bit) == 0 ? Padding(chart, cell) : 0;
            return center + (way * ((size / 2) - new Vector2(inset)));
        }
        if (cell.Item.Arrow != '\0' || cell.Children.Count > 0)
            return center + (way * size / 2);
        Span<Vector2> outline = stackalloc Vector2[PixelShapes.MaxPoints];
        outline = outline[..PixelShapes.Outline(cell.Shape, center, size, outline, CornerRadius(chart, cell.Shape))];
        return PixelShapes.Clip(outline, outside, center);
    }

    /// <summary>Where the ray from <paramref name="from"/> along <paramref name="unit"/> leaves the block's outline (Mermaid 13's <c>clipAt</c>).</summary>
    private static Vector2 Clip(PixelChart chart, Cell cell, Vector2 from, Vector2 unit) {
        Vector2 center = (cell.Min + cell.Max) / 2, size = cell.Max - cell.Min;
        Span<Vector2> outline = stackalloc Vector2[Math.Max(PixelShapes.MaxPoints, ArrowPoints)];
        if (cell.Item.Arrow != '\0' && cell.Children.Count == 0)
            outline = outline[..ArrowOutline(chart, cell, outline)];
        else
            outline = outline[..PixelShapes.Outline(cell.Shape, center, size, outline, CornerRadius(chart, cell.Shape))];
        float far = ((size.X + size.Y) * 2) + 1;
        return PixelShapes.Clip(outline, from + (unit * far), from);
    }

    /// <summary>The direction to leave in: across the gap between two blocks that overlap in the other direction.</summary>
    private static Vector2 Way(Cell from, Cell to) {
        Vector2 a = (from.Min + from.Max) / 2, b = (to.Min + to.Max) / 2;
        float gapX = MathF.Max(to.Min.X - from.Max.X, from.Min.X - to.Max.X), gapY = MathF.Max(to.Min.Y - from.Max.Y, from.Min.Y - to.Max.Y);
        bool horizontal = gapX > 0 && (gapY <= 0 || gapX > gapY);
        return horizontal ? new(b.X >= a.X ? 1 : -1, 0) : new(0, b.Y >= a.Y ? 1 : -1);
    }
}
