using System.Globalization;
using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Diagrams.EventModeling;

/// <summary>
/// An event model under <c>layout: swimlane</c> (Mermaid 13 diagram-eventmodeling/src/layout/swimlane.ts): the lanes and sized boxes of
/// the type's own layout, placed and joined at right angles by the lane layout, with time running to the right.
/// </summary>
internal static partial class EventModelingLowering {
    /// <summary>Mermaid's gaps (graphOf): between boxes across the lanes and along them, and between lines.</summary>
    private const float LaneNodeGap = 30, LaneRankGap = 50, LaneEdgeGap = 10, LanePadding = 15;

    /// <summary>Places the lanes and boxes and routes the relations; false when the drawing is too large.</summary>
    private static bool ArrangeLanes(MermaidDocument document, in LayoutSettings options, ref LowerState state) {
        List<Lane> lanes = state.Lanes;
        List<Box> boxes = state.Boxes;
        int count = lanes.Count + boxes.Count;
        using var graph = new LayeredGraph(pooled: true) { Stepped = true };
        var facts = new LaneItem[count];
        var ids = new ReadOnlyMemory<char>[count];
        for (int i = 0; i < lanes.Count; i++) {
            Lane lane = lanes[i];
            lane.Place = i;
            Vector2 title = new(LaneLabelWidth(lane.Label, state.LaneFont, state.LaneBold, state.LaneSpacing), state.LaneFont.LineHeight);
            Insets room = new(LanePadding, LanePadding, LanePadding, LanePadding);
            graph.AddCluster(room, title.X + (2 * LanePadding));
            facts[i] = new(room, title, LaneShape.Flat, false);
            ids[i] = string.Create(CultureInfo.InvariantCulture, $"lane{i}").AsMemory();
        }
        for (int i = 0; i < boxes.Count; i++) {
            graph.AddNode(boxes[i].Width, boxes[i].Height, boxes[i].Lane.Place);
            ids[lanes.Count + i] = string.Create(CultureInfo.InvariantCulture, $"box{i}").AsMemory();
        }
        foreach (Relation relation in state.Relations)
            graph.AddEdge(lanes.Count + relation.Source, lanes.Count + relation.Target, 0, 0);
        graph.LaneFacts = facts;
        graph.LaneRanks = Columns(lanes.Count, boxes);
        if (!GraphEngines.Arrange(graph, FlowDirection.Right, new LayeredSpacing(LaneNodeGap, LaneRankGap, LaneEdgeGap, state.Padding, options.MaxVertices), options, ids: ids))
            return MermaidLimits.FailLayout(document, document.Root.Span);

        ReadOnlySpan<LayeredGraph.Item> items = graph.Items;
        for (int i = 0; i < lanes.Count; i++) {
            ref readonly LayeredGraph.Item placed = ref items[i];
            (lanes[i].X, lanes[i].Y, lanes[i].Width, lanes[i].Height) = (placed.Left, placed.Top, placed.Width, placed.Height);
            lanes[i].Title = graph.LaneTitles[i];
        }
        for (int i = 0; i < boxes.Count; i++)
            (boxes[i].X, boxes[i].Y) = (items[lanes.Count + i].Left, items[lanes.Count + i].Top);
        state.Routes = new(state.Relations.Count);
        for (int e = 0; e < state.Relations.Count; e++)
            state.Routes.Add([.. graph.Route(e)]);
        return FitsPixels(document, MathF.Max(state.Padding * 2, graph.Width), MathF.Max(state.Padding * 2, graph.Height), ref state);
    }

    /// <summary>
    /// Each box's column (frameLayers): the first that is not before the previous frame's and is free in its lane. So a screen, its
    /// command and its event stand below each other, and time never runs back.
    /// </summary>
    private static int[] Columns(int lanes, List<Box> boxes) {
        var columns = new int[lanes + boxes.Count];
        var free = new int[lanes];
        int previous = 0;
        for (int i = 0; i < boxes.Count; i++) {
            ref int next = ref free[boxes[i].Lane.Place];
            previous = columns[lanes + i] = Math.Max(previous, next);
            next = previous + 1;
        }
        return columns;
    }
}
