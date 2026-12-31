namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>
/// Mermaid 13's swimlane layout from ranks to the finished drawing (core/src/layout/swimlane/layoutCore.ts): the places
/// (<see cref="LanePlacer"/>), the routes (<see cref="LaneRouter"/>), the turn, the passes that clean the routes
/// (<see cref="LaneRoutes"/>) and the last steps (<see cref="LaneFinish"/>).
/// </summary>
internal sealed partial class LaneLayout {
    private readonly LanePlacer _placer = new();
    private readonly LaneRouter _router = new();
    private readonly LaneRoutes _passes = new();
    private readonly LaneFinish _finish = new();
    private LaneBox[] _boxes = [];
    private LaneLink[] _links = [];

    /// <summary>Called once everything stands and nothing is routed, for the test that compares that with Mermaid's.</summary>
    internal Action? Placed;

    /// <summary>
    /// Lays the nodes out; each has its size, and everything else but its place and title. <paramref name="lanes"/> are all lanes
    /// from the first on, <paramref name="keys"/> order the nodes of a rank and lane, and <paramref name="closing"/> tells the edges
    /// that run against the ranks. <paramref name="routes"/> gets each edge's route. False when <paramref name="accept"/> refuses
    /// the places, asked once before anything is routed and once at the end, when frames go round their loops too (then with true).
    /// </summary>
    internal bool Run(LaneNode[] nodes, int nodeCount, LaneEdge[] edges, int edgeCount, int[] ranks, ReadOnlySpan<int> lanes, int[] keys,
        ReadOnlySpan<bool> closing, double nodeGap, double rankGap, FlowDirection direction, List<LanePoint>[] routes, Func<LaneNode[], bool, bool>? accept = null) {
        bool sideways = direction is FlowDirection.Right or FlowDirection.Left;
        _placer.Place(nodes, nodeCount, edges, edgeCount, ranks, lanes, keys, closing, nodeGap, rankGap, sideways, direction == FlowDirection.Up);
        Placed?.Invoke();
        LaneWork.Allow(nodeCount, edgeCount);
        if (accept is not null) {
            // As it will lie once turned; the search for routes takes it unturned.
            var standing = (LaneNode[])nodes.Clone();
            _placer.Turn(routes, direction == FlowDirection.Left);
            if (!accept(nodes, false))
                return false;
            standing.CopyTo(nodes, 0);
        }
        Route(nodes, nodeCount, edges, edgeCount, sideways, routes);
        _placer.Turn(routes, direction == FlowDirection.Left);
        // The passes take a loop's label, which stands nowhere yet, to stand at the origin.
        foreach (ref LaneNode node in nodes.AsSpan(0, nodeCount)) {
            if (double.IsNaN(node.X))
                (node.X, node.Y) = (0, 0);
        }

        _passes.Clean(nodes, nodeCount, edges, edgeCount, routes, sideways);
        _finish.Run(nodes, nodeCount, edges, edgeCount, routes, sideways, LaneFinish.LoopSides(sideways, direction is FlowDirection.Left or FlowDirection.Up));
        return accept is null || accept(nodes, true);
    }

    /// <summary>Routes a drawing whose ranks still grow down; a sideways one's boxes as they will lie, and as far apart (turnedRouting.ts).</summary>
    internal void Route(LaneNode[] nodes, int nodeCount, LaneEdge[] edges, int edgeCount, bool sideways, List<LanePoint>[] routes) {
        double stretch = sideways ? Math.Min(_placer.MostStretch, LanePlacer.Stretch(nodes, nodeCount)) : 1;
        if (_boxes.Length < nodeCount)
            _boxes = new LaneBox[nodeCount];
        if (_links.Length < edgeCount)
            _links = new LaneLink[edgeCount];
        for (int i = 0; i < nodeCount; i++) {
            ref readonly LaneNode node = ref nodes[i];
            (double width, double height) = sideways ? (node.Height, node.Width) : (node.Width, node.Height);
            _boxes[i] = new() {
                X = node.X,
                Y = node.Y * stretch,
                Width = width,
                Height = height,
                DrawnWidth = width,
                DrawnHeight = height,
                Lane = node.Lane,
                Open = node.Group || node.Label,
                Shape = node.Shape,
            };
        }
        for (int e = 0; e < edgeCount; e++)
            _links[e] = new(edges[e].From, edges[e].To, edges[e].Label >= 0);
        _router.Route(_boxes, nodeCount, _links, edgeCount, routes);
        if (!sideways)
            return;
        for (int e = 0; e < edgeCount; e++) {
            foreach (ref LanePoint point in LaneGeometry.Span(routes[e]))
                point = point with { Y = point.Y / stretch };
        }
    }
}
