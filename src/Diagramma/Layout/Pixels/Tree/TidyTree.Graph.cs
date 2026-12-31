using System.Numerics;

namespace Diagramma.Layout.Pixels.Tree;

internal sealed partial class TidyTree {
    /// <summary>Whether <paramref name="graph"/> has only boxes and clusters: tidy-tree has no ports.</summary>
    internal static bool Supports(LayeredGraph graph) {
        foreach (ref readonly LayeredGraph.Item item in graph.Items) {
            if (item.Kind == LayeredGraph.ItemKind.Port)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Lays a sized <see cref="LayeredGraph"/> out with the tidy tree: its clusters are the groups, a cluster's insets their
    /// padding and its minimum width the title's room; the places, cluster sizes, routes and label centres go back into the
    /// graph. A <paramref name="twoSided"/> graph is a mindmap's, whose edges run from parent to child whichever way they
    /// are ranked. False when the routes exceed <see cref="LayeredSpacing.MaxVertices"/>.
    /// </summary>
    internal static bool Arrange(LayeredGraph graph, FlowDirection direction, in LayeredSpacing spacing, TidyTreeOrientation orientation, bool twoSided) {
        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        ReadOnlySpan<LayeredGraph.Edge> edges = graph.Edges;
        if (!LayoutBudget.Fits(items.Length + edges.Length, spacing.MaxVertices))
            return false;
        // Item index to tree item: node i, or group g as NodeCount + g.
        int[] map = new int[items.Length];
        int nodes = 0, groups = 0;
        foreach (ref readonly LayeredGraph.Item item in items) {
            if (item.Kind != LayeredGraph.ItemKind.Cluster)
                nodes++;
        }
        for (int i = 0; i < items.Length; i++)
            map[i] = items[i].Kind == LayeredGraph.ItemKind.Cluster ? nodes + groups++ : i - groups;
        var model = new TidyTreeGraph {
            NodeCount = nodes,
            Width = new double[nodes],
            Height = new double[nodes],
            NodeParent = new int[nodes],
            Groups = new TreeGroup[groups],
            Edges = new TreeEdge[edges.Length],
            NodeSpacing = spacing.Node,
            RankSpacing = spacing.Rank,
            Direction = direction switch {
                FlowDirection.Up => TreeDirection.BT,
                FlowDirection.Right => TreeDirection.LR,
                FlowDirection.Left => TreeDirection.RL,
                _ => TreeDirection.TB,
            },
            TwoSided = twoSided,
            Routing = graph.Stepped ? TreeRouting.Stepped : TreeRouting.Curved,
        };
        for (int i = 0; i < items.Length; i++) {
            ref readonly LayeredGraph.Item item = ref items[i];
            int parent = item.Parent >= 0 && item.Parent < items.Length && items[item.Parent].Kind == LayeredGraph.ItemKind.Cluster ? map[item.Parent] - nodes : -1;
            if (item.Kind == LayeredGraph.ItemKind.Cluster) {
                Insets insets = item.Insets;
                model.Groups[map[i] - nodes] = new TreeGroup {
                    PadLeft = insets.Left,
                    PadTop = insets.Top,
                    PadRight = insets.Right,
                    PadBottom = insets.Bottom,
                    TitleWidth = Math.Max(0, item.MinWidth - insets.Left - insets.Right),
                    TitleSpan = item.TopTitle.Width > 0 ? item.TopTitle.Width : item.Title ?? Math.Max(0, item.MinWidth - insets.Left - insets.Right),
                    Header = item.TitleBand + (item.TopTitle.Width > 0 && item.Header > 0 ? TitleClear : 0),
                    Parent = parent,
                };
                continue;
            }
            model.Width[map[i]] = item.Width;
            model.Height[map[i]] = item.Height;
            model.NodeParent[map[i]] = parent;
        }
        for (int e = 0; e < edges.Length; e++) {
            ref readonly LayeredGraph.Edge edge = ref edges[e];
            // A mindmap ranks its left branches backwards; its tree runs from the earlier node, the parent, to its child.
            (int from, int to) = twoSided && edge.To < edge.From ? (edge.To, edge.From) : (edge.From, edge.To);
            model.Edges[e] = new TreeEdge {
                Source = map[from],
                Target = map[to],
                LabelWidth = edge.LabelWidth,
                LabelHeight = edge.LabelHeight,
                StartWidth = edge.TailEnd.X,
                StartHeight = edge.TailEnd.Y,
                EndWidth = edge.HeadEnd.X,
                EndHeight = edge.HeadEnd.Y,
                Stem = LinkLabels.Stem(edge, tail: from == edge.From, sideways: direction is FlowDirection.Left or FlowDirection.Right),
                Mark = from == edge.From ? edge.HeadMark : edge.TailMark,
                OwnTail = Math.Max(edge.TailMark, (edge.Heads & 2) != 0 ? ArrowRoom : 0),
                OwnHead = Math.Max(edge.HeadMark, (edge.Heads & 1) != 0 ? ArrowRoom : 0),
            };
        }

        TidyTreeResult result = Layout(model, orientation);

        var centers = new Vector2[items.Length];
        for (int i = 0; i < items.Length; i++) {
            int at = map[i];
            if (at < nodes) {
                centers[i] = new((float)result.X[at], (float)result.Y[at]);
                continue;
            }
            TreeRect box = result.GroupBoxes[at - nodes];
            graph.SetSize(i, new Vector2((float)(box.X1 - box.X0), (float)(box.Y1 - box.Y0)));
            centers[i] = new((float)box.CenterX, (float)box.CenterY);
        }
        graph.PlaceNodes(centers, spacing.Margin);
        // PlaceNodes moved the boxes; the routes and labels move with them.
        Vector2 shift = items.Length > 0 ? graph.Items[0].Center - centers[0] : Vector2.Zero;
        var routes = new List<List<Vector2>>(edges.Length);
        var labels = new List<Vector2>(edges.Length);
        for (int e = 0; e < edges.Length; e++) {
            var route = new List<Vector2>(result.RouteCount[e]);
            for (int p = 0; p < result.RouteCount[e]; p++) {
                (double x, double y) = result.Points[result.RouteStart[e] + p];
                route.Add(new Vector2((float)x, (float)y) + shift);
            }
            // A loop starts and ends inside its box, so that it is cut where it meets the outline, whatever the shape (Mermaid 13 cuts it there too).
            if (route.Count == 4 && edges[e].IsLoop) {
                Vector2 middle = graph.Items[edges[e].From].Center;
                bool upright = MathF.Abs(route[0].X - route[1].X) < 0.01f;
                route[0] = upright ? route[0] with { Y = middle.Y } : route[0] with { X = middle.X };
                route[3] = upright ? route[3] with { Y = middle.Y } : route[3] with { X = middle.X };
            }
            routes.Add(route);
            labels.Add(result.Labels[e] is { } label
                ? new Vector2((float)label.X, (float)label.Y) + shift
                : route.Count > 0 ? (route[0] + route[^1]) / 2 : Vector2.Zero);
        }
        return graph.PlaceFlatRoutes(routes, spacing.Margin, spacing.MaxVertices, labels);
    }
}
