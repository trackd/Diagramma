using System.Numerics;
using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>A laid-out drawing with titled frames and lines that may run through the titles.</summary>
internal interface ITitledDrawing {
    LayeredGraph Graph { get; }
    /// <summary>How many edges the drawing has, drawn or not.</summary>
    int EdgeCount { get; }
    /// <summary>Whether an edge has a line.</summary>
    bool HasLine(int edge);
    /// <summary>Where an edge's line runs, in the graph's coordinates: its route, or points along its curve.</summary>
    ReadOnlySpan<Vector2> LineOf(int edge);
    Vector2 TitleSize(int group);
    /// <summary>The center of a frame's title at a place, in the graph's coordinates.</summary>
    Vector2 TitleAt(int group, GroupTitlePlace place);
}

/// <summary>
/// The titles of a drawing's frames and the lines near them, for the flowchart drawing and <see cref="PixelGraph"/>: which place an
/// <c>auto</c> title takes, how many lines run through a title, and where along its band one is clear of them.
/// </summary>
internal sealed class GraphTitles(ITitledDrawing drawing) {
    /// <summary>The places an <c>auto</c> title is tried at on one layout, in order (Mermaid 13 core/src/layout/title-ladder.ts:15).</summary>
    private static ReadOnlySpan<GroupTitlePlace> TopLadder => [GroupTitlePlace.TopLeft, GroupTitlePlace.TopCenter, GroupTitlePlace.TopRight];

    /// <summary>The lines by where they lie, while the titles of many groups are placed on them.</summary>
    private RouteIndex? _index;
    private readonly List<int> _near = [];

    /// <summary>Whether a title at this place is in a band at the frame's bottom.</summary>
    internal static bool IsLow(GroupTitlePlace place) => place is GroupTitlePlace.BottomLeft or GroupTitlePlace.BottomCenter or GroupTitlePlace.BottomRight;

    /// <summary>A title's middle across its frame: <paramref name="reach"/> to the side its place names, or the frame's own.</summary>
    internal static float Across(GroupTitlePlace place, float middle, float reach) => place switch {
        GroupTitlePlace.TopLeft or GroupTitlePlace.BottomLeft => middle - reach,
        GroupTitlePlace.TopRight or GroupTitlePlace.BottomRight => middle + reach,
        _ => middle,
    };

    /// <summary>Sorts the lines by where they lie, where <paramref name="titles"/> titles are worth that. Returns whether they are.</summary>
    internal bool Index(int titles) {
        if (!RouteIndex.Pays(titles, drawing.EdgeCount))
            return false;
        _index = new RouteIndex(drawing.EdgeCount);
        for (int e = 0; e < drawing.EdgeCount; e++) {
            if (drawing.HasLine(e))
                _index.Add(e, drawing.LineOf(e));
        }
        return true;
    }

    internal void Drop() {
        _index?.Return();
        _index = null;
    }

    /// <summary>
    /// The edges that may come near a place, in their order; all of them without an index. They are in <paramref name="into"/>, or else
    /// in a list that the next call takes.
    /// </summary>
    internal RouteIndex.Found Near(Vector2 min, Vector2 max, List<int>? into = null) => _index?.Near(min, max, into ?? _near) ?? new(null, drawing.EdgeCount);

    /// <summary>A frame's title, in the graph's coordinates, moved clear of the lines that run through it (<see cref="TitleSpans"/>).</summary>
    internal Vector2 Clear(int group, Vector2 title, float padding) {
        Vector2 size = drawing.TitleSize(group);
        TitleSpans spans = TitleSpans.Start(title, size);
        ref readonly LayeredGraph.Item frame = ref drawing.Graph.Items[group];
        (Vector2 min, Vector2 max) = TitleSpans.Reach(title, size, frame.X, frame.Width, padding);
        RouteIndex.Found near = Near(min, max);
        for (int i = 0; i < near.Count; i++) {
            int e = near[i];
            if (drawing.HasLine(e))
                spans.Add(drawing.Graph, e, drawing.LineOf(e));
        }
        return spans.Clear(frame.X, frame.Width, padding);
    }

    /// <summary>
    /// An <c>auto</c> title's place at the top: the first no route runs through, else the one fewest run through, the earliest on a
    /// tie (core/src/layout/title-ladder.ts:36-82).
    /// </summary>
    internal GroupTitlePlace BestAtTop(int group, out int fewest) {
        GroupTitlePlace best = GroupTitlePlace.TopCenter;
        fewest = int.MaxValue;
        foreach (GroupTitlePlace tried in TopLadder) {
            int crossings = Crossings(group, drawing.TitleAt(group, tried));
            if (crossings < fewest)
                (fewest, best) = (crossings, tried);
            if (crossings == 0)
                break;
        }
        return best;
    }

    /// <summary>
    /// How many routes run through a frame's title (core/src/layout/validate.ts countTitleCrossings), its box less half a pixel each
    /// side. The frame's own links count too, and a line along that box's edge does not.
    /// </summary>
    internal int Crossings(int group, Vector2 center) {
        Vector2 size = drawing.TitleSize(group);
        if (size.X <= 2 * TitleSpans.Slack || size.Y <= 2 * TitleSpans.Slack)
            return 0;
        Vector2 min = center - (size / 2) + new Vector2(TitleSpans.Slack), max = center + (size / 2) - new Vector2(TitleSpans.Slack);
        int count = 0;
        RouteIndex.Found near = Near(min, max);
        for (int n = 0; n < near.Count; n++) {
            int e = near[n];
            if (!drawing.HasLine(e))
                continue;
            ReadOnlySpan<Vector2> route = drawing.Graph.Route(e);
            (Vector2 first, Vector2 last) = TitleSpans.Ends(drawing.Graph, e, route);
            for (int i = 1; i < route.Length; i++) {
                if (PixelRoutes.Meets(i == 1 ? first : route[i - 1], i == route.Length - 1 ? last : route[i], min, max, edges: false)) {
                    count++;
                    break;
                }
            }
        }
        return count;
    }

    /// <summary>Every edge's route, moved by <paramref name="shift"/>; one without a line has no points. For the line hops only.</summary>
    internal static List<List<Vector2>> Routes(ITitledDrawing drawing, Vector2 shift) {
        var routes = new List<List<Vector2>>(drawing.EdgeCount);
        for (int e = 0; e < drawing.EdgeCount; e++) {
            var points = new List<Vector2>();
            if (drawing.HasLine(e)) {
                foreach (Vector2 point in drawing.Graph.Route(e))
                    points.Add(point + shift);
            }
            routes.Add(points);
        }
        return routes;
    }
}
