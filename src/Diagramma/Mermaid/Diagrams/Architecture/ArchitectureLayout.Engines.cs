using System.Numerics;
using Diagramma.Layout.Pixels;
using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Architecture;

internal static partial class ArchitectureLayout {
    /// <summary>
    /// How much of an architecture diagram's placement an engine other than compass may leave out: its edges, whether one
    /// ends on a group's border (<c>{group}</c>), and whether it has an <c>align</c>.
    /// </summary>
    internal static (int Edges, bool GroupEnds, bool Aligns) Placement(MermaidDocument document) {
        (int edges, bool groupEnds, bool aligns) = (0, false, false);
        for (int row = 1; row < document.NodeCount; row++) {
            switch (document.Row(row).Kind) {
                case SyntaxKind.ArchitectureEdge:
                    edges++;
                    ref ArchitectureEdgeData data = ref Data<ArchitectureEdgeData>(document, row);
                    groupEnds |= data.FromGroup || data.ToGroup;
                    break;
                case SyntaxKind.Setting:
                    aligns = true;
                    break;
            }
        }
        return (edges, groupEnds, aligns);
    }

    /// <summary>
    /// Lays the diagram out with the engine <c>layout</c> names, as Mermaid 13 hands architecture's graph to one
    /// (diagram-architecture/src/layout/prepare.ts and layout.ts): services, then junctions, then groups, each in the order
    /// written, top to bottom, with the builder's spacing; a service is its icon over its label, a junction an icon's square,
    /// a group its padding round its members with its title over them. A flow engine reads no side, so its lines are drawn
    /// again from the sides they name (<see cref="HonourSides"/>); swimlane's lines stay as it routed them. <c>align</c> and
    /// <c>{group}</c> ends are not placed by either.
    /// </summary>
    private static bool DrawByEngine(PixelChart chart, float top, float margin, Unit root, List<Node> nodes, List<Edge> edges, Unit[] units, Dictionary<int, PixelText>? richLabels, EdgePlacement[] routes, out int simplified) {
        LayoutSettings options = chart.Options;
        int count = nodes.Count;
        int[] item = new int[count];
        int[] order = new int[count];
        int leaves = 0;
        for (int kind = 0, next = 0; kind < 3; kind++) {
            for (int i = 0; i < count; i++) {
                ShapeKind shape = nodes[i].Shape;
                if ((shape == ShapeKind.Cluster ? 2 : shape == ShapeKind.InitialState ? 1 : 0) != kind)
                    continue;
                order[next] = i;
                item[i] = next++;
                leaves += kind < 2 ? 1 : 0;
            }
        }
        using var graph = new LayeredGraph(pooled: true) { Stepped = true };
        var ids = new ReadOnlyMemory<char>[count];
        var titles = new Vector2[count];
        LaneItem[] facts = options.Engine == GraphEngine.Swimlane ? new LaneItem[count] : [];
        foreach (int i in order) {
            Unit unit = units[i];
            Node node = nodes[i];
            SizeForEngine(chart, unit, node, richLabels);
            if (node.Shape == ShapeKind.Cluster) {
                float pad = unit.Padding ?? 40;
                Vector2 title = titles[i] = TitleSize(unit);
                graph.AddCluster(new Insets(pad, pad + title.Y, pad, pad), title.X + (pad * 2));
                if (facts.Length > 0)
                    facts[item[i]] = new(new(pad, pad, pad, pad), title, LaneShape.Flat, false);
            }
            else {
                graph.AddNode(unit.Size.X, unit.Size.Y);
            }

            ids[item[i]] = node.Id.AsMemory();
        }
        for (int i = 0; i < count; i++) {
            if (nodes[i].Parent >= 0)
                graph.SetParent(item[i], item[nodes[i].Parent]);
        }
        for (int e = 0; e < edges.Count; e++) {
            Vector2 label = routes[e].Text?.Size ?? Vector2.Zero;
            graph.AddEdge(item[edges[e].From], item[edges[e].To], label.X, label.Y);
        }
        graph.LaneFacts = facts;
        bool arranged = GraphEngines.Arrange(graph, FlowDirection.Down, new LayeredSpacing(50, 50, 20, margin, options.MaxVertices), options, ids: ids);
        simplified = graph.Simplified;
        if (!arranged)
            return false;

        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        // A place the engine could not work out fails the drawing rather than drawing it nowhere.
        foreach (ref readonly LayeredGraph.Item placed in items) {
            if (!float.IsFinite(placed.X) || !float.IsFinite(placed.Y) || !float.IsFinite(placed.Width) || !float.IsFinite(placed.Height))
                return false;
        }
        for (int i = 0; i < count; i++) {
            Unit unit = units[i];
            ref readonly LayeredGraph.Item placed = ref items[item[i]];
            if (nodes[i].Shape != ShapeKind.Cluster) {
                unit.Min = placed.Center - (unit.Size / 2);
                continue;
            }
            unit.Min = new(placed.Left, placed.Top);
            unit.Size = new(placed.Width, placed.Height);
            unit.TitleOffset = graph.LaneTitles.Length > 0 && graph.LaneTitles[item[i]] is { } title
                ? title - (titles[i] / 2) - unit.Min
                : new((placed.Width - titles[i].X) / 2, (unit.Padding ?? 40) / 2);
        }
        var lines = new List<Vector2>[edges.Count];
        var labels = new Vector2[edges.Count];
        for (int e = 0; e < edges.Count; e++) {
            ReadOnlySpan<Vector2> route = graph.Route(e);
            var line = new List<Vector2>(Math.Max(2, route.Length));
            foreach (Vector2 point in route) {
                if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
                    return false;
                line.Add(point);
            }
            lines[e] = line;
            labels[e] = graph.Edges[e].Label;
            if (!float.IsFinite(labels[e].X) || !float.IsFinite(labels[e].Y))
                labels[e] = line.Count > 1 ? (line[0] + line[^1]) / 2 : default;
        }
        if (!GraphEngines.ReadsSides(options.Engine)) {
            Honour(nodes, edges, units, routes, item, leaves, titles, lines, labels);
        }
        else if (options.Engine == GraphEngine.Swimlane) {
            for (int e = 0; e < edges.Count; e++) {
                RunOn(lines[e], nodes[edges[e].To], units[edges[e].To]);
                lines[e].Reverse();
                RunOn(lines[e], nodes[edges[e].From], units[edges[e].From]);
                lines[e].Reverse();
            }
        }

        Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
        foreach (Unit unit in units)
            (low, high) = (Vector2.Min(low, unit.Min), Vector2.Max(high, unit.Max));
        for (int e = 0; e < edges.Count; e++) {
            List<Vector2> line = lines[e];
            if (line.Count < 2) {
                // An edge the engine drew no route for runs straight between its nodes.
                line.Clear();
                line.Add(units[edges[e].From].Center);
                line.Add(units[edges[e].To].Center);
                labels[e] = (line[0] + line[1]) / 2;
            }
            foreach (Vector2 point in line)
                (low, high) = (Vector2.Min(low, point - new Vector2(2)), Vector2.Max(high, point + new Vector2(2)));
            routes[e].Points = line;
            routes[e].Caption = labels[e];
            if (routes[e].Text is { } text)
                (low, high) = (Vector2.Min(low, labels[e] - (text.Size / 2)), Vector2.Max(high, labels[e] + (text.Size / 2)));
        }
        Vector2 shift = new Vector2(margin, top + margin - chart.Margin) - low;
        return Finish(chart, root, nodes, edges, routes, shift, high + shift, margin, alongRoute: true);
    }

    // A line's end run on to what is drawn (render/edges.ts endPoint), but along its own last leg, as lanes read no side: to the
    // middle of a junction, which is not drawn, and beside a label wider than its icon on to the icon.
    private static void RunOn(List<Vector2> line, Node node, Unit unit) {
        if (line.Count < 2)
            return;
        Vector2 end = line[^1], leg = end - line[^2];
        bool level = MathF.Abs(leg.X) > MathF.Abs(leg.Y);
        if (node.Shape == ShapeKind.InitialState) {
            Vector2 middle = unit.Center;
            line[^1] = level ? new(middle.X, end.Y) : new(end.X, middle.Y);
            if (Vector2.DistanceSquared(line[^1], middle) > 0.01f)
                line.Add(middle);
        }
        else if (level && node.Shape != ShapeKind.Cluster && end.Y < unit.Min.Y + unit.BodySize.Y) {
            float half = unit.BodySize.X / 2;
            line[^1] = end with { X = leg.X > 0 ? MathF.Max(end.X, unit.Center.X - half) : MathF.Min(end.X, unit.Center.X + half) };
        }
    }

    // The lines out of the sides they name, on a flow engine's places.
    private static void Honour(List<Node> nodes, List<Edge> edges, Unit[] units, EdgePlacement[] routes, int[] item, int leaves, Vector2[] titles, List<Vector2>[] lines, Vector2[] labels) {
        var boxes = new (Vector2 Min, Vector2 Max)[leaves];
        float[] anchors = new float[leaves];
        int groups = 0;
        for (int i = 0; i < nodes.Count; i++) {
            Unit unit = units[i];
            if (nodes[i].Shape == ShapeKind.Cluster) {
                groups++;
                continue;
            }
            boxes[item[i]] = (unit.Min, unit.Max);
            // A line to a service's left or right meets its icon's middle (Mermaid's anchorY).
            anchors[item[i]] = nodes[i].Shape != ShapeKind.InitialState ? unit.BodySize.Y / 2 : float.NaN;
        }
        var frames = new HonourSides.Frame[groups];
        for (int i = 0, g = 0; i < nodes.Count; i++) {
            if (nodes[i].Shape != ShapeKind.Cluster)
                continue;
            Unit unit = units[i];
            Vector2 title = unit.Min + unit.TitleOffset;
            frames[g++] = new(unit.Min, unit.Max, title, title + titles[i]);
        }
        var sided = new HonourSides.SidedEdge[edges.Count];
        for (int e = 0; e < edges.Count; e++) {
            Edge edge = edges[e];
            sided[e] = new(item[edge.From], item[edge.To], edge.FromPort, edge.ToPort, routes[e].Text?.Size ?? Vector2.Zero);
        }
        HonourSides.Apply(boxes, anchors, sided, lines, labels, frames);
    }

    // A service as Mermaid sizes it for an engine: its icon over its label, no wider than the label needs; a junction an
    // icon's square; a group's title, which sits over its members.
    private static void SizeForEngine(PixelChart chart, Unit unit, Node node, Dictionary<int, PixelText>? richLabels) {
        bool group = node.Shape == ShapeKind.Cluster;
        unit.Text = LabelText(chart, unit, node, NodeLabelWidth(group, unit.IconSize), richLabels);
        if (group)
            return;
        if (node.Shape == ShapeKind.InitialState) {
            unit.Size = new(unit.IconSize);
            return;
        }
        unit.BodySize = new(unit.IconSize);
        unit.Size = new(MathF.Max(unit.IconSize, unit.Text?.Size.X ?? 0), unit.IconSize + unit.CaptionHeight);
    }

    // The size of a group's title as Paint draws it: its icon, then its label.
    private static Vector2 TitleSize(Unit unit) {
        Vector2 size = unit.Text?.Size ?? Vector2.Zero;
        if (unit.Icon != IconKind.None)
            size = new(unit.GroupIcon + (unit.Text is null ? 0 : 4 + size.X), MathF.Max(size.Y, unit.GroupIcon));
        return size;
    }

    /// <summary>
    /// Moves everything by <paramref name="shift"/> and paints it: groups, lines with their arrowheads, services, then the
    /// captions. An arrowhead points along its <paramref name="alongRoute"/> line's last leg, or else into the side its end names.
    /// </summary>
    private static bool Finish(PixelChart chart, Unit root, List<Node> nodes, List<Edge> edges, EdgePlacement[] routes, Vector2 shift, Vector2 high, float margin, bool alongRoute) {
        Move(root, shift);
        // A node's part has its index.
        foreach (Node node in nodes) {
            chart.Scene.Part(node.Shape == ShapeKind.Cluster ? ScenePartKind.Group : ScenePartKind.Node, node.Id, node.Label, sourceSpan: node.SourceSpan,
                ast: AstNames.On && node.Shape == ShapeKind.InitialState ? new("junction:", node.Id) : null);
        }

        Paint(chart, root, nodes, true);
        for (int i = 0; i < edges.Count; i++) {
            List<Vector2> route = routes[i].Points!;
            for (int point = 0; point < route.Count; point++)
                route[point] += shift;
            bool reverse = edges[i].FromArrow && !edges[i].Arrow;
            chart.Scene.Line(chart.Scene.Part(ScenePartKind.Edge, string.Empty, edges[i].Label,
                reverse ? edges[i].To : edges[i].From, reverse ? edges[i].From : edges[i].To,
                edges[i].FromArrow != edges[i].Arrow, edges[i].SourceSpan, astReversed: reverse), [.. route]);
            // Square corners, whatever the layout (render/edges.ts). archEdgeWidth, 3 unset, in every family (diagram-architecture theme/table.ts).
            int line = (chart.Options.Theme?.ArchitectureEdge ?? PixelScene.Foreground).Rgb;
            int arrow = (chart.Options.Theme?.ArchitectureArrow ?? chart.Options.Theme?.ArchitectureEdge ?? PixelScene.Foreground).Rgb;
            PixelRouter.Draw(chart.Scene, route, false, false, line, (chart.Options.Theme?.ArchitectureEdgeWidth ?? 3) * PixelScene.LinePixel, false, cornerRadius: 0);
            if (edges[i].FromArrow)
                Arrow(chart, route[0], alongRoute ? Back(route, true, edges[i].FromPort) : Way(edges[i].FromPort), arrow);
            if (edges[i].Arrow)
                Arrow(chart, route[^1], alongRoute ? Back(route, false, edges[i].ToPort) : Way(edges[i].ToPort), arrow);
        }
        Paint(chart, root, nodes, false);
        chart.Scene.MarkHere();
        for (int i = 0; i < edges.Count; i++) {
            if (routes[i].Text is not { } text)
                continue;
            Vector2 middle = routes[i].Caption + shift, half = (text.Size / 2) + new Vector2(3, -2);
            if (routes[i].Aside != Vector2.Zero) {
                DrawAside(chart, root, text, middle, routes[i]);
                chart.Scene.Area(nodes.Count + i, middle - routes[i].Aside, middle + routes[i].Aside);
                continue;
            }
            chart.Scene.FillRectangle(middle - half, middle + half, 0, PixelScene.Backdrop);
            chart.Scene.Area(nodes.Count + i, middle - half, middle + half);
            Block(chart, text, middle.X, middle.Y - (text.Size.Y / 2), GeometryAnchor.Middle);
        }
        return chart.Finish(high.X + margin, high.Y + margin);
    }

    private static void Arrow(PixelChart chart, Vector2 at, Vector2 back, int color) {
        Vector2 side = new(-back.Y, back.X);
        chart.Scene.FillPolygon([at - (back * 2), at + (back * (34f / 3)) + (side * (20f / 3)), at + (back * (34f / 3)) - (side * (20f / 3))], color);
    }

    // The way back along a route from its start or end: the first leg that has a length, or the side's way.
    private static Vector2 Back(List<Vector2> route, bool start, char port) {
        Vector2 end = start ? route[0] : route[^1];
        for (int i = 1; i < route.Count; i++) {
            Vector2 next = start ? route[i] : route[^(i + 1)];
            if (Vector2.DistanceSquared(next, end) > 1e-6f)
                return Vector2.Normalize(next - end);
        }
        return Way(port);
    }
}
