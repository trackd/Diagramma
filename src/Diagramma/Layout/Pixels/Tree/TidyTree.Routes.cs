namespace Diagramma.Layout.Pixels.Tree;

/// <summary>A box side an edge leaves or enters by.</summary>
internal enum TreeSide : byte { Top, Bottom, Left, Right }

internal sealed partial class TidyTree {
    /// <summary>An edge's route in the shared point list, its ports, the tree direction of a tree edge, and where the trunk it shares splits (0 for midway).</summary>
    private readonly record struct RoutedEdge(int Start, int Count, TreeSide From, TreeSide To, TreeDirection Direction, bool IsTree, bool SelfLoop, double Split = 0, bool Own = false, bool Crowded = false);

    /// <summary>The port point on <paramref name="box"/> where an edge in <paramref name="direction"/> leaves or enters (portPointOnBox).</summary>
    private static (double X, double Y) Port(in TreeRect box, TreeDirection direction, bool exit) {
        bool useMax = exit ? Sign(direction) > 0 : Sign(direction) < 0;
        return Horizontal(direction)
            ? (useMax ? box.X1 : box.X0, (box.Y0 + box.Y1) / 2)
            : ((box.X0 + box.X1) / 2, useMax ? box.Y1 : box.Y0);
    }

    /// <summary>A tree edge, port to port; stepped routing adds a bus at mid-depth (routeTreeEdge), or <paramref name="split"/> past the parent.</summary>
    private static void RouteTreeEdge(TreeDirection direction, in TreeRect source, in TreeRect target, TreeRouting routing, double split, List<(double X, double Y)> points, out TreeSide from, out TreeSide to) {
        (from, to) = (Exit(direction), Entry(direction));
        (double X, double Y) start = Port(source, direction, exit: true);
        (double X, double Y) end = Port(target, direction, exit: false);
        points.Add(start);
        if (routing == TreeRouting.Stepped) {
            if (!Horizontal(direction)) {
                double midY = split > 0 ? start.Y + (split * Sign(direction)) : (start.Y + end.Y) / 2;
                points.Add((start.X, midY));
                points.Add((end.X, midY));
            }
            else {
                double midX = split > 0 ? start.X + (split * Sign(direction)) : (start.X + end.X) / 2;
                points.Add((midX, start.Y));
                points.Add((midX, end.Y));
            }
        }
        points.Add(end);
    }

    private static ((double X, double Y) Point, TreeSide Side) ExitPoint(in TreeRect box, double dx, double dy) {
        double hw = (box.X1 - box.X0) / 2, hh = (box.Y1 - box.Y0) / 2;
        double tx = dx == 0 ? double.PositiveInfinity : hw / Math.Abs(dx);
        double ty = dy == 0 ? double.PositiveInfinity : hh / Math.Abs(dy);
        double t = Math.Min(tx, ty);
        TreeSide side = tx <= ty ? (dx >= 0 ? TreeSide.Right : TreeSide.Left) : (dy >= 0 ? TreeSide.Bottom : TreeSide.Top);
        return ((box.X0 + hw + (dx * t), box.Y0 + hh + (dy * t)), side);
    }

    /// <summary>A link from a box to itself, out of one side and back in there; the side.</summary>
    private static TreeSide RouteLoop(TreeRect box, SelfLoop loop, bool horizontal, List<(double X, double Y)> points) {
        double along = (horizontal ? box.X1 - box.X0 : box.Y1 - box.Y0) * loop.Along;
        double side = horizontal ? (loop.Near ? box.Y0 : box.Y1) : loop.Near ? box.X0 : box.X1, outside = loop.Near ? side - loop.Outside : side + loop.Outside;
        Add(side, -along);
        Add(outside, -along);
        Add(outside, along);
        Add(side, along);
        return horizontal ? (loop.Near ? TreeSide.Top : TreeSide.Bottom) : loop.Near ? TreeSide.Left : TreeSide.Right;

        void Add(double across, double from) {
            points.Add(horizontal ? (box.CenterX + from, across) : (across, box.CenterY + from));
        }
    }

    /// <summary>Any other edge: straight from border to border along the centres (routeNonTreeEdge).</summary>
    private static void RouteNonTreeEdge(in TreeRect source, in TreeRect target, List<(double X, double Y)> points, out TreeSide from, out TreeSide to) {
        double dx = (target.X0 + target.X1 - source.X0 - source.X1) / 2;
        double dy = (target.Y0 + target.Y1 - source.Y0 - source.Y1) / 2;
        if (dx == 0 && dy == 0)
            dx = 1;
        ((double X, double Y) Point, TreeSide Side) a = ExitPoint(source, dx, dy);
        ((double X, double Y) Point, TreeSide Side) b = ExitPoint(target, -dx, -dy);
        points.Add(a.Point);
        points.Add(b.Point);
        (from, to) = (a.Side, b.Side);
    }

    /// <summary>
    /// Edge label placement (routes.ts): each label takes the first clear candidate beside its edge, else the nearest clear
    /// place outward along the edge's normal. The outward search is quadratic, so once <see cref="WorkBudget"/> box tests are
    /// spent a label takes its first candidate, as the search does when it finds nothing clear.
    /// </summary>
    private sealed class LabelPlacer {
        internal const double Gap = 4;
        private const double ClearSlack = 0.25, OwnEps = 1e-6;

        private readonly TidyTreeGraph _graph;
        private readonly RoutedEdge[] _routed;
        private readonly List<(double X, double Y)> _points;
        private readonly TreeRect[] _boxes;
        private readonly List<TreeRect> _markers = [], _placed = [];
        private long _work;

        internal long Work => _work;

        internal LabelPlacer(TidyTreeGraph graph, RoutedEdge[] routed, List<(double X, double Y)> points, TreeRect[] boxes) {
            (_graph, _routed, _points, _boxes) = (graph, routed, points, boxes);
        }

        private enum Slot : byte { Label, Start, End }

        private static double Depth(double width, double height, bool horizontal) => horizontal ? width : height;

        private static (double Start, double End) EndReserves(in TreeEdge edge, double headRoom) =>
            (edge.StartMarkerLength, Math.Max(edge.EndMarkerLength, headRoom));

        /// <summary>The depth a tree edge's labels need between parent and child (edgeLabelDepth).</summary>
        internal static double LabelDepth(in TreeEdge edge, bool horizontal, double headRoom, bool stepped) {
            double dm = edge.HasLabel ? Depth(edge.LabelWidth, edge.LabelHeight, horizontal) : 0;
            double ds = edge.HasStart ? Depth(edge.StartWidth, edge.StartHeight, horizontal) : 0;
            double de = edge.HasEnd ? Depth(edge.EndWidth, edge.EndHeight, horizontal) : 0;
            if (dm == 0 && ds == 0 && de == 0)
                return 0;
            if (ds == 0 && de == 0)
                return dm;
            (double start, double end) = EndReserves(edge, headRoom);
            if (dm == 0 && !stepped) {
                double startSpan = ds > 0 ? start + ds + Gap : start;
                double endSpan = de > 0 ? end + de + Gap : end;
                return startSpan + endSpan + Gap;
            }
            double startHalf = ds > 0 ? start + ds + (2 * Gap) + (dm / 2) : start + (dm / 2);
            double endHalf = de > 0 ? end + de + (2 * Gap) + (dm / 2) : end + (dm / 2);
            return 2 * Math.Max(startHalf, endHalf);
        }

        /// <summary>The depth a tree edge needs for its label between the split of its trunk and the child.</summary>
        internal static double OwnDepth(in TreeEdge edge, bool horizontal, double headRoom, double split) =>
            split + (edge.HasLabel ? Depth(edge.LabelWidth, edge.LabelHeight, horizontal) + (3 * Gap) : 0) + OwnEnd(edge, horizontal, headRoom);

        /// <summary>The part of a tree edge its arrowhead and end label take.</summary>
        private static double OwnEnd(in TreeEdge edge, bool horizontal, double headRoom) =>
            Math.Max(EndReserves(edge, headRoom).End, Math.Max(edge.Mark, 12)) + Gap + (edge.HasEnd ? Depth(edge.EndWidth, edge.EndHeight, horizontal) + Gap : 0);

        /// <summary>The breadth a tree edge's labels need beside the child (edgeLabelBreadth).</summary>
        internal static double LabelBreadth(in TreeEdge edge, bool horizontal) => Math.Max(
            Math.Max(edge.HasLabel ? Depth(edge.LabelWidth, edge.LabelHeight, !horizontal) : 0, edge.HasStart ? Depth(edge.StartWidth, edge.StartHeight, !horizontal) : 0),
            edge.HasEnd ? Depth(edge.EndWidth, edge.EndHeight, !horizontal) : 0);

        private ReadOnlySpan<(double X, double Y)> Route(in RoutedEdge routed) =>
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_points).Slice(routed.Start, routed.Count);

        private static (double X, double Y) Outward(TreeSide side) => side switch {
            TreeSide.Left => (-1, 0),
            TreeSide.Right => (1, 0),
            TreeSide.Top => (0, -1),
            _ => (0, 1),
        };

        private static TreeRect MarkerEnvelope((double X, double Y) anchor, (double X, double Y) next, TreeSide side, double length, double width, bool follow) {
            double length0 = follow ? Math.Sqrt(((next.X - anchor.X) * (next.X - anchor.X)) + ((next.Y - anchor.Y) * (next.Y - anchor.Y))) : 0;
            (double ux, double uy) = length0 > 0 ? ((next.X - anchor.X) / length0, (next.Y - anchor.Y) / length0) : Outward(side);
            double tipX = anchor.X + (ux * length), tipY = anchor.Y + (uy * length);
            double spreadX = Math.Abs(uy) * width / 2, spreadY = Math.Abs(ux) * width / 2;
            return new TreeRect(Math.Min(anchor.X, tipX) - spreadX, Math.Min(anchor.Y, tipY) - spreadY, Math.Max(anchor.X, tipX) + spreadX, Math.Max(anchor.Y, tipY) + spreadY);
        }

        private bool Overlap(in TreeRect a, in TreeRect b) {
            _work++;
            return a.X0 < b.X1 - ClearSlack && b.X0 < a.X1 - ClearSlack && a.Y0 < b.Y1 - ClearSlack && b.Y0 < a.Y1 - ClearSlack;
        }

        private bool IsClear(in TreeRect rect, bool isEnd) {
            for (int i = 0; i < _graph.NodeCount; i++) {
                if (Overlap(rect, _boxes[i]))
                    return false;
            }
            foreach (TreeRect other in _placed) {
                if (Overlap(rect, other))
                    return false;
            }
            if (isEnd) {
                foreach (TreeRect marker in _markers) {
                    if (Overlap(rect, marker))
                        return false;
                }
            }
            return true;
        }

        private static bool SegmentCrosses((double X, double Y) a, (double X, double Y) b, in TreeRect rect) {
            double dx = b.X - a.X, dy = b.Y - a.Y, t0 = 0, t1 = 1;
            Span<(double P, double Q)> sides = [(-dx, a.X - rect.X0), (dx, rect.X1 - a.X), (-dy, a.Y - rect.Y0), (dy, rect.Y1 - a.Y)];
            foreach ((double p, double q) in sides) {
                if (Math.Abs(p) < OwnEps) {
                    if (q <= OwnEps)
                        return false;
                    continue;
                }
                double t = q / p;
                if (p < 0)
                    t0 = Math.Max(t0, t);
                else
                    t1 = Math.Min(t1, t);
            }
            return t1 - t0 > OwnEps;
        }

        private static TreeRect RectAt((double X, double Y) at, double width, double height) =>
            new(at.X - (width / 2), at.Y - (height / 2), at.X + (width / 2), at.Y + (height / 2));

        private bool IsClearOf((double X, double Y) at, double width, double height, bool isEnd, ((double X, double Y) A, (double X, double Y) B)? own) {
            TreeRect rect = RectAt(at, width, height);
            return IsClear(rect, isEnd) && !(own is { } segment && SegmentCrosses(segment.A, segment.B, rect));
        }

        private static (double X, double Y) Beside((double X, double Y) anchor, double ux, double uy, double width, double height, int sideSign) {
            double nx = -uy * sideSign, ny = ux * sideSign;
            double off = (((Math.Abs(nx) * width) + (Math.Abs(ny) * height)) / 2) + Gap;
            return (anchor.X + (nx * off), anchor.Y + (ny * off));
        }

        private static (double Fx, double Fy) Forward(TreeDirection direction) => direction switch {
            TreeDirection.TB => (0, 1),
            TreeDirection.BT => (0, -1),
            TreeDirection.LR => (1, 0),
            _ => (-1, 0),
        };

        private void Candidates(in TreeEdge edge, in RoutedEdge routed, Slot slot, double width, double height, Span<(double X, double Y)> into, out int count) {
            ReadOnlySpan<(double X, double Y)> points = Route(routed);
            (double X, double Y) first = points[0];
            (double X, double Y) last = points[^1];
            bool stepped = _graph.Routing == TreeRouting.Stepped;
            if (routed.IsTree) {
                (double fx, double fy) = Forward(routed.Direction);
                double gap = ((last.X - first.X) * fx) + ((last.Y - first.Y) * fy);
                if (slot == Slot.Label && routed.Split > 0) {
                    // On the link's own part, between the split and the head.
                    double middle = (gap - routed.Split - (2 * Gap) - OwnEnd(edge, Horizontal(routed.Direction), _graph.HeadRoom)) / 2;
                    middle += OwnEnd(edge, Horizontal(routed.Direction), _graph.HeadRoom);
                    into[0] = (last.X - (fx * middle), last.Y - (fy * middle));
                    count = 1;
                    return;
                }
                if (slot == Slot.Label) {
                    (double, double) onChild = (last.X - (fx * gap / 2), last.Y - (fy * gap / 2));
                    (double, double) onChord = ((first.X + last.X) / 2, (first.Y + last.Y) / 2);
                    (into[0], into[1]) = stepped ? (onChild, onChord) : (onChord, onChild);
                    count = 2;
                    return;
                }
                bool isStart = slot == Slot.Start;
                double depth = Horizontal(routed.Direction) ? width : height;
                (double startReserve, double endReserve) = EndReserves(edge, _graph.HeadRoom);
                double offset = isStart ? startReserve + Gap + (depth / 2) : gap - (endReserve + Gap + (depth / 2));
                count = 2;
                if (stepped) {
                    (double, double) anchor = isStart ? (first.X + (fx * offset), first.Y + (fy * offset)) : (last.X - (fx * (gap - offset)), last.Y - (fy * (gap - offset)));
                    double cross = ((last.X - first.X) * -fy) + ((last.Y - first.Y) * fx);
                    int preferred = isStart ? (cross > 1e-6 ? -1 : 1) : (cross < -1e-6 ? -1 : 1);
                    into[0] = Beside(anchor, fx, fy, width, height, preferred);
                    into[1] = Beside(anchor, fx, fy, width, height, -preferred);
                    return;
                }
                double dx = last.X - first.X, dy = last.Y - first.Y, len = Math.Sqrt((dx * dx) + (dy * dy));
                double ux = len > 0 ? dx / len : fx, uy = len > 0 ? dy / len : fy;
                double fraction = gap > 0 ? offset / gap : 0.5;
                (double, double) at = (first.X + (dx * fraction), first.Y + (dy * fraction));
                double dot = (-uy * fx) + (ux * fy);
                int side = isStart ? (dot >= 0 ? 1 : -1) : (dot <= 0 ? 1 : -1);
                into[0] = Beside(at, ux, uy, width, height, side);
                into[1] = Beside(at, ux, uy, width, height, -side);
                return;
            }
            if (routed.SelfLoop) {
                (double X, double Y) outer = points[1];
                (double X, double Y) outerEnd = points[2];
                (double ox, double oy) = Outward(routed.From);
                double x = ((outer.X + outerEnd.X) / 2) + (ox * ((width / 2) + Gap)), y = ((outer.Y + outerEnd.Y) / 2) + (oy * ((height / 2) + Gap));
                count = 1;
                if (slot != Slot.Label) {
                    double off = (slot == Slot.Start ? -1 : 1) * (Gap + ((ox != 0 ? edge.LabelHeight + height : edge.LabelWidth + width) / 2));
                    (x, y) = ox != 0 ? (x, y + off) : (x + off, y);
                }
                into[0] = (x, y);
                return;
            }
            if (slot == Slot.Label) {
                into[0] = ((first.X + last.X) / 2, (first.Y + last.Y) / 2);
                count = 1;
                if (routed.Own) {
                    // Between the marks, in the room kept for it.
                    double length = Math.Max(1, Math.Abs(last.X - first.X) + Math.Abs(last.Y - first.Y)), shift = (edge.OwnTail - edge.OwnHead) / 2 / length;
                    into[0] = (into[0].X + ((last.X - first.X) * shift), into[0].Y + ((last.Y - first.Y) * shift));
                }
                return;
            }
            {
                double dx = last.X - first.X, dy = last.Y - first.Y, len = Math.Sqrt((dx * dx) + (dy * dy));
                double ux = len > 0 ? dx / len : 1, uy = len > 0 ? dy / len : 0;
                double halfAlong = ((Math.Abs(ux) * width) + (Math.Abs(uy) * height)) / 2;
                (double startReserve, double endReserve) = EndReserves(edge, _graph.HeadRoom);
                bool isStart = slot == Slot.Start;
                double reserve = isStart ? startReserve : endReserve;
                double raw = reserve + Gap + halfAlong;
                double along = reserve > 0 && raw + halfAlong <= len ? raw : Math.Min(len / 2, raw);
                (double, double) at = isStart ? (first.X + (ux * along), first.Y + (uy * along)) : (last.X - (ux * along), last.Y - (uy * along));
                into[0] = Beside(at, ux, uy, width, height, 1);
                into[1] = Beside(at, ux, uy, width, height, -1);
                count = 2;
            }
        }

        private (double X, double Y) ClearBeyond((double X, double Y) anchor, double nx, double ny, double width, double height, bool isEnd, ((double X, double Y), (double X, double Y))? own) {
            TreeRect bounds = new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
            for (int i = 0; i < _graph.NodeCount; i++)
                bounds.Merge(_boxes[i]);
            foreach (TreeRect r in _placed)
                bounds.Merge(r);
            if (isEnd) {
                foreach (TreeRect r in _markers)
                    bounds.Merge(r);
            }
            if (bounds.X0 > bounds.X1)
                return anchor;
            double hw = width / 2, hh = height / 2;
            Span<(double X, double Y)> candidates = [
                (bounds.X1 + hw + Gap, anchor.Y),
                (bounds.X0 - hw - Gap, anchor.Y),
                (anchor.X, bounds.Y1 + hh + Gap),
                (anchor.X, bounds.Y0 - hh - Gap),
                default,
                default,
            ];
            Span<(double X, double Y)> corners = [(bounds.X0, bounds.Y0), (bounds.X1, bounds.Y0), (bounds.X0, bounds.Y1), (bounds.X1, bounds.Y1)];
            double halfProjection = (Math.Abs(nx) * hw) + (Math.Abs(ny) * hh);
            for (int s = 0; s < 2; s++) {
                double vx = s == 0 ? nx : -nx, vy = s == 0 ? ny : -ny, max = 0;
                foreach ((double X, double Y) c in corners)
                    max = Math.Max(max, ((c.X - anchor.X) * vx) + ((c.Y - anchor.Y) * vy));
                double distance = max + halfProjection + Gap;
                candidates[4 + s] = (anchor.X + (vx * distance), anchor.Y + (vy * distance));
            }
            // A stable sort by distance from the anchor.
            Span<int> order = [0, 1, 2, 3, 4, 5];
            Span<double> keys = stackalloc double[6];
            for (int i = 0; i < 6; i++)
                keys[i] = Math.Sqrt(((candidates[i].X - anchor.X) * (candidates[i].X - anchor.X)) + ((candidates[i].Y - anchor.Y) * (candidates[i].Y - anchor.Y)));
            for (int i = 1; i < 6; i++) {
                for (int j = i; j > 0 && keys[order[j]] < keys[order[j - 1]]; j--)
                    (order[j], order[j - 1]) = (order[j - 1], order[j]);
            }
            foreach (int i in order) {
                if (IsClearOf(candidates[i], width, height, isEnd, own))
                    return candidates[i];
            }
            return candidates[order[0]];
        }

        private (double X, double Y) Place(in TreeEdge edge, in RoutedEdge routed, Slot slot, double width, double height) {
            Span<(double X, double Y)> candidates = stackalloc (double, double)[2];
            Candidates(edge, routed, slot, width, height, candidates, out int count);
            bool isEnd = slot != Slot.Label;
            for (int i = 0; i < count; i++) {
                TreeRect rect = RectAt(candidates[i], width, height);
                if (IsClear(rect, isEnd)) {
                    _placed.Add(rect);
                    return candidates[i];
                }
            }
            (double X, double Y) chosen = candidates[0];
            if (routed.Own && slot == Slot.Label && AlongOwn(edge, routed, width, height) is { } along) {
                _placed.Add(RectAt(along, width, height));
                return along;
            }
            if (_work < WorkBudget) {
                // The slot's normal, and the segment the label must not sit on.
                ReadOnlySpan<(double X, double Y)> points = Route(routed);
                (double nx, double ny) = routed.SelfLoop ? Outward(routed.From) : (1, 0);
                ((double, double), (double, double))? own = null;
                if (!routed.SelfLoop) {
                    (double X, double Y) a = points[0];
                    (double X, double Y) b = points[^1];
                    if (points.Length >= 2 && slot == Slot.Start)
                        b = points[1];
                    else if (points.Length >= 2 && slot == Slot.End)
                        a = points[^2];
                    double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt((dx * dx) + (dy * dy));
                    if (len != 0)
                        (nx, ny) = (-dy / len, dx / len);
                    if (slot != Slot.Label && points.Length >= 2)
                        own = slot == Slot.Start ? (points[0], points[1]) : (points[^2], points[^1]);
                }
                chosen = SearchOutward(candidates[0], nx, ny, width, height, isEnd, own);
            }
            _placed.Add(RectAt(chosen, width, height));
            return chosen;
        }

        /// <summary>A clear place for the label of a link between a box and a group around it, off the middle but on the line and between its marks.</summary>
        private (double X, double Y)? AlongOwn(in TreeEdge edge, in RoutedEdge routed, double width, double height) {
            ReadOnlySpan<(double X, double Y)> points = Route(routed);
            (double X, double Y) a = points[0], b = points[^1];
            double length = Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y), half = (a.X == b.X ? height : width) / 2;
            double low = edge.OwnTail + half + Gap, high = length - edge.OwnHead - half - Gap;
            // A step is no longer than a label, so that one that fits between two others is found.
            int steps = Math.Clamp((int)((high - low) / half), 8, 4 * MostRows);
            for (int step = 1; high > low && step <= 2 * steps && _work < WorkBudget; step++) {
                double at = (((low + high) / 2) + ((high - low) / 2 * ((step + 1) / 2) / steps * ((step & 1) == 1 ? 1 : -1))) / length;
                (double X, double Y) place = (a.X + ((b.X - a.X) * at), a.Y + ((b.Y - a.Y) * at));
                if (IsClear(RectAt(place, width, height), isEnd: false))
                    return place;
            }
            return routed.Crowded ? ((a.X + b.X) / 2, (a.Y + b.Y) / 2) : null;
        }

        private (double X, double Y) SearchOutward((double X, double Y) anchor, double nx, double ny, double width, double height, bool isEnd, ((double X, double Y), (double X, double Y))? own) {
            double step = Math.Max(Math.Min(width, height), 8) + Gap;
            for (int ring = 1; ring <= 200 && _work < WorkBudget; ring++) {
                double distance = ring * step;
                for (int sign = 1; sign >= -1; sign -= 2) {
                    (double, double) candidate = (anchor.X + (nx * distance * sign), anchor.Y + (ny * distance * sign));
                    if (IsClearOf(candidate, width, height, isEnd, own))
                        return candidate;
                }
            }
            return _work < WorkBudget ? ClearBeyond(anchor, nx, ny, width, height, isEnd, own) : anchor;
        }

        /// <param name="result">What gets the places.</param>
        /// <param name="set">Labels that have a place already, by edge.</param>
        internal void PlaceAll(TidyTreeResult result, System.Numerics.Vector2?[]? set) {
            TreeEdge[] edges = _graph.Edges;
            for (int e = 0; e < edges.Length; e++) {
                ref readonly TreeEdge edge = ref edges[e];
                RoutedEdge routed = _routed[e];
                ReadOnlySpan<(double X, double Y)> points = Route(routed);
                if (points.Length < 2)
                    continue;
                bool follow = _graph.Routing == TreeRouting.Straight || (!routed.IsTree && !routed.SelfLoop);
                if (edge.StartMarkerLength > 0 || edge.StartMarkerWidth > 0)
                    _markers.Add(MarkerEnvelope(points[0], points[1], routed.From, edge.StartMarkerLength, edge.StartMarkerWidth, follow));
                if (edge.EndMarkerLength > 0 || edge.EndMarkerWidth > 0)
                    _markers.Add(MarkerEnvelope(points[^1], points[^2], routed.To, edge.EndMarkerLength, edge.EndMarkerWidth, follow));
            }
            for (int e = 0; e < edges.Length; e++) {
                ref readonly TreeEdge edge = ref edges[e];
                RoutedEdge routed = _routed[e];
                if (edge.HasLabel && set?[e] is { } place) {
                    result.Labels[e] = (place.X, place.Y);
                    _placed.Add(RectAt((place.X, place.Y), edge.LabelWidth, edge.LabelHeight));
                }
                else if (edge.HasLabel) {
                    result.Labels[e] = Place(edge, routed, Slot.Label, edge.LabelWidth, edge.LabelHeight);
                }

                if (edge.HasStart)
                    result.StartLabels[e] = Place(edge, routed, Slot.Start, edge.StartWidth, edge.StartHeight);
                if (edge.HasEnd)
                    result.EndLabels[e] = Place(edge, routed, Slot.End, edge.EndWidth, edge.EndHeight);
            }
        }
    }
}
