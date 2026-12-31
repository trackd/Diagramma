using System.Numerics;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>
/// Mermaid 13's <c>swimlane</c> as a peer of the layered engine, for any graph type whose document asks for it: the same layout
/// as the flowchart's (core/src/layout/swimlane), whose lanes the type draws as the plain groups they are.
/// </summary>
internal sealed partial class LaneLayout {
    /// <summary>
    /// Lays a sized <see cref="LayeredGraph"/> out in lanes, as its <see cref="LayeredGraph.LaneFacts"/> say: places, group sizes, routes
    /// and label centres go back into it. A <paramref name="parentFirst"/> graph's edges run from their earlier node, and
    /// <paramref name="ids"/> decide between equal nodes and lanes. One wider than <paramref name="availableWidth"/> has its gaps
    /// along the width closed up as far as that takes, as the flowchart's. False when it exceeds <see cref="LayeredSpacing.MaxVertices"/>.
    /// </summary>
    internal static bool Arrange(LayeredGraph graph, FlowDirection direction, in LayeredSpacing spacing, float? availableWidth, bool parentFirst, LaneTuning tuning, ReadOnlyMemory<char>[]? ids) {
        int count = graph.Items.Length;
        if (!LayoutBudget.Fits(count + graph.Edges.Length, spacing.MaxVertices))
            return false;
        // A type whose groups have no title to place says nothing of them.
        LaneItem[] facts = graph.LaneFacts;
        if (facts.Length == 0) {
            facts = new LaneItem[count];
            for (int i = 0; i < count; i++)
                facts[i] = new(IsGroup(graph, i) ? graph.Items[i].Insets : default, default, LaneShape.Flat, false);
        }
        long steps = LaneWork.Spent;
        LaneDrawing lanes = Arranged(spacing.Node, spacing.Rank, false);
        steps = LaneWork.Spent - steps;
        // A drawing whose routes took most of the work budget stays as wide as it is, rather than lose them.
        if (availableWidth - (2 * spacing.Margin) is float room && DrawnWidth(graph, lanes) is var width && width > room && LaneWork.Affords(3 * steps)) {
            bool across = direction is FlowDirection.Left or FlowDirection.Right;
            float node = across ? spacing.Node : MathF.Min(CloseNodes, spacing.Node), rank = across ? MathF.Min(CloseRanks, spacing.Rank) : spacing.Rank;
            LaneDrawing close = Arranged(node, rank, true);
            float narrow = DrawnWidth(graph, close), left = MathF.Floor(room) - 1 - narrow, more = width - narrow;
            if (more > 0) {
                lanes = close;
                // No closer than it has to be: the width grows evenly with the gaps.
                if (left > 0 && Arranged(node + ((spacing.Node - node) * left / more), rank + ((spacing.Rank - rank) * left / more), true) is var roomy && DrawnWidth(graph, roomy) is var its && its > narrow && its <= room)
                    lanes = roomy;
            }
        }
        LaneDetours.Mend(graph, lanes);
        Vector2[] sizes = LabelSizes(graph);
        Func<List<(Vector2 Min, Vector2 Max)>> obstacles = () => Obstacles(graph, lanes);
        LaneLabels.Part(graph, lanes.Routes, lanes.Labels, sizes, null, null, obstacles);
        LaneLabels.Beside(graph, lanes.Routes, lanes.Labels, sizes, null, null, obstacles);
        LaneLabels.OffOthers(graph, lanes, lanes.Labels, sizes, obstacles);
        LaneDetours.UncoverLinks(graph, lanes, sizes);
        for (int i = 0; i < count; i++) {
            if (graph.Items[i].Kind == LayeredGraph.ItemKind.Cluster)
                graph.SetSize(i, lanes.Sizes[i]);
        }

        graph.PlaceNodes(lanes.At, spacing.Margin);
        Vector2 shift = count > 0 ? graph.Items[0].Center - lanes.At[0] : Vector2.Zero;
        foreach (List<Vector2> route in lanes.Routes) {
            foreach (ref Vector2 point in LaneGeometry.Span(route))
                point += shift;
        }

        foreach (ref Vector2 label in lanes.Labels.AsSpan())
            label += shift;
        graph.LaneTitles = Array.ConvertAll(lanes.Titles, title => title is { } band ? ((band.Min + band.Max) / 2) + shift : (Vector2?)null);
        // A route ends on a group's frame as it is: one to the group's own content runs inside it, one between two lanes that touch
        // only across their border, and one may come back through the frame it left.
        for (int e = 0; e < graph.Edges.Length; e++) {
            if (IsGroup(graph, graph.Edges[e].From) || IsGroup(graph, graph.Edges[e].To))
                graph.SetInside(e);
        }

        return graph.PlaceFlatRoutes(lanes.Routes, spacing.Margin, spacing.MaxVertices, lanes.Labels);

        LaneDrawing Arranged(float nodeGap, float rankGap, bool tight) {
            return Arrange(graph, facts, direction, nodeGap, rankGap, tuning, item => ids?[item].ToString() ?? "",
            (a, b) => ids is null ? a.CompareTo(b) : ids[a].Span.SequenceCompareTo(ids[b].Span), parentFirst, tight);
        }
    }

    /// <summary>The least gap between two nodes of a lane or two lanes, and between two ranks that lie across, where the width is short.</summary>
    internal const float CloseNodes = 20, CloseRanks = 40;

    /// <summary>How wide the boxes, frames, links and labels are together; the lane of the loose nodes, which is not drawn, may be wider.</summary>
    private static float DrawnWidth(LayeredGraph graph, LaneDrawing lanes) {
        (float left, float right) = (float.PositiveInfinity, float.NegativeInfinity);
        for (int i = 0; i < lanes.At.Length; i++)
            Take(lanes.At[i].X, lanes.Sizes[i].X / 2);
        for (int e = 0; e < lanes.Routes.Count; e++) {
            foreach (Vector2 point in lanes.Routes[e])
                Take(point.X, 0);
            if (graph.Edges[e].HasLabel)
                Take(lanes.Labels[e].X, graph.Edges[e].LabelWidth / 2);
        }
        return MathF.Max(0, right - left);

        void Take(float at, float half) {
            (left, right) = (MathF.Min(left, at - half), MathF.Max(right, at + half));
        }
    }

    private static Vector2[] LabelSizes(LayeredGraph graph) {
        var sizes = new Vector2[graph.Edges.Length];
        for (int e = 0; e < sizes.Length; e++) {
            if (graph.Edges[e].HasLabel)
                sizes[e] = new(graph.Edges[e].LabelWidth, graph.Edges[e].LabelHeight);
        }

        return sizes;
    }

    /// <summary>The boxes of the lanes and groups.</summary>
    internal static List<(Vector2 Min, Vector2 Max)> Frames(LayeredGraph graph, LaneDrawing lanes) {
        var frames = new List<(Vector2 Min, Vector2 Max)>();
        for (int i = 0; i < graph.Items.Length; i++) {
            if (graph.Items[i].Kind == LayeredGraph.ItemKind.Cluster)
                frames.Add((lanes.At[i] - (lanes.Sizes[i] / 2), lanes.At[i] + (lanes.Sizes[i] / 2)));
        }

        return frames;
    }

    /// <summary>What a link's label may not cover besides another: the nodes and the titles.</summary>
    private static List<(Vector2 Min, Vector2 Max)> Obstacles(LayeredGraph graph, LaneDrawing lanes) {
        var boxes = new List<(Vector2 Min, Vector2 Max)>(graph.Items.Length);
        for (int i = 0; i < graph.Items.Length; i++) {
            if (graph.Items[i].Kind != LayeredGraph.ItemKind.Cluster)
                boxes.Add((lanes.At[i] - (lanes.Sizes[i] / 2), lanes.At[i] + (lanes.Sizes[i] / 2)));
            else if (lanes.Titles[i] is { } title)
                boxes.Add(title);
        }
        return boxes;
    }
}
