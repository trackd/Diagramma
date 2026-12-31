using System.Numerics;
using Diagramma.Layout.Pixels;
using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Architecture;

internal static partial class ArchitectureLayout {
    private const int MaxReroutedEdges = 200;

    private struct EdgePlacement {
        internal List<Vector2>? Points;
        internal PixelText? Text;
        internal Vector2 Caption;
        /// <summary>Halfway along the line between the two boxes' sides, where Mermaid hangs a straight line's label.</summary>
        internal Vector2 Middle;
        /// <summary>For a label beside its line, how far it is turned and the half of the upright box it covers; the box is empty for one on its line.</summary>
        internal float Angle;
        internal Vector2 Aside;
    }

    /// <summary>A service, junction or group; a group is laid out on its own and is one unit among its siblings.</summary>
    private sealed class Unit(int node) {
        internal readonly int Node = node;
        internal readonly List<Unit> Children = [];
        internal PixelText? Text;
        internal IconKind Icon;
        internal float GlyphSize, GlyphWidth;
        internal Vector2 Size;
        internal Vector2 BodySize;
        internal float? RequestedIconSize, Padding;
        internal float IconSize => RequestedIconSize ?? 80;
        /// <summary>The text that stands in for an icon (<c>service a "text"</c>).</summary>
        internal PixelText? IconText;
        /// <summary>From the icon's bottom to its label's top.</summary>
        internal float CaptionGap;
        internal float CaptionHeight => Text is null ? 0 : CaptionGap + Text.Size.Y;
        /// <summary>A service with an icon that its lines need more room beside than the icon has: a box round both.</summary>
        internal bool Framed => Icon != IconKind.None && (BodySize.X > IconSize || BodySize.Y > IconSize);
        /// <summary>Within its parent, then in the drawing.</summary>
        internal Vector2 Min;
        /// <summary>The first and last cell it takes on the grid.</summary>
        internal int Column, Row, LastColumn, LastRow;
        /// <summary>What a group is widened by for the ends on its sides.</summary>
        internal Vector2 Extra;
        /// <summary>The side of a group's icon (diagram-architecture layout/metrics.ts <c>groupIcon</c>).</summary>
        internal float GroupIcon => (Padding ?? 40) * 0.75f;
        /// <summary>Where a group's title starts, from its corner.</summary>
        internal Vector2 TitleOffset = new(10, 6);
        /// <summary>No place on the group's top had room for the title beside the lines.</summary>
        internal bool TitleCrossed;
        internal Vector2 Max => Min + Size;
        internal Vector2 Center => Min + (Size / 2);
    }

    /// <summary>
    /// Everything goes on a grid: an edge's ports say on which side of its source its target is (<c>Arrange</c>). Edges are
    /// then routed around the services, and the groups' titles set beside the lines that come through there.
    /// </summary>
    // The edges' scratch is taken here, apart from the drawing's loops, which then stay quick-jitted on a cold start: a method with
    // a loop and a stackalloc is fully optimised on its first call.
    private static bool Draw(PixelChart chart, List<Node> nodes, List<Edge> edges, List<IconKind> icons, List<(bool Row, List<int> Nodes)> aligned, Dictionary<int, PixelText>? richLabels, float? padding, float? iconSize, out int straight, out int simplified) {
        // Many edges go to the heap: the diagram says how many there are, and a full stack ends the process.
        Span<Vector2> terminals = edges.Count <= 256 ? stackalloc Vector2[edges.Count * 2] : new Vector2[edges.Count * 2];
        return Draw(chart, nodes, edges, icons, aligned, richLabels, padding, iconSize, terminals, out straight, out simplified);
    }

    private static bool Draw(PixelChart chart, List<Node> nodes, List<Edge> edges, List<IconKind> icons, List<(bool Row, List<int> Nodes)> aligned, Dictionary<int, PixelText>? richLabels, float? padding, float? iconSize,
        Span<Vector2> terminals, out int straight, out int simplified) {
        straight = simplified = 0;
        float top = chart.Begin(null, showTitle: false);
        var root = new Unit(-1);
        var units = new Unit[nodes.Count];
        // The label's first line has its middle one font size under the icon (diagram-architecture layout/metrics.ts `labelGap`).
        float captionGap = chart.Font.Size - (chart.Line / 2);
        for (int i = 0; i < nodes.Count; i++) {
            units[i] = new Unit(i) {
                Icon = icons[i],
                CaptionGap = captionGap,
                IconText = icons[i] == IconKind.Text ? Prepared(richLabels, IconTextKey + i) : null,
                RequestedIconSize = nodes[i].Shape == ShapeKind.Cluster ? null : iconSize,
                Padding = padding
            };
            if (nodes[i].IconGlyph is { } glyph) {
                float side = nodes[i].Shape == ShapeKind.Cluster ? units[i].GroupIcon : units[i].IconSize;
                float size = side * 0.5625f;
                if (size > 0) {
                    var font = new LabelFont { Size = size, Face = nodes[i].IconFace };
                    float width = font.Measure(glyph);
                    if (width > side) {
                        size *= side / width;
                        width = (font with { Size = size }).Measure(glyph);
                    }
                    (units[i].GlyphSize, units[i].GlyphWidth) = (size, width);
                }
            }
        }
        for (int i = 0; i < nodes.Count; i++) {
            (nodes[i].Parent < 0 ? root : units[nodes[i].Parent]).Children.Add(units[i]);
        }
        var routes = new EdgePlacement[edges.Count];
        for (int i = 0; i < edges.Count; i++) {
            if (edges[i].Label.Length > 0)
                routes[i].Text = Wrap(chart, edges[i].Label, float.PositiveInfinity, prepared: Prepared(richLabels, -i - 1));
        }

        float margin = padding ?? (chart.Margin + 32);
        if (chart.Options.Engine is not (GraphEngine.Default or GraphEngine.Compass) && nodes.Count > 0)
            return DrawByEngine(chart, top, margin, root, nodes, edges, units, richLabels, routes, out simplified);
        Arrange(chart, root, nodes, edges, units, aligned, richLabels, routes);
        Move(root, new(margin, top + margin - chart.Margin));
        PixelRouter router;
        var obstacles = new List<(Vector2 Min, Vector2 Max)>(units.Length * 2);
        // What Mermaid's router keeps off (compass.ts nodeSpace): a service with its label, a junction's square; and whose each is.
        var boxes = new List<(Vector2 Min, Vector2 Max)>(units.Length);
        var boxNodes = new List<int>(units.Length);
        CompassRoutes.Obstacles? compassObstacles = null;
        CompassRoutes.Space? space = null;
        // The ends that meet at one point on one side, gathered once: end 2i leaves edge i and end 2i + 1 arrives, and an end's
        // ordinal is its place among them. An end whose point is not a number meets none, as no comparison holds.
        int ends = edges.Count * 2;
        int[] rented = ArrayPool<int>.Shared.Rent(Math.Max(1, ends * 2));
        Span<int> meeting = rented.AsSpan(0, ends), ordinals = rented.AsSpan(ends, ends);
        List<PortBundle> bundles = Meetings(meeting, ordinals);
        for (int index = 0; index < edges.Count; index++) {
            terminals[index * 2] = Endpoint(index, true, meeting, ordinals);
            terminals[(index * 2) + 1] = Endpoint(index, false, meeting, ordinals);
        }
        for (int index = 0; index < edges.Count; index++)
            LineUp(index, meeting, terminals);
        ArrayPool<int>.Shared.Return(rented);
        Vector2 low, high;
        // One budget for every route of the render: both passes, and both clearances of an edge.
        var work = new PixelRouter.SearchWork();
        CaptionSpans? spans = null;
        for (bool titles = false; ; titles = true) {
            straight = 0;
            spans?.Placed.Clear();
            AddObstacles(titles);
            (low, high) = (root.Min, root.Max);
            for (int edgeIndex = 0; edgeIndex < edges.Count; edgeIndex++) {
                Edge edge = edges[edgeIndex];
                Vector2 leave = Way(edge.FromPort), arrive = Way(edge.ToPort);
                Vector2 from = terminals[edgeIndex * 2], to = terminals[(edgeIndex * 2) + 1];
                PixelText? text = routes[edgeIndex].Text;
                float clearance = EdgeClearance(edge, text);
                List<Vector2> route;
                bool noted = false;
                if (edge.From == edge.To && nodes[edge.From].Shape == ShapeKind.InitialState) {
                    route = JunctionLoop(from, edge, JunctionRadius(edgeIndex, edges, routes));
                }
                else if (edge.From != edge.To && Compass(edgeIndex, from, to) is { } simple) {
                    route = simple;
                    noted = true;
                    router.AddRoute(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(route));
                }
                else if (!router.TryRoute(from, leave, to, arrive, clearance, out route) && !router.TryRoute(from, leave, to, arrive, 4, out route) && work.Spent) {
                    // No search left for it: Mermaid's own route between the two sides, whatever it crosses.
                    route = Plain(edgeIndex, from, to);
                    straight++;
                }
                if (!noted)
                    space!.Add(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(route), Port(edge.From, edge.FromGroup, edge.FromPort, from).At, Port(edge.To, edge.ToGroup, edge.ToPort, to).At, text is not null);
                foreach (Vector2 point in route)
                    (low, high) = (Vector2.Min(low, point - new Vector2(4)), Vector2.Max(high, point + new Vector2(4)));
                Vector2 middle = text is null ? default : CaptionPosition(chart, route, text.Size, units, nodes, terminals, spans ??= new());
                if (text is not null)
                    router.AddBox(middle - (text.Size / 2), middle + (text.Size / 2));
                ref EdgePlacement placed = ref routes[edgeIndex];
                (placed.Points, placed.Caption) = (route, middle);
                placed.Middle = (Port(edge.From, edge.FromGroup, edge.FromPort, from).At + Port(edge.To, edge.ToGroup, edge.ToPort, to).At) / 2;
            }
            // Routing again round the titles doubles the work, so a drawing with many lines keeps its first routes.
            if (PlaceTitles(units, nodes, routes) || titles || edges.Count > MaxReroutedEdges)
                break;
        }
        if (spans is not null)
            PlaceCaptions(chart, units, nodes, edges, routes, terminals, spans, ref low, ref high);
        var shift = Vector2.Max(Vector2.Zero, root.Min - low);
        return Finish(chart, root, nodes, edges, routes, shift, high + shift, margin, alongRoute: false);

        List<PortBundle> Meetings(Span<int> meeting, Span<int> ordinals) {
            var points = new Dictionary<(Vector2 Way, Vector2 Point), int>();
            var bundles = new List<PortBundle>();
            var order = new List<(int Bundle, int Turn, float Leg, int End)>(meeting.Length);
            for (int end = 0; end < meeting.Length; end++) {
                Edge item = edges[end / 2];
                bool leaves = (end & 1) == 0;
                Vector2 way = Way(leaves ? item.FromPort : item.ToPort), point = End(leaves ? item.From : item.To, way, leaves ? item.FromGroup : item.ToGroup);
                if (float.IsNaN(point.X) || float.IsNaN(point.Y)) {
                    meeting[end] = -1;
                    continue;
                }
                if (!points.TryGetValue((way, point), out int bundle)) {
                    points.Add((way, point), bundle = bundles.Count);
                    bundles.Add(new());
                }
                PixelText? caption = routes[end / 2].Text;
                bundles[bundle] = bundles[bundle].With(leaves ? item.FromArrow : item.Arrow, caption is not null, CaptionRoom(item, caption, leaves ? item.FromPort : item.ToPort), !leaves && meeting[end - 1] == bundle);
                meeting[end] = bundle;
                // Which way the line turns off, and how far out: to the middle between two sides that face, to the other end's own
                // line, or a stub past the further of the two.
                Vector2 arrive = Way(leaves ? item.ToPort : item.FromPort), off = End(leaves ? item.To : item.From, arrive, leaves ? item.ToGroup : item.FromGroup) - point;
                float ahead = Vector2.Dot(off, way), across = way.X == 0 ? off.X : off.Y;
                float leg = arrive == way ? MathF.Max(ahead, 0) + CompassRoutes.Stub : ahead <= 0 ? CompassRoutes.Stub : arrive == -way ? ahead / 2 : ahead;
                int turn = MathF.Abs(across) < 0.5f ? 0 : MathF.Sign(across);
                order.Add((bundle, turn, turn < 0 ? leg : -leg, turn > 0 ? -end : end));
            }
            // The line that turns off first is the outermost on the side it turns to, so that no other crosses it on its way out;
            // of two that turn at one place, the one routed first, which the other keeps off.
            order.Sort();
            for (int i = 0, first = 0; i < order.Count; i++) {
                if (order[i].Bundle != order[first].Bundle)
                    first = i;
                ordinals[Math.Abs(order[i].End)] = i - first;
            }
            return bundles;
        }

        // Every end on a side meets its middle (compass.ts port), so the edges into one side merge into one trunk under one
        // arrowhead; an end on a group's side moves along it in line with the other end when that is a service or junction
        // (compass.ts inLine). Ends that would tell different things on one trunk (PortBundle.Apart) are spread along the side
        // instead, so that each still reads.
        Vector2 Endpoint(int edgeIndex, bool source, ReadOnlySpan<int> meeting, ReadOnlySpan<int> ordinals) {
            Edge edge = edges[edgeIndex];
            int node = source ? edge.From : edge.To, other = source ? edge.To : edge.From;
            Vector2 way = Way(source ? edge.FromPort : edge.ToPort);
            bool group = source ? edge.FromGroup : edge.ToGroup, otherGroup = source ? edge.ToGroup : edge.FromGroup;
            Vector2 point = End(node, way, group);
            if (nodes[node].Shape == ShapeKind.InitialState)
                return point;
            int end = (edgeIndex * 2) + (source ? 0 : 1);
            PortBundle bundle = meeting[end] < 0 ? default : bundles[meeting[end]];
            if (!bundle.Apart) {
                if (!group || nodes[node].Parent < 0 || (otherGroup && nodes[other].Parent >= 0))
                    return point;
                Unit holder = units[nodes[node].Parent];
                Vector2 toward = End(other, Way(source ? edge.ToPort : edge.FromPort), false);
                return way.X != 0 ? point with { Y = Math.Clamp(toward.Y, holder.Min.Y, holder.Max.Y) } : point with { X = Math.Clamp(toward.X, holder.Min.X, holder.Max.X) };
            }
            Unit unit = units[node], owner = group && nodes[node].Parent >= 0 ? units[nodes[node].Parent] : unit;
            Vector2 min = owner.Min, max = owner.Max;
            if (owner == unit && nodes[node].Shape != ShapeKind.Cluster) {
                min = new(unit.Center.X - (unit.BodySize.X / 2), unit.Min.Y);
                max = min + unit.BodySize;
            }
            float center = way.X == 0 ? point.X : point.Y;
            float low = way.X == 0 ? min.X : min.Y, high = way.X == 0 ? max.X : max.Y;
            float room = MathF.Max(0, MathF.Min(center - low, high - center) - PixelRouter.Clear);
            float step = MathF.Min(bundle.Pitch, room * 2 / (bundle.Count - 1));
            float offset = (ordinals[end] - ((bundle.Count - 1) / 2f)) * step;
            return point + (way.X == 0 ? new Vector2(offset, 0) : new Vector2(0, offset));
        }

        // An end alone on its service's side moves along it to where a spread end faces it, so that the line between them is straight.
        void LineUp(int index, ReadOnlySpan<int> meeting, Span<Vector2> terminals) {
            Edge edge = edges[index];
            int source = index * 2, target = source + 1;
            Vector2 way = Way(edge.FromPort), delta = terminals[target] - terminals[source];
            if (meeting[source] < 0 || meeting[target] < 0 || edge.From == edge.To || Way(edge.ToPort) != -way || Vector2.Dot(delta, way) <= 0)
                return;
            bool from = bundles[meeting[source]].Apart, to = bundles[meeting[target]].Apart;
            if (from == to)
                return;
            int mover = from ? target : source, node = from ? edge.To : edge.From;
            if (bundles[meeting[mover]].Count > 1 || (from ? edge.ToGroup : edge.FromGroup) || nodes[node].Shape is ShapeKind.InitialState or ShapeKind.Cluster)
                return;
            Unit unit = units[node];
            float off = way.X != 0 ? delta.Y : delta.X, half = ((way.X != 0 ? unit.BodySize.Y : unit.BodySize.X) / 2) - PixelRouter.Clear;
            if (MathF.Abs(off) <= half)
                terminals[mover] += (way.X != 0 ? new Vector2(0, off) : new Vector2(off, 0)) * (from ? -1 : 1);
        }

        // Mermaid's route between the two sides, kept off the services and the edges before it (CompassRoutes.RouteApart); null where
        // it still crosses a service, for the grid router to go round it.
        List<Vector2>? Compass(int edgeIndex, Vector2 from, Vector2 to) {
            Edge edge = edges[edgeIndex];
            (int fromNode, int toNode) = (Owner(edge.From, edge.FromGroup), Owner(edge.To, edge.ToGroup));
            if (fromNode == toNode)
                return null;
            CompassRoutes.Port s = Port(edge.From, edge.FromGroup, edge.FromPort, from), e = Port(edge.To, edge.ToGroup, edge.ToPort, to);
            Buffer16<Vector2> buffer = default;
            Span<Vector2> points = buffer;
            int count = work.Spent ? CompassRoutes.Route(in s, in e, points)
                : CompassRoutes.RouteApart(space!, edge.From, edge.To, in s, in e, Face(edge.From, edge.FromGroup, in s), Face(edge.To, edge.ToGroup, in e), routes[edgeIndex].Text?.Size.Y ?? 0, points);
            // The obstacles are all in before the first route: a grid over them finds the ones near each stretch.
            compassObstacles ??= new CompassRoutes.Obstacles(obstacles);
            if (!compassObstacles.Clear(points[..count]))
                return null;
            space!.Add(points[..count], points[0], points[count - 1], routes[edgeIndex].Text is not null);
            var route = new List<Vector2>(count);
            route.AddRange(points[..count]);
            Meet(route, 0, edge.FromPort, from);
            Meet(route, count - 1, edge.ToPort, to);
            return route;
        }

        List<Vector2> Plain(int edgeIndex, Vector2 from, Vector2 to) {
            Edge edge = edges[edgeIndex];
            CompassRoutes.Port s = Port(edge.From, edge.FromGroup, edge.FromPort, from), e = Port(edge.To, edge.ToGroup, edge.ToPort, to);
            Buffer16<Vector2> points = default;
            int count = CompassRoutes.Route(in s, in e, points);
            if (count < 2)
                return [from, to];
            var route = new List<Vector2>(count);
            route.AddRange(((ReadOnlySpan<Vector2>)points)[..count]);
            Meet(route, 0, edge.FromPort, from);
            Meet(route, count - 1, edge.ToPort, to);
            return route;
        }

        // An end on the side of all its service takes, its label and all, or of a junction's square, which its line runs on from.
        CompassRoutes.Port Port(int node, bool group, char port, Vector2 at) {
            Vector2 way = Way(port);
            Unit unit = units[Owner(node, group)];
            (Vector2 min, Vector2 max) = Square(unit);
            if (unit.Node == node)
                at = way.X != 0 ? new(way.X < 0 ? min.X : max.X, at.Y) : new(at.X, way.Y < 0 ? min.Y : max.Y);
            return new(at, way, min, max);
        }

        (Vector2 Min, Vector2 Max) Square(Unit unit) {
            return nodes[unit.Node].Shape != ShapeKind.InitialState ? (unit.Min, unit.Max)
            : (unit.Center - new Vector2(unit.IconSize / 2), unit.Center + new Vector2(unit.IconSize / 2));
        }

        // Where an end may move to along its side (compass.ts face): all of a group's border, and a service's icon, not its label.
        // Not at all at a junction, where Mermaid leaves the line's end in the air beside the point the others meet at.
        CompassRoutes.Port Face(int node, bool group, in CompassRoutes.Port port) {
            Unit unit = units[Owner(node, group)];
            if (unit.Node != node)
                return port;
            if (nodes[node].Shape == ShapeKind.InitialState)
                return port with { Min = port.At, Max = port.At };
            float middle = unit.Center.X, half = unit.BodySize.Y / 2;
            return port with { Min = new(MathF.Max(port.Min.X, middle - half), port.Min.Y), Max = new(MathF.Min(port.Max.X, middle + half), MathF.Min(port.Max.Y, port.Min.Y + unit.BodySize.Y)) };
        }

        // The route's end drawn on along its side's axis to the icon or the junction's point.
        static void Meet(List<Vector2> route, int index, char port, Vector2 end) {
            route[index] = port is 'L' or 'R' ? new(end.X, route[index].Y) : new(route[index].X, end.Y);
        }

        int Owner(int node, bool group) {
            return group && nodes[node].Parent >= 0 ? nodes[node].Parent : node;
        }

        // A title is in the way only when no place in its group's top is clear of the lines.
        void AddObstacles(bool titles) {
            router = new PixelRouter { Work = work };
            obstacles.Clear();
            boxes.Clear();
            boxNodes.Clear();
            compassObstacles = null;
            foreach (Unit unit in units) {
                if (nodes[unit.Node].Shape != ShapeKind.Cluster) {
                    (Vector2 min, Vector2 max) = Square(unit);
                    boxes.Add((min, max));
                    boxNodes.Add(unit.Node);
                }
                if (nodes[unit.Node].Shape == ShapeKind.InitialState)
                    continue;
                if (nodes[unit.Node].Shape != ShapeKind.Cluster) {
                    Box(new(unit.Center.X - (unit.BodySize.X / 2), unit.Min.Y), new(unit.Center.X + (unit.BodySize.X / 2), unit.Min.Y + unit.BodySize.Y));
                    if (unit.Text is not null && !unit.Framed)
                        Box(new(unit.Center.X - (unit.Text.Size.X / 2), unit.Min.Y + unit.BodySize.Y + unit.CaptionGap), new(unit.Center.X + (unit.Text.Size.X / 2), unit.Max.Y));
                }
                else {
                    if (!titles)
                        unit.TitleOffset = new(10, 6);
                    router.AddArea(unit.Min, unit.Max);
                    (Vector2 Min, Vector2 Max) heading = CaptionObstacle(chart, unit, nodes[unit.Node]);
                    if (titles && unit.TitleCrossed && heading.Max.X > heading.Min.X && heading.Max.Y > heading.Min.Y) {
                        Box(heading.Min, heading.Max);
                        boxes.Add((heading.Min, heading.Max));
                        boxNodes.Add(unit.Node);
                    }
                }
            }
            space = new CompassRoutes.Space(boxes, boxNodes, work);
        }

        void Box(Vector2 min, Vector2 max) {
            router.AddBox(min, max);
            obstacles.Add((min, max));
        }

        // On the service's border, or straight out from it on its group's.
        Vector2 End(int node, Vector2 way, bool group) {
            Unit unit = units[node], owner = group && nodes[node].Parent >= 0 ? units[nodes[node].Parent] : unit;
            if (nodes[node].Shape == ShapeKind.InitialState)
                return unit.Center;
            bool iconService = nodes[node].Shape != ShapeKind.Cluster;
            Vector2 unitCenter = iconService ? new(unit.Center.X, unit.Min.Y + (unit.BodySize.Y / 2)) : unit.Center;
            Vector2 ownerCenter = owner == unit ? unitCenter : owner.Center;
            Vector2 ownerSize = owner == unit && iconService ? unit.BodySize : owner.Size;
            if (owner == unit && iconService && way.Y > 0 && unit.Text is not null && !unit.Framed)
                return new(unitCenter.X, unit.Max.Y);
            return new(way.X == 0 ? unitCenter.X : ownerCenter.X + (way.X * ownerSize.X / 2), way.Y == 0 ? unitCenter.Y : ownerCenter.Y + (way.Y * ownerSize.Y / 2));
        }
    }

    private static Vector2 Way(char port) => port switch { 'L' => new(-1, 0), 'R' => new(1, 0), 'T' => new(0, -1), _ => new(0, 1) };

    private static PixelText Wrap(PixelChart chart, string text, float width, bool bold = false, PixelText? prepared = null) =>
        prepared ?? chart.Wrap(text, width, bold);

    // What is drawn under a service or in a group's corner. A node's own label is its part's: an untitled service's is its id,
    // the same string, and a text icon's is both of its texts, where the title alone goes under the square.
    private static PixelText? LabelText(PixelChart chart, Unit unit, Node node, float width, Dictionary<int, PixelText>? richLabels) =>
        Prepared(richLabels, unit.Node) ?? (node.Label.Length == 0 || unit.Icon == IconKind.Text || ReferenceEquals(node.Label, node.Id) ? null : chart.Wrap(node.Label, width));

    private static PixelText? Prepared(Dictionary<int, PixelText>? labels, int key) =>
        labels is not null && labels.TryGetValue(key, out PixelText? text) ? text : null;

    private static float NodeLabelWidth(bool group, float iconSize) => group ? float.PositiveInfinity : iconSize * 1.5f;

    private static void Block(PixelChart chart, PixelText text, float x, float top, GeometryAnchor anchor = GeometryAnchor.Start, int color = PixelScene.Foreground, LabelDecoration decoration = LabelDecoration.None, float? lineHeight = null) {
        if (text.IsStyled) {
            float center = anchor == GeometryAnchor.Middle ? x : anchor == GeometryAnchor.End ? x - (text.Size.X / 2) : x + (text.Size.X / 2);
            text.Draw(chart.Scene, new(center, top + (text.Size.Y / 2)), color, decoration, anchor != GeometryAnchor.Middle);
        }
        else {
            chart.Block(text, x, top, anchor, color, decoration, lineHeight);
        }
    }

    private static void Move(Unit unit, Vector2 by) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        unit.Min += by;
        foreach (Unit child in unit.Children)
            Move(child, by);
    }

    private static void Paint(PixelChart chart, Unit unit, List<Node> nodes, bool groups) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (unit.Node >= 0 && nodes[unit.Node].Shape == ShapeKind.Cluster == groups) {
            if (nodes[unit.Node].Shape == ShapeKind.InitialState)
                chart.Scene.Area(unit.Node, unit.Center - new Vector2(4), unit.Center + new Vector2(4));
            else
                chart.Scene.Area(unit.Node, unit.Min, unit.Max);
            if (groups) {
                chart.Scene.StrokeRectangle(unit.Min, unit.Max, 0, BorderColor(chart.Options.Theme), BorderWidth(chart.Options.Theme), (8, 8));
                float x = unit.Min.X + unit.TitleOffset.X, y = unit.Min.Y + unit.TitleOffset.Y;
                if (unit.Icon != IconKind.None) {
                    Tile(chart, unit, nodes[unit.Node], new(x + (unit.GroupIcon / 2), y + (unit.GroupIcon / 2)), unit.GroupIcon);
                    x += unit.GroupIcon + 4;
                }
                if (unit.Text is not null) {
                    if (unit.Icon != IconKind.None)
                        y += MathF.Max(0, unit.GroupIcon - unit.Text.Size.Y) / 2;
                    Block(chart, unit.Text, x, y);
                }
            }
            else if (nodes[unit.Node].Shape == ShapeKind.InitialState) {
                // A junction is a shared routing point, not a visible node.
            }
            else {
                DiagramTheme? theme = chart.Options.Theme;
                float x = unit.Center.X - (unit.BodySize.X / 2), y = unit.Min.Y, contentY = y;
                if (unit.Framed) {
                    chart.Fill(x, y, unit.BodySize.X, unit.BodySize.Y, (theme?.NodeFill ?? PixelScene.Backdrop).Rgb, radius: 5);
                    chart.Outline(x, y, unit.BodySize.X, unit.BodySize.Y, (theme?.NodeStroke ?? PixelScene.Foreground).Rgb, radius: 5);
                    contentY += (unit.BodySize.Y - unit.IconSize - unit.CaptionHeight) / 2;
                }
                if (unit.Icon == IconKind.None) {
                    // Neither icon nor text: v12's dashed outline, its top corners round, in a group's border (render/render.ts `drawService`).
                    var outline = new Buffer16<Vector2>();
                    PixelShapes.TopRounded(outline, new(x, y), unit.BodySize, MathF.Min(5, unit.IconSize / 2));
                    chart.Scene.StrokePolygon(outline, BorderColor(theme), BorderWidth(theme), (8, 8));
                }
                else {
                    Tile(chart, unit, nodes[unit.Node], new(unit.Center.X, contentY + (unit.IconSize / 2)), unit.IconSize);
                }

                if (unit.Text is not null) {
                    Block(chart, unit.Text, unit.Center.X, (unit.Framed ? contentY + unit.IconSize : y + unit.BodySize.Y) + unit.CaptionGap, GeometryAnchor.Middle,
                        ((unit.Framed ? theme?.NodeText : theme?.Text) ?? PixelScene.Foreground).Rgb);
                }
            }
        }
        foreach (Unit child in unit.Children)
            Paint(chart, child, nodes, groups);
    }

    // archGroupBorderWidth, 2 unset, in every family (diagram-architecture theme/table.ts).
    private static float BorderWidth(DiagramTheme? theme) => (theme?.ArchitectureGroupBorderWidth ?? 2) * PixelScene.LinePixel;

    // archGroupBorderColor: the indigo family's, else the theme's node border (v12's primaryBorderColor).
    private static int BorderColor(DiagramTheme? theme) =>
        (theme?.ArchitectureGroupBorder ?? (theme is { ReduxColorSlots: false } ? theme.NodeStroke : theme is { IsDark: true } ? 0xcccccc : 0x171717)).Rgb;

    /// <summary>An icon's blue square with its white picture, the same in every theme (render/builtins.ts).</summary>
    private static void Tile(PixelChart chart, Unit unit, Node node, Vector2 center, float size) {
        if (unit.Icon == IconKind.Unknown) {
            PixelIcons.Unknown(chart, center - new Vector2(size / 2), size);
            return;
        }
        chart.Fill(center.X - (size / 2), center.Y - (size / 2), size, size, 0x087ebf);
        if (unit.Icon == IconKind.Host)
            HostGlyph(chart.Scene, unit, node, center, 0xffffff);
        else if (unit.Icon != IconKind.Text)
            ModernGlyph(chart.Scene, unit.Icon, center, 22.5f * size / 80);
        else if (unit.IconText is { } text)
            Block(chart, text, center.X, center.Y - (text.Size.Y / 2), GeometryAnchor.Middle, 0xffffff);
    }

    // Added to a node's index: its icon text's key among the prepared labels.
    private const int IconTextKey = 0x4000_0000;

    /// <summary>
    /// The text of a text icon, wrapped inside its square with 1 px free. Text the square has no room for is set smaller;
    /// Mermaid 13 cuts it off with an ellipsis (render/assets.ts <c>fitTextIcon</c>).
    /// </summary>
    private static PixelText? FitIconText(List<PixelTextLine> runs, LabelFont font, float iconSize) {
        float room = iconSize - 2;
        if (!(room > 0))
            return null;
        var text = new PixelText(runs, font, room, false, breakLongWords: true);
        for (int attempt = 0; attempt < 8 && text.Size.Y > room && font.Size > 1; attempt++) {
            font = font with { Size = MathF.Max(1, font.Size * MathF.Min(0.95f, MathF.Sqrt(room / text.Size.Y))) };
            text = new PixelText(runs, font, room, false, breakLongWords: true);
        }
        return text;
    }

    private static void HostGlyph(PixelSceneBuilder scene, Unit unit, Node node, Vector2 center, int color) {
        if (node.IconGlyph is { } glyph && unit.GlyphSize > 0)
            PixelIcons.Draw(scene, glyph, new LabelFont { Size = unit.GlyphSize, Face = node.IconFace }, center, color, unit.GlyphWidth);
    }

    private static void ModernGlyph(PixelSceneBuilder scene, IconKind icon, Vector2 at, float size) {
        float scale = size / 22.5f, width = 2 * scale * PixelScene.LinePixel;
        const int white = 0xffffff;
        Vector2 P(float x, float y) {
            return at + new Vector2(x * scale, y * scale);
        }

        switch (icon) {
            case IconKind.Server:
                scene.StrokeRectangle(P(-22.5f, -22.5f), P(22.5f, 22.5f), 2 * scale, white, width);
                for (int row = -1; row <= 1; row++) {
                    float y = row * 15;
                    if (row < 1)
                        scene.StrokeLine(P(-22.5f, y + 7.5f), P(22.5f, y + 7.5f), white, width);
                    for (int dot = 0; dot < 3; dot++)
                        scene.FillEllipse(P(-17.5f + (dot * 5), y), new Vector2(1.25f * scale), white);
                    scene.StrokeLine(P(4, y), P(15.5f, y), white, scale * PixelScene.LinePixel);
                }
                break;
            case IconKind.Database:
                scene.StrokeEllipse(P(0, -17.86f), new Vector2(20 * scale, 7.14f * scale), white, width);
                scene.StrokeLine(P(-20, -17.86f), P(-20, 17.86f), white, width);
                scene.StrokeLine(P(20, -17.86f), P(20, 17.86f), white, width);
                for (int row = -1; row <= 1; row++)
                    scene.StrokeArc(P(0, (row * 11.9f) + 5.95f), new Vector2(20 * scale, 7.14f * scale), 0, MathF.PI, white, width);
                break;
            case IconKind.Disk:
                scene.StrokeRectangle(P(-20, -25), P(20, 25), scale, white, width);
                foreach (float x in (ReadOnlySpan<float>)[-16, 16]) {
                    foreach (float y in (ReadOnlySpan<float>)[-20.8f, 20.8f])
                        scene.FillEllipse(P(x, y), new Vector2(1.3f * scale), white);
                }

                scene.StrokeEllipse(P(0, -6.25f), new Vector2(14 * scale, 14.58f * scale), white, width);
                scene.FillEllipse(P(0, -6.25f), new Vector2(4 * scale, 4.17f * scale), white);
                scene.StrokePolygon([P(-4, 1), P(-13, 13), P(-8, 16), P(-2, 3)], white, width);
                break;
            case IconKind.Internet:
                scene.StrokeEllipse(at, new Vector2(size), white, width);
                scene.StrokeLine(P(0, -22.5f), P(0, 22.5f), white, width);
                scene.StrokeLine(P(-22.5f, 0), P(22.5f, 0), white, width);
                scene.StrokeLine(P(-20.25f, -9.9f), P(20.25f, -9.9f), white, width);
                scene.StrokeLine(P(-20.25f, 9.9f), P(20.25f, 9.9f), white, width);
                scene.StrokeBezier([P(0, -22.5f), P(-15, -12), P(-15, 12), P(0, 22.5f)], white, width, false);
                scene.StrokeBezier([P(0, -22.5f), P(15, -12), P(15, 12), P(0, 22.5f)], white, width, false);
                break;
            case IconKind.Cloud:
                scene.StrokeBezier([P(-20, 12.5f), P(-27, 12.5f), P(-27, 5), P(-22.5f, 3), P(-23, -1), P(-20, -3), P(-17, -3),
                    P(-14, -11), P(-6, -12), P(-2.5f, -10), P(5, -16), P(15, -12), P(17, -2),
                    P(21, -1), P(22, 1), P(21, 3), P(27, 4), P(27, 12.5f), P(20, 12.5f),
                    P(8, 12.5f), P(-8, 12.5f), P(-20, 12.5f)], white, width, false);
                break;
        }
    }
}
